"""
The outer skin of the three-door hot hatch of the eighties (hatch-80s), read off a four-view drawing (one pixel 10.06 mm, scaled by the
wheelbase of 2475) and photographs: 3980 x 1665 mm without the arch trims, roof 1403. A boxy hatchback: an upright nose that is one
grille from wing to wing, bumpers standing out as black bands, a crease along the whole flank that becomes the ledge under the tail lamps,
a broad rear pillar. As in rally_hatch_shell.py the ring is a net of given points: ten heights for every key column.
Blender axes: Z up, nose -Y, the car's left +X.

  ring    lo foot of lip / sill, li, b0 bumper band's foot, b1 b2 its face, bi back at the body, gl gt the grille (gt: the flank's crease,
          the tail lamps' foot), hh the wing's shoulder / the lamps' head, be bonnet's edge, belt, foot of the rear window
  top     bonnet, windscreen, roof, hatch: columns from the middle out
  side    the side windows and the rear pillar; it closes to a point (FB) over the tail lamp
"""
import math
from mathutils import Vector
from cargrid import Mono, Spline, fair, lerp, sm

AXF, AXR = -1.1846, 1.2902
WR = 0.292                      # tyre radius (185/60 R14, a little fuller)
ZC, RA = 0.300, 0.325           # wheel arch: centre height, radius

ROWK = ["lo", "li", "b0", "b1", "b2", "bi", "gl", "gt", "hh", "be"]
# shares of the way to the next row: one per segment
FR = [[0], [0, .5], [0], [0, .33, .67], [0, .5], [0], [0, .5, .93], [0, .25, .6], [0, .5]]
RI, _i = {}, 0
for n_, f_ in zip(ROWK, FR + [[0]]):
    RI[n_] = _i
    _i += len(f_)
NR = _i

ZA, ZB = .520, .575                                                         # the arches' upper corners: from there the opening runs on its circle
_c = lambda ax, z, s: ax + s * (RA if z <= ZC else math.sqrt(RA * RA - (z - ZC) ** 2))
YA = _c(AXF, ZA, -1), _c(AXF, ZA, 1), _c(AXR, ZB, -1), _c(AXR, ZB, 1)
F_, G_, H_ = AXF - RA, AXF + RA, AXR - RA                          # the openings stand upright below their middle
I_ = AXR + RA
TOP = ZC + RA

# name, segments to the next, hard corner?, ten points (x, y, z)
COLS = [
    ("F0", 3, 0, [(0, -1.79, 0.178), (0, -1.818, 0.262), (0, -1.882, 0.378), (0, -1.97, 0.392), (0, -1.982, 0.502), (0, -1.912, 0.522), (0, -1.903, 0.553), (0, -1.87, 0.742), (0, -1.858, 0.763), (0, -1.838, 0.778)]),
    ("F1", 3, 0, [(0.3, -1.785, 0.178), (0.3, -1.813, 0.262), (0.3, -1.877, 0.378), (0.3, -1.965, 0.392), (0.3, -1.977, 0.502), (0.3, -1.907, 0.522), (0.3, -1.898, 0.553), (0.3, -1.865, 0.742), (0.3, -1.853, 0.762), (0.3, -1.833, 0.777)]),
    ("F2", 2, 0, [(0.46, -1.774, 0.178), (0.475, -1.802, 0.262), (0.485, -1.866, 0.378), (0.5, -1.95, 0.392), (0.5, -1.962, 0.502), (0.5, -1.896, 0.522), (0.5, -1.887, 0.553), (0.495, -1.854, 0.742), (0.49, -1.842, 0.757), (0.475, -1.822, 0.772)]),
    ("FC", 3, 0, [(0.605, -1.756, 0.178), (0.624, -1.784, 0.262), (0.643, -1.844, 0.378), (0.662, -1.926, 0.392), (0.667, -1.937, 0.502), (0.664, -1.878, 0.522), (0.667, -1.87, 0.553), (0.66, -1.838, 0.742), (0.648, -1.822, 0.757), (0.63, -1.8, 0.764)]),
    ("K", 3, 0, [(0.686, -1.728, 0.178), (0.704, -1.744, 0.262), (0.719, -1.786, 0.378), (0.737, -1.862, 0.392), (0.744, -1.867, 0.502), (0.728, -1.818, 0.522), (0.738, -1.818, 0.553), (0.728, -1.786, 0.716), (0.7, -1.768, 0.753), (0.636, -1.72, 0.783)]),
    ("SD", 3, 0, [(0.755, -1.655, 0.178), (0.767, -1.66, 0.262), (0.774, -1.66, 0.378), (0.791, -1.67, 0.392), (0.795, -1.67, 0.502), (0.783, -1.66, 0.522), (0.788, -1.66, 0.565), (0.786, -1.66, 0.699), (0.752, -1.65, 0.766), (0.646, -1.6, 0.801)]),
    ("A0", 5, 0, [(.790, F_, .178), (.800, F_, .262), (.806, F_, .372), (.816, F_, .392), (.819, F_, .470), (.819, YA[0], ZA), (0.82, -1.435, 0.632), (0.816, -1.44, 0.706), (0.776, -1.45, 0.792), (0.657, -1.46, 0.8215)]),
    ("AX", 5, 0, [(0, 0, 0), (0, 0, 0), (0, 0, 0), (0, 0, 0), (0, 0, 0), (.828, AXF, TOP), (0.831, -1.182, 0.674), (0.83, -1.182, 0.724), (0.792, -1.182, 0.822), (0.681, -1.185, 0.873)]),
    ("A1", 2, 0, [(.785, G_, .205), (.800, G_, .257), (.812, G_, .337), (.819, G_, .400), (.822, G_, .470), (.826, YA[1], ZA), (0.83, -0.93, 0.628), (0.832, -0.925, 0.736), (0.804, -0.95, 0.834), (0.697, -1.0, 0.897)]),
    ("HR", 1, 0, [(0.785, -0.8, 0.205), (0.8, -0.8, 0.257), (0.812, -0.8, 0.337), (0.819, -0.8, 0.405), (0.822, -0.8, 0.475), (0.825, -0.803, 0.53), (0.828, -0.807, 0.622), (0.833, -0.814, 0.742), (0.813, -0.815, 0.838), (0.724, -0.795, 0.914)]),
    ("WB", 1, 0, [(0.785, -0.77, 0.205), (0.8, -0.77, 0.257), (0.812, -0.77, 0.337), (0.819, -0.774, 0.405), (0.822, -0.778, 0.475), (0.825, -0.781, 0.53), (0.828, -0.785, 0.622), (0.833, -0.782, 0.742), (0.816, -0.762, 0.838), (0.757, -0.7, 0.918)]),
    ("DF", 2, 0, [(0.785, -0.7, 0.205), (0.8, -0.702, 0.257), (0.812, -0.708, 0.337), (0.819, -0.722, 0.405), (0.822, -0.731, 0.475), (0.825, -0.737, 0.53), (0.828, -0.742, 0.622), (0.833, -0.73, 0.743), (0.819, -0.708, 0.8392), (0.768, -0.668, 0.92)]),
    ("GS", 4, 0, [(0.785, -0.5, 0.205), (0.8, -0.5, 0.257), (0.812, -0.5, 0.337), (0.819, -0.5, 0.405), (0.822, -0.5, 0.475), (0.825, -0.5, 0.53), (0.828, -0.5, 0.622), (0.833, -0.5, 0.744), (0.819, -0.5, 0.8404), (0.777, -0.501, 0.9215)]),
    ("WT", 5, 0, [(0.785, -0.08, 0.205), (0.8, -0.08, 0.257), (0.812, -0.08, 0.337), (0.819, -0.08, 0.405), (0.822, -0.08, 0.475), (0.825, -0.08, 0.53), (0.828, -0.08, 0.622), (0.833, -0.08, 0.748), (0.819, -0.08, 0.8452), (0.786, -0.08, 0.928)]),
    ("BF", 1, 0, [(0.785, 0.33, 0.205), (0.8, 0.335, 0.257), (0.812, 0.35, 0.337), (0.819, 0.38, 0.405), (0.822, 0.387, 0.475), (0.825, 0.389, 0.53), (0.828, 0.39, 0.622), (0.833, 0.39, 0.752), (0.819, 0.388, 0.85), (0.787, 0.382, 0.935)]),
    ("DR", 2, 0, [(0.785, 0.395, 0.205), (0.8, 0.4, 0.257), (0.812, 0.415, 0.337), (0.819, 0.445, 0.405), (0.822, 0.452, 0.475), (0.825, 0.454, 0.53), (0.828, 0.455, 0.622), (0.833, 0.455, 0.753), (0.819, 0.453, 0.8512), (0.787, 0.447, 0.936)]),
    ("QG", 4, 0, [(0.785, 0.487, 0.205), (0.8, 0.487, 0.257), (0.812, 0.487, 0.337), (0.819, 0.487, 0.405), (0.822, 0.487, 0.475), (0.825, 0.487, 0.53), (0.828, 0.487, 0.622), (0.833, 0.487, 0.754), (0.819, 0.487, 0.8524), (0.7865, 0.487, 0.937)]),
    ("RF", 3, 0, [(0.785, 0.76, 0.205), (0.8, 0.76, 0.257), (0.812, 0.76, 0.337), (0.819, 0.76, 0.405), (0.822, 0.76, 0.475), (0.825, 0.76, 0.53), (0.828, 0.76, 0.622), (0.833, 0.76, 0.756), (0.819, 0.76, 0.8548), (0.783, 0.76, 0.943)]),
    ("B0", 5, 0, [(.788, H_, .205), (.802, H_, .260), (.813, H_, .337), (.820, H_, .400), (.823, H_, .470), (.828, YA[2], ZB), (0.83, 1.045, 0.632), (0.833, 1.035, 0.758), (0.816, 1.005, 0.857), (0.777, 0.98, 0.948)]),
    ("BX", 5, 0, [(0, 0, 0), (0, 0, 0), (0, 0, 0), (0, 0, 0), (0, 0, 0), (.829, AXR, TOP), (0.83, 1.29, 0.676), (0.829, 1.29, 0.76), (0.806, 1.27, 0.864), (0.765, 1.24, 0.956)]),
    ("B1", 2, 0, [(.768, I_, .285), (.780, I_, .325), (.794, I_, .424), (.808, I_, .440), (.810, I_, .490), (.813, YA[3], ZB), (0.816, 1.555, 0.636), (0.815, 1.565, 0.761), (0.788, 1.56, 0.88), (0.744, 1.545, 0.965)]),
    ("BS", 3, 0, [(0.758, 1.668, 0.285), (0.77, 1.67, 0.338), (0.783, 1.672, 0.432), (0.803, 1.68, 0.446), (0.808, 1.68, 0.564), (0.798, 1.672, 0.587), (0.804, 1.672, 0.645), (0.803, 1.674, 0.768), (0.773, 1.664, 0.905), (0.734, 1.652, 0.974)]),
    ("FB", 2, 0, [(0.722, 1.755, 0.285), (0.735, 1.768, 0.34), (0.748, 1.78, 0.435), (0.78, 1.812, 0.448), (0.786, 1.818, 0.566), (0.766, 1.798, 0.589), (0.776, 1.795, 0.645), (0.776, 1.794, 0.772), (0.74, 1.772, 0.944), (0.722, 1.765, 0.979)]),
    ("CS", 3, 0, [(0.66, 1.812, 0.285), (0.67, 1.828, 0.342), (0.682, 1.842, 0.437), (0.702, 1.91, 0.449), (0.707, 1.92, 0.567), (0.7, 1.866, 0.59), (0.706, 1.872, 0.645), (0.702, 1.868, 0.774), (0.664, 1.832, 0.947), (0.702, 1.786, 0.983)]),
    ("LI", 1, 0, [(0.48, 1.845, 0.285), (0.48, 1.864, 0.342), (0.48, 1.88, 0.437), (0.48, 1.96, 0.449), (0.48, 1.97, 0.567), (0.48, 1.909, 0.59), (0.47, 1.92, 0.645), (0.458, 1.916, 0.775), (0.548, 1.86, 0.947), (0.676, 1.804, 0.986)]),
    ("RC", 5, 0, [(0.42, 1.85, 0.285), (0.42, 1.869, 0.342), (0.42, 1.885, 0.437), (0.42, 1.965, 0.449), (0.42, 1.975, 0.567), (0.42, 1.913, 0.59), (0.42, 1.924, 0.645), (0.42, 1.919, 0.775), (0.47, 1.873, 0.947), (0.65, 1.82, 0.988)]),
    ("R1", 3, 0, [(0.3, 1.856, 0.285), (0.3, 1.875, 0.342), (0.3, 1.891, 0.437), (0.3, 1.972, 0.449), (0.3, 1.982, 0.567), (0.3, 1.919, 0.59), (0.3, 1.931, 0.645), (0.3, 1.926, 0.776), (0.3, 1.89, 0.947), (0.255, 1.884, 0.997)]),
    ("R0", 0, 0, [(0, 1.86, 0.285), (0, 1.879, 0.342), (0, 1.895, 0.437), (0, 1.977, 0.449), (0, 1.987, 0.567), (0, 1.924, 0.59), (0, 1.937, 0.645), (0, 1.932, 0.776), (0, 1.899, 0.947), (0, 1.892, 0.999)]),
]
NAMES = [c[0] for c in COLS]
CI, _i = {}, 0
for n_, k_, _h, _p in COLS:
    CI[n_] = _i
    _i += k_
NC = _i + 1
NX = CI["FC"]
assert NX == CI["R0"] - CI["RC"], (NX, CI["R0"] - CI["RC"])
PT = {n: [Vector(p) for p in ps] for n, _k, _h, ps in COLS}
ARCH = ((AXF, CI["A0"], CI["AX"], CI["A1"], "bi"), (AXR, CI["B0"], CI["BX"], CI["B1"], "bi"))
AR = ROWK.index("bi")


def _lines():
    """Every key row as points over the dense columns: monotone between the hard corners."""
    out = []
    brk = [0] + [i for i, c in enumerate(COLS) if c[2]] + [len(COLS) - 1]
    for r in range(len(ROWK)):
        L = [None] * NC
        for a, b in zip(brk, brk[1:]):
            ks = [i for i in range(a, b + 1) if not (r < AR and NAMES[i] in ("AX", "BX"))]
            u = [0.0]
            for i, j in zip(ks, ks[1:]):
                u.append(u[-1] + (PT[NAMES[j]][r] - PT[NAMES[i]][r]).length + 1e-6)
            m = [Mono([(t, PT[NAMES[i]][r][d]) for t, i in zip(u, ks)]) for d in range(3)]
            for n, (i, j) in enumerate(zip(ks, ks[1:])):
                c0, c1 = CI[NAMES[i]], CI[NAMES[j]]
                for c in range(c0, c1 + 1):
                    t = lerp(u[n], u[n + 1], (c - c0) / (c1 - c0))
                    L[c] = Vector(tuple(f(t) for f in m))
        out.append(L)
    for ax, c0, _cm, c1, _r in ARCH:                              # the openings' upper edges, on their circles
        t0 = math.pi - math.asin(((ZA if ax < 0 else ZB) - ZC) / RA)
        for c in range(c0, c1 + 1):
            t = lerp(t0, math.pi - t0, (c - c0) / (c1 - c0))
            out[AR][c] = Vector((out[AR][c].x, ax + RA * math.cos(t), ZC + RA * math.sin(t)))
    return out


LINES = _lines()
FAIRED = []


def in_arch(c):
    return next((a for a in ARCH if a[1] < c < a[3]), None)


def key_of(c):
    k = max(i for i, n in enumerate(NAMES) if CI[n] <= c)
    return NAMES[k], (c - CI[NAMES[k]]) / COLS[k][1] if COLS[k][1] else 0.0


def keyed(*t):
    m = Mono([(CI[k], v) for k, v in t])
    return lambda c: m(c)


# how hard a row's corner is; elsewhere the section runs through the row in a curve
HARD = {"li": lambda c: 1, "b0": keyed(("F0", 1), ("SD", 1), ("A0", .3), ("A1", .6), ("B0", .6), ("B1", .3), ("BS", 1), ("R0", 1)),
        "b1": keyed(("F0", .7), ("SD", .7), ("A0", 0), ("B1", 0), ("BS", .7), ("R0", .7)), "b2": keyed(("F0", .45), ("SD", .45), ("A0", 0), ("B1", 0), ("BS", .45), ("R0", .45)),
        "bi": keyed(("F0", 1), ("SD", 1), ("A0", 0), ("B1", 0), ("BS", 1), ("R0", 1)), "gl": keyed(("F0", 1), ("FC", 1), ("K", .2), ("SD", 0), ("R0", 0)),
        "gt": keyed(("F0", .8), ("FC", .8), ("K", .5), ("SD", .7), ("A0", .8), ("R0", .8)), "hh": keyed(("F0", 0), ("SD", 0), ("AX", .1), ("WB", 0), ("FB", 0), ("LI", .2), ("R0", .2))}


def section(c):
    """The dense rows at column c, from its first row (the arch's edge inside an arch)."""
    k0 = AR if in_arch(c) else 0
    K = [LINES[k][c] for k in range(k0, len(ROWK))]
    n = len(K)
    h = [1 if i in (0, n - 1) else HARD[ROWK[k0 + i]](c) for i in range(n)]
    tan = []
    for i in range(n):
        if i in (0, n - 1):
            a, b = (K[0], K[1]) if i == 0 else (K[-2], K[-1])
            tan.append((b - a).normalized())
            continue
        d0, d1 = K[i] - K[i - 1], K[i + 1] - K[i]
        tan.append((d0.normalized() * d1.length + d1.normalized() * d0.length).normalized())      # the nearer neighbour counts for more
    out = []
    for i in range(n - 1):
        a, b = K[i], K[i + 1]
        L, w = (b - a).length, (b - a).normalized()
        ta, tb = tan[i].lerp(w, h[i]), tan[i + 1].lerp(w, h[i + 1])
        for f in FR[k0 + i]:
            s = 1 - f
            out.append(a * s ** 3 + (a + ta * L / 3) * (3 * s * s * f) + (b - tb * L / 3) * (3 * s * f * f) + b * f ** 3)
    out.append(K[-1].copy())
    return RI[ROWK[k0]], out


LEDGE = .0060


def ring():
    """RING[r][c]: points of the ring (None inside the arches)."""
    G = [[None] * NC for _ in range(NR)]
    for c in range(NC):
        r0, col = section(c)
        for r, p in enumerate(col):
            G[r0 + r][c] = p
        for ax, c0, _cm, c1, _r in ARCH:                          # the openings' sides: upright, then the circle
            if c in (c0, c1):
                for r in range(RI["bi"]):
                    p = G[r][c]
                    if True:
                        p.y = ax + (RA if p.z <= ZC else math.sqrt(RA * RA - (p.z - ZC) ** 2)) * (1 if c == c1 else -1)
    last = NR - 1
    for a, b, r0, keep in ((CI["K"], CI["B0"], RI["bi"], .012), (CI["B0"], CI["FB"], RI["bi"], .012)):      # the flank: under the crease and over it
        for lo_, hi_ in ((r0, RI["gt"]), (RI["gt"], last)):
            rs, cs = range(lo_, hi_ + 1), range(a, b + 1)
            net = [[G[r][c] for c in cs] for r in rs] + [[G[r][c] for r in rs] for c in cs]
            fix = [G[r][c] for r in rs for c in cs if c in (a, b) or r in (lo_, hi_)]
            FAIRED.append(fair(net, fix, keep=keep, axes=(0,)))
    r = RI["gt"] - 1                                                # the flank's crease is a small ledge: the panel under it stands back
    mv = []
    for c in range(CI["K"], NC):
        t = G[r][min(c + 1, NC - 1)] - G[r][c - 1]
        n = Vector((t.y, -t.x, 0)).normalized() if c < NC - 1 else Vector((0, 1, 0))
        mv.append((c, n * (LEDGE * sm((c - CI["K"]) / 4))))
    for c, d in mv:
        G[r][c] -= d
    return G


_s = [0.0]
for _cc in range(1, NC):
    _d = [(LINES[k][_cc] - LINES[k][_cc - 1]).length for k in (ROWK.index("gl"), ROWK.index("hh"))]
    _s.append(_s[-1] + sum(_d) / 2)
SMAX = _s[-1]


def col_s(c, z):
    """The place of dense column c along the car's side, nose 0: only to lay a unit's cells flat."""
    return _s[c]


def across(row, front=True):
    """y over x along a key row across the nose or the tail."""
    L = LINES[ROWK.index(row)]
    ps = [L[c] for c in (range(0, CI["A0"] + 1) if front else range(CI["B1"] + 1, NC))]
    return Mono(sorted({round(p.x, 5): p.y for p in ps}.items()))


# ---- top ----------------------------------------------------------------------------------------------------------------
HOOD_Z = Spline(*zip(*[(-1.838, .7780), (-1.798, .7890), (-1.738, .8020), (-1.617, .8280), (-1.496, .8520), (-1.376, .8760), (-1.255, .8980), (-1.134, .9160), (-1.014, .9320), (-.905, .9460)]))
ROOF_Z = Spline(*zip(*[(-.360, 1.3400), (-.290, 1.3710), (-.200, 1.3890), (-.050, 1.4000), (.150, 1.4060), (.375, 1.4090), (.700, 1.4090), (.950, 1.4060), (1.150, 1.3940), (1.290, 1.3790), (1.385, 1.3580)]))
ROOF_E = Spline(*zip(*[(-.297, (.545, 1.3230)), (-.150, (.552, 1.3480)), (.10, (.556, 1.3600)), (.45, (.557, 1.3640)), (.80, (.555, 1.3630)), (1.10, (.551, 1.3560)), (1.351, (.546, 1.3420))]))
TOPY = {"WT": -.297, "BF": .400, "DR": .455, "QG": .487, "RF": .740, "B0": .950, "BX": 1.140, "B1": 1.351}                     # the roof's edge over the belt's columns
JS = list(range(NX, CI["RC"] + 1))
CREASE = 5                                                       # the bonnet's crease


def col_t(i, y):
    """Share of the half width at which column i runs at y."""
    n = [0, .15, .30, .45, .585, .706, .80, .90, 1.0]
    g = [0, .135, .27, .40, .52, .625, .75, .88, 1.0]
    d = [0, .13, .26, .390, .520, .650, .785, .922, 1.0]
    return lerp(lerp(n[i], g[i], sm((y + 1.80) / .95)), d[i], sm((y + .85) / .3))


NOSE_Y = lambda t: lerp(-1.838, -1.800, t ** 2.4)
HOOD_END = lambda t: -.905 + .110 * t ** 2.4
FOOT = lambda t: (-.865 + .165 * t ** 2.2, .9720 - .054 * t ** 2.2)
HEAD = lambda t: -.360 + .063 * t ** 2.4
ROOF_END = lambda t: 1.385 - .034 * t ** 2.6


def crown(zc, ze, t, p):
    return zc + (ze - zc) * t ** p


def top_edge_y(c):
    n, f = key_of(c)
    return TOPY[n] if f == 0 else lerp(TOPY[n], TOPY[NAMES[NAMES.index(n) + 1]], f)


# the middle line of the hatch from the roof's end to the rear window's foot: share of the rows -> (y, z)
HATCH = Spline(*zip(*[(0, (1.385, 1.3580)), (.12, (1.450, 1.3260)), (.35, (1.572, 1.2430)), (.70, (1.748, 1.1260)), (.88, (1.848, 1.0580)), (1.0, (1.892, .9990))]))


def share(c):
    """How far down the hatch the row at column c runs: most of the way is taken before the edge reaches the lamp's corner."""
    a, b, d = CI["B1"], CI["FB"], CI["RC"]
    return .78 * (c - a) / (b - a) if c <= b else lerp(.78, 1.0, (c - b) / (d - b))


def top(G):
    """TOP[j][i]: j over JS (the ring's side columns), i from the middle out."""
    last = NR - 1
    c_hr, c_wb, c_wt, c_b1, c_fb, c_rc = (CI[k] for k in ("HR", "WB", "WT", "B1", "FB", "RC"))
    T = []
    for c in JS:
        E = G[last][c]
        row = []
        for i in range(NX + 1):
            if c <= c_hr:                                                                   # bonnet
                k = (E.y - NOSE_Y(1)) / (HOOD_END(1) - NOSE_Y(1))
                t = col_t(i, E.y)
                y = lerp(NOSE_Y(t), HOOD_END(t), k)
                z = crown(HOOD_Z(lerp(NOSE_Y(0), HOOD_END(0), k)), E.z, t, lerp(3.0, 2.6, k))
                if i <= CREASE:                                                             # the middle between the two creases, a little proud
                    z += .006 * sm(k * 6)
                elif i < NX:
                    z += .006 * sm(k * 6) * max(0.0, 1 - (i - CREASE)) 
                p = Vector((E.x * t, y, z))
            elif c <= c_wt:                                                                 # cowl, windscreen
                e0, e1 = G[last][c_wb].y, G[last][c_wt].y
                k = max(0.0, (E.y - e0) / (e1 - e0))
                t = col_t(i, -.45)
                (y0, z0), (y1, z1) = FOOT(t), (HEAD(t), crown(ROOF_Z(-.360), ROOF_E(-.297)[1], t, 2.6))
                b = 4 * k * (1 - k)
                p = Vector(((lerp(.757, ROOF_E(-.297)[0], k) + .008 * b) * t, lerp(y0, y1, k) - .004 * b, lerp(z0, z1, k) + .006 * b))
            elif c <= c_b1:                                                                 # roof
                ye = top_edge_y(c)
                k = (ye - TOPY["WT"]) / (TOPY["B1"] - TOPY["WT"])
                t = col_t(i, 0)
                xe, ze = ROOF_E(ye)
                p = Vector((xe * t, lerp(HEAD(t), ROOF_END(t), k), crown(ROOF_Z(lerp(-.360, 1.385, k)), ze, t, 3.2)))
            else:                                                                           # the hatch: under the spoiler, the rear window
                k = share(c)
                f = (c - c_b1) / (c_fb - c_b1)
                X = E if c >= c_fb else T[c_b1 - NX][NX].lerp(G[last][c_fb], f) + Vector((.012, .010, .012)) * (4 * f * (1 - f))
                t = col_t(i, 1.8)
                yc, zc = HATCH(k)
                q = lerp(3.0, 2.8, k)
                p = Vector((X.x * t, lerp(yc, X.y, t ** q), lerp(zc, X.z, t ** q)))
            row.append(p)
        if c <= c_wb or c >= c_fb:
            row[NX] = E.copy()
        if c == NX:
            row = [G[last][i].copy() for i in range(NX + 1)]
        if c == c_rc:
            row = [G[last][CI["R0"] - i].copy() for i in range(NX + 1)]
        T.append(row)
    for mid, w in ((c_wt, 2),):                                                             # the windscreen's edge turns into the roof's in a curve
        for _ in range(2):
            e = {c: T[c - NX][NX].copy() for c in range(mid - w - 1, mid + w + 2)}
            for c in range(mid - w, mid + w + 1):
                d = ((e[c - 1] + e[c + 1]) * .5 - e[c]) * (.45 * (1 - abs(c - mid) / (w + 1)))
                for i in range(NX + 1):
                    T[c - NX][i] += d * (i / NX) ** 8
    cs = list(range(NX, c_hr + 1))                                                          # no ripples in the bonnet, its border stays
    net = [[T[c - NX][i] for i in range(NX + 1)] for c in cs] + [[T[c - NX][i] for c in cs] for i in range(NX + 1)]
    fix = T[0] + T[c_hr - NX] + [T[c - NX][NX] for c in cs]
    FAIRED.append(fair(net, fix, keep=.03, axes=(2,)))
    return T


SK = 7                                                                                     # rows of the side windows' patch


def side(G, T):
    """SIDE[k][c - c_wb]: from the belt (k 0) to the roof's edge (k SK - 1) over the columns from the windscreen's foot to the tail lamp's head."""
    c0, c1 = CI["WB"], CI["FB"]
    last = NR - 1
    S = [[None] * (c1 - c0 + 1) for _ in range(SK)]
    for c in range(c0, c1 + 1):
        A, B = G[last][c], T[c - NX][NX]
        h = (B - A).length
        lo, hi = min(.012, .12 * h), h - min(.040, .30 * h)
        ts = [0.0] + [lerp(lo, hi, j / (SK - 3)) / h if h > 1e-6 else 0.0 for j in range(SK - 2)] + [1.0]
        for k, t in enumerate(ts):
            b = 4 * t * (1 - t) * min(.008, .03 * h)
            S[k][c - c0] = A.lerp(B, t) + Vector((b * .85, 0, b * .5))
    return S
