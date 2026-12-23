"""
The outer skin of the three-door rally hatchback of 2015 (rally-hatch), read off a four-view drawing (wheelbase 2489, scaled by it) and
photographs: 3860 x 1820 mm without the splitter, roof 1393. A small hatchback with wide arches built on: the front ones a face of their
own beside the head lamps that ends in a step at the door, the rear ones a swelling over the whole flank. So, as in s1_quattro_shell.py,
the ring is a net of given points: nine heights for every key column, broken where the car has a hard corner.
Blender axes: Z up, nose -Y, the car's left +X.

  ring    lo sill / splitter .. be bonnet's edge, belt, head of the tail lamp, foot of the rear window
  top     bonnet, windscreen, roof, rear window: columns from the middle out
  side    the side windows; it closes to a point (FB) over the tail lamp
"""
import math
from mathutils import Vector
from cargrid import Mono, Spline, fair, lerp, sm

AXF, AXR = -1.1834, 1.3056
WR = 0.318                      # tyre radius
ZC, RA = 0.335, 0.355           # wheel arch: centre height, radius

ROWK = ["lo", "sp", "li", "lt", "ar", "fl", "hb", "hh", "be"]
# shares of the way to the next row: one per segment
FR = [[0], [0], [0, .5], [0, .5], [0, .34, .67], [0, .33, .67], [0, .08, .36, .64, .92], [0, .5]]
RI, _i = {}, 0
for n_, f_ in zip(ROWK, FR + [[0]]):
    RI[n_] = _i
    _i += len(f_)
NR = _i

ZA = .500                                                         # the arches' upper corners: from there the opening runs on its circle
_c = lambda ax, z, s: ax + s * (RA if z <= ZC else math.sqrt(RA * RA - (z - ZC) ** 2))
YA = _c(AXF, ZA, -1), _c(AXF, ZA, 1), _c(AXR, ZA, -1), _c(AXR, ZA, 1)
F_, G_, H_ = AXF - RA, AXF + RA, AXR - RA                          # the openings stand upright below their middle
TOP = ZC + RA

# name, segments to the next, hard corner?, nine points (x, y, z)
COLS = [
    ("F0", 4, 0, [(0, -1.908, .108), (0, -1.936, .132), (0, -1.908, .160), (0, -1.912, .290), (0, -1.930, .366), (0, -1.924, .480), (0, -1.906, .600), (0, -1.872, .636), (0, -1.840, .650)]),
    ("F1", 4, 0, [(.250, -1.902, .108), (.250, -1.930, .132), (.250, -1.902, .160), (.250, -1.906, .290), (.250, -1.922, .366), (.250, -1.915, .480), (.235, -1.893, .597), (.225, -1.861, .635), (.215, -1.830, .650)]),
    ("L0", 3, 0, [(.500, -1.878, .108), (.500, -1.906, .132), (.497, -1.878, .160), (.495, -1.878, .290), (.495, -1.888, .366), (.490, -1.876, .470), (.445, -1.848, .562), (.420, -1.822, .626), (.405, -1.796, .647)]),
    ("FC", 3, 0, [(.640, -1.838, .108), (.642, -1.864, .132), (.635, -1.838, .162), (.632, -1.834, .292), (.632, -1.830, .385), (.628, -1.806, .485), (.605, -1.748, .582), (.535, -1.722, .688), (.520, -1.708, .705)]),
    ("K", 3, 0, [(.775, -1.744, .108), (.778, -1.766, .132), (.768, -1.746, .164), (.764, -1.738, .296), (.762, -1.728, .402), (.756, -1.702, .520), (.722, -1.602, .632), (.628, -1.585, .748), (.612, -1.574, .762)]),
    ("SD", 3, 0, [(.878, -1.640, .108), (.884, -1.655, .132), (.882, -1.642, .166), (.881, -1.636, .300), (.880, -1.628, .425), (.873, -1.600, .580), (.756, -1.472, .672), (.692, -1.452, .772), (.676, -1.442, .784)]),
    ("A0", 5, 0, [(.902, F_, .108), (.908, F_, .132), (.909, F_, .170), (.910, F_, .300), (.910, YA[0], ZA), (.902, -1.440, .662), (.766, -1.362, .706), (.722, -1.340, .782), (.698, -1.330, .802)]),
    ("AX", 5, 0, [(0, 0, 0), (0, 0, 0), (0, 0, 0), (0, 0, 0), (.910, AXF, TOP), (.902, -1.170, .733), (.776, -1.195, .762), (.738, -1.190, .812), (.704, -1.185, .834)]),
    ("A1", 2, 1, [(.898, G_, .108), (.905, G_, .132), (.908, G_, .170), (.909, G_, .300), (.910, YA[1], ZA), (.901, -.905, .664), (.806, -.985, .764), (.766, -1.040, .822), (.707, -1.095, .852)]),
    ("HR", 2, 0, [(.895, -.806, .108), (.902, -.806, .132), (.888, -.806, .176), (.864, -.806, .285), (.852, -.812, .455), (.846, -.830, .628), (.815, -.875, .742), (.777, -.960, .815), (.706, -1.035, .866)]),
    ("WB", 1, 0, [(.893, -.796, .108), (.900, -.796, .132), (.876, -.796, .182), (.852, -.798, .270), (.843, -.804, .440), (.839, -.815, .610), (.818, -.850, .718), (.786, -.905, .800), (.696, -.965, .892)]),
    ("WC", 2, 0, [(.893, -.780, .108), (.900, -.780, .132), (.874, -.780, .185), (.850, -.782, .265), (.841, -.788, .430), (.838, -.800, .595), (.822, -.825, .700), (.798, -.865, .765), (.752, -.905, .802)]),
    ("DF", 2, 0, [(.893, -.752, .108), (.900, -.752, .132), (.873, -.752, .186), (.849, -.758, .262), (.841, -.772, .425), (.839, -.788, .590), (.828, -.790, .693), (.808, -.780, .755), (.762, -.765, .812)]),
    ("GS", 5, 0, [(.893, -.560, .108), (.900, -.560, .132), (.873, -.560, .186), (.849, -.562, .262), (.842, -.568, .425), (.841, -.580, .592), (.832, -.590, .700), (.813, -.595, .766), (.768, -.600, .829)]),
    ("WT", 5, 0, [(.893, -.120, .108), (.900, -.120, .132), (.874, -.120, .186), (.850, -.120, .262), (.843, -.120, .428), (.843, -.120, .604), (.835, -.120, .722), (.818, -.120, .797), (.773, -.120, .874)]),
    ("BF", 1, 0, [(.893, .310, .108), (.900, .310, .132), (.874, .312, .186), (.851, .375, .262), (.843, .425, .428), (.843, .467, .612), (.836, .490, .745), (.820, .485, .840), (.772, .472, .932)]),
    ("DR", 2, 0, [(.893, .385, .108), (.900, .385, .132), (.874, .388, .186), (.851, .450, .262), (.843, .500, .428), (.843, .542, .612), (.836, .565, .748), (.820, .560, .847), (.771, .546, .939)]),
    ("QG", 4, 0, [(.893, .480, .108), (.900, .480, .132), (.875, .485, .186), (.851, .535, .262), (.844, .580, .428), (.844, .615, .612), (.837, .635, .750), (.820, .630, .852), (.769, .618, .945)]),
    ("RF", 3, 0, [(.893, .800, .108), (.900, .800, .132), (.882, .800, .182), (.858, .808, .275), (.850, .822, .430), (.856, .845, .618), (.842, .860, .770), (.805, .850, .885), (.758, .820, .964)]),
    ("B0", 5, 0, [(.898, H_, .108), (.905, H_, .132), (.907, H_, .180), (.909, H_, .300), (.910, YA[2], ZA), (.899, 1.038, .676), (.850, 1.050, .806), (.786, 1.035, .925), (.736, 1.020, .998)]),
    ("BX", 5, 0, [(0, 0, 0), (0, 0, 0), (0, 0, 0), (0, 0, 0), (.910, AXR, TOP), (.897, 1.300, .744), (.818, 1.282, .826), (.752, 1.245, .990), (.688, 1.205, 1.046)]),
    ("B1", 3, 0, [(.872, 1.662, .262), (.884, 1.662, .290), (.893, 1.661, .322), (.902, 1.6577, .380), (.908, YA[3], ZA), (.889, 1.572, .664), (.780, 1.482, .846), (.645, 1.374, 1.094), (.628, 1.345, 1.104)]),
    ("FB", 2, 0, [(.792, 1.742, .200), (.808, 1.752, .232), (.822, 1.758, .285), (.832, 1.760, .385), (.836, 1.754, .500), (.815, 1.722, .625), (.724, 1.592, .824), (.607, 1.440, 1.125), (.596, 1.430, 1.138)]),
    ("CS", 3, 0, [(.692, 1.800, .188), (.700, 1.818, .222), (.708, 1.830, .280), (.714, 1.836, .385), (.714, 1.832, .500), (.695, 1.812, .612), (.632, 1.722, .796), (.578, 1.484, 1.124), (.569, 1.478, 1.136)]),
    ("LI", 4, 0, [(.585, 1.826, .187), (.565, 1.862, .222), (.540, 1.884, .280), (.500, 1.905, .400), (.500, 1.910, .500), (.498, 1.894, .604), (.500, 1.822, .772), (.561, 1.507, 1.117), (.556, 1.500, 1.128)]),
    ("RC", 5, 0, [(.420, 1.846, .187), (.410, 1.884, .222), (.400, 1.905, .280), (.395, 1.924, .405), (.395, 1.930, .500), (.400, 1.914, .602), (.425, 1.868, .790), (.440, 1.852, .876), (.446, 1.800, .928)]),
    ("R1", 3, 0, [(.160, 1.854, .187), (.160, 1.892, .222), (.160, 1.914, .280), (.160, 1.933, .405), (.160, 1.939, .500), (.160, 1.926, .602), (.165, 1.882, .795), (.170, 1.888, .880), (.170, 1.846, .934)]),
    ("R0", 0, 0, [(0, 1.855, .187), (0, 1.893, .222), (0, 1.915, .280), (0, 1.934, .405), (0, 1.940, .500), (0, 1.928, .602), (0, 1.884, .796), (0, 1.892, .881), (0, 1.852, .935)]),
]
NAMES = [c[0] for c in COLS]
CI, _i = {}, 0
for n_, k_, _h, _p in COLS:
    CI[n_] = _i
    _i += k_
NC = _i + 1
NX = CI["L0"]
assert NX == CI["R0"] - CI["RC"], (NX, CI["R0"] - CI["RC"])
PT = {n: [Vector(p) for p in ps] for n, _k, _h, ps in COLS}
ARCH = ((AXF, CI["A0"], CI["AX"], CI["A1"], "ar"), (AXR, CI["B0"], CI["BX"], CI["B1"], "ar"))
AR = ROWK.index("ar")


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
        t0 = math.pi - math.asin((ZA - ZC) / RA)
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
HARD = {"sp": lambda c: 1, "li": lambda c: 1, "lt": keyed(("F0", 1), ("K", 1), ("SD", 0), ("B1", 0), ("CS", .2), ("LI", 1), ("R0", 1)),
        "ar": keyed(("F0", 1), ("L0", .8), ("K", .3), ("A0", 0), ("R0", 0)),
        "fl": keyed(("F0", 0), ("FC", .1), ("K", .1), ("SD", .35), ("A0", .8), ("A1", .8), ("WB", 0), ("RF", 0), ("B0", .3), ("BX", .9), ("B1", .8), ("LI", .6), ("R0", .6)),
        "hb": keyed(("F0", 1), ("SD", 1), ("A0", .8), ("A1", .4), ("WB", .6), ("DR", .6), ("B0", 0), ("R0", 0)),
        "hh": keyed(("F0", .4), ("A0", .3), ("WB", .2), ("DF", .2), ("B1", .2), ("LI", 1), ("R0", 1))}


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
                        p.y = ax + (RA if p.z <= ZC else math.sqrt(RA * RA - (p.z - ZC) ** 2)) * (1 if c == c1 else -1)
    last = NR - 1
    for a, b, r0, keep in ((CI["HR"] + 1, CI["B0"], RI["ar"], .02), (CI["B0"], CI["B1"], RI["fl"], .03)):      # the flank, the rear swelling
        rs, cs = range(r0, NR), range(a, b + 1)
        net = [[G[r][c] for c in cs] for r in rs] + [[G[r][c] for r in rs] for c in cs]
        fix = [G[r][c] for r in rs for c in cs if c in (a, b) or r in (r0, last)]
        FAIRED.append(fair(net, fix, keep=keep, axes=(0,)))
    # the corners of both bumpers: no kink between the lamp, the arch and the nose
    for a, b, r0, r1 in ((0, CI["A0"], RI["lt"], RI["hb"]), (CI["B1"], NC - 1, RI["li"], RI["fl"])):
        rs, cs = range(r0, r1 + 1), range(a, b + 1)
        net = [[G[r][c] for c in cs] for r in rs] + [[G[r][c] for r in rs] for c in cs]
        fix = [G[r][c] for r in rs for c in cs if c in (a, b) or r in (r0, r1)]
        FAIRED.append(fair(net, fix, keep=.06, axes=(0, 1)))
    return G


_s = [0.0]
for _cc in range(1, NC):
    _d = [(LINES[k][_cc] - LINES[k][_cc - 1]).length for k in (ROWK.index("fl"), ROWK.index("hh"))]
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
HOOD_Z = Spline(*zip(*[(-1.840, .6500), (-1.780, .6860), (-1.695, .7230), (-1.579, .7660), (-1.463, .8060), (-1.346, .8410), (-1.230, .8710), (-1.100, .8990)]))
ROOF_Z = Spline(*zip(*[(-.195, 1.2640), (-.10, 1.3010), (.00, 1.3340), (.14, 1.3670), (.28, 1.3860), (.45, 1.3930), (.75, 1.3860), (1.00, 1.3680), (1.25, 1.3440), (1.45, 1.3190)]))
ROOF_E = Spline(*zip(*[(-.145, (.566, 1.2380)), (-.02, (.583, 1.2830)), (.12, (.590, 1.3130)), (.30, (.592, 1.3330)), (.55, (.589, 1.3380)), (.80, (.583, 1.3260)), (1.05, (.577, 1.2980)), (1.30, (.573, 1.2480))]))
TOPY = {"WT": -.145, "BF": .505, "DR": .575, "QG": .650, "RF": .820, "B0": .990, "BX": 1.140, "B1": 1.300}                     # the roof's edge over the belt's columns
JS = list(range(NX, CI["RC"] + 1))
CREASE = 5                                                       # the bonnet's crease


def col_t(i, y):
    """Share of the half width at which column i runs at y."""
    n = [0, .14, .28, .42, .555, .67, .78, .89, 1.0]
    g = [0, .135, .270, .405, .540, .675, .810, .940, 1.0]
    d = [0, .13, .26, .381, .506, .630, .755, .880, 1.0]
    return lerp(lerp(n[i], g[i], sm((y + 1.0) / .15)), d[i], sm((y - 1.40) / .35))


NOSE_Y = lambda t: lerp(-1.840, -1.796, t ** 2.2)
HOOD_END = lambda t: -1.100 + .065 * t ** 2.4
FOOT = lambda t: (-1.040 + .075 * t ** 2.4, .9160 - .024 * t ** 2.2)
HEAD = lambda t: -.195 + .050 * t ** 2.4
ROOF_END = lambda t: 1.450 - .150 * t ** 2.6


def crown(zc, ze, t, p):
    return zc + (ze - zc) * t ** p


def top_edge_y(c):
    n, f = key_of(c)
    return TOPY[n] if f == 0 else lerp(TOPY[n], TOPY[NAMES[NAMES.index(n) + 1]], f)


# the middle line of the hatch from the roof's end to the rear window's foot: share of the rows -> (y, z)
HATCH = Spline(*zip(*[(0, (1.450, 1.3190)), (.10, (1.476, 1.2420)), (.35, (1.590, 1.1420)), (.70, (1.732, 1.0270)), (1.0, (1.852, .9350))]))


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
                z = crown(HOOD_Z(lerp(NOSE_Y(0), HOOD_END(0), k)), E.z, t, lerp(2.6, 2.2, k))
                if i <= CREASE:                                                             # the middle between the two creases, a little proud
                    z += .007 * sm(k * 5) * (.3 + .7 * (i / CREASE) ** 2)
                elif i < NX:
                    z += .007 * sm(k * 5) * (1 - sm((i - CREASE) / (NX - CREASE)))
                p = Vector((E.x * t, y, z))
            elif c <= c_wt:                                                                 # cowl, windscreen
                e0, e1 = G[last][c_wb].y, G[last][c_wt].y
                k = max(0.0, (E.y - e0) / (e1 - e0))
                t = col_t(i, -.45)
                (y0, z0), (y1, z1) = FOOT(t), (HEAD(t), crown(ROOF_Z(-.195), ROOF_E(-.145)[1], t, 2.4))
                b = 4 * k * (1 - k)
                p = Vector(((lerp(.696, ROOF_E(-.145)[0], k) + .008 * b) * t, lerp(y0, y1, k) - .004 * b, lerp(z0, z1, k) + .006 * b))
            elif c <= c_b1:                                                                 # roof
                ye = top_edge_y(c)
                k = (ye - TOPY["WT"]) / (TOPY["B1"] - TOPY["WT"])
                t = col_t(i, 0)
                xe, ze = ROOF_E(ye)
                p = Vector((xe * t, lerp(HEAD(t), ROOF_END(t), k), crown(ROOF_Z(lerp(-.195, 1.450, k)), ze, t, 2.6)))
            else:                                                                           # the hatch: under the spoiler, the rear window
                k = (c - c_b1) / (c_rc - c_b1)
                X = E if c >= c_fb else T[c_b1 - NX][NX].lerp(G[last][c_fb], (c - c_b1) / (c_fb - c_b1))
                t = col_t(i, 1.8)
                yc, zc = HATCH(k)
                q = lerp(3.2, 2.2, k)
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
            b = 4 * t * (1 - t) * min(.014, .05 * h)
            S[k][c - c0] = A.lerp(B, t) + Vector((b * .85, 0, b * .5))
    return S
