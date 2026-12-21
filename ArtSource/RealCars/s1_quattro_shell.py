"""
The outer skin of the short group B rally coupe (s1-quattro), read off a four-view drawing: 4228 x 1850 x 1346 mm, wheelbase 2224.
A narrow two-door body with boxes built on: a chin whose ends climb over the front wheels as a fence, sills like a skirt, rear wings that
begin with an air intake behind the door and end in louvres beside the tail lamps. So the ring is not one outline drawn in and out (as in
s13_shell.py) but a net of given points: a row of nine heights for every key column, broken where the car has a hard corner.
Blender axes: Z up, nose -Y, the car's left +X.
"""
import math
from mathutils import Vector
from cargrid import Mono, Spline, fair, lerp, sm

AXF, AXR = -1.050, 1.174
WR = 0.305                      # tyre radius
ZC, RA = 0.315, 0.342           # wheel arch: centre height, radius

ROWK = ["lo", "ci", "ar", "rg", "bb", "bt", "lb", "ch", "be"]
# shares of the way to the next row: one per segment
FR = [[0], [0, .5], [0, .34, .67], [0, .5], [0, .15, .85], [0], [0, .06, .5, .94], [0, .33, .67]]
RI = {}
_i = 0
for n_, f_ in zip(ROWK, FR + [[0]]):
    RI[n_] = _i
    _i += len(f_)
NR = _i                                                           # rows of the ring; the last is the belt / bonnet edge

# the fence over the front wheel, seen from the side
RIDGE = Mono([(-1.985, .290), (-1.90, .345), (-1.80, .415), (-1.70, .498), (-1.60, .583), (-1.50, .650), (-1.40, .694), (-1.30, .720), (-1.15, .738), (-.85, .738), (-.70, .725)])
_af = lambda y, z: (y, z)


def _arch(ax, z, s):
    return ax + s * math.sqrt(RA * RA - (z - ZC) ** 2)


ZA = .500                                                         # the arches' upper corners: from there the opening runs on its circle
YA = _arch(AXF, ZA, -1), _arch(AXF, ZA, 1), _arch(AXR, ZA, -1), _arch(AXR, ZA, 1)
TOP_F, TOP_R = ZC + RA, ZC + RA
R_ = lambda y: RIDGE(y)

# name, segments to the next, hard corner?, nine points (x, y, z)
COLS = [
    ("F0", 4, 0, [(0, -2.098, .130), (0, -2.106, .250), (0, -2.010, .298), (0, -1.945, .366), (0, -1.905, .446), (0, -1.905, .566), (0, -1.845, .585), (0, -1.838, .772), (0, -1.795, .7850)]),
    ("F1", 1, 0, [(.430, -2.086, .130), (.430, -2.094, .250), (.428, -2.000, .298), (.425, -1.934, .366), (.422, -1.893, .446), (.422, -1.893, .566), (.425, -1.829, .585), (.425, -1.822, .771), (.425, -1.787, .7835)]),
    ("L0", 3, 0, [(.500, -2.080, .130), (.500, -2.088, .250), (.495, -1.995, .298), (.482, -1.929, .366), (.470, -1.889, .446), (.470, -1.889, .566), (.478, -1.824, .585), (.478, -1.817, .771), (.478, -1.785, .7825)]),
    ("FC", 2, 0, [(.735, -2.047, .130), (.735, -2.055, .250), (.722, -1.975, .294), (.690, -1.905, .362), (.640, -1.865, .446), (.640, -1.865, .566), (.700, -1.782, .585), (.700, -1.776, .768), (.686, -1.768, .7770)]),
    ("K", 3, 1, [(.855, -2.000, .130), (.860, -2.008, .250), (.864, -2.000, .262), (.868, -1.988, .290), (.742, -1.778, .446), (.742, -1.778, .566), (.746, -1.722, .585), (.746, -1.718, .766), (.687, -1.750, .7790)]),
    ("SD", 3, 0, [(.876, -1.900, .130), (.881, -1.900, .250), (.882, -1.885, .285), (.883, -1.870, R_(-1.87)), (.759, -1.690, .470), (.759, -1.690, .570), (.757, -1.688, .592), (.757, -1.686, .765), (.688, -1.715, .7860)]),
    ("FL", 4, 0, [(.888, -1.700, .130), (.893, -1.700, .250), (.895, -1.690, .360), (.896, -1.675, R_(-1.675)), (.775, -1.545, .600), (.773, -1.545, .640), (.770, -1.545, .672), (.766, -1.550, .775), (.688, -1.600, .8080)]),
    ("A0", 5, 0, [(.898, -1.405, .130), (.904, -1.400, .250), (.906, YA[0], ZA), (.907, -1.345, R_(-1.345)), (.816, -1.330, .735), (.804, -1.330, .756), (.792, -1.332, .776), (.770, -1.340, .806), (.687, -1.370, .8440)]),
    ("AX", 5, 0, [(0, 0, 0), (0, 0, 0), (.911, AXF, TOP_F), (.912, AXF, R_(AXF)), (.846, AXF, .760), (.832, AXF, .779), (.815, AXF, .798), (.775, AXF, .834), (.686, -1.080, .8740)]),
    ("A1", 2, 1, [(.902, -.652, .225), (.913, -.656, .250), (.912, YA[1], ZA), (.912, -.760, R_(-.760)), (.842, -.755, .768), (.829, -.755, .787), (.813, -.755, .806), (.781, -.755, .848), (.686, -.780, .8940)]),
    ("HR", 1, 0, [(.905, -.610, .225), (.915, -.600, .247), (.868, -.600, .345), (.858, -.630, .600), (.838, -.625, .720), (.830, -.625, .750), (.818, -.625, .780), (.788, -.625, .840), (.688, -.588, .9030)]),
    ("WB", 1, 0, [(.907, -.580, .225), (.917, -.570, .247), (.842, -.560, .338), (.834, -.585, .580), (.828, -.590, .680), (.825, -.590, .715), (.818, -.590, .750), (.795, -.585, .822), (.728, -.500, .9160)]),
    ("DF", 2, 1, [(.907, -.540, .225), (.917, -.530, .247), (.829, -.530, .335), (.822, -.553, .565), (.823, -.562, .660), (.822, -.562, .698), (.818, -.560, .722), (.806, -.548, .800), (.757, -.445, .9050)]),
    ("GS", 3, 0, [(.907, -.360, .225), (.917, -.360, .247), (.829, -.360, .335), (.822, -.360, .566), (.824, -.360, .661), (.823, -.360, .698), (.819, -.360, .723), (.808, -.360, .801), (.774, -.330, .8990)]),
    ("WT", 5, 0, [(.907, -.050, .225), (.917, -.050, .247), (.829, -.050, .335), (.823, -.050, .568), (.825, -.050, .663), (.824, -.050, .699), (.820, -.050, .725), (.809, -.050, .803), (.777, -.045, .9010)]),
    ("BF", 1, 0, [(.907, .505, .225), (.917, .505, .247), (.829, .507, .335), (.823, .530, .572), (.825, .538, .666), (.824, .539, .702), (.820, .540, .728), (.809, .540, .808), (.777, .530, .9050)]),
    ("DR", 2, 1, [(.907, .562, .225), (.917, .562, .247), (.829, .567, .335), (.823, .590, .572), (.825, .598, .667), (.824, .599, .703), (.820, .600, .730), (.808, .598, .815), (.777, .588, .9055)]),
    ("IN", 2, 1, [(.905, .738, .225), (.919, .738, .262), (.925, .738, .420), (.926, .738, .560), (.926, .738, .640), (.926, .738, .672), (.926, .738, .700), (.924, .738, .745), (.776, .655, .9060)]),
    ("B0", 5, 0, [(.907, .812, .225), (.921, .820, .262), (.926, YA[2], ZA), (.927, .892, .672), (.927, .892, .688), (.927, .892, .702), (.927, .892, .720), (.925, .892, .748), (.774, .940, .9080)]),
    ("BX", 5, 0, [(0, 0, 0), (0, 0, 0), (.926, AXR, TOP_R), (.927, AXR, .680), (.927, AXR, .694), (.927, AXR, .707), (.927, AXR, .724), (.925, AXR, .751), (.768, 1.290, .9150)]),
    ("B1", 5, 0, [(.912, 1.532, .276), (.921, 1.524, .310), (.925, YA[3], ZA), (.926, 1.460, .672), (.926, 1.460, .690), (.926, 1.460, .706), (.926, 1.460, .724), (.922, 1.460, .754), (.764, 1.430, .9240)]),
    ("FB", 2, 1, [(.892, 1.905, .342), (.903, 1.920, .400), (.906, 1.930, .490), (.907, 1.940, .580), (.907, 1.944, .635), (.907, 1.946, .660), (.907, 1.948, .690), (.904, 1.952, .762), (.728, 1.905, .9540)]),
    ("FI", 2, 1, [(.775, 1.915, .338), (.785, 1.930, .400), (.789, 1.936, .470), (.792, 1.945, .545), (.793, 1.950, .575), (.791, 1.948, .605), (.794, 1.955, .668), (.772, 1.962, .884), (.716, 1.950, .9640)]),
    ("LC", 3, 0, [(.725, 1.920, .336), (.738, 1.970, .402), (.742, 1.982, .470), (.744, 1.992, .545), (.745, 1.996, .575), (.744, 1.984, .605), (.742, 2.004, .668), (.728, 2.012, .884), (.690, 1.988, .9660)]),
    ("RC", 2, 0, [(.605, 1.925, .335), (.612, 1.990, .403), (.614, 2.003, .470), (.616, 2.012, .545), (.616, 2.016, .575), (.616, 2.002, .605), (.616, 2.026, .668), (.628, 2.034, .884), (.636, 2.013, .9680)]),
    ("R1", 5, 0, [(.550, 1.927, .335), (.555, 1.993, .403), (.556, 2.006, .470), (.557, 2.015, .545), (.558, 2.018, .575), (.558, 2.004, .605), (.558, 2.029, .668), (.560, 2.038, .884), (.560, 2.016, .9690)]),
    ("RM", 1, 0, [(.030, 1.934, .335), (.030, 2.000, .403), (.030, 2.012, .470), (.030, 2.021, .545), (.030, 2.024, .575), (.030, 2.009, .605), (.030, 2.036, .668), (.030, 2.046, .884), (.030, 2.024, .9740)]),
    ("R0", 0, 0, [(0, 1.934, .335), (0, 2.000, .403), (0, 2.012, .470), (0, 2.021, .545), (0, 2.024, .575), (0, 2.009, .605), (0, 2.036, .668), (0, 2.046, .884), (0, 2.024, .9740)]),
]
NAMES = [c[0] for c in COLS]
CI = {}                                                          # name -> dense column index
_i = 0
for n_, k_, _h, _p in COLS:
    CI[n_] = _i
    _i += k_
NC = _i + 1
NX = CI["FC"]
assert NX == CI["R0"] - CI["RC"]
PT = {n: [Vector(p) for p in ps] for n, _k, _h, ps in COLS}


def _lines():
    """Every key row as points over the dense columns: monotone between the hard corners, straight across an arch's missing part."""
    out = []
    brk = [0] + [i for i, c in enumerate(COLS) if c[2]] + [len(COLS) - 1]
    for r in range(len(ROWK)):
        L = [None] * NC
        for a, b in zip(brk, brk[1:]):
            ks = [i for i in range(a, b + 1) if not (r < 2 and NAMES[i] in ("AX", "BX"))]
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
    ar = ROWK.index("ar")                                         # the openings' upper edges, on their circles
    for ax, c0, _cm, c1, _r in ARCH:
        t0 = math.pi - math.asin((ZA - ZC) / RA)
        for c in range(c0, c1 + 1):
            t = lerp(t0, math.pi - t0, (c - c0) / (c1 - c0))
            out[ar][c] = Vector((out[ar][c].x, ax + RA * math.cos(t), ZC + RA * math.sin(t)))
    return out


ARCH = ((AXF, CI["A0"], CI["AX"], CI["A1"], "ar"), (AXR, CI["B0"], CI["BX"], CI["B1"], "ar"))
LINES = _lines()
FAIRED = []                                                       # how far the last smoothing moved a point


def in_arch(c):
    return next((a for a in ARCH if a[1] < c < a[3]), None)


def ring():
    """RING[r][c]: points of the ring (None inside the arches)."""
    G = [[None] * NC for _ in range(NR)]
    for c in range(NC):
        for k, n in enumerate(ROWK):
            A = LINES[k][c]
            B = LINES[k + 1][c] if k + 1 < len(ROWK) else None
            for q, f in enumerate(FR[k] if B else [0]):
                if in_arch(c) and k < 2:
                    continue
                if n == "ar" and CI["K"] <= c <= CI["A1"]:        # the band under the fence's edge keeps its width
                    band = 1 - min(.075, .62 * (B.z - A.z)) / (B.z - A.z)
                    f = (0, band / 2, band)[q]
                p = A.lerp(B, f) if B else A.copy()
                if n == "ci" and f:                               # the arches' lower ends keep to the circle
                    for ax, c0, _cm, c1, _r in ARCH:
                        if c in (c0, c1) and abs(p.z - ZC) < RA:
                            p.y = ax + math.sqrt(RA * RA - (p.z - ZC) ** 2) * (1 if c == c1 else -1)
                if n == "ch" and f:                               # the shoulder over the waist and the wings: a round, not a chamfer
                    k_ = 4 * f * (1 - f)
                    up = .013 if c < CI["IN"] else .013 * max(0.0, 1 - (c - CI["DR"]) / 2)
                    if c <= NX:
                        up = .004
                    p += Vector((.6, 0, .8)) * up * k_ if c > NX else Vector((0, -.6, .8)) * up * k_
                if n == "ci" and f and c <= CI["FC"]:             # the chin's slope is hollow
                    p.z -= .006
                G[RI[n] + q][c] = p
    for a, b, r0 in ((CI["A1"], CI["DF"], RI["ar"]),):            # behind the wheel: no ripples
        net = [G[r][a:b + 1] for r in range(r0, NR)] + [[G[r][c] for r in range(r0, NR)] for c in range(a, b + 1)]
        fix = [G[r][c] for r in range(r0, NR) for c in range(a, b + 1) if c in (a, b) or r in (r0, NR - 1)]
        FAIRED.append(fair(net, fix, keep=.05))
    return G


_s = [0.0]
for _c in range(1, NC):
    _d = [(LINES[k][_c] - LINES[k][_c - 1]).length for k in (ROWK.index("bb"), ROWK.index("ch"))]
    _s.append(_s[-1] + sum(_d) / 2)
SMAX = _s[-1]


def col_s(c, z):
    """The place of dense column c along the car's side, nose 0: only to lay a lamp's cells flat."""
    return _s[c]


def across(row, front=True):
    """y over x along a key row across the nose or the tail."""
    L = LINES[ROWK.index(row)]
    ps = [L[c] for c in (range(0, CI["K"] + 1) if front else range(CI["LC"], NC))]
    return Mono(sorted({round(p.x, 5): p.y for p in ps}.items()))


# ---- top ----------------------------------------------------------------------------------------------------------------
HOOD_Z = Spline(*zip(*[(-1.795, .7850), (-1.70, .8080), (-1.50, .8440), (-1.25, .8700), (-1.00, .8900), (-.80, .9030), (-.660, .9130)]))
ROOF_Z = Spline(*zip(*[(-.066, 1.306), (.00, 1.3240), (.10, 1.3350), (.30, 1.3420), (.55, 1.3460), (.85, 1.3460), (1.090, 1.3330)]))
ROOF_E = Spline(*zip(*[(-.045, (.512, 1.283)), (.05, (.524, 1.3010)), (.20, (.530, 1.3090)), (.50, (.531, 1.3130)), (.80, (.526, 1.3130)), (1.070, (.506, 1.3080))]))
TOPY = {"WT": -.045, "BF": .562, "DR": .604, "IN": .648, "B0": .790, "BX": .905, "B1": 1.070}                # the roof's edge over the belt's columns
JS = list(range(NX, CI["RC"] + 1))
CREASE = 5                                                       # the bonnet's crease


def col_t(i, y):
    """Share of the half width at which column i runs at y."""
    a = [0, .155, .310, .465, .620, .685, .790, .895, 1.0]
    g = [0, .135, .270, .405, .540, .675, .805, .938, 1.0]
    d = [0, .047, .215, .383, .551, .719, .888, .944, 1.0]
    u = lerp(a[i], g[i], sm((y + .60) / .10))
    return lerp(u, d[i], sm((y - 1.88) / .14))


NOSE_Y = lambda t: lerp(-1.795, -1.768, t ** 2.4)
HOOD_END = lambda t: -.660 + .072 * t ** 2.4
FOOT = lambda t: (-.608 + .108 * t ** 3.0, .934 - .018 * t ** 2.2)
HEAD = lambda t: -.066 + .021 * t ** 2.4
ROOF_END = lambda t: 1.090 - .020 * t ** 2
BACK = lambda t: (1.935 - .030 * t ** 2, .984 - .030 * t ** 2.4)


def crown(zc, ze, t, p):
    return zc + (ze - zc) * t ** p


def key_of(c):
    k = max(i for i, n in enumerate(NAMES) if CI[n] <= c)
    n = NAMES[k]
    return n, (c - CI[n]) / COLS[k][1] if COLS[k][1] else 0.0


def top_edge_y(c):
    n, f = key_of(c)
    return TOPY[n] if f == 0 else lerp(TOPY[n], TOPY[NAMES[NAMES.index(n) + 1]], f)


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
                x = E.x * t
                z = crown(HOOD_Z(lerp(NOSE_Y(0), HOOD_END(0), k)), E.z, t, 2.4)
                if i <= CREASE:                                                             # the flat middle between the creases, a little proud
                    z += .006 * sm(k * 5) * (.4 + .6 * (i / CREASE) ** 2)
            elif c <= c_wt:                                                                 # windscreen
                e0, e1 = G[last][c_wb].y, G[last][c_wt].y
                k = (E.y - e0) / (e1 - e0)
                t = col_t(i, -.45)
                y0, z0 = FOOT(t)
                y1, z1 = HEAD(t), crown(ROOF_Z(-.066), ROOF_E(-.045)[1], t, 2.4)
                b = 4 * k * (1 - k)
                x = (lerp(.728, ROOF_E(-.045)[0], k) + .006 * b) * t
                y, z = lerp(y0, y1, k) - .004 * b, lerp(z0, z1, k) + .008 * b
            elif c <= c_b1:                                                                 # roof
                ye = top_edge_y(c)
                k = (ye - TOPY["WT"]) / (TOPY["B1"] - TOPY["WT"])
                t = col_t(i, 0)
                y = lerp(HEAD(t), ROOF_END(t), k)
                xe, ze = ROOF_E(ye)
                x, z = xe * t, crown(ROOF_Z(lerp(-.066, 1.090, k)), ze, t, 2.4)
            elif c <= c_fb:                                                                 # the long rear window between the sails
                k = (c - c_b1) / (c_fb - c_b1)
                t = col_t(i, 1.2)
                y0, z0 = ROOF_END(t), crown(ROOF_Z(1.090), ROOF_E(1.070)[1], t, 2.4)
                y1, z1 = BACK(t)
                x = lerp(ROOF_E(1.070)[0], G[last][c_fb].x, k) * t
                y, z = lerp(y0, y1, k), lerp(z0, z1, k) + .008 * 4 * k * (1 - k)
            else:                                                                           # the lip behind it
                R = G[last][c_rc]
                k = sum((G[last][j + 1] - G[last][j]).length for j in range(c_fb, c)) / sum((G[last][j + 1] - G[last][j]).length for j in range(c_fb, c_rc))
                t = col_t(i, lerp(1.90, 2.02, k))
                y0, z0 = BACK(t)
                x, y, z = E.x * t, lerp(y0, lerp(2.024, E.y, t ** 2), k), lerp(z0, lerp(.974, E.z, t ** 2), k)
            row.append(Vector((x, y, z)))
        if c <= c_wb or c >= c_fb:
            row[NX] = E.copy()
        if c == NX:
            row = [G[last][i].copy() for i in range(NX + 1)]
        if c == c_rc:
            row = [G[last][CI["R0"] - i].copy() for i in range(NX + 1)]
        T.append(row)
    for mid, w in ((c_wt, 2), (c_b1, 1)):                                                   # the roof's edge turns in a curve
        for _ in range(2):
            e = {c: T[c - NX][NX].copy() for c in range(mid - w - 1, mid + w + 2)}
            for c in range(mid - w, mid + w + 1):
                d = ((e[c - 1] + e[c + 1]) * .5 - e[c]) * (.45 * (1 - abs(c - mid) / (w + 1)))
                for i in range(NX + 1):
                    T[c - NX][i] += d * (i / NX) ** 8
    return T


SK = 7                                                                                     # rows of the side windows' patch


def side(G, T):
    """SIDE[k][c - c_wb]: from the belt (k 0) to the roof's edge (k SK - 1) over the columns between the screens' feet."""
    c0, c1 = CI["WB"], CI["FB"]
    last = NR - 1
    S = [[None] * (c1 - c0 + 1) for _ in range(SK)]
    for c in range(c0, c1 + 1):
        A, B = G[last][c], T[c - NX][NX]
        h = (B - A).length
        lo, hi = min(.012, .12 * h), h - min(.036, .30 * h)
        ts = [0.0] + [lerp(lo, hi, j / (SK - 3)) / h if h > 1e-6 else 0.0 for j in range(SK - 2)] + [1.0]
        for k, t in enumerate(ts):
            b = 4 * t * (1 - t) * min(.012, .05 * h)
            S[k][c - c0] = A.lerp(B, t) + Vector((b * .85, 0, b * .5))
    return S
