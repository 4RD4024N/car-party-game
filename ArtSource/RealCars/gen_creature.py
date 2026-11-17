"""
The night hunt's creature ("Yaratık"): half hearse, half beast - a warped van grown through with flesh, its grille
torn open into a toothed mouth, its headlights two slanted eyes; a backbone with spines along hood and roof, ribs
gripping the cabin, thorns down both flanks, chains, stitched wounds. Built procedurally for Unity
(ARABA_MODELI_TEKNIK.md) with the shared parts of carparts.py / carwheels.py:

  blender -b --python gen_creature.py -- <out .blend>

Blender: Z up, front -Y, car's left +X, metres, ground Z=0. Root empty "creature" -> body (the lower shell: wheel
wells, the mouth, shut lines), body_cabin, body_glass_* (blind panes), body_details (mouth, teeth, eyes, lamps, tail
pipes), body_bones, body_flesh, body_chains, body_under, 4 wheel-*, LampRig. Export with export_realcar.py.

What the game measures stays as on the first model (ArtSource/Party/_build/build_creature.py): the wheels at x 0.90,
y -1.55 / 1.45, radius 0.38; the box round everything but the wheels (the hull is that box less 0.2): half width
X_MAX, front Y_MIN, rear Y_MAX - the outermost thorns, the fangs and the tail bones are set on those. The lamps are
where they were: the eyes are the headlamps, their lenses glow by themselves (EyeLens, TailLens, TurnLens).
"""
import bpy, bmesh, math, sys, os, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import carparts as cp
import carwheels as cw
from carparts import Geo, lerp, lin, tab, clamp, smooth01
from mathutils import Vector

NAME = "creature"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None

cp.reset()
cp.materials(CarPaint=((0.62, 0.62, 0.62), 0.55, 0.55),                 # the night hunt tints it almost black
             Glass=((0.035, 0.05, 0.065), 0.0, 0.10, 1.0),              # blind panes: nothing to see inside
             Flesh=((0.42, 0.11, 0.13), 0.0, 0.45),
             FleshDark=((0.17, 0.045, 0.06), 0.0, 0.50),
             Throat=((0.045, 0.010, 0.014), 0.0, 0.60),
             Vein=((0.33, 0.04, 0.12), 0.0, 0.35),
             Bone=((0.62, 0.58, 0.45), 0.0, 0.70),
             Teeth=((0.72, 0.66, 0.46), 0.0, 0.40),
             Chain=((0.20, 0.20, 0.23), 0.5, 0.50),
             Rust=((0.30, 0.15, 0.08), 0.3, 0.80),
             Tire=((0.065, 0.065, 0.065), 0.0, 0.95),
             Rim=((0.27, 0.15, 0.085), 0.4, 0.70),
             RimShade=((0.13, 0.075, 0.045), 0.3, 0.80),
             RimDark=((0.030, 0.020, 0.016), 0.0, 0.80),
             Pupil=((0.012, 0.008, 0.006), 0.0, 0.40),
             EyeLens=((0.5, 0.45, 0.1), 0.0, 0.20, 1.0, (1.0, 0.85, 0.2, 1.5)),
             TailLens=((0.45, 0.04, 0.03), 0.0, 0.20, 1.0, (0.9, 0.05, 0.02, 0.8)),
             TurnLens=((0.5, 0.27, 0.04), 0.0, 0.20, 1.0, (1.0, 0.5, 0.05, 0.8)))

# ------------------------------------------------------------------ what the game measures (as the first model)
WX, WR = 0.90, 0.38                 # wheels: half track, radius
YA_F, YA_R = -1.55, 1.45            # axles
X_MAX = 1.0426                      # half width of the box round everything but the wheels
Y_MIN, Y_MAX = -2.480, 2.5265       # its front and rear
Z_MAX = 2.30                        # the tallest spine
SILL = 1.16                         # the hood's height; the cabin stands on it
ARCH = 0.48

# ------------------------------------------------------------------ grown shapes
OUTW = {'top': Vector((0, 0, 1)), 'front': Vector((0, -1, 0)), 'rear': Vector((0, 1, 0))}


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


def skin(surf, view, a, b, sx=1):
    """(point, outward normal) of the skin under a point of a flat view - 'side' (y, z) on the side sx; 'top' (x, y),
    'front' / 'rear' (x, z) with x taken on the side sx - or None."""
    h = surf.side(a, b, sx) if view == 'side' else surf.view(view, sx * a, b)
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


def blob(g, surf, view, c, r, mat, h=0.014, rim=None, sx=1, seed=0, N=16, wob=0.22, aspect=1.0, rot=0.0, sink=0.007,
         rings=((0.86, 0.60), (0.60, 0.92), (0.30, 1.0))):
    """A patch grown on the skin: an uneven outline of about radius r round c (a point of the flat view), cast onto
    the body; its rim sunk into the skin, its middle h proud. rim: the material of the outer band."""
    rnd = random.Random(1000 + seed)
    ph = [rnd.uniform(0.0, 2 * math.pi) for _ in range(3)]
    cr, sr = math.cos(math.radians(rot)), math.sin(math.radians(rot))
    mid = skin(surf, view, c[0], c[1], sx)
    if mid is None:
        print("blob: no skin at", view, c)
        return []
    ax = 0 if view == 'side' else (2 if view == 'top' else 1)       # the axis the view looks along
    rows = []
    for f, lf in ((1.0, None),) + tuple(rings):
        row = []
        for i in range(N):
            t = 2 * math.pi * i / N
            rr = r * f * (1.0 + wob * (0.5 * math.sin(2 * t + ph[0]) + 0.3 * math.sin(3 * t + ph[1]) + 0.2 * math.sin(5 * t + ph[2])))
            u, v = rr * math.cos(t) * aspect, rr * math.sin(t)
            hit = skin(surf, view, c[0] + u * cr - v * sr, c[1] + u * sr + v * cr, sx)
            if hit is None or abs(hit[0][ax] - mid[0][ax]) > 0.10 + 1.6 * rr:       # fell off an edge
                print("blob: off the skin at", view, c, r)
                return []
            row.append(hit[0] + hit[1] * (-sink if lf is None else h * lf))
        rows.append(row)
    vr = [[g.bm.verts.new(p) for p in row] for row in rows]
    vc = g.bm.verts.new(mid[0] + mid[1] * h)
    fs = []
    for k in range(len(vr) - 1):
        name = (rim or mat) if k == 0 else mat
        for i in range(N):
            fs.append(g._face((vr[k][i], vr[k][(i + 1) % N], vr[k + 1][(i + 1) % N], vr[k + 1][i]), name))
    for i in range(N):
        fs.append(g._face((vr[-1][i], vr[-1][(i + 1) % N], vc), mat))
    fs = [f for f in fs if f]
    for f in fs:
        g._orient(f, mid[1])
    return fs


def tumour(g, surf, view, c, r, mat, sx=1, seed=0, rim="FleshDark", buds=3):
    """A swelling with smaller ones budding round it."""
    blob(g, surf, view, c, r, mat, h=0.50 * r, rim=rim, sx=sx, seed=seed, N=14, rings=((0.90, 0.40), (0.70, 0.78), (0.42, 0.96)))
    rnd = random.Random(500 + seed)
    for k in range(buds):
        a, d, rb = rnd.uniform(0, 2 * math.pi), r * rnd.uniform(0.85, 1.15), r * rnd.uniform(0.28, 0.45)
        blob(g, surf, view, (c[0] + d * math.cos(a), c[1] + d * math.sin(a)), rb, mat, h=0.6 * rb, rim=rim, sx=sx, seed=seed * 10 + k,
             N=10, rings=((0.86, 0.50), (0.55, 0.92)))


def vein(g, surf, view, pts, r=0.013, sx=1, mat="Vein", N=5, steps=4, taper=0.55):
    """A vein crawling over the skin along the points of a flat view, half sunk, thinning toward its end."""
    P = [h for h in (skin(surf, view, p[0], p[1], sx) for p in crv(pts, steps)) if h is not None]
    if len(P) < 3:
        return []
    path = [p + n * (r * 0.30) for p, n in P]
    path[0] = P[0][0] - P[0][1] * r
    path[-1] = P[-1][0] - P[-1][1] * r
    return g.tube(path, r, mat, N, scale=lambda i, t: (1.0 - taper * t,) * 2)


def wound(g, surf, view, pts, sx=1, w=0.055, h=0.017, step=0.075):
    """A gash along the points of a flat view: two swollen lips with the dark cut between them, closed with staples."""
    P = [hh for hh in (skin(surf, view, p[0], p[1], sx) for p in crv(pts, 5)) if hh is not None]
    if len(P) < 3:
        return
    up = sum((n for _, n in P), Vector((0, 0, 0))).normalized()
    sec = [(-w / 2, -0.006), (-0.30 * w, 0.85 * h), (-0.07 * w, h), (0.0, 0.25 * h), (0.07 * w, h), (0.30 * w, 0.85 * h), (w / 2, -0.006)]
    names = ["Flesh", "Flesh", "FleshDark", "FleshDark", "Flesh", "Flesh", "Flesh"]

    def swell(t):
        return 0.25 + 0.75 * math.sin(math.pi * t) ** 0.6
    fs = g.sweep([p for p, _ in P], sec, names, up=up, scale=lambda i, t: (swell(t),) * 2)
    g.shade(60, fs)
    total = sum((b[0] - a[0]).length for a, b in zip(P, P[1:]))
    acc, last = 0.0, -1.0
    for i in range(1, len(P) - 1):
        acc += (P[i][0] - P[i - 1][0]).length
        t = acc / total
        if acc - last < step or t < 0.10 or t > 0.90:
            continue
        last = acc
        p, n = P[i]
        T = (P[i + 1][0] - P[i - 1][0]).normalized()
        S_ = n.cross(T).normalized()
        s = swell(t)
        g.sweep([p - S_ * (w * 0.62 * s) + n * 0.002, p + n * (h * s + 0.007), p + S_ * (w * 0.62 * s) + n * 0.002],
                cp.circle(0.0042, 4, math.pi / 4), "Chain")


def along(P, s):
    """Point and direction at the length s along the polyline P."""
    acc = 0.0
    for a, b in zip(P, P[1:]):
        l = (b - a).length
        if s <= acc + l or b is P[-1]:
            return a + (b - a) * clamp((s - acc) / l, 0.0, 1.0), (b - a).normalized()
        acc += l


def chain(g, pts, pitch=0.066, w=0.040, r=0.0065, mat="Chain", ref=(1, 0, 0), steps=4):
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


def clip_x(poly, x0, keep_less):
    """The part of a polygon [(x, z)] on one side of x = x0."""
    out = []
    for i in range(len(poly)):
        p, q = poly[i], poly[(i + 1) % len(poly)]
        ip, iq = (p[0] <= x0) == keep_less, (q[0] <= x0) == keep_less
        if ip:
            out.append((p[0], p[1]))
        if ip != iq:
            t = (x0 - p[0]) / (q[0] - p[0])
            out.append((x0, p[1] + (q[1] - p[1]) * t))
    return out


def grow(poly, d):
    """An outline pushed out from its middle by d."""
    c = sum((Vector(p) for p in poly), Vector((0, 0))) / len(poly)
    return [tuple(Vector(p) + (Vector(p) - c).normalized() * d) for p in poly]


def leaf(a, b, w, n=7, belly=0.0, power=0.8):
    """A leaf (a slit eye, a claw mark) from a to b in a flat view: w wide in the middle. belly (-1..1) moves the
    width to one side."""
    A, B = Vector(a), Vector(b)
    t = (B - A).normalized()
    nr = Vector((-t.y, t.x))
    L = (B - A).length
    one = [A + t * (L * s) + nr * (w * 0.5 * (1 + belly) * math.sin(math.pi * s) ** power) for s in lin(0.0, 1.0, n)]
    two = [A + t * (L * s) - nr * (w * 0.5 * (1 - belly) * math.sin(math.pi * s) ** power) for s in lin(0.0, 1.0, n)]
    return [tuple(p) for p in two] + [tuple(p) for p in reversed(one[1:-1])]


def ragged(R, seed, N=44):
    """A torn wheel opening: a circle of about R, uneven (counter-clockwise seen from the car's left, from 12
    degrees under the rear of the axle line)."""
    rnd = random.Random(seed)
    p1, p2, p3 = (rnd.uniform(0.0, 2 * math.pi) for _ in range(3))
    out = []
    for i in range(N):
        t = 2 * math.pi * i / N - math.radians(12)
        rr = R * (1.0 + 0.030 * math.sin(3 * t + p1) + 0.020 * math.sin(7 * t + p2) + 0.010 * math.sin(13 * t + p3))
        out.append((rr * math.cos(t), rr * math.sin(t)))
    return out


def warp(ob):
    """The shell buckled: the flanks dented (inward only, so the body is never wider than drawn), hood and roof
    heaved. The same on both sides, so parts mirrored across the car still sit on the skin."""
    for v in ob.data.vertices:
        x, y, z = v.co
        ax = abs(x)
        n1 = math.sin(2.3 * y + 1.1) * math.cos(3.1 * z + 0.4)
        n2 = math.sin(5.1 * y - 0.7) * math.sin(4.3 * ax + 2.0 * z + 1.3)
        n3 = math.sin(1.7 * y + 0.9) * math.cos(2.9 * ax + 0.6)
        side = smooth01((ax - 0.72) / 0.20)
        dent = side * (0.018 * 0.5 * (1.0 - n1) + 0.006 * 0.5 * (1.0 - n2))
        if ax > 1e-6:
            v.co.x -= math.copysign(dent, x)
        v.co.z += (1.0 - side) * smooth01((z - 0.45) / 0.20) * (0.016 * n3 + 0.006 * n2)
    ob.data.update()


# ------------------------------------------------------------------ lower shell: y, half width, bottom z, top z, crown
TUB = [
    (-2.40, 0.840, 0.400, 1.080, 0.010),
    (-2.34, 0.890, 0.385, 1.092, 0.016),
    (-2.22, 0.950, 0.360, 1.105, 0.022),
    (-2.00, 0.990, 0.340, 1.120, 0.028),
    (-1.70, 1.000, 0.330, 1.130, 0.030),
    (-1.40, 1.000, 0.320, 1.140, 0.030),
    (-1.15, 1.000, 0.315, 1.150, 0.028),
    (-0.90, 1.000, 0.310, 1.160, 0.020),
    (-0.60, 0.995, 0.305, 1.160, 0.000),
    (-0.30, 0.990, 0.300, 1.160, 0.000),
    (0.00, 0.990, 0.300, 1.160, 0.000),
    (0.30, 0.990, 0.300, 1.160, 0.000),
    (0.60, 0.990, 0.300, 1.160, 0.000),
    (0.90, 0.990, 0.300, 1.160, 0.000),
    (1.20, 0.990, 0.300, 1.160, 0.000),
    (1.50, 0.990, 0.300, 1.160, 0.000),
    (1.80, 0.985, 0.305, 1.160, 0.000),
    (2.05, 0.975, 0.315, 1.160, 0.000),
    (2.22, 0.950, 0.335, 1.160, 0.000),
    (2.33, 0.915, 0.365, 1.160, 0.000),
    (2.38, 0.900, 0.380, 1.160, 0.000),
]
NT = len(TUB)


def tub_half(y, W, zb, zt, c):
    h = zt - zb
    return [(0.0, y, zb), (0.40 * W, y, zb), (0.66 * W, y, zb), (0.93 * W, y, zb + 0.09 * h), (W, y, zb + 0.30 * h),
            (W, y, zb + 0.55 * h), (W, y, zb + 0.78 * h), (0.99 * W, y, zt - 0.05), (0.955 * W, y, zt - 0.008),
            (0.80 * W, y, zt + 0.15 * c), (0.50 * W, y, zt + 0.60 * c), (0.22 * W, y, zt + 0.92 * c), (0.0, y, zt + c)]


def tub_mat(j, k):
    if j <= 1:
        return "Underbody"
    ym = 0.5 * (TUB[k][0] + TUB[k + 1][0])
    if ym < -2.25:                      # the face's flesh runs round the nose
        return "Flesh"
    if j == 2:
        return "FleshDark"
    if j == 3 and ym < -0.9:            # jaw and cheeks
        return "Flesh"
    return "CarPaint"


root = cp.empty(NAME)
tub = cp.loft([tub_half(*t) for t in TUB], tub_mat,
              lambda j, e: "Underbody" if j <= 1 else ("Flesh" if e == 0 else "CarPaint"),
              crease=lambda j, k: {2: 0.3, 7: 0.4}.get(j, 0.0),
              ring_crease=lambda j, k: 0.85 if k in (0, NT - 1) and j >= 2 else 0.0)
body = tub.to_object("body", root)
cp.subsurf(body, 2)
warp(body)
ARCH_F, ARCH_R = ragged(ARCH, 3), ragged(ARCH, 8)
cp.flare_arches(body, [(YA_F, WR, ARCH, 0.022, 0.16), (YA_R, WR, ARCH, 0.022, 0.16)], 0.80)
cp.boolean(body, cp.arch_cutter([(YA_F, WR, ARCH_F), (YA_R, WR, ARCH_R)], 0.60, 1.20, mat_name="FleshDark"))
S0 = cp.Surf(body)                      # the shell before the mouth is cut: what the face is laid on
FY, RY = S0.yf(0.0, 0.95), S0.yr(0.0, 0.80)
print("face y", round(FY, 4), "tail y", round(RY, 4))


def face(x, z):
    return S0.yf(x, z, default=FY)


def tail(x, z):
    return S0.yr(x, z, default=RY)


# the mouth: the grille torn open - a wide grin, its edge ragged, a throat behind
MW = 0.645


def z_up(x):
    return 0.845 + 0.022 * (x / MW) ** 2


def z_lo(x):
    return 0.475 + 0.065 * (x / MW) ** 2


def mouth_outline(n=12, jag=0.007):
    xs = lin(-0.58, 0.58, n + 1)
    lower = [(x, z_lo(x) + (jag if i % 2 else -jag)) for i, x in enumerate(xs)]
    upper = [(x, z_up(x) + (jag if i % 2 else -jag)) for i, x in enumerate(reversed(xs))]
    zl, zu = z_lo(0.58), z_up(0.58)
    right = [(0.625, zl + 0.055), (MW, 0.5 * (zl + zu)), (0.625, zu - 0.055)]
    left = [(-x, z) for x, z in reversed(right)]
    return lower + right + upper + left


MOUTH = mouth_outline()
cut = Geo()
cut.prism(MOUTH, "FleshDark", (0.0, FY + 0.22, 0.0), (1, 0, 0), (0, 0, 1), 0.45)
cp.boolean(body, cut.to_object("cutter"))
cut = Geo()
cut.prism([(0.36 * math.cos(a), 0.665 + 0.125 * math.sin(a)) for a in (2 * math.pi * i / 16 for i in range(16))], "Throat",
          (0.0, FY + 0.42, 0.0), (1, 0, 0), (0, 0, 1), 0.30)
cp.boolean(body, cut.to_object("cutter"))
# what is left of the car: the bonnet's shut line, the doors, the tail door
cp.cut_grooves(body, S0, [('top', cp.fillet([(0.76, -2.12), (0.76, -1.02), (-0.76, -1.02), (-0.76, -2.12)], 0.09, 3, closed=True), (1,), True),
                          ('side', [(-0.52, 1.11), (-0.52, 0.40)], (1, -1)),
                          ('side', [(0.36, 1.11), (0.36, 0.40)], (1, -1)),
                          ('rear', cp.fillet([(0.47, 1.13), (0.47, 0.56), (-0.47, 0.56), (-0.47, 1.13)], 0.05, 3), (1,))], batch=4)
cp.tidy(body, 38)
print("body polys", len(body.data.polygons), [m.name for m in body.data.materials])

# ------------------------------------------------------------------ cabin: a raked screen, slit windows, a long roof
ROOF = [(-0.95, 1.10), (-0.90, 1.16), (-0.55, 1.58), (-0.20, 1.84), (0.30, 1.875), (1.60, 1.90), (2.15, 1.86), (2.38, 1.62)]
CY = [-0.95, -0.90, -0.82, -0.72, -0.61, -0.50, -0.38, -0.26, -0.14, 0.0, 0.16, 0.32, 0.44, 0.60, 0.82, 1.04, 1.20, 1.45, 1.70,
      1.92, 2.10, 2.18, 2.26, 2.33, 2.368]
NC = len(CY)


def cab_half(y):
    """Half ring: 0-1 the foot in the lower shell, 2 the sill, 3-4 the window, 5 the rail's lower edge, 6 the roof's
    corner, 7 the rail's inner edge, 8-10 the roof (the screen and the tail window where the ring is low)."""
    zt = max(tab(ROOF, y), SILL + 0.004)
    zb = SILL - 0.03
    xb = 0.94 * tab(TUB, y, 1)
    rise = zt - SILL
    k = clamp(rise / 0.30, 0.04, 1.0)
    xt = xb - 0.085 * clamp(rise / 0.70, 0.0, 1.0)

    def xz(z):
        return lerp(xb, xt, clamp((z - SILL) / max(rise, 1e-3), 0.0, 1.0))
    zw0 = SILL + 0.20 * k
    zw1 = max(zw0 + 0.002, min(1.68, zt - 0.19 * k))
    zs = max(zw1 + 0.002, zt - 0.10 * k)
    zc = max(zs + 0.002, zt - 0.035 * k)
    c = 0.022 * k
    pts = [(0.0, zb - 0.10), (xb - 0.02, zb - 0.10), (xb, zb), (xz(zw0), zw0), (xz(zw1), zw1), (xz(zs) + 0.004, zs), (xz(zc), zc),
           (xt - 0.055, zt - 0.010 * k), (0.62 * xt, zt + 0.45 * c), (0.30 * xt, zt + 0.85 * c), (0.0, zt + c)]
    return [(x, y, z) for x, z in pts]


def cab_mat(j, k):
    ym = 0.5 * (CY[k] + CY[k + 1])
    if j in (7, 8, 9) and (-0.82 < ym < -0.26 or 2.18 < ym < 2.33):         # screen, tail window
        return "Glass"
    if j == 3 and (-0.50 < ym < 0.32 or 0.44 < ym < 1.04):                  # door glass, the second window
        return "Glass"
    return "CarPaint"


cab = cp.loft([cab_half(y) for y in CY], cab_mat, lambda j, e: "CarPaint",
              crease=lambda j, k: {2: 0.5, 3: 0.8, 4: 0.8, 5: 0.5, 7: 0.4}.get(j, 0.0),
              ring_crease=lambda j, k: 0.8 if k == NC - 1 and j >= 2 else 0.0)
cabin = cab.to_object("body_cabin", body)
cp.subsurf(cabin, 1)
warp(cabin)
cp.drop_under(cabin, S0)
panes = cp.make_windows(cabin, body, frames=(("Rust", 0.022, -0.006),), corner=0.03)
cp.shade_ob(cabin, 40)
print("panes", [p.name for p in panes])
S = cp.Surf(body, cabin, *panes)

lamps = {}
dt = Geo()          # mouth, teeth, eyes, lamps, tail pipes
bn = Geo()          # bones
fl = Geo()          # flesh
ch = Geo()          # chains, hooks, the tail bar

# ------------------------------------------------------------------ the face
# lips round the mouth, lumpy
lip = [(p[0], face(p[0], p[1]) - 0.008, p[1]) for p in cp.resample(MOUTH, 0.05, closed=True)]
dt.sweep(lip, cp.rounded_rect(0.066, 0.058, 0.024, 3), "Flesh", up=(0, -1, 0), closed=True,
         scale=lambda i, t: (1.0 + 0.18 * math.sin(18 * math.pi * t + 1.0), 1.0 + 0.15 * math.sin(14 * math.pi * t)))
# the outer teeth: the upper row hangs, the lower stands; they pass each other like a trap's
rnd = random.Random(21)
for k in range(12):
    x = -0.565 + 1.13 * k / 11
    ln = 0.13 + 0.09 * (k % 3 == 1) + 0.03 * rnd.random()
    zr = z_up(x) + 0.010
    yr = face(x, zr) + 0.012
    horn(dt, [(x, yr, zr), (x * 1.02, lerp(yr, FY - 0.047, 0.62), zr - 0.5 * ln), (x * 1.04, FY - 0.047, zr - 0.01 - ln)],
         0.040 + 0.006 * (k % 3 == 1), "Teeth", steps=3, power=0.9)
for k in range(11):
    x = -0.52 + 1.04 * k / 10
    ln = 0.09 + 0.07 * (k % 2) + 0.03 * rnd.random()
    zr = z_lo(x) - 0.010
    yr = face(x, zr) + 0.012
    horn(dt, [(x, yr, zr), (x * 1.02, lerp(yr, FY - 0.042, 0.62), zr + 0.5 * ln), (x * 1.03, FY - 0.042, zr + 0.01 + ln)],
         0.033, "Teeth", steps=3, power=0.9)
# a second row deeper in
for k in range(9):
    x = -0.44 + 0.88 * k / 8
    ln = 0.07 + 0.035 * (k % 2) + 0.02 * rnd.random()
    horn(dt, [(x, FY + 0.115, z_up(x) + 0.012), (x, FY + 0.10, z_up(x) - 0.5 * ln), (x, FY + 0.085, z_up(x) - ln)], 0.025, "Teeth",
         N=6, steps=2)
for k in range(8):
    x = -0.39 + 0.78 * k / 7
    ln = 0.06 + 0.03 * (k % 2) + 0.02 * rnd.random()
    horn(dt, [(x, FY + 0.115, z_lo(x) - 0.012), (x, FY + 0.10, z_lo(x) + 0.5 * ln), (x, FY + 0.085, z_lo(x) + ln)], 0.023, "Teeth",
         N=6, steps=2)
for sx in (1, -1):
    # the fangs over the lip's corners: their points are the foremost of the creature
    zr = z_up(0.5) + 0.028
    horn(dt, [(sx * 0.50, face(0.50, zr) - 0.004, zr), (sx * 0.512, FY - 0.036, 0.73), (sx * 0.52, FY - 0.056, 0.60), (sx * 0.52, Y_MIN + 0.002, 0.505)],
         0.056, "Teeth", N=8, steps=3, power=0.8, tip=0.05)
    # strands of flesh across the corners
    for x0, bow in ((0.565, 0.030), (0.607, 0.016)):
        a, b = Vector((sx * x0, FY - 0.012, z_up(x0) - 0.015)), Vector((sx * x0, FY - 0.012, z_lo(x0) + 0.015))
        dt.sweep(crv([a, (a + b) / 2 + Vector((sx * 0.012, -bow, 0.0)), b], 5), cp.circle(0.011, 5), "Flesh",
                 scale=lambda i, t: (0.42 + 0.58 * (2 * t - 1) ** 2,) * 2)

# the eyes: slanted slits, the inner end low; a slit pupil; the headlamps
EYE_A, EYE_B = (0.135, 0.930), (0.635, 1.022)
EYE = leaf(EYE_A, EYE_B, 0.086, 9, belly=-0.62)
XC = 0.5 * (EYE_A[0] + EYE_B[0])
ye = face(XC, 0.97)
E = Geo()
for piece in (clip_x(EYE, XC - 0.013, True), clip_x(EYE, XC + 0.013, False)):
    E.prism(piece, "EyeLens", (0.0, ye + 0.012, 0.0), (1, 0, 0), (0, 0, 1), 0.023, bevel=0.004, seg=2, back=False)
lamps["Headlight_L"], lamps["Headlight_R"] = dt.both(E)
E.bm.free()
E = Geo()
E.prism(clip_x(clip_x(EYE, XC + 0.013, True), XC - 0.013, False), "Pupil", (0.0, ye + 0.012, 0.0), (1, 0, 0), (0, 0, 1), 0.0195, back=False)
SOCKET = grow(EYE, 0.017)
E.prism(SOCKET, "FleshDark", (0.0, ye + 0.012, 0.0), (1, 0, 0), (0, 0, 1), 0.016, back=False)
E.sweep([(p[0], face(p[0], p[1]) - 0.005, p[1]) for p in cp.resample(grow(EYE, 0.024), 0.04, closed=True)], cp.circle(0.013, 5),
        "Flesh", up=(0, -1, 0), closed=True)
# the brow: a heavy bone over each eye, standing over the hood's edge
brow = crv([(0.085, FY - 0.030, 1.045), (0.40, FY - 0.040, 1.115), (0.745, FY - 0.014, 1.180)], 5)
E.sweep(brow, cp.circle(0.037, 7), "Bone", up=(0, -1, 0), scale=lambda i, t: (0.80 + 0.45 * (2 * t - 1) ** 4, 0.92 + 0.5 * (2 * t - 1) ** 4))
for p, r in ((brow[0], 0.047), (brow[-1], 0.052)):
    E.ball(p, r, "Bone", 8, 4)
# a nostril slit
E.prism(leaf((0.030, 0.893), (0.062, 0.940), 0.020, 5), "Throat", (0.0, face(0.045, 0.915) + 0.004, 0.0), (1, 0, 0), (0, 0, 1), 0.008, back=False)
dt.both(E)
E.bm.free()
# the turn lamps: amber boils beside the mouth's corners
for m in (False, True):
    side = "R" if m else "L"
    lamps["TurnFront_" + side] = cp.round_lamp(dt, (0.745, face(0.745, 0.63) - 0.004, 0.63), 0.036, (0, -1, 0), lens="TurnLens",
                                               bezel="FleshDark", bezel_w=0.014, proud=0.008, bulge=0.35, inner="TurnLens", N=12,
                                               mirror=m, back=0.02)

# ------------------------------------------------------------------ the tail
# brake lamps: three glowing claw marks a side; a boil of a turn lamp under them
SL = Geo()
slashes = []
for i in range(3):
    a, b = (0.548 + 0.092 * i, 0.838), (0.648 + 0.092 * i, 1.152)
    yl = tail(0.5 * (a[0] + b[0]), 0.995)
    lf = leaf(a, b, 0.052, 7)
    SL.prism([(-x, z) for x, z in lf], "TailLens", (0.0, yl - 0.012, 0.0), (-1, 0, 0), (0, 0, 1), 0.022, bevel=0.004, seg=2, back=False)
    slashes.append((yl, lf))
lamps["Brake_L"], lamps["Brake_R"] = dt.both(SL)
SL.bm.free()
SL = Geo()
for yl, lf in slashes:
    SL.prism([(-x, z) for x, z in grow(lf, 0.013)], "FleshDark", (0.0, yl - 0.012, 0.0), (-1, 0, 0), (0, 0, 1), 0.016, back=False)
dt.both(SL)
SL.bm.free()
for m in (False, True):
    side = "R" if m else "L"
    lamps["TurnRear_" + side] = cp.round_lamp(dt, (0.77, tail(0.77, 0.65) + 0.004, 0.65), 0.048, (0, 1, 0), lens="TurnLens",
                                              bezel="FleshDark", bezel_w=0.016, proud=0.008, bulge=0.35, inner="TurnLens", N=12,
                                              mirror=m, back=0.02)
# two rusty tail pipes
for sx in (1, -1):
    c = Vector((sx * 0.46, Y_MAX - 0.027, 0.44))
    r = 0.072
    dt.lathe([(-0.36, r * 0.92), (-0.03, r), (0.0, r * 1.07), (0.0, r * 0.80), (-0.30, r * 0.74)], ["Rust", "Rust", "Rust", "Underbody"],
             c, (0, 1, 0), 12)
    dt.disc(c - Vector((0, 0.30, 0)), (0, 1, 0), r * 0.74, "Underbody", 12)
    dt.torus(c - Vector((0, 0.112, 0)), (0, 1, 0), r + 0.012, 0.012, "Chain", 12, 5)
# the bar the tail chains hang from, on two stubs; a ring round it for every chain
ch.bar((-0.64, RY + 0.045, 0.610), (0.64, RY + 0.045, 0.640), 0.085, 0.055, "Rust", (0, 1, 0), 0.014)
for x in (-0.30, 0.30):
    ch.box((x - 0.035, RY - 0.02, 0.595), (x + 0.035, RY + 0.030, 0.655), "Rust")
for i, x in enumerate((-0.55, 0.0, 0.58)):
    zb = 0.625 + 0.015 * x / 0.64
    ch.torus((x, RY + 0.045, zb), (1, 0, 0), 0.064, 0.007, "Chain", 12, 4)
    end = chain(ch, [(x, RY + 0.060, zb - 0.075), (x + 0.03, RY + 0.085, 0.47), (x + 0.02, RY + 0.100, 0.38), (x + 0.06, RY + 0.105, 0.29),
                     (x + 0.05, RY + 0.100, 0.215)])
    hook(ch, end, 0.085, turn=(3.5, 0.0, 2.8)[i])

# ------------------------------------------------------------------ the backbone: hood, roof, the fan over the tail
for k in range(8):                      # low on the hood (the hood camera looks over it)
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
        hgt = 0.20 + 0.18 * (0.5 + 0.5 * math.sin(k * 1.3)) + 0.04 * rnd.random()
        zt = min(z + hgt, Z_MAX - 0.004)
        horn(bn, [(0.0, y - 0.01, z), (0.0, y + 0.03, lerp(z, zt, 0.55)), (0.0, y + 0.15, zt)], 0.048, steps=3, power=0.8, up=(0, 1, 0),
             flat=0.6)
for y0 in (0.0, 0.5, 1.0, 1.5, 2.0):    # ribs from the backbone over the roof's edge and down across the windows
    for sx in (1, -1):
        pts = [(sx * 0.04, y0, S.z(sx * 0.04, y0) + 0.020)]
        for x, dy, lift in ((0.28, -0.020, 0.034), (0.55, -0.035, 0.038), (0.76, -0.030, 0.040)):
            pts.append((sx * x, y0 + dy, S.z(sx * x, y0 + dy) + lift))
        zr = S.z(sx * 0.78, y0 - 0.02)
        pts.append((sx * (S.x(y0 - 0.02, zr - 0.07, sx) + 0.030), y0 - 0.02, zr - 0.022))
        for z, dy, off in ((1.74, 0.0, 0.040), (1.59, 0.04, 0.036), (1.43, 0.12, 0.022)):
            pts.append((sx * (S.x(y0 + dy, z, sx) + off), y0 + dy, z))
        horn(bn, pts, 0.036, steps=3, power=0.6, tip=0.10)
for k in range(-2, 3):                  # the fan over the tail window: its points are the rearmost of the creature
    x0 = 0.19 * k
    z0 = S.z(x0, 2.14)
    horn(bn, [(x0, 2.14, z0 - 0.02), (0.225 * k, 2.33, z0 + 0.075 + 0.02 * abs(k)), (0.262 * k, Y_MAX - 0.0015, z0 + 0.05 + 0.06 * abs(k))],
         0.046, steps=4, power=0.75, up=(0, 0, 1), flat=0.8)

# ------------------------------------------------------------------ flanks: thorns, chains, wounds
for sx in (1, -1):
    for k in range(13):                 # hooked thorns swept back under the shoulder; every third one out to X_MAX
        y = -1.95 + 0.31 * k
        z = 0.965 + 0.012 * math.sin(1.7 * k + (0.0 if sx > 0 else 1.9))
        big = 1.0 + 0.25 * (k % 3 == 1)
        xb = S.x(y, z, sx, default=0.98)
        xm = S.x(y + 0.11, z + 0.03, sx, default=xb)
        xt = X_MAX - 0.003 if k % 3 == 1 else min(S.x(y + 0.21, z + 0.09, sx, default=xb) + 0.032, X_MAX - 0.008)
        horn(bn, [(sx * (xb - 0.012), y, z), (sx * (xm + 0.018), y + 0.11 * big, z + 0.030 * big), (sx * xt, y + 0.215 * big, z + 0.100 * big)],
             0.046 * big, steps=3, power=0.8, up=(0, 0, 1), flat=0.60)

    def flank(y, z, sx=sx):             # where a chain lies: just off the skin, never past the box
        return Vector((sx * min(S.x(y, z, sx, default=1.0) + 0.022, X_MAX - 0.0205), y, z))
    chain(ch, [flank(y, z) for y, z in crv([(-0.66, 0.975), (-0.36, 0.80), (0.05, 0.69), (0.45, 0.67), (0.85, 0.75), (1.20, 0.90),
                                           (1.50, 0.975)], 4)], ref=(sx, 0, 0), steps=1)
    y0, z1 = (-0.85, 0.66) if sx > 0 else (2.10, 0.62)       # a loose end with a hook, another place on each side
    end = chain(ch, [flank(y0 + 0.02 * s, lerp(0.965, z1, s)) for s in lin(0.0, 1.0, 5)], ref=(sx, 0, 0), steps=1)
    hook(ch, end, 0.085, turn=math.pi / 2)

wound(fl, S, 'side', [(-0.92, 0.52), (-0.65, 0.47), (-0.30, 0.52), (0.00, 0.47)], 1)
wound(fl, S, 'side', [(0.05, 0.42), (0.35, 0.47), (0.65, 0.43), (0.84, 0.48)], -1)
wound(fl, S, 'top', [(-0.56, -1.78), (-0.44, -1.48), (-0.53, -1.16)])
wound(fl, S, 'rear', [(-0.30, 0.76), (-0.05, 0.90), (0.22, 1.04)], w=0.06, h=0.019)
wound(fl, S, 'side', [(1.30, 1.42), (1.52, 1.50), (1.78, 1.46)], -1, w=0.05)

# the wheel openings: lips of flesh round the torn edges
LIP = [(-0.014, -0.060), (-0.014, 0.004), (-0.004, 0.014), (0.020, 0.016), (0.042, 0.008), (0.050, -0.006)]
L = Geo()
cp.arch_lip(L, S0, YA_F, WR, ARCH, LIP, "Flesh", sides=(1,), outline=ARCH_F)
cp.arch_lip(L, S0, YA_R, WR, ARCH, LIP, "Flesh", sides=(1,), outline=ARCH_R)
fl.both(L)
L.bm.free()

# ------------------------------------------------------------------ flesh: swellings, patches, veins
for i, (x, y, r, m) in enumerate(((0.32, -1.95, 0.15, "Flesh"), (-0.30, -1.58, 0.17, "FleshDark"), (0.36, -1.22, 0.12, "Flesh"),
                                  (-0.28, 0.25, 0.15, "Flesh"), (0.30, 0.74, 0.17, "FleshDark"), (-0.24, 1.26, 0.14, "Flesh"),
                                  (0.27, 1.76, 0.15, "FleshDark"))):
    tumour(fl, S, 'top', (x, y), r, m, seed=i, rim="Vein" if m == "FleshDark" else "FleshDark")
PATCHES = [  # view, side, centre, radius, material, height, aspect, turn
    ('side', 1, (-0.55, 0.74), 0.20, "Flesh", 0.016, 1.5, 12), ('side', 1, (0.64, 0.86), 0.15, "FleshDark", 0.012, 1.2, -20),
    ('side', 1, (2.17, 0.72), 0.12, "Flesh", 0.014, 1.0, 0), ('side', 1, (-0.12, 1.50), 0.15, "Flesh", 0.012, 1.3, 30),
    ('side', 1, (1.75, 1.42), 0.17, "FleshDark", 0.014, 1.4, -10),
    ('side', -1, (0.12, 0.84), 0.21, "Flesh", 0.016, 1.3, -15), ('side', -1, (-0.74, 0.62), 0.13, "FleshDark", 0.012, 1.0, 0),
    ('side', -1, (2.16, 0.80), 0.12, "Flesh", 0.014, 1.0, 40), ('side', -1, (0.74, 1.52), 0.17, "Flesh", 0.012, 1.4, 15),
    ('top', 1, (0.30, -0.66), 0.14, "Flesh", 0.014, 1.2, 0), ('top', 1, (-0.52, -2.22), 0.13, "Flesh", 0.014, 1.5, 20),
    ('top', 1, (0.62, -2.20), 0.11, "FleshDark", 0.012, 1.3, -30), ('top', 1, (-0.50, 2.02), 0.13, "Flesh", 0.014, 1.0, 0),
    ('rear', 1, (-0.18, 0.82), 0.15, "FleshDark", 0.012, 1.5, 25), ('rear', 1, (0.24, 1.30), 0.14, "Flesh", 0.014, 1.2, 0),
    ('front', 1, (0.0, 1.01), 0.070, "FleshDark", 0.010, 0.8, 0),
    # tongues of the face's flesh reaching back over the hood and round the nose
    ('top', 1, (0.21, -2.12), 0.12, "Flesh", 0.014, 1.9, 90), ('top', 1, (-0.25, -2.15), 0.10, "Flesh", 0.012, 1.8, 80),
    ('top', 1, (-0.02, -2.02), 0.075, "Flesh", 0.012, 2.4, 90),
    ('side', 1, (-2.13, 0.95), 0.085, "Flesh", 0.012, 2.2, 5), ('side', 1, (-2.17, 0.70), 0.070, "Flesh", 0.012, 1.8, -8),
    ('side', -1, (-2.15, 0.90), 0.080, "Flesh", 0.012, 2.0, -6), ('side', -1, (-2.16, 0.68), 0.075, "Flesh", 0.012, 2.0, 10),
]
for i, (view, sx, c, r, m, h, asp, rot) in enumerate(PATCHES):
    blob(fl, S, view, c, r, m, h=h, rim="FleshDark" if m == "Flesh" else "Vein", sx=sx, seed=40 + i, aspect=asp, rot=rot)

# veins over hood, screen and roof: seven wander back from the nose, never close enough to run side by side
paths = []
for seed in range(7):
    rnd = random.Random(seed + 40)
    x = (rnd.random() - 0.5) * 1.1
    xs = []
    for i in range(15):
        xs.append(x)
        x = clamp(x + (rnd.random() - 0.5) * 0.30, -0.62, 0.62)
    paths.append(xs)
GAP = 0.05
for i in range(15):
    for s in range(1, 7):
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
    vein(fl, S, 'top', pts, 0.015 - 0.001 * (seed % 3), steps=3)
    for _ in range(2):                  # side shoots
        i = rnd.randrange(1, 12)
        sg = 1.0 if rnd.random() < 0.5 else -1.0
        x, y = pts[i]
        vein(fl, S, 'top', [(x, y), (x + sg * 0.09, y + 0.10), (clamp(x + sg * 0.20, -0.80, 0.80), y + 0.17),
                            (clamp(x + sg * 0.27, -0.84, 0.84), y + 0.30)], 0.009, steps=3, taper=0.7)
# veins running down the flanks from under the thorns
for sx, y0s in ((1, (-0.70, -0.18, 0.30, 0.78, 2.08)), (-1, (-0.86, -0.34, 0.50, 0.82, 2.22))):
    for i, y in enumerate(y0s):
        b = 0.03 * math.sin(2.1 * i + sx)
        vein(fl, S, 'side', [(y, 0.955), (y + 0.035 + b, 0.84), (y - 0.02 + b, 0.72), (y + 0.03, 0.60), (y + 0.01 - b, 0.50)], 0.011, sx,
             steps=3, taper=0.6)

rig = cp.lamp_rig(root, lamps)
dt.to_object("body_details", body)
bn.to_object("body_bones", body)
fl.to_object("body_flesh", body)
ch.to_object("body_chains", body)

# ------------------------------------------------------------------ underside: axles, sinews and dampers in the wells
u = Geo()
for ya in (YA_F, YA_R):
    u.cyl((-0.80, ya, WR), (0.80, ya, WR), 0.036, "Chassis", 8)
    for sx in (1, -1):
        u.cyl((sx * 0.66, ya + 0.07, 0.83), (sx * 0.73, ya + 0.02, WR + 0.03), 0.024, "Rust", 8)
        u.tube(crv([(sx * 0.63, ya - 0.15, 0.80), (sx * 0.67, ya - 0.10, 0.62), (sx * 0.74, ya - 0.03, WR + 0.02)], 3), 0.017, "Flesh", 6)
        u.tube(crv([(sx * 0.62, ya + 0.20, 0.74), (sx * 0.66, ya + 0.13, 0.58), (sx * 0.75, ya + 0.04, WR)], 3), 0.014, "FleshDark", 6)
u.ball((0.0, YA_R, WR), 0.11, "Chassis", 10, 5)
u.to_object("body_under", body)

# ------------------------------------------------------------------ wheels: knobbly tyres on rusty dished wheels, a bone spike
W = 0.256                # with the side walls' bulge the tyre is 0.28 wide, as the first model's
RIM = 0.20
af = cw.flange_a(W)
wheel = dict(R=WR, W=W, rim_R=RIM, N=40, lip=0.016, barrel_drop=0.030,
             tyre=dict(grooves=3, groove_w=0.018, groove_d=0.012, crown=0.006, bulge=0.012, blocks=0.012),
             face=[dict(kind="disc", prof=[(af - 0.050, 0.040), (af - 0.050, 0.095), (af - 0.030, 0.120), (af - 0.030, 0.168), (af - 0.012, RIM - 0.012)],
                        th=0.008, mat="Rim", wall="RimShade", holes=dict(n=6, shape="trap", r0=0.124, r1=0.164, w0=0.020, w1=0.032, fillet=0.006)),
                   dict(kind="ring", prof=[(af - 0.052, 0.062), (af - 0.040, 0.058), (af - 0.020, 0.036), (0.136, 0.0)], mat="Bone", N=8),
                   dict(kind="lugs", n=5, r=0.076, a=af - 0.052, mat="Chain", size=0.012, h=0.016, phase=18.0)])
cw.add_wheels(root, wheel, wheel, WX, WX, YA_F, YA_R)

# ------------------------------------------------------------------ z-fighting, checks, report, save
cp.finish(root, rig, NAME, OUT)
