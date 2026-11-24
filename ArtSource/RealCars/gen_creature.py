"""
The night hunt's creature ("Yaratık"): a hearse that something has grown into. Its panels are still dark sheet
metal, dented and heaved, but the grille has torn open into a mouth with gums and uneven teeth, the lamps have sunk
into two slanted eyes under bone brows, the shut lines have swollen shut with flesh, and flesh pushes out through
the wheel openings, the gashes and the swellings in bonnet and roof. A backbone runs from the nose over the roof
(its spines the tallest thing on it) to a fan of bones over the tail, ribs grip the blind rear of the cabin, thorns
run down both flanks; chains and hooks hang on it. The two flanks are not alike.
Built for Unity (ARABA_MODELI_TEKNIK.md) from designed surfaces (carskin.py): mouth, eyes, lamps, swellings, gashes
and seams are drawn into the skin; teeth, bones, chains and veins come from the parts below, wheels from carwheels.py.

  blender -b --python gen_creature.py -- <out .blend>

Blender: Z up, front -Y, car's left +X, metres, ground Z=0.

What the game measures stays as it was: the wheels at x 0.90, y -1.55 / 1.45, radius 0.38; the box round everything
but the wheels (the hull is that box less 0.2): half width X_MAX, front Y_MIN, rear Y_MAX - the outermost thorns,
the fangs and the tail's bones are set on those; the hood camera where it was (the HoodCamera node). The eyes are the
headlamps; their lenses, the tail's claw marks and the boils of the turn lamps glow by themselves.
"""
import bpy, bmesh, math, sys, os, random
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import carparts as cp
import carwheels as cw
import carskin as sk
from carparts import Geo, lerp, lin, clamp, smooth01
from carskin import Pchip, Region, Line
from mathutils import Vector

NAME = "creature"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None

cp.reset()
cp.materials(CarPaint=((0.42, 0.43, 0.45), 0.55, 0.52),                 # the night hunt tints it almost black
             Glass=((0.030, 0.040, 0.050), 0.0, 0.10, 1.0),             # blind panes: nothing to see inside
             Flesh=((0.36, 0.085, 0.095), 0.0, 0.45),
             FleshDark=((0.15, 0.038, 0.048), 0.0, 0.50),
             Throat=((0.040, 0.008, 0.012), 0.0, 0.60),
             Vein=((0.30, 0.035, 0.10), 0.0, 0.35),
             Bone=((0.60, 0.55, 0.42), 0.0, 0.70),
             Teeth=((0.70, 0.64, 0.45), 0.0, 0.40),
             Chain=((0.20, 0.20, 0.23), 0.5, 0.50),
             Rust=((0.28, 0.14, 0.075), 0.3, 0.80),
             Tire=((0.065, 0.065, 0.065), 0.0, 0.95),
             Rim=((0.27, 0.15, 0.085), 0.4, 0.70),
             RimShade=((0.13, 0.075, 0.045), 0.3, 0.80),
             RimDark=((0.030, 0.020, 0.016), 0.0, 0.80),
             Pupil=((0.012, 0.008, 0.006), 0.0, 0.40),
             EyeLens=((0.5, 0.45, 0.1), 0.0, 0.20, 1.0, (1.0, 0.85, 0.2, 1.5)),
             TailLens=((0.45, 0.04, 0.03), 0.0, 0.20, 1.0, (0.9, 0.05, 0.02, 0.8)),
             TurnLens=((0.5, 0.27, 0.04), 0.0, 0.20, 1.0, (1.0, 0.5, 0.05, 0.8)))

# ------------------------------------------------------------------ what the game measures (kept as it was)
WX, WR = 0.90, 0.38                 # wheels: half track, radius
YA_F, YA_R = -1.55, 1.45            # axles
X_MAX = 1.0426                      # half width of the box round everything but the wheels
Y_MIN, Y_MAX = -2.480, 2.5265       # its front and rear
Z_MAX = 2.30                        # the tallest spine
HOOD_CAMERA = (0.0, -1.13, 1.41)    # the hood view's place (as the game measured it on the model before)
ARCH = 0.48                         # wheel openings
YF, YR, HW = -2.400, 2.400, 1.000   # the body's nose and tail, its half width


# ------------------------------------------------------------------ grown shapes
def crv(pts, steps=4):
    """Catmull-Rom through the points (2D or 3D), 'steps' pieces a span."""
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


def horn(g, pts, r, mat="Bone", N=7, steps=3, power=0.85, tip=0.07, up=None, flat=1.0, knob=0.0):
    """A horn through the points (smoothed), round at its root (radius r; 'flat' squeezes it across 'up'), tapering
    to its tip; knob swells the root."""
    def sc(i, t):
        s = max(tip, (1.0 - t) ** power)
        if knob:
            s *= 1.0 + knob * math.exp(-(t / 0.10) ** 2)
        return (s * flat, s)
    return g.sweep(crv(pts, steps), cp.circle(r, N), mat, up=up, scale=sc)


def knuckle(g, c, axis, length, r, mat="Bone", N=8):
    """A vertebra: an egg along 'axis'."""
    prof = [(-length / 2, 0.0), (-0.36 * length, 0.72 * r), (-0.12 * length, r), (0.12 * length, 0.92 * r), (0.36 * length, 0.72 * r),
            (length / 2, 0.0)]
    return g.lathe(prof, mat, c, axis, N)


def vein(g, surf, view, pts, r=0.013, sx=1, mat="Vein", N=5, steps=4, taper=0.55):
    """A vein crawling over the skin along the points of a flat view, half sunk, thinning toward its end."""
    P = [h for h in (skin(surf, view, p[0], p[1], sx) for p in crv(pts, steps)) if h is not None]
    if len(P) < 3:
        return []
    path = [p + n * (r * 0.30) for p, n in P]
    path[0] = P[0][0] - P[0][1] * r
    path[-1] = P[-1][0] - P[-1][1] * r
    return g.tube(path, r, mat, N, scale=lambda i, t: (1.0 - taper * t,) * 2)


def along(P, s):
    """Point and direction at the length s along the polyline P."""
    acc = 0.0
    for a, b in zip(P, P[1:]):
        l = (b - a).length
        if s <= acc + l or b is P[-1]:
            return a + (b - a) * clamp((s - acc) / l, 0.0, 1.0), (b - a).normalized()
        acc += l


def chain(g, pts, pitch=0.072, w=0.042, r=0.0068, mat="Chain", ref=(1, 0, 0), steps=4):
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
    """A meat hook hanging from 'top', its point turned up."""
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
    """An uneven outline of about radius r round c in a flat view."""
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


# ------------------------------------------------------------------ top view: a blunt box of a hearse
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
UN, UT = 0.60, 0.62             # the nose's and the tail's sections are held this far from the centre line


# ------------------------------------------------------------------ the sheet metal is not sound any more: the flanks
# dented (inward only, so the body is never wider than drawn), bonnet and roof heaved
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


# ------------------------------------------------------------------ the lines of the side view
ZB = Pchip([-2.50, -2.40, -2.10, -1.55, -0.60, 1.45, 2.10, 2.40, 2.50], [0.400, 0.400, 0.360, 0.330, 0.315, 0.315, 0.345, 0.385, 0.385])       # lower edge
ZC = Pchip([-2.60, -2.40, -2.00, -1.40, -0.93, -0.60, 0.50, 2.60], [1.075, 1.105, 1.135, 1.158, 1.168, 1.168, 1.000, 0.800])                # bonnet, centre line
ZE = Pchip([-2.60, -2.40, -2.00, -1.40, -0.93, -0.60, 0.50, 2.60], [1.075, 1.090, 1.108, 1.126, 1.136, 1.136, 1.000, 0.800])                # ... its edges
# the cabin: a raked screen, a long roof rising a little toward the back (the beast's hunch), rounded down to the tail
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
Y_W, Y_C = -0.96, -0.82         # the last section of the bonnet, the first of the cabin
SECT = [(-2.05, 'wing'), (-1.55, 'wing'), (-1.15, 'wing'), (Y_W, 'wing'), (Y_C, 'cabin'), (-0.40, 'cabin'), (0.40, 'cabin'), (1.45, 'cabin'),
        (2.05, 'cabin')]
side = Dented(G, [(0.0, NOSE), (UN, NOSE)] + [(uy(y), section(y, k)) for y, k in SECT] + [(U - UT, TAIL), (U, TAIL)],
              kinks={4: [(0.0, 0.0), (UN, 0.0), (uy(-2.05), 0.5), (uy(2.05), 0.5), (U - UT, 0.0), (U, 0.0)],
                     6: [(0.0, 0.0), (uy(Y_W), 0.0), (uy(Y_C), 1.0), (uy(2.05), 1.0), (U - UT, 0.0), (U, 0.0)],
                     7: [(0.0, 0.0), (uy(Y_W), 0.0), (uy(Y_C), 1.0), (uy(2.05), 1.0), (U - UT, 0.0), (U, 0.0)]})

# ------------------------------------------------------------------ the shell
SETBACK = Pchip([0.0, UN, uy(-2.05), uy(-1.15), uy(Y_C), uy(-0.40), uy(1.45), uy(2.05), U - UT, U],
                [0.025, 0.028, 0.035, 0.035, 0.022, 0.030, 0.035, 0.040, 0.035, 0.035])
ZROWS = [0.44, 0.50, 0.56, 0.62, 0.76, 0.83, 0.90, 1.04, 1.24, 1.30, 1.36, 1.42, 1.54, 1.60, 1.66, 1.82]
sh = sk.Shell(side, t_low, t_can, sk.stations(G, 0.075, 0.035, at=[UN, uy(Y_W), uy(Y_C), U - UT]), SETBACK, k=3, zrows=ZROWS,
              top_step=0.08, top_w=1.0)
Y_COWL = sh.feet[0]
uAF, uAR = uy(YA_F), uy(YA_R)
ZT_TAIL = sh.z_top(U)
print("TAIL top", round(ZT_TAIL, 3), "cowl", round(Y_COWL, 3))


def zrow(k, y):
    return side.zf[k](uy(y))


def zt(y):
    return sh.z_top(uy(y))


def SV(pts):
    """Side view (y, z) -> the side patch's (u, z)."""
    return [(uy(p[0]), p[1]) for p in pts]


def TP(pts):
    """Points on the tail (distance from its centre line, z) -> the side patch's (u, z)."""
    return [(U - p[0], p[1]) for p in pts]


def same(pts):
    return [(p[0], p[1]) for p in pts]


def patch(R, conv, c, r, mat, h, seed, aspect=1.0, rot=0.0, bud=0.0):
    """A swelling of flesh drawn into the skin: an uneven outline, its middle h proud, a darker rim; bud: a boil
    standing that much higher in its middle."""
    rim = "FleshDark" if mat == "Flesh" else "Vein"
    R.append(Region(conv(blobpoly(c, r, seed, aspect, rot)), level=h, ramp=0.30 * r, mat=mat, ramp_mat=rim, sharp=(False, False), step=0.05))
    if bud > 0:
        R.append(Region(conv(blobpoly(c, 0.46 * r, seed + 7, aspect, rot, N=12)), level=h + bud, ramp=0.20 * r, mat=mat, sharp=(False, False),
                        step=0.04))


def gash(R, conv, a, b, w, seed=0):
    """A wound torn into the skin from a to b: a dark cut between swollen lips."""
    lf = leaf(a, b, w, 9, belly=0.25 * math.sin(seed * 1.7))
    R.append(Region(conv(sk.offset_poly(lf, 0.024)), inner=conv(sk.offset_poly(lf, 0.008)), level=0.012, mat="Flesh", ramp_mat="Flesh",
                    sharp=(False, False), step=0.04))
    R.append(Region(conv(lf), level=-0.014, ramp=0.008, mat="FleshDark", ramp_mat="Flesh", sharp=(False, True), step=0.04))


def seam(R, L, path, closed=False):
    """A shut line swollen shut: a bead of flesh along it."""
    rg, ln = sk.groove(path, closed=closed, width=0.036, depth=-0.014, mat="Flesh", step=0.05)
    R += rg
    L += ln


# ------------------------------------------------------------------ the face, by distance from the nose's centre line
MW = 0.645


def z_up(x):
    return 0.845 + 0.022 * (x / MW) ** 2


def z_lo(x):
    return 0.475 + 0.065 * (x / MW) ** 2


def mouth_outline(n=12, jag=0.008):
    xs = lin(-0.58, 0.58, n + 1)
    lower = [(x, z_lo(x) + (jag if i % 2 else -jag)) for i, x in enumerate(xs)]
    upper = [(x, z_up(x) + (jag if i % 2 else -jag)) for i, x in enumerate(reversed(xs))]
    zl, zu = z_lo(0.58), z_up(0.58)
    right = [(0.625, zl + 0.055), (MW, 0.5 * (zl + zu)), (0.625, zu - 0.055)]
    left = [(-x, z) for x, z in reversed(right)]
    return lower + right + upper + left


MOUTH = mouth_outline()
EYE = leaf((0.135, 0.915), (0.635, 1.005), 0.086, 9, belly=-0.62)       # a slanted slit, its inner end low
EYE_C = (0.385, 0.940)
RAG_F, RAG_R = ragged(ARCH, 3), ragged(ARCH, 8)
# swellings on the flanks (side view: centre, radius, material, height, aspect, turn, boil) - each side its own
FLANK = {True: [((-0.60, 0.72), 0.19, "Flesh", 0.016, 1.4, 12, 0.0), ((0.86, 0.80), 0.15, "FleshDark", 0.012, 1.2, -20, 0.014),
                ((2.12, 0.74), 0.12, "Flesh", 0.014, 1.0, 0, 0.0), ((1.74, 1.42), 0.16, "FleshDark", 0.014, 1.3, -10, 0.0),
                ((-2.12, 0.92), 0.080, "Flesh", 0.012, 1.9, 5, 0.0)],
         False: [((0.12, 0.80), 0.20, "Flesh", 0.016, 1.3, -15, 0.016), ((-0.76, 0.62), 0.12, "FleshDark", 0.012, 1.0, 0, 0.0),
                 ((2.14, 0.82), 0.12, "Flesh", 0.014, 1.0, 40, 0.0), ((0.98, 1.46), 0.17, "Flesh", 0.012, 1.4, 15, 0.020),
                 ((-2.14, 0.72), 0.075, "Flesh", 0.012, 1.8, 10, 0.0)]}
# ... and on bonnet and roof (top view of each half: x from the centre line)
CROWN = {True: [((0.32, -1.95), 0.14, "Flesh", 0.030, 1.0, 0, 0.030), ((0.38, -1.24), 0.12, "Flesh", 0.022, 1.2, 30, 0.0),
                ((0.31, 0.74), 0.16, "FleshDark", 0.030, 1.1, 0, 0.034), ((0.28, 1.62), 0.13, "Flesh", 0.024, 1.0, 0, 0.0),
                ((0.56, 0.20), 0.10, "Flesh", 0.012, 1.6, 80, 0.0)],
         False: [((0.31, -1.58), 0.16, "FleshDark", 0.032, 1.0, 0, 0.034), ((0.50, -2.02), 0.10, "Flesh", 0.014, 1.4, 20, 0.0),
                 ((0.29, 0.25), 0.14, "Flesh", 0.028, 1.0, 0, 0.026), ((0.25, 1.26), 0.13, "Flesh", 0.024, 1.0, 0, 0.022),
                 ((0.58, 1.70), 0.10, "FleshDark", 0.012, 1.5, 70, 0.0)]}
BROOD = (1.04, 1.44)                # the left flank's brood of small eyes (side view)
BROOD_EYES = [(-0.065, 0.030, 0.034), (0.055, 0.050, 0.026), (0.020, -0.052, 0.030), (-0.090, -0.050, 0.020), (0.095, -0.020, 0.018)]
# rust eating through the paint (centre, radius, aspect, turn): flanks, then bonnet and roof
RUST = {True: [((0.10, 0.44), 0.10, 2.4, 0), ((-2.20, 0.60), 0.085, 1.2, 0), ((2.20, 0.98), 0.10, 1.0, 0), ((0.70, 1.30), 0.12, 1.8, 10)],
        False: [((-0.30, 0.45), 0.11, 2.0, 0), ((1.30, 1.50), 0.13, 1.5, 0), ((2.22, 0.60), 0.09, 1.0, 0), ((-2.20, 0.95), 0.08, 1.4, 0)]}
RUST_TOP = {True: [((0.60, 1.10), 0.12, 1.8, 80), ((0.62, -1.62), 0.09, 1.6, 85)], False: [((0.55, -1.80), 0.10, 1.5, 30), ((0.62, 0.90), 0.11, 1.6, 85)]}
CUR = {"left": True}                # which half is being drawn (the top patch's regions ask)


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
    # ---- creases: the flank's, the sill and the foot of the glass
    L.append(Line([(u, side.zf[4](u)) for u in us if uy(-2.0) <= u <= uy(2.0)], sharp=True, step=0.3))
    for k in (6, 7):
        L.append(Line([(u, side.zf[k](u)) for u in us if uy(Y_C) <= u <= uy(2.0) and sh.z_top(u) > side.zf[k](u) + 0.05], sharp=True, step=0.3))
    # ---- rust; swellings and gashes, the brood of eyes on the left
    for i, (c, r, asp, rot) in enumerate(RUST[left]):
        R.append(Region(SV(blobpoly(c, r, 140 + i + (0 if left else 20), asp, rot)), level=None, mat="Rust", step=0.05))
    for i, (c, r, mat, h, asp, rot, bud) in enumerate(FLANK[left]):
        patch(R, SV, c, r, mat, h, 40 + i + (0 if left else 20), asp, rot, bud)
    if left:
        gash(R, SV, (-0.22, 0.50), (0.34, 0.57), 0.050, 1)
        patch(R, SV, BROOD, 0.17, "Flesh", 0.030, 77, 1.1, 0.0)
        for dy, dz, r in BROOD_EYES:
            c = (BROOD[0] + dy, BROOD[1] + dz)
            R.append(Region(SV(sk.ring(c, r, 12)), inner=SV(sk.ring(c, 0.55 * r, 10)), level=0.048, mat="EyeLens", ramp_mat="FleshDark",
                            sharp=(False, False), step=0.2))
            R.append(Region(SV(leaf((c[0], c[1] - 0.42 * r), (c[0], c[1] + 0.42 * r), 0.38 * r, 5)), level=0.049, mat="Pupil", step=0.2))
    else:
        gash(R, SV, (0.50, 0.50), (0.88, 0.60), 0.046, 2)
        gash(R, SV, (1.52, 1.34), (1.86, 1.50), 0.050, 3)
    # ---- wheel openings: torn edges with a lip of flesh
    for uc, rag in ((uAF, RAG_F), (uAR, RAG_R)):
        R.append(Region([(uc + 1.115 * dy, WR + 1.115 * dz) for dy, dz in rag], inner=[(uc + dy, WR + dz) for dy, dz in rag], level=0.020,
                        hole=True, ramp_mat="Flesh", sharp=(False, True), step=0.2, name="arch"))
    # ---- the face: the mouth torn open with its lips, the eyes sunk under their brows, nostrils, the boils of the
    # turn lamps beside the mouth's corners
    R.append(Region(sk.offset_poly(MOUTH, 0.050), inner=same(MOUTH), level=0.020, hole=True, ramp_mat="Flesh", sharp=(False, True), step=0.05,
                    name="mouth"))
    R.append(Region(sk.offset_poly(EYE, 0.032), inner=sk.offset_poly(EYE, 0.006), level=-0.024, mat="FleshDark", ramp_mat="FleshDark",
                    sharp=(False, False), step=0.05, name="socket"))
    R.append(Region(same(EYE), level=-0.014, ramp=0.016, mat="EyeLens", ramp_mat="EyeLens", sharp=(True, False), step=0.05, name="Headlight"))
    R.append(Region(leaf((EYE_C[0] + 0.004, EYE_C[1] - 0.034), (EYE_C[0] - 0.004, EYE_C[1] + 0.030), 0.024, 5), level=-0.0135, mat="Pupil", step=0.05))
    R.append(Region(leaf((0.030, 0.868), (0.062, 0.915), 0.020, 5), level=-0.012, ramp=0.004, mat="Throat", ramp_mat="FleshDark", step=0.05))
    R.append(Region(sk.ring((0.800, 0.600), 0.052, 14), inner=sk.ring((0.800, 0.600), 0.038, 14), level=0.006, mat="FleshDark", ramp_mat="FleshDark",
                    sharp=(False, False), step=0.2))
    R.append(Region(sk.ring((0.800, 0.600), 0.036, 14), inner=sk.ring((0.800, 0.600), 0.014, 8), level=0.022, mat="TurnLens", ramp_mat="TurnLens",
                    sharp=(False, False), step=0.2, name="TurnFront"))
    # ---- the tail: three glowing claw marks a side, a boil of a turn lamp under them
    for i in range(3):
        lf = leaf((0.548 + 0.092 * i, 0.838), (0.648 + 0.092 * i, 1.152), 0.052, 7)
        R.append(Region(TP(sk.offset_poly(lf, 0.016)), inner=TP(sk.offset_poly(lf, 0.002)), level=-0.010, mat="FleshDark", ramp_mat="FleshDark",
                        sharp=(False, False), step=0.05))
        R.append(Region(TP(lf), level=-0.004, ramp=0.006, mat="TailLens", ramp_mat="TailLens", step=0.05, name="Brake"))
    R.append(Region(TP(sk.ring((0.770, 0.630), 0.064, 14)), inner=TP(sk.ring((0.770, 0.630), 0.050, 14)), level=0.006, mat="FleshDark",
                    ramp_mat="FleshDark", sharp=(False, False), step=0.2))
    R.append(Region(TP(sk.ring((0.770, 0.630), 0.048, 14)), inner=TP(sk.ring((0.770, 0.630), 0.018, 8)), level=0.024, mat="TurnLens",
                    ramp_mat="TurnLens", sharp=(False, False), step=0.2, name="TurnRear"))
    # ---- blind glass in rusted frames: the door's window; the tail's
    g = band(-0.50, 0.34, 0.035, 0.085, r=0.03)
    R.append(Region(SV(sk.offset_poly(g, 0.022)), level=0.002, mat="Rust", step=0.06))
    R.append(Region(SV(g), level=-0.006, ramp=0.004, mat="Glass", ramp_mat="Rust", step=0.06, name="glass_side"))
    zw = min(1.56, ZT_TAIL - 0.07)
    g = [(p.x, p.y) for p in sk.round_poly([(-0.20, 1.245), (0.66, 1.245), (0.60, zw), (-0.20, zw)], [0, 0.04, 0.04, 0], 3)]
    R.append(Region(TP(sk.offset_poly(g, 0.022)), level=0.002, mat="Rust", step=0.06))
    R.append(Region(TP(g), level=-0.006, ramp=0.004, mat="Glass", ramp_mat="Rust", step=0.06, name="glass_rear"))
    # ---- what were shut lines: the doors' and the tail door's, swollen shut
    for y in (-0.52, 0.40):
        seam(R, L, SV([(y, 0.43), (y, 1.10)]))
    seam(R, L, TP([(0.47, 1.14), (0.47, 0.60), (0.40, 0.555), (-0.20, 0.555)]))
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
    # ---- rust, swellings and boils: each half its own
    for i, (c, r, asp, rot) in enumerate(RUST_TOP[CUR["left"]]):
        R.append(Region(blobpoly(c, r, 180 + i + (0 if CUR["left"] else 20), asp, rot), level=None, mat="Rust", step=0.05))
    for i, (c, r, mat, h, asp, rot, bud) in enumerate(CROWN[CUR["left"]]):
        patch(R, same, c, r, mat, h, 60 + i + (0 if CUR["left"] else 20), asp, rot, bud)
    # ---- the blind windscreen in its rusted frame
    g = screen(lambda x: sh.ycr(0, x) + 0.065, lambda x: -0.385 + 0.05 * (x / 0.8) ** 2, lambda y: sh.xB(y) - 0.075)
    R.append(Region(sk.offset_poly(g, 0.024), level=0.002, mat="Rust", step=0.06))
    R.append(Region(g, level=-0.006, ramp=0.004, mat="Glass", ramp_mat="Rust", step=0.06, name="glass_front"))
    # ---- the bonnet's shut line, swollen shut
    seam(R, L, sym([(p.x, p.y) for p in sk.round_poly([(0.0, -2.20), (0.74, -2.20), (0.76, -1.05), (0.0, -1.05)], [0, 0.09, 0.09, 0], 3,
                                                       closed=False)]), closed=True)
    return R, L


root = cp.empty(NAME)
skin_, T = sh.build(side_regions, top_regions)
lamps = {}
for s in "LR":
    lamps["Headlight_" + s] = sh.tagged(s, "Headlight", "Headlight~")
    lamps["TurnFront_" + s] = sh.tagged(s, "TurnFront", "TurnFront~")
    lamps["Brake_" + s] = sh.tagged(s, "Brake", "Brake~")
    lamps["TurnRear_" + s] = sh.tagged(s, "TurnRear", "TurnRear~")
rig = cp.lamp_rig(root, lamps)
body, panes = sh.finish(root, [("glass_front", "LR", "body_glass_front"), ("glass_rear", "LR", "body_glass_rear"),
                               ("glass_side", "L", "body_glass_L"), ("glass_side", "R", "body_glass_R")])
S = cp.Surf(body, *panes)


def face(x, z, lift=0.0):
    """The nose's skin at x (from the centre line) and height z."""
    p = side.P(abs(x), z, lift)
    return Vector((math.copysign(p.x, x) if x else 0.0, p.y, p.z))


FY = face(0.0, 0.95).y
RY = side.P(U, 0.80).y
print("face y", round(FY, 4), "tail y", round(RY, 4))

dt = Geo()          # mouth, teeth, brows, tail pipes
bn = Geo()          # bones
ch = Geo()          # chains, hooks, staples, the tail bar
fl = Geo()          # veins, sinews

# ------------------------------------------------------------------ the mouth: gums running back into a throat; teeth
MC = Vector((0.0, 0.0, 0.66))
rings = []
for back, shrink, drop in ((0.006, 1.02, 0.0), (0.060, 1.03, 0.0), (0.200, 0.86, 0.01), (0.360, 0.50, 0.02)):
    ring = []
    for x, z in MOUTH:
        p = face(x, z)
        ring.append(Vector((x * shrink, p.y + back, MC.z + (z - MC.z) * shrink - drop)))
    rings.append(ring)
for k, name in enumerate(("Flesh", "FleshDark", "Throat")):
    dt.grid([rings[k], rings[k + 1]], name, lambda c: Vector((-c.x, 0.0, MC.z - c.z)) + Vector((0.0, -0.2, 0.0)), closed=True)
dt.poly(rings[-1], "Throat", (0, -1, 0))
# the tongue: a dark slab lolling over the lower teeth's roots
dt.sweep(crv([(0.0, FY + 0.30, 0.545), (0.0, FY + 0.16, 0.560), (0.02, FY + 0.04, 0.575), (0.03, FY - 0.020, 0.560)], 4),
         cp.rounded_rect(0.26, 0.050, 0.022, 3), "FleshDark", up=(0, 0, 1), scale=lambda i, t: (1.0 - 0.45 * t ** 2, 1.0 - 0.3 * t))
# the outer teeth: the upper row hangs, the lower stands; uneven, they pass each other like a trap's
rnd = random.Random(21)
for k in range(13):
    x = -0.565 + 1.13 * k / 12 + 0.012 * (rnd.random() - 0.5)
    ln = (0.10 + 0.11 * (k % 3 == 1) + 0.05 * rnd.random()) * (0.8 + 0.4 * rnd.random())
    zr = z_up(x) + 0.006
    yr = face(x, zr).y + 0.020
    lean = 0.03 * (rnd.random() - 0.5)
    horn(dt, [(x, yr, zr + 0.02), (x * 1.02 + lean * 0.5, lerp(yr, FY - 0.040, 0.62), zr - 0.5 * ln), (x * 1.04 + lean, FY - 0.040, zr - 0.01 - ln)],
         0.036 + 0.008 * (k % 3 == 1), "Teeth", steps=3, power=0.9)
for k in range(11):
    x = -0.52 + 1.04 * k / 10 + 0.012 * (rnd.random() - 0.5)
    ln = (0.08 + 0.08 * (k % 2) + 0.04 * rnd.random()) * (0.8 + 0.4 * rnd.random())
    zr = z_lo(x) - 0.006
    yr = face(x, zr).y + 0.020
    lean = 0.03 * (rnd.random() - 0.5)
    horn(dt, [(x, yr, zr - 0.02), (x * 1.02 + lean * 0.5, lerp(yr, FY - 0.036, 0.62), zr + 0.5 * ln), (x * 1.03 + lean, FY - 0.036, zr + 0.01 + ln)],
         0.031, "Teeth", steps=3, power=0.9)
for k in range(9):                      # a second row deeper in
    x = -0.44 + 0.88 * k / 8
    ln = 0.07 + 0.035 * (k % 2) + 0.02 * rnd.random()
    horn(dt, [(x, FY + 0.125, z_up(x) + 0.012), (x, FY + 0.11, z_up(x) - 0.5 * ln), (x, FY + 0.095, z_up(x) - ln)], 0.024, "Teeth", N=6, steps=2)
for k in range(8):
    x = -0.39 + 0.78 * k / 7
    ln = 0.06 + 0.03 * (k % 2) + 0.02 * rnd.random()
    horn(dt, [(x, FY + 0.125, z_lo(x) - 0.012), (x, FY + 0.11, z_lo(x) + 0.5 * ln), (x, FY + 0.095, z_lo(x) + ln)], 0.022, "Teeth", N=6, steps=2)
for sx in (1, -1):
    # the fangs over the lip's corners: their points are the foremost of the creature
    zr = z_up(0.5) + 0.028
    horn(dt, [(sx * 0.50, face(0.50, zr).y + 0.010, zr), (sx * 0.512, FY - 0.036, 0.73), (sx * 0.52, FY - 0.056, 0.60), (sx * 0.52, Y_MIN + 0.0013, 0.505)],
         0.056, "Teeth", N=8, steps=3, power=0.8, tip=0.05)
    # strands of flesh across the corners
    for x0, bow in ((0.565, 0.030), (0.607, 0.016)):
        a, b = Vector((sx * x0, FY - 0.004, z_up(x0) - 0.012)), Vector((sx * x0, FY - 0.004, z_lo(x0) + 0.012))
        dt.sweep(crv([a, (a + b) / 2 + Vector((sx * 0.012, -bow, 0.0)), b], 5), cp.circle(0.011, 5), "Flesh",
                 scale=lambda i, t: (0.42 + 0.58 * (2 * t - 1) ** 2,) * 2)
    # the brow: a heavy bone over each eye, standing over the bonnet's edge
    brow = crv([(sx * 0.085, FY - 0.024, 1.040), (sx * 0.40, FY - 0.030, 1.108), (sx * 0.745, FY - 0.008, 1.172)], 5)
    bn.sweep(brow, cp.circle(0.036, 7), "Bone", up=(0, -1, 0), scale=lambda i, t: (0.80 + 0.45 * (2 * t - 1) ** 4, 0.92 + 0.5 * (2 * t - 1) ** 4))
    for p, r in ((brow[0], 0.044), (brow[-1], 0.048)):
        bn.ball(p, r, "Bone", 8, 4)

# ------------------------------------------------------------------ the tail: two rusty pipes; the bar the chains hang
# from, on two stubs, a ring round it for every chain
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

# ------------------------------------------------------------------ the backbone: bonnet, roof, the fan over the tail
for k in range(8):                      # low on the bonnet (the hood camera looks over it)
    y = -2.17 + 0.165 * k
    z = S.z(0.0, y)
    knuckle(bn, (0.0, y, z + 0.004), (0, 1, 0), 0.125, 0.038)
    for sx in (1, -1):
        horn(bn, [(sx * 0.02, y, z + 0.012), (sx * 0.07, y + 0.015, z + 0.020), (sx * 0.125, y + 0.045, S.z(sx * 0.125, y + 0.045) + 0.006)],
             0.017, N=5, steps=2)
rnd = random.Random(5)
for k in range(12):                     # the roof: a vertebra with a tall spine swept back, the tallest at Z_MAX
    y = -0.10 + 0.2 * k
    z = S.z(0.0, y)
    knuckle(bn, (0.0, y, z + 0.008), (0, 1, 0), 0.16, 0.052)
    if k < 11:
        hgt = 0.20 + 0.22 * (0.5 + 0.5 * math.sin(k * 1.3)) + 0.05 * rnd.random()
        zt_ = min(z + hgt, Z_MAX - 0.004)
        horn(bn, [(0.0, y - 0.01, z), (0.012 * math.sin(2.1 * k), y + 0.03, lerp(z, zt_, 0.55)), (0.02 * math.sin(2.1 * k + 1.0), y + 0.15, zt_)],
             0.048, steps=3, power=0.8, up=(0, 1, 0), flat=0.6)
for y0 in (0.62, 1.02, 1.42, 1.82):     # ribs from the backbone over the roof's edge and down the blind rear of the cabin
    for sx in (1, -1):
        pts = [(sx * 0.04, y0, S.z(sx * 0.04, y0) + 0.020)]
        for x, dy, lift in ((0.28, -0.020, 0.034), (0.55, -0.035, 0.038), (0.76, -0.030, 0.040)):
            pts.append((sx * x, y0 + dy, S.z(sx * x, y0 + dy) + lift))
        zr = S.z(sx * 0.78, y0 - 0.02)
        pts.append((sx * (S.x(y0 - 0.02, zr - 0.07, sx) + 0.030), y0 - 0.02, zr - 0.022))
        for z, dy, off in ((1.70, 0.0, 0.040), (1.52, 0.04, 0.036), (1.34, 0.12, 0.024), (1.22, 0.17, 0.004)):
            pts.append((sx * (S.x(y0 + dy, z, sx) + off), y0 + dy, z))
        horn(bn, pts, 0.036, steps=3, power=0.6, tip=0.10)
for k in range(-2, 3):                  # the fan over the tail: its points are the rearmost of the creature
    x0 = 0.19 * k
    z0 = S.z(x0, 2.14)
    horn(bn, [(x0, 2.14, z0 - 0.02), (0.225 * k, 2.33, z0 + 0.075 + 0.02 * abs(k)), (0.262 * k, Y_MAX - 0.0015, z0 + 0.05 + 0.06 * abs(k))],
         0.046, steps=4, power=0.75, up=(0, 0, 1), flat=0.8)

# ------------------------------------------------------------------ flanks: thorns, chains
for sx in (1, -1):
    for k in range(13):                 # hooked thorns swept back along the flank's crease; every third one out to X_MAX
        y = -1.95 + 0.31 * k
        z = 0.965 + 0.012 * math.sin(1.7 * k + (0.0 if sx > 0 else 1.9))
        big = 1.0 + 0.25 * (k % 3 == 1)
        xb = S.x(y, z, sx, default=0.98)
        xm = S.x(y + 0.11, z + 0.03, sx, default=xb)
        xt = X_MAX - 0.003 if k % 3 == 1 else min(S.x(y + 0.21, z + 0.09, sx, default=xb) + 0.032, X_MAX - 0.008)
        horn(bn, [(sx * (xb - 0.012), y, z), (sx * (xm + 0.018), y + 0.11 * big, z + 0.030 * big), (sx * xt, y + 0.215 * big, z + 0.100 * big)],
             0.046 * big, steps=3, power=0.8, up=(0, 0, 1), flat=0.60)

    def flank(y, z, sx=sx):             # where a chain lies: just off the skin, never past the box
        return Vector((sx * min(S.x(y, z, sx, default=1.0) + 0.022, X_MAX - 0.0290), y, z))
    chain(ch, [flank(y, z) for y, z in crv([(-0.66, 0.975), (-0.36, 0.80), (0.05, 0.69), (0.45, 0.67), (0.85, 0.75), (1.20, 0.90),
                                           (1.50, 0.975)], 4)], ref=(sx, 0, 0), steps=1)
    y0, z1 = (-0.85, 0.66) if sx > 0 else (2.10, 0.62)       # a loose end with a hook, another place on each side
    end = chain(ch, [flank(y0 + 0.02 * s, lerp(0.965, z1, s)) for s in lin(0.0, 1.0, 5)], ref=(sx, 0, 0), steps=1)
    hook(ch, end, 0.085, turn=math.pi / 2)


# ------------------------------------------------------------------ staples across the gashes and along a seam
def staples(P, w, n, lift=0.016):
    """P(t) -> a point of the skin's side view along a wound; n staples across it, w wide."""
    for i in range(n):
        t = (i + 0.5) / n
        a, b = P(t - 0.02), P(t + 0.02)
        h = skin(S, *a)
        if h is None:
            continue
        p, nr = h
        hb = skin(S, *b)
        if hb is None:
            continue
        T_ = (hb[0] - p).normalized()
        across = nr.cross(T_).normalized()
        ch.sweep([p - across * (w / 2) + nr * 0.002, p + nr * lift, p + across * (w / 2) + nr * 0.002], cp.circle(0.0045, 4, math.pi / 4), "Chain")


staples(lambda t: ('side', lerp(-0.22, 0.34, t), lerp(0.50, 0.57, t), 1), 0.10, 5)
staples(lambda t: ('side', lerp(0.50, 0.88, t), lerp(0.50, 0.60, t), -1), 0.10, 4)
staples(lambda t: ('side', lerp(1.52, 1.86, t), lerp(1.34, 1.50, t), -1), 0.10, 3)
staples(lambda t: ('side', -0.52, lerp(0.50, 1.05, t), -1), 0.085, 6)
staples(lambda t: ('side', 0.40, lerp(0.50, 1.05, t), 1), 0.085, 6)

# ------------------------------------------------------------------ veins: over bonnet, screen and roof from the nose
# back, never close enough to run side by side; down the flanks from under the thorns
paths = []
for seed in range(6):
    rnd = random.Random(seed + 40)
    x = (rnd.random() - 0.5) * 1.1
    xs = []
    for i in range(15):
        xs.append(x)
        x = clamp(x + (rnd.random() - 0.5) * 0.30, -0.62, 0.62)
    paths.append(xs)
GAP = 0.06
for i in range(15):
    for s in range(1, 6):
        for _ in range(12):
            hit = [paths[t][i] for t in range(s) if abs(paths[s][i] - paths[t][i]) < GAP - 1e-9]
            if not hit:
                break
            sg = 1.0 if paths[s][i] >= hit[0] else -1.0
            nx = hit[0] + sg * GAP
            paths[s][i] = nx if abs(nx) <= 0.62 else hit[0] - sg * GAP
for seed, xs in enumerate(paths):
    rnd = random.Random(seed + 90)
    pts = [(x, -2.02 + 0.28 * i) for i, x in enumerate(xs)]
    vein(fl, S, 'top', pts, 0.014 - 0.001 * (seed % 3), steps=3)
    for _ in range(2):                  # side shoots
        i = rnd.randrange(1, 12)
        sg = 1.0 if rnd.random() < 0.5 else -1.0
        x, y = pts[i]
        vein(fl, S, 'top', [(x, y), (x + sg * 0.09, y + 0.10), (clamp(x + sg * 0.20, -0.80, 0.80), y + 0.17),
                            (clamp(x + sg * 0.27, -0.84, 0.84), y + 0.30)], 0.009, steps=3, taper=0.7)
for sx, y0s in ((1, (-0.70, -0.18, 0.30, 0.78, 2.08)), (-1, (-0.86, -0.34, 0.50, 0.82, 2.22))):
    for i, y in enumerate(y0s):
        b = 0.03 * math.sin(2.1 * i + sx)
        vein(fl, S, 'side', [(y, 0.955), (y + 0.035 + b, 0.84), (y - 0.02 + b, 0.72), (y + 0.03, 0.60), (y + 0.01 - b, 0.50)], 0.011, sx,
             steps=3, taper=0.6)

dt.to_object("body_details", body)
bn.to_object("body_bones", body)
fl.to_object("body_flesh", body)
ch.to_object("body_chains", body)

# ------------------------------------------------------------------ underside: wells and floor; axles, sinews and
# dampers in the wells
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

# ------------------------------------------------------------------ wheels: knobbly tyres on rusty dished wheels, a bone spike
W = 0.256                # with the side walls' bulge the tyre is 0.28 wide, as it was
RIM = 0.20
af = cw.flange_a(W)
wheel = dict(R=WR, W=W, rim_R=RIM, N=40, lip=0.016, barrel_drop=0.030,
             tyre=dict(grooves=3, groove_w=0.018, groove_d=0.012, crown=0.006, bulge=0.012, blocks=0.012),
             face=[dict(kind="disc", prof=[(af - 0.050, 0.040), (af - 0.050, 0.095), (af - 0.030, 0.120), (af - 0.030, 0.168), (af - 0.012, RIM - 0.012)],
                        th=0.008, mat="Rim", wall="RimShade", holes=dict(n=6, shape="trap", r0=0.124, r1=0.164, w0=0.020, w1=0.032, fillet=0.006)),
                   dict(kind="ring", prof=[(af - 0.052, 0.062), (af - 0.040, 0.058), (af - 0.020, 0.036), (0.136, 0.0)], mat="Bone", N=8),
                   dict(kind="lugs", n=5, r=0.076, a=af - 0.052, mat="Chain", size=0.012, h=0.016, phase=18.0)])
cw.add_wheels(root, wheel, wheel, WX, WX, YA_F, YA_R)

# ------------------------------------------------------------------ the hood view's place, as it was
cp.empty("HoodCamera", root).location = HOOD_CAMERA

# ------------------------------------------------------------------ z-fighting, checks, report, save
cp.finish(root, rig, NAME, OUT)
