"""
The outer skin of the short mid-engined rally wedge of 1974 (rally-wedge), read off the maker's four-view drawing (3710 long, wheelbase
2180, 1110 high) and photographs of the rally cars with the wide rear arches: a pointed nose, one hard line round the whole car at half its
height, a second one along the shoulders, a screen bent round like a visor, two buttresses that fall from the roof's end to a flat tail.
As in rally_hatch_shell.py the ring is a net of given points: nine heights for every key column.
Blender axes: Z up, nose -Y, the car's left +X.

  ring    lo foot, si door's foot, g0 under the grille, ar the hard line (the arches' edge), fl, sh shoulder, h1, h2, be: the edge of the
          bonnet, the windows' foot, the edge of the engine's lid
  top     bonnet, cowl, windscreen, roof, slope with the louvres, lid: columns from the middle out
  side    the side windows; it closes to a point (BX) at the buttress' foot
"""
import math
from mathutils import Vector
from cargrid import Mono, Spline, fair, lerp, sm

AXF, AXR = -0.980, 1.200
WR = 0.310                      # tyre radius
ZC, RA = 0.312, 0.355           # wheel arch: centre height, radius

ROWK = ["lo", "si", "g0", "ar", "fl", "sh", "h1", "h2", "be"]
FR = [[0], [0], [0, .5], [0, .5], [0, .33, .67], [0], [0, .25, .5, .75], [0]]      # shares of the way to the next row
RI, _i = {}, 0
for n_, f_ in zip(ROWK, FR + [[0]]):
    RI[n_] = _i
    _i += len(f_)
NR = _i
AR = ROWK.index("ar")

# ---- heights read off the drawing's side view ---------------------------------------------------------------------------------
HOOD = Spline(*zip(*[(-1.815, .5050), (-1.723, .5510), (-1.560, .6200), (-1.357, .6850), (-1.173, .7280), (-.970, .7560), (-.827, .7740), (-.660, .7900)]))
WAIST = lambda y: .515 + .0300 * (y + .654)
SHOULDER = Mono([(-1.30, .668), (-.827, .728), (-.38, .772), (.27, .820), (.516, .836), (1.208, .850), (1.50, .836), (1.859, .794)])
BELT = Mono([(-.545, .794), (-.385, .800), (.272, .845), (.516, .857), (1.167, .874), (1.262, .879), (1.40, .869), (1.60, .848), (1.859, .805)])
BELT_X = Mono([(-.385, .556), (-.065, .597), (.30, .603), (.67, .603), (1.167, .592)])


def hood(x, y):
    return HOOD(y) - .016 * (abs(x) / .695) ** 2.5


def circ(ax, z, s, r=RA):
    return ax + s * (r if z <= ZC else math.sqrt(max(0, r * r - (z - ZC) ** 2)))


def front(x, y):
    """The four upper rows' heights before the windscreen are the bonnet's own."""
    return (x, y, hood(x, y))


def flank(ys, xb, zb=None, bulge=0.0):
    """A column of the flank: its y at every row; xb the belt's place across."""
    lo, si, g0, ar, fl, sh, h1, h2, be = ys
    zs, zb = SHOULDER(sh), zb if zb is not None else BELT(be)
    zw = WAIST(ar)
    return [(.742, lo, .168), (.803, si, .307), (.819, g0, .420), (.828, ar, zw), (.777, fl, lerp(zw, zs, .50)), (.695, sh, zs),
            (lerp(.695, xb, .34), h1, lerp(zs, zb, .42)), (lerp(.695, xb, .86), h2, lerp(zs, zb, .90)), (xb, be, zb)]


_n = (0, 0, 0)                                                     # inside an arch: worked out below
# name, segments to the next, hard corner?, nine points (x, y, z)
COLS = [
    ("F0", 4, 0, [(0, -1.640, .235), (0, -1.752, .272), (0, -1.806, .338), (0, -1.868, .432), (0, -1.842, .468), front(0, -1.815), front(0, -1.798), front(0, -1.762), front(0, -1.745)]),
    ("F1", 4, 0, [(.220, -1.636, .234), (.222, -1.747, .272), (.224, -1.801, .338), (.226, -1.863, .432), (.224, -1.837, .468), front(.222, -1.810), front(.219, -1.793), front(.216, -1.758), front(.213, -1.742)]),
    ("L0", 2, 0, [(.420, -1.622, .232), (.430, -1.732, .271), (.436, -1.786, .338), (.440, -1.848, .432), (.434, -1.822, .468), front(.428, -1.795), front(.424, -1.779), front(.418, -1.747), front(.413, -1.732)]),
    ("FC", 2, 0, [(.555, -1.604, .230), (.572, -1.714, .270), (.582, -1.770, .338), (.588, -1.834, .432), (.580, -1.807, .468), front(.570, -1.779), front(.540, -1.772), front(.450, -1.742), front(.413, -1.722)]),
    ("K", 1, 1, [(.660, -1.570, .229), (.694, -1.688, .270), (.708, -1.750, .338), (.719, -1.816, .433), (.709, -1.787, .468), front(.694, -1.756), front(.655, -1.752), front(.450, -1.736), front(.413, -1.710)]),
    ("P0", 3, 0, [(.672, -1.545, .228), (.704, -1.655, .270), (.716, -1.715, .340), (.7245, -1.780, .4345), (.716, -1.755, .474), front(.694, -1.730), front(.655, -1.730), front(.450, -1.726), front(.413, -1.690)]),
    ("P1", 3, 0, [(.702, -1.440, .224), (.738, -1.490, .272), (.753, -1.500, .350), (.763, -1.510, .4540), (.744, -1.508, .530), front(.694, -1.505), front(.655, -1.505), front(.450, -1.505), front(.413, -1.505)]),
    ("A0", 5, 0, [(.738, circ(AXF, .22, -1), .220), (.782, circ(AXF, .28, -1), .280), (.799, circ(AXF, .37, -1), .370), (.808, circ(AXF, .478, -1), .478), (.806, -1.340, .560), (.700, -1.330, .674), front(.655, -1.310), front(.450, -1.300), front(.413, -1.300)]),
    ("AX", 5, 0, [_n, _n, _n, (.846, AXF, ZC + RA), (.843, AXF, ZC + RA + .034), (.735, AXF, .752), (.640, AXF, .764), front(.450, AXF), front(.413, AXF)]),
    ("A1", 1, 1, [(.742, circ(AXF, .168, 1), .168), (.803, circ(AXF, .307, 1), .307), (.819, circ(AXF, .420, 1), .420), (.829, circ(AXF, WAIST(-.67), 1), WAIST(-.67)), (.800, -.668, .612), (.697, -.700, .7360), front(.655, -.705), front(.450, -.705), front(.413, -.705)]),
    ("HR", 1, 0, flank((-.612, -.612, -.625, -.650, -.645, -.660, -.662, -.664, -.665), .413, hood(.413, -.665))),
    ("WM", 1, 0, flank((-.598, -.596, -.606, -.622, -.620, -.605, -.580, -.560, -.545), .507, .7935)),
    ("DF", 1, 0, flank((-.580, -.577, -.586, -.594, -.590, -.545, -.480, -.425, -.385), .556)),
    ("GS", 4, 0, flank((-.500, -.500, -.505, -.510, -.505, -.465, -.400, -.350, -.315), .568)),
    ("WT", 4, 0, flank((-.120, -.120, -.120, -.120, -.120, -.100, -.080, -.070, -.060), BELT_X(-.060))),
    ("MD", 4, 0, flank((.080, .080, .110, .130, .150, .190, .200, .205, .210), BELT_X(.21))),
    ("DR", 2, 0, flank((.200, .231, .325, .404, .465, .506, .509, .511, .512), BELT_X(.512))),
    ("CF", 1, 0, flank((.660, .670, .710, .740, .738, .728, .724, .722, .720), BELT_X(.720))),
    ("RF", 2, 0, flank((.760, .766, .790, .835, .840, .826, .822, .820, .820), BELT_X(.820))),
    ("B0", 5, 0, [(.752, circ(AXR, .168, -1), .168), (.812, circ(AXR, .307, -1), .307), (.838, circ(AXR, .420, -1), .420), (.858, circ(AXR, .566, -1), .566), (.824, .935, .645), (.702, .960, SHOULDER(.96)), (.668, .955, .853), (.612, .950, .865), (BELT_X(.95), .950, BELT(.95))]),
    ("BX", 2, 0, [_n, _n, _n, (.915, AXR, ZC + RA), (.906, AXR, ZC + RA + .034), (.722, 1.190, .853), (.676, 1.180, .863), (.606, 1.170, .872), (.592, 1.167, .874)]),
    ("BY", 1, 0, [_n, _n, _n, _n, _n, (.721, 1.300, .851), (.660, 1.285, .862), (.558, 1.266, .876), (.535, 1.262, .879)]),
    ("BZ", 2, 0, [_n, _n, _n, _n, _n, (.719, 1.375, .847), (.640, 1.350, .858), (.480, 1.318, .873), (.444, 1.312, .876)]),
    ("B1", 2, 0, [(.800, 1.622, .262), (.828, 1.598, .300), (.872, circ(AXR, .420, 1), .420), (.892, circ(AXR, .580, 1), .580), (.872, 1.478, .655), (.716, 1.480, .8375), (.640, 1.475, .849), (.480, 1.470, .860), (.444, 1.470, BELT(1.47))]),
    ("RS", 2, 0, [(.752, 1.645, .262), (.783, 1.660, .302), (.822, 1.672, .410), (.846, 1.672, .543), (.824, 1.672, .655), (.717, 1.672, .8230), (.640, 1.672, .8320), (.480, 1.672, .8380), (.444, 1.672, BELT(1.672))]),
    ("TC", 2, 1, [(.668, 1.674, .264), (.708, 1.722, .306), (.758, 1.798, .398), (.792, 1.8480, .497), (.790, 1.8500, .600), (.726, 1.8480, .7950), (.650, 1.8300, .7995), (.480, 1.795, .8170), (.444, 1.775, BELT(1.775))]),
    ("CS", 2, 0, [(.580, 1.690, .264), (.605, 1.738, .306), (.622, 1.812, .394), (.625, 1.8630, .497), (.625, 1.8650, .600), (.610, 1.8590, .7955), (.580, 1.850, .7985), (.480, 1.805, .8140), (.444, 1.785, BELT(1.785))]),
    ("LI", 4, 0, [(.500, 1.698, .264), (.496, 1.746, .306), (.484, 1.820, .392), (.450, 1.8690, .497), (.385, 1.8720, .598), (.462, 1.8650, .7960), (.458, 1.852, .7995), (.450, 1.820, .8090), (.444, 1.800, BELT(1.800))]),
    ("R1", 4, 0, [(.200, 1.704, .264), (.200, 1.752, .306), (.200, 1.826, .392), (.200, 1.8740, .497), (.195, 1.8760, .600), (.200, 1.8700, .7965), (.203, 1.857, .7995), (.206, 1.824, .8090), (.210, 1.804, BELT(1.804))]),
    ("R0", 0, 0, [(0, 1.705, .264), (0, 1.753, .306), (0, 1.827, .392), (0, 1.8750, .497), (0, 1.8770, .600), (0, 1.8710, .7965), (0, 1.858, .7995), (0, 1.825, .8090), (0, 1.805, BELT(1.805))]),
]
NAMES = [c[0] for c in COLS]
CI, _i = {}, 0
for nm_, k_, _h, _p in COLS:
    CI[nm_] = _i
    _i += k_
NC = _i + 1
NX = CI["L0"]
assert NX == CI["R0"] - CI["LI"], (NX, CI["R0"] - CI["LI"])
PT = {n: [Vector(p) for p in ps] for n, _k, _h, ps in COLS}
ARCH = ((AXF, CI["A0"], CI["AX"], CI["A1"], "ar"), (AXR, CI["B0"], CI["BX"], CI["B1"], "ar"))
CORNER = {"be": ("L0", "HR", "DF", "BX", "BY", "BZ", "LI"), "h2": ("K", "HR", "BZ", "LI"), "h1": ("LI",), "sh": ("LI",), "fl": ("LI",)}


def in_arch(c):
    return next((a for a in ARCH if a[1] < c < a[3]), None)


def _lines():
    """Every key row as points over the dense columns: monotone between its corners."""
    out = []
    for r, rk in enumerate(ROWK):
        L = [None] * NC
        have = [i for i in range(len(COLS)) if PT[NAMES[i]][r].length > 0 and not (r < AR and in_arch(CI[NAMES[i]]))]
        brk = [0] + [i for i in have if COLS[i][2] or NAMES[i] in CORNER.get(rk, ())] + [len(COLS) - 1]
        for a, b in zip(brk, brk[1:]):
            ks = [i for i in have if a <= i <= b]
            u = [0.0]
            for i, j in zip(ks, ks[1:]):
                u.append(u[-1] + (PT[NAMES[j]][r] - PT[NAMES[i]][r]).length + 1e-6)
            m = [Mono([(t, PT[NAMES[i]][r][d]) for t, i in zip(u, ks)]) if len(ks) > 2 else (lambda t, p=PT[NAMES[ks[0]]][r][d], q=PT[NAMES[ks[-1]]][r][d], w=u[-1]: p + (q - p) * t / w) for d in range(3)]
            for n, (i, j) in enumerate(zip(ks, ks[1:])):
                c0, c1 = CI[NAMES[i]], CI[NAMES[j]]
                for c in range(c0, c1 + 1):
                    t = lerp(u[n], u[n + 1], (c - c0) / (c1 - c0))
                    L[c] = Vector(tuple(f(t) for f in m))
        out.append(L)
    fl = ROWK.index("fl")
    for ax, c0, _cm, c1, _r in ARCH:                              # the openings' upper edges on their circles, the lip round them
        a0 = math.pi - math.asin((out[AR][c0].z - ZC) / RA)
        a1 = math.asin((out[AR][c1].z - ZC) / RA)
        for c in range(c0, c1 + 1):
            t = lerp(a0, a1, (c - c0) / (c1 - c0))
            out[AR][c] = Vector((out[AR][c].x, ax + RA * math.cos(t), ZC + RA * math.sin(t)))
            if c0 < c < c1:
                q = RA + .034
                out[fl][c] = Vector((out[AR][c].x - .004, ax + q * math.cos(t), ZC + q * math.sin(t)))
    return out


LINES = _lines()
FAIRED = []


def key_of(c):
    k = max(i for i, n in enumerate(NAMES) if CI[n] <= c)
    return NAMES[k], (c - CI[NAMES[k]]) / COLS[k][1] if COLS[k][1] else 0.0


def keyed(*t):
    m = Mono([(CI[k], v) for k, v in t])
    return lambda c: m(c)


# how hard a row's corner is; elsewhere the section runs through the row in a curve
HARD = {"si": lambda c: .7, "g0": keyed(("F0", 1), ("K", 1), ("P1", .3), ("A0", 0), ("R0", 0)), "ar": lambda c: 1,
        "fl": keyed(("F0", 0), ("P1", 0), ("A0", .6), ("A1", .6), ("HR", 0), ("RF", 0), ("B0", .6), ("B1", .6), ("RS", 0), ("R0", 0)),
        "sh": keyed(("F0", 1), ("P1", 1), ("A0", .7), ("AX", .1), ("A1", .6), ("HR", 1), ("RF", 1), ("BX", .6), ("RS", 1), ("R0", 1))}


def section(c):
    """The dense rows at column c, from its first row (the arch's edge inside an arch)."""
    k0 = AR if in_arch(c) else 0
    P = [LINES[k][c] for k in range(k0, len(ROWK))]
    n = len(P)
    h = [1 if i in (0, n - 1) else HARD.get(ROWK[k0 + i], lambda c: 0)(c) for i in range(n)]
    tan = []
    for i in range(n):
        if i in (0, n - 1):
            a, b = (P[0], P[1]) if i == 0 else (P[-2], P[-1])
            tan.append((b - a).normalized())
            continue
        d0, d1 = P[i] - P[i - 1], P[i + 1] - P[i]
        tan.append((d0.normalized() * d1.length + d1.normalized() * d0.length).normalized())      # the nearer neighbour counts for more
    out = []
    for i in range(n - 1):
        a, b = P[i], P[i + 1]
        L, w = (b - a).length, (b - a).normalized()
        ta, tb = tan[i].lerp(w, h[i]), tan[i + 1].lerp(w, h[i + 1])
        for f in FR[k0 + i]:
            s = 1 - f
            out.append(a * s ** 3 + (a + ta * L / 3) * (3 * s * s * f) + (b - tb * L / 3) * (3 * s * f * f) + b * f ** 3)
    out.append(P[-1].copy())
    return RI[ROWK[k0]], out


def ring():
    """RING[r][c]: points of the ring (None inside the arches)."""
    G = [[None] * NC for _ in range(NR)]
    for c in range(NC):
        r0, col = section(c)
        for r, p in enumerate(col):
            G[r0 + r][c] = p
        for ax, c0, _cm, c1, _r in ARCH:                          # the openings' sides: upright, then the circle
            if c in (c0, c1):
                for r in range(RI["ar"]):
                    p = G[r][c]
                    if not (ax > 0 and c == c1 and p.z < .36):
                        p.y = circ(ax, p.z, 1 if c == c1 else -1)
    # the front arch's bell over the bonnet's shoulder, the rear arch's swelling: no ripples between the lip and the shoulder
    for a, b, r0, r1, keep in ((CI["P1"], CI["HR"], RI["fl"], RI["h2"], .05), (CI["RF"], CI["RS"], RI["fl"], RI["sh"], .05)):
        rs, cs = range(r0, r1 + 1), range(a, b + 1)
        net = [[G[r][c] for c in cs] for r in rs] + [[G[r][c] for r in rs] for c in cs]
        fix = [G[r][c] for r in rs for c in cs if c in (a, b) or r in (r0, r1)]
        FAIRED.append(fair(net, fix, keep=keep, axes=(0, 2)))
    return G


_s = [0.0]
for _cc in range(1, NC):
    _d = [(LINES[k][_cc] - LINES[k][_cc - 1]).length for k in (ROWK.index("fl"), ROWK.index("sh"))]
    _s.append(_s[-1] + sum(_d) / 2)
SMAX = _s[-1]


def col_s(c, z):
    """The place of dense column c along the car's side, nose 0: only to lay a unit's cells flat."""
    return _s[c]


def across(row, front_=True):
    """y over x along a key row across the nose or the tail."""
    L = LINES[ROWK.index(row)]
    ps = [L[c] for c in (range(0, CI["K"] + 1) if front_ else range(CI["TC"], NC))]
    return Mono(sorted({round(p.x, 5): p.y for p in ps}.items()))


# ---- top ----------------------------------------------------------------------------------------------------------------
ROOF_Z = Spline(*zip(*[(-.210, 1.0740), (-.130, 1.0980), (.00, 1.1080), (.28, 1.1010), (.50, 1.0890), (.690, 1.0740)]))
ROOF_E = Spline(*zip(*[(-.054, (.475, 1.0600)), (.10, (.485, 1.0680)), (.30, (.491, 1.0660)), (.50, (.495, 1.0570)), (.675, (.496, 1.0450))]))
EDGE = {"WT": -.054, "MD": .250, "DR": .545, "CF": .675}                                    # the roof's edge over the belt's columns
BUTTRESS = {"CF": (.496, .675, 1.0450), "RF": (.522, .810, 1.0060), "B0": (.558, .985, .9480)}
# the foot of the windscreen from the middle to its corner, by its own length
_foot = Spline(*zip(*[(-.20, (-.198, -.770)), (0, (0, -.800)), (.20, (.198, -.770)), (.45, (.405, -.655)), (.60, (.500, -.540)), (.765, (.556, -.385))]))
FOOT_N = .765
OFF = {"HR": (.030, 0), "WM": (.014, 0), "DF": (0, 0)}


def foot(t, out):
    """Share t of the windscreen's foot, 'out' metres before it."""
    s = t * FOOT_N
    p, a, b = _foot(s), _foot(s - .01), _foot(min(FOOT_N, s + .01))
    d = (b[0] - a[0], b[1] - a[1])
    l_ = math.hypot(*d)
    return p[0] + d[1] / l_ * out, p[1] - d[0] / l_ * out


def share_of(x):
    """The foot's share at which it is x off the middle."""
    return next(k / 400 for k in range(401) if foot(k / 400, 0)[0] >= x or k == 400)


def top(G):
    """TOP[c - NX][i]: over the ring's side columns L0..LI, i from the middle out."""
    last = NR - 1
    c = CI
    T = []
    even = lambda i: i / NX
    TR = [0, .150, .300, .445, .590, .725, .800, .870, 1.0]         # roof and slope: the last strip is the buttress' top
    TW = [0, .150, .300, .450, .600, .740, .860, .937, 1.0]         # screen: the last strip is its pillar
    NOSE = lambda t: G[last][0].y + (G[last][NX].y - G[last][0].y) * t ** 2.2
    zf = lambda x, y: .7815 + .0185 * (abs(x) / .556) ** 2
    for cc in range(NX, c["LI"] + 1):
        E = G[last][cc]
        row = []
        for i in range(NX + 1):
            t = TW[i] if c["WM"] <= cc <= c["CF"] else even(i)
            if cc < c["HR"]:                                        # bonnet
                k = (E.y - NOSE(1)) / (G[last][c["HR"]].y - NOSE(1))
                a = share_of(.413) * t
                x1, y1 = foot(a, .030)
                x0, y0 = E.x * t, NOSE(t)
                x, y = lerp(x0, x1, k ** 3), lerp(y0, y1, k)
                p = Vector((x, y, HOOD(y) - .016 * (abs(x) / .695) ** 2.5 + .004 * sm(k * 4) * (1 - (x / .413) ** 4)))
            elif cc < c["DF"]:                                      # cowl
                n = "HR" if cc == c["HR"] else "WM"
                a = share_of(.413) if n == "HR" else share_of(.500)
                x, y = foot(a * t, OFF[n][0])
                z = HOOD(y) + .002 if n == "HR" else lerp(HOOD(y), zf(x, y), .6)
                p = Vector((x, y, z))
            elif cc <= c["WT"]:                                     # windscreen: straight lines from the foot to the roof's front edge
                k = [0, .2, .4, .6, .8, 1][cc - c["DF"]]
                x0, y0 = foot(t, 0)
                x1 = .475 * t
                y1, z1 = -.210 + .156 * t ** 2.2, 1.0740 - .014 * t ** 2.5
                b = 4 * k * (1 - k)
                p = Vector((lerp(x0, x1, k) + .006 * b * t, lerp(y0, y1, k) - .003 * b, lerp(zf(x0, y0), z1, k) + .008 * b))
            elif cc <= c["CF"]:                                     # roof
                n, f = key_of(cc)
                ye = EDGE[n] if f == 0 else lerp(EDGE[n], EDGE[NAMES[NAMES.index(n) + 1]], f)
                k = (ye - EDGE["WT"]) / (EDGE["CF"] - EDGE["WT"])
                t = lerp(t, TR[i], sm(k))
                xe, ze = ROOF_E(ye)
                yc = lerp(-.210 + .156 * t ** 2.2, lerp(.690, .675, t), k)
                zc = ROOF_Z(yc if yc < .690 else .690) if t < 1 else ze
                p = Vector((xe * t, yc, zc + (ze - zc) * t ** 2.6 if t < 1 else ze))
                if cc == c["WT"]:
                    p.z = 1.0740 - .014 * t ** 2.5
            elif cc <= c["BY"]:                                     # the slope between the buttresses
                n0, n1, n2 = c["CF"], c["BX"], c["BY"]
                k = (cc - n0) / (n2 - n0)
                t = TR[i]
                yc = lerp(.690, 1.262, k)
                zc = lerp(1.0740, .8820, k)
                if cc >= n1:
                    e = E
                else:
                    ks = sorted((c[n], q) for n, q in BUTTRESS.items()) + [(n1, tuple(G[last][n1]))]
                    e = Vector([Mono([(u, q[d]) for u, q in ks])(cc) for d in range(3)])
                w = max(0, (t - .870) / .130)
                xi = lerp(.432, .465, k)
                x = xi * t / .870 if t <= .870 else lerp(xi, e.x, w)
                zi = zc - .010 * (t / .87) ** 2.5
                p = Vector((x, lerp(yc, e.y, w), lerp(zi, e.z, w)))
            else:                                                   # the engine's lid
                k = (E.y - G[last][c["BZ"]].y) / (G[last][c["LI"]].y - G[last][c["BZ"]].y)
                y = lerp(1.306, G[last][NC - 1].y, k) if i == 0 else lerp(lerp(1.306, G[last][NC - 1].y, k), E.y, t ** 2)
                p = Vector((E.x * t, y, BELT(y) + .006 * (1 - t ** 2.5) * sm((1 - k) * 5)))
            row.append(p)
        if cc <= c["DF"] or cc >= c["BX"]:
            row[NX] = E.copy()
        if cc == NX:
            row = [G[last][i].copy() for i in range(NX + 1)]
        if cc == c["LI"]:
            row = [G[last][c["R0"] - i].copy() for i in range(NX + 1)]
        T.append(row)
    cs = list(range(c["DF"], c["CF"] + 1))                                                  # screen and roof: no ripples, the head stays an edge
    for a, b in ((c["WT"], c["CF"]),):
        net = [[T[q - NX][i] for i in range(NX + 1)] for q in range(a, b + 1)] + [[T[q - NX][i] for q in range(a, b + 1)] for i in range(NX + 1)]
        fix = T[a - NX] + T[b - NX] + [T[q - NX][NX] for q in range(a, b + 1)]
        FAIRED.append(fair(net, fix, keep=.05, axes=(2,)))
    return T


SK = 7                                                                                     # rows of the side windows' patch


def side(G, T):
    """SIDE[k][c - DF]: from the belt (k 0) to the roof's edge (k SK - 1) over the columns from the windscreen's corner to the buttress' foot."""
    c0, c1 = CI["DF"], CI["BX"]
    last = NR - 1
    W = [[None] * (c1 - c0 + 1) for _ in range(SK)]
    for c in range(c0, c1 + 1):
        A, B = G[last][c], T[c - NX][NX]
        h = (B - A).length
        lo, hi = min(.010, .12 * h), h - min(.016, .20 * h)
        ts = [0.0] + [lerp(lo, hi, j / (SK - 3)) / h if h > 1e-6 else 0.0 for j in range(SK - 2)] + [1.0]
        for k, t in enumerate(ts):
            b = 4 * t * (1 - t) * min(.012, .05 * h)
            W[k][c - c0] = A.lerp(B, t) + Vector((b * .85, 0, b * .5))
    return W
