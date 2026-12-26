"""
The outer skin of the rotary coupe of the nineties, late series (coupe-fd), read off a four-view drawing (scaled by its wheelbase, 2425)
and photographs: 4285 x 1760 x 1230 mm. A body without one straight line. As in roadster_90s_shell.py the ring is a net of given points,
nine heights for every key column. The hatch with its big round glass is cut out of the top; its side gap and the ring's last row are one line.
Blender axes: Z up, nose -Y, the car's left +X.

  ring    lo foot of the bumpers / sill .. ar arches' corners, wd widest line, st foot of the tail's panel, be bonnet's edge, belt, hatch's edge
  top     bonnet with the pop-up lids, cowl, windscreen, roof, hatch: columns from the middle out
  side    between belt and roof: the door's window; it closes to a point (BX) where the hatch's gap comes down to the belt
"""
import math
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from cargrid import Mono, Spline, fair, lerp, sm

AXF, AXR = -1.3125, 1.1125
WR = 0.318                      # tyre radius
ZC, RA = 0.325, 0.365           # wheel arch: centre height, radius

ROWK = ["lo", "li", "m0", "m1", "ar", "wd", "st", "hi", "be"]
# shares of the way to the next row: one per segment
FR = [[0], [0], [0, .2, .4, .6, .8], [0, .5], [0, .33, .67], [0, .5], [0, .5], [0, .34, .68]]
RI, _i = {}, 0
for n_, f_ in zip(ROWK, FR + [[0]]):
    RI[n_] = _i
    _i += len(f_)
NR = _i

ZA = .500                                                         # the arches' upper corners: from there the opening runs on its circle
_c = lambda ax, s: ax + s * math.sqrt(RA * RA - (ZA - ZC) ** 2)
Y0, Y1, Y2, Y3 = _c(AXF, -1), _c(AXF, 1), _c(AXR, -1), _c(AXR, 1)
F_, G_, H_, K_ = AXF - RA, AXF + RA, AXR - RA, AXR + RA
TOP = ZC + RA
O_ = (0, 0, 0)


def _x(x, *yz):
    return [(x, y, z) for y, z in yz]


def _y(y, *xz):
    return [(x, y, z) for x, z in xz]


# name, segments to the next, nine points (x, y, z)
COLS = [
    ("F0", 3, _x(0, (-2.055, .212), (-2.082, .222), (-2.093, .246), (-2.112, .385), (-2.118, .440), (-2.098, .492), (-2.062, .535), (-2.024, .565), (-1.985, .588))),
    ("F1", 3, _x(.200, (-2.050, .212), (-2.076, .222), (-2.087, .246), (-2.106, .385), (-2.111, .440), (-2.092, .492), (-2.056, .534), (-2.018, .564), (-1.975, .587))),
    ("F2", 1, [(.366, -2.040, .216), (.372, -2.060, .226), (.376, -2.071, .249), (.382, -2.088, .385), (.386, -2.093, .440), (.388, -2.077, .492), (.390, -2.042, .533), (.392, -2.006, .562), (.395, -1.956, .586)]),
    ("F3", 2, [(.422, -2.032, .222), (.428, -2.052, .232), (.432, -2.063, .254), (.438, -2.079, .385), (.442, -2.084, .441), (.444, -2.068, .492), (.446, -2.035, .533), (.448, -2.000, .562), (.450, -1.950, .586)]),
    ("F4", 2, [(.560, -2.005, .230), (.568, -2.022, .240), (.572, -2.032, .264), (.580, -2.047, .385), (.583, -2.052, .443), (.582, -2.040, .496), (.580, -2.012, .536), (.578, -1.982, .565), (.575, -1.935, .589)]),
    ("F5", 1, [(.670, -1.948, .232), (.680, -1.962, .243), (.686, -1.970, .265), (.696, -1.980, .384), (.700, -1.985, .447), (.693, -1.982, .503), (.684, -1.962, .540), (.672, -1.938, .570), (.660, -1.898, .600)]),
    ("BE", 1, [(.724, -1.875, .233), (.735, -1.888, .245), (.742, -1.895, .267), (.752, -1.900, .385), (.758, -1.905, .455), (.752, -1.908, .515), (.740, -1.895, .552), (.724, -1.875, .583), (.700, -1.845, .618)]),
    ("SE", 3, [(.757, -1.790, .234), (.768, -1.800, .247), (.775, -1.800, .270), (.785, -1.800, .390), (.797, -1.790, .490), (.787, -1.825, .545), (.770, -1.815, .583), (.746, -1.800, .615), (.704, -1.785, .648)]),
    ("A0", 5, [(.780, F_, .235), (.790, F_, .250), (.797, F_, .275), (.810, F_, .400), (.828, Y0, ZA), (.826, -1.685, .592), (.806, -1.680, .642), (.772, -1.665, .676), (.702, -1.640, .705)]),
    ("AX", 5, [O_, O_, O_, O_, (.876, AXF, TOP), (.872, -1.3125, .709), (.856, -1.312, .729), (.816, -1.311, .754), (.698, -1.310, .779)]),
    ("A1", 1, [(.790, G_, .158), (.812, G_, .180), (.835, G_, .275), (.862, G_, .400), (.872, Y1, ZA), (.868, -.975, .655), (.850, -.975, .718), (.812, -.975, .765), (.697, -.970, .801)]),
    ("V0", 2, _y(-.86, (.785, .158), (.808, .180), (.824, .270), (.850, .400), (.861, .500), (.862, .635), (.847, .706), (.810, .768), (.697, .808))),
    ("HR", 1, [(.778, -.615, .160), (.802, -.615, .182), (.817, -.615, .268), (.843, -.615, .400), (.853, -.615, .500), (.857, -.615, .630), (.844, -.620, .703), (.808, -.625, .768), (.699, -.620, .819)]),
    ("WB", 1, [(.777, -.585, .160), (.801, -.585, .182), (.816, -.585, .267), (.842, -.585, .400), (.852, -.585, .500), (.856, -.585, .629), (.844, -.583, .702), (.808, -.575, .769), (.702, -.505, .830)]),
    ("DF", 3, [(.776, -.545, .161), (.800, -.545, .183), (.815, -.545, .266), (.841, -.545, .400), (.851, -.545, .500), (.855, -.545, .628), (.843, -.540, .702), (.808, -.525, .770), (.711, -.420, .834)]),
    ("WT", 3, [(.768, -.300, .165), (.792, -.300, .186), (.813, -.300, .266), (.838, -.285, .400), (.848, -.270, .500), (.853, -.255, .624), (.842, -.230, .703), (.808, -.200, .773), (.729, -.120, .841)]),
    ("RM", 4, [(.766, -.040, .168), (.790, -.040, .190), (.811, -.040, .268), (.837, .050, .400), (.848, .090, .500), (.852, .130, .621), (.841, .160, .708), (.807, .180, .783), (.737, .250, .851)]),
    ("DR", 3, [(.768, .120, .172), (.792, .120, .193), (.812, .120, .276), (.840, .475, .400), (.850, .597, .500), (.853, .655, .625), (.842, .685, .722), (.806, .700, .805), (.722, .690, .871)]),
    ("B0", 6, [(.772, H_, .178), (.798, H_, .200), (.824, H_, .285), (.852, H_, .400), (.864, Y2, ZA), (.866, .800, .640), (.850, .800, .737), (.800, .795, .822), (.702, .780, .881)]),
    ("BX", 5, [O_, O_, O_, O_, (.877, AXR, TOP), (.869, 1.1125, .732), (.845, 1.112, .784), (.788, 1.111, .844), (.660, 1.110, .890)]),
    ("B1", 2, [(.790, K_, .215), (.806, K_, .245), (.822, K_, .300), (.842, K_, .400), (.857, Y3, ZA), (.862, 1.430, .640), (.846, 1.430, .735), (.788, 1.420, .815), (.652, 1.410, .885)]),
    ("SB", 2, _y(1.640, (.752, .243), (.770, .270), (.790, .320), (.810, .410), (.822, .500), (.826, .625), (.812, .715), (.762, .794), (.646, .869))),
    ("TL", 2, [(.700, 1.800, .270), (.716, 1.805, .295), (.736, 1.810, .340), (.758, 1.815, .420), (.768, 1.820, .500), (.770, 1.818, .598), (.757, 1.800, .682), (.728, 1.785, .775), (.640, 1.775, .850)]),
    ("T5", 2, [(.665, 1.870, .284), (.684, 1.890, .308), (.704, 1.910, .350), (.725, 1.935, .420), (.735, 1.945, .500), (.728, 1.925, .593), (.713, 1.885, .672), (.690, 1.870, .772), (.632, 1.855, .843)]),
    ("RC", 3, [(.592, 1.935, .298), (.610, 1.965, .321), (.628, 1.990, .359), (.648, 2.022, .420), (.655, 2.030, .500), (.650, 2.010, .588), (.630, 1.935, .665), (.622, 1.925, .772), (.612, 1.921, .840)]),
    ("T4", 3, [(.462, 1.970, .300), (.475, 2.005, .323), (.486, 2.035, .360), (.498, 2.072, .420), (.502, 2.083, .500), (.500, 2.065, .586), (.500, 1.958, .660), (.500, 1.953, .776), (.500, 1.960, .845)]),
    ("TI", 3, [(.310, 1.990, .272), (.318, 2.030, .299), (.325, 2.065, .343), (.333, 2.104, .420), (.336, 2.117, .500), (.335, 2.103, .584), (.335, 1.974, .655), (.332, 1.970, .795), (.330, 1.988, .855)]),
    ("R1", 3, [(.155, 2.000, .250), (.160, 2.046, .285), (.165, 2.082, .338), (.168, 2.122, .420), (.170, 2.136, .500), (.170, 2.123, .583), (.170, 1.983, .650), (.170, 1.981, .803), (.170, 2.004, .864)]),
    ("R0", 0, _x(0, (2.005, .243), (2.050, .280), (2.087, .335), (2.128, .420), (2.1425, .500), (2.129, .582), (1.986, .648), (1.984, .806), (2.009, .868))),
]
NAMES = [c[0] for c in COLS]
CI, _i = {}, 0
for n_, k_, _p in COLS:
    CI[n_] = _i
    _i += k_
NC = _i + 1
NX = CI["BE"]
assert NX == CI["R0"] - CI["RC"], (NX, CI["R0"] - CI["RC"])
PT = {n: [Vector(p) for p in ps] for n, _k, ps in COLS}
ARCH = ((AXF, CI["A0"], CI["AX"], CI["A1"], "ar"), (AXR, CI["B0"], CI["BX"], CI["B1"], "ar"))
AR = ROWK.index("ar")
FAIRED = []


def _lines():
    """Every key row as points over the dense columns: a smooth curve through the key points."""
    out = []
    for r in range(len(ROWK)):
        L = [None] * NC
        ks = [i for i in range(len(COLS)) if not (r < AR and NAMES[i] in ("AX", "BX"))]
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
        z0, z1 = out[AR][c0].z, out[AR][c1].z
        t0, t1 = math.pi - math.asin((z0 - ZC) / RA), math.asin((z1 - ZC) / RA)
        for c in range(c0, c1 + 1):
            t = lerp(t0, t1, (c - c0) / (c1 - c0))
            out[AR][c] = Vector((out[AR][c].x, ax + RA * math.cos(t), ZC + RA * math.sin(t)))
    return out


LINES = _lines()


def in_arch(c):
    return next((a for a in ARCH if a[1] < c < a[3]), None)


def key_of(c):
    k = max(i for i, n in enumerate(NAMES) if CI[n] <= c)
    return NAMES[k], (c - CI[NAMES[k]]) / COLS[k][1] if COLS[k][1] else 0.0


def keyed(*t):
    m = Mono([(CI[k], v) for k, v in t])
    return lambda c: m(c)


# how hard a row's corner is; elsewhere the section runs through the row in a curve
HARD = {"li": lambda c: .7, "m0": keyed(("F0", .2), ("SE", .2), ("A1", .8), ("WT", 1), ("B0", .8), ("B1", .2), ("R0", .2)), "m1": lambda c: 0, "ar": lambda c: 0, "wd": lambda c: 0,
        "st": keyed(("F0", 0), ("SB", 0), ("RC", .75), ("R0", .75)), "hi": lambda c: 0}
# how level the last row is reached: where it runs on into the bonnet or the hatch, not under the window
LEVEL = keyed(("F0", .3), ("BE", .7), ("AX", .8), ("HR", .5), ("DF", .15), ("DR", .15), ("BX", .75), ("SB", .8), ("T5", .5), ("RC", .15), ("R0", .15))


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
    # the last row meets the bonnet / the boot lid, not a wall: there the section comes in nearly level
    tan[-1] = (tan[-1] + Vector((-abs(tan[-1].x), tan[-1].y, tan[-1].z * .15)) * 1.4 * LEVEL(c)).normalized()
    out = []
    for i in range(n - 1):
        a, b = K[i], K[i + 1]
        L, w = (b - a).length, (b - a).normalized()
        ta, tb = tan[i].lerp(w, h[i]), tan[i + 1] if i == n - 2 else tan[i + 1].lerp(w, h[i + 1])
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
                    p.y = ax + (RA if p.z <= ZC else math.sqrt(RA * RA - (p.z - ZC) ** 2)) * (1 if c == c1 else -1)
    last = NR - 1

    def even(c0, c1, r0, r1, keep, axes, hold=()):
        rs, cs = range(r0, r1 + 1), range(c0, c1 + 1)
        net = [[G[r][c] for c in cs] for r in rs] + [[G[r][c] for r in rs] for c in cs]
        fix = [G[r][c] for r in rs for c in cs if r in (r0, r1) or c in hold or c in (c0, c1) and c not in (0, NC - 1)]
        FAIRED.append(fair(net, fix, keep=keep, axes=axes))
    even(0, CI["TL"], RI["ar"], last, .012, (0, 1, 2), hold=(0,))  # the nose and the flanks above the arches in one
    even(0, CI["A0"], RI["li"], RI["ar"], .03, (0, 1))
    even(CI["B1"], NC - 1, RI["li"], RI["st"], .03, (0, 1))
    even(CI["B1"], NC - 1, RI["st"], last, .05, (0, 1))
    even(0, CI["A0"], RI["m0"] + 1, RI["st"], .008, (0, 1), hold=(0,))   # the strip over the seam of two passes
    even(CI["A1"], CI["B0"], RI["m0"], RI["ar"], .03, (0,))
    for r in range(NR):                                           # the middle stays the middle
        for c in (0, NC - 1):
            G[r][c].x = 0.0
    for r in range(NR):                                           # a slight roll of the wing out to the arch's edge
        for c in range(NC):
            p = G[r][c]
            if p is None or r > RI["hi"]:
                continue
            for ax in (AXF, AXR):
                d = math.hypot(p.y - ax, p.z - ZC) - RA
                if p.z > ZC - .06 and d < .060:
                    p.x += .0050 * (1 - sm(d / .060)) * sm((p.z - ZC + .06) / .12)
    return door_line(G)


# the door's gap from the sill's row up its rear edge to the belt, seen from the side (y, z)
DOOR_E = [(.120, .275), (.200, .281), (.290, .299), (.390, .338), (.500, .407), (.590, .505), (.641, .610), (.674, .725), (.687, .800), (.690, .871)]


def door_line(G):
    """The rear edge's column on to one smooth curve; the columns beside it give way, all on the same skin."""
    c0, cd, c1, r0, last = CI["RM"], CI["DR"], CI["B0"], RI["m0"], NR - 1
    rows = range(r0, last + 1)
    v = [tuple(G[r][c]) for r in rows for c in range(c0 - 1, c1 + 1)]
    w = c1 - c0 + 2
    old = BVHTree.FromPolygons(v, [(k * w + i, k * w + i + 1, (k + 1) * w + i + 1, (k + 1) * w + i) for k in range(len(rows) - 1) for i in range(w - 1)])
    at = [0.0]
    for a, b in zip(DOOR_E, DOOR_E[1:]):
        at.append(at[-1] + math.dist(a, b))
    curve = Spline(at, DOOR_E)
    fine = [(s, curve(s)) for s in (at[-1] * k / 400 for k in range(401))]
    ra = RI["ar"]
    s_ar = min(fine, key=lambda f: abs(f[1][1] - G[ra][cd].z))[0]
    move = {}
    for r in rows:
        if r <= ra:                                               # even steps along the low sweep, above it the rows keep their heights
            y, z = curve(s_ar * (r - r0) / (ra - r0))
        else:
            y, z = min(fine, key=lambda f: abs(f[1][1] - G[r][cd].z))[1]
        move[r] = (y - G[r][cd].y, z - G[r][cd].z)
    for r in rows:
        for c in range(c0 + 1, c1):
            k = (c - c0) / (cd - c0) if c <= cd else (c1 - c) / (c1 - cd)
            p = G[r][c]
            y, z = p.y + move[r][0] * k, p.z + move[r][1] * k
            h = old.ray_cast(Vector((3, y, z)), Vector((-1, 0, 0)))[0]
            G[r][c] = Vector((h.x if h and r not in (r0, last) else p.x, y, z if r != last else p.z))
    return G


_s = [0.0]
for _cc in range(1, NC):
    _d = [(LINES[k][_cc] - LINES[k][_cc - 1]).length for k in (ROWK.index("ar"), ROWK.index("hi"))]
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
HOOD_Z = Spline(*zip(*[(-1.985, .5880), (-1.90, .6350), (-1.80, .6780), (-1.70, .7130), (-1.60, .7410), (-1.50, .7630), (-1.31, .7920), (-1.10, .8110), (-.845, .8290)]))
ROOF_Z = Spline(*zip(*[(-.120, 1.1870), (.00, 1.2130), (.10, 1.2250), (.20, 1.2305), (.32, 1.2320), (.45, 1.2285), (.60, 1.2190), (.710, 1.2060)]))
# the roof's edge (x, z), then the hatch's side gap down to the belt
ROOF_E = Spline(*zip(*[(-.030, (.528, 1.1690)), (.080, (.526, 1.1930)), (.20, (.526, 1.2040)), (.35, (.527, 1.2060)), (.50, (.529, 1.2000)), (.62, (.533, 1.1870)), (.715, (.541, 1.1600))]))
HATCH_E = Mono([(.715, .541), (.80, .568), (.90, .603), (1.00, .634), (1.11, .660)]), Mono([(.715, 1.160), (.75, 1.122), (.80, 1.068), (.90, .972), (1.00, .912), (1.11, .890)])
HATCH_Z = Spline(*zip(*[(.710, 1.2060), (.90, 1.1530), (1.10, 1.0920), (1.30, 1.0290), (1.50, .9660), (1.62, .9330), (1.75, .9080), (1.88, .8880), (2.009, .8680)]))
TOPY = {"WT": -.030, "RM": .300, "DR": .580, "B0": .715, "BX": 1.110}          # the top's edge over the belt's columns
JS = list(range(NX, CI["RC"] + 1))
LID = CI["F3"]                                                   # the bonnet column the pop-up lids' inner edge runs on


def crown(zc, ze, t, p):
    return zc + (ze - zc) * t ** p


def top_edge_y(c):
    n, f = key_of(c)
    return TOPY[n] if f == 0 else lerp(TOPY[n], TOPY[NAMES[NAMES.index(n) + 1]], f)


HOOD_END = lambda t: -.845 + .225 * t ** 3                         # the bonnet's rear edge, the screen's foot, its head
FOOT = lambda t: (-.785 + .280 * t ** 3, .8330 - .003 * t ** 2)
HEAD = lambda t: -.120 + .090 * t ** 2.4


def bubble(x, y):
    """The roof's shallow valley between its two low domes, fading into screen and hatch."""
    return -.0110 * math.exp(-(x / .150) ** 2) * sm((y + .10) / .16) * (1 - sm((y - .60) / .30))


CREASE = .55


def swell(x, y):
    """The bonnet's middle, a little proud between two soft shoulders that lean out toward the screen."""
    e = lerp(.385, .545, sm((y + 1.90) / 1.05))
    return .0085 * (1 - sm((abs(x) - e + .035) / .085)) * sm((y + 1.93) / .22) * (1 - .75 * sm((y + 1.05) / .22))


def top(G):
    """TOP[j][i]: j over JS (the ring's side columns), i from the middle out."""
    last = NR - 1
    c_hr, c_wb, c_wt, c_b0, c_bx, c_rc = (CI[k] for k in ("HR", "WB", "WT", "B0", "BX", "RC"))
    f, b = [G[last][i] for i in range(NX + 1)], [G[last][CI["R0"] - i] for i in range(NX + 1)]
    T = []
    for c in JS:
        E = G[last][c]
        row = []
        for i in range(NX + 1):
            u = i / NX
            if c <= c_hr:                                                                   # bonnet
                k = (E.y - f[NX].y) / (G[last][c_hr].y - f[NX].y)
                t = lerp(f[i].x / f[NX].x, u, sm((k - .20) / .65))
                x = E.x * t
                y = E.y + (f[i].y - f[NX].y) * max(0, 1 - k / .28) - .225 * (1 - t ** 3) * k ** 1.6
                kc = (y - (f[i].y)) / (HOOD_END(t) - f[i].y)
                z = crown(HOOD_Z(lerp(-1.985, -.845, kc)), E.z, t, 2.4) + swell(x, y)
                z += (f[i].z - crown(.588, f[NX].z, t, 2.4)) * (1 - k) ** 4
                p = Vector((x, y, z))
            elif c <= c_wt:                                                                 # cowl, windscreen
                e0, e1 = G[last][c_wb].y, G[last][c_wt].y
                k = (E.y - e0) / (e1 - e0)
                (y0, z0), (y1, z1) = FOOT(u), (HEAD(u), crown(ROOF_Z(-.120), ROOF_E(-.030)[1], u, 2.6))
                q = 4 * k * (1 - k)
                p = Vector(((lerp(.702, ROOF_E(-.030)[0], k) + .010 * q) * u, lerp(y0, y1, k) - .006 * q, lerp(z0, z1, k) + .016 * q))
            elif c <= c_b0:                                                                 # roof
                ye = top_edge_y(c)
                k = (ye - TOPY["WT"]) / (TOPY["B0"] - TOPY["WT"])
                xe, ze = ROOF_E(ye)
                y = lerp(HEAD(u), .710 + .005 * u, k)
                p = Vector((xe * u, y, crown(ROOF_Z(lerp(-.120, .710, k)), ze, u, 2.8) + bubble(xe * u, y)))
            else:                                                                           # the hatch
                X = E
                if c < c_bx:
                    ye = top_edge_y(c)
                    X = Vector((HATCH_E[0](ye), ye, HATCH_E[1](ye)))
                k = (X.y - .715) / (b[NX].y - .715)
                t = lerp(u, b[i].x / b[NX].x, sm((k - .55) / .45))
                y = X.y + (b[i].y - b[NX].y) * sm(k * .9) ** 1.0 / sm(.9)
                yc = X.y + (b[0].y - b[NX].y) * sm(k * .9) / sm(.9)
                z = crown(HATCH_Z(yc), X.z, t, lerp(2.8, 3.0, k)) + bubble(X.x * t, y)
                z += (b[i].z - crown(b[0].z, b[NX].z, t, 3.0)) * k ** 4
                p = Vector((X.x * t, y, z))
            row.append(p)
        if c <= c_wb or c >= c_bx:
            row[NX] = E.copy()
        if c == NX:
            row = [p.copy() for p in f]
        if c == c_rc:
            row = [p.copy() for p in b]
        T.append(row)
    for mid, w, n in ((c_wt, 2, 2), (c_b0, 2, 2)):                                          # the screen's edge turns into the roof's in a curve
        for _ in range(n):
            e = {c: T[c - NX][NX].copy() for c in range(mid - w - 1, mid + w + 2)}
            for c in range(mid - w, mid + w + 1):
                d = ((e[c - 1] + e[c + 1]) * .5 - e[c]) * (.45 * (1 - abs(c - mid) / (w + 1)))
                for i in range(NX + 1):
                    T[c - NX][i] += d * (i / NX) ** 8

    def even(a, b_, keep):                                                                   # no ripples; the borders stay
        cs = list(range(a, b_ + 1))
        net = [T[c - NX] for c in cs] + [[T[c - NX][i] for c in cs] for i in range(NX + 1)]
        fix = T[a - NX] + T[b_ - NX] + [T[c - NX][NX] for c in cs]
        FAIRED.append(fair(net, fix, keep=keep, axes=(2,)))
    even(NX, c_hr, .04)
    for c in range(NX + 1, c_hr):                                                            # the shoulders once more: evening out had left them hardly readable
        for i in range(NX):
            p = T[c - NX][i]
            p.z += CREASE * swell(p.x, p.y) * (1 - sm((p.y + 1.10) / .25))
    even(c_b0, c_rc, .04)
    return T


SK = 7                                                                                     # rows of the side windows' patch


def side(G, T):
    """SIDE[k][c - c_wb]: from the belt (k 0) to the top's edge (k SK - 1), from the windscreen's foot to where the hatch's gap meets the belt."""
    c0, c1 = CI["WB"], CI["BX"]
    last = NR - 1
    S = [[None] * (c1 - c0 + 1) for _ in range(SK)]
    for c in range(c0, c1 + 1):
        A, B = G[last][c], T[c - NX][NX]
        h = (B - A).length
        lo, hi = min(.014, .12 * h), h - min(.030, .30 * h)
        ts = [0.0] + [lerp(lo, hi, j / (SK - 3)) / h if h > 1e-6 else 0.0 for j in range(SK - 2)] + [1.0]
        for k, t in enumerate(ts):
            q = 4 * t * (1 - t) * min(.020, .06 * h)
            S[k][c - c0] = A.lerp(B, t) + Vector((q * .85, 0, q * .5))
    return S
