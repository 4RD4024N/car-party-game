"""
The outer skin of the small open two-seater of the nineties (roadster-90s), read off a four-view drawing (scaled by its wheelbase, 2265)
and photographs: 3920 x 1690 mm, the screen's top at 1155. A round body without a hard line but the groove that runs right round it at
bumper height. The ring is a net of given points, eight heights for every key column (as in rally_hatch_shell.py). There is no roof: the
top is three patches of its own.
Blender axes: Z up, nose -Y, the car's left +X.

  ring    lo sill / bumpers' foot .. be bonnet's edge, belt, round the folded top, the boot lid's side gap
  hood    bonnet and cowl up to the screen's foot: rows are the ring's columns, columns run from the middle out
  screen  windscreen and its header, from the foot to the header's rear edge; same columns
  deck    behind the folded top: a painted strip, then the boot lid; rows are the ring's columns
"""
import math
from mathutils import Vector
from cargrid import Mono, Spline, fair, lerp, sm

AXF, AXR = -1.1325, 1.1325
WR = 0.289                      # tyre radius
ZC, RA = 0.280, 0.335           # wheel arch: centre height, radius

ROWK = ["lo", "li", "bu", "st", "ar", "md", "hi", "be"]
# shares of the way to the next row: one per segment
FR = [[0], [0, .36, .70], [0, .5], [0], [0, .2, .4, .6, .8], [0, .25, .5, .75], [0, .25, .5, .75]]
RI, _i = {}, 0
for n_, f_ in zip(ROWK, FR + [[0]]):
    RI[n_] = _i
    _i += len(f_)
NR = _i

ZA, ZB = .476, .500                                                # the arches' upper corners: from there the opening runs on its circle
_c = lambda ax, z, s: ax + s * (RA if z <= ZC else math.sqrt(RA * RA - (z - ZC) ** 2))
Y0, Y1, Y2, Y3 = _c(AXF, ZA, -1), _c(AXF, ZA, 1), _c(AXR, ZA, -1), _c(AXR, ZB, 1)
F_, G_, H_, K_ = AXF - RA, AXF + RA, AXR - RA, AXR + RA
TOP = ZC + RA
O_ = (0, 0, 0)

# name, segments to the next, eight points (x, y, z)
COLS = [
    ("F0", 3, [(0, -1.785, .195), (0, -1.803, .222), (0, -1.897, .392), (0, -1.907, .445), (0, -1.900, .476), (0, -1.838, .540), (0, -1.774, .584), (0, -1.712, .612)]),
    ("F1", 3, [(.160, -1.778, .195), (.160, -1.796, .222), (.160, -1.888, .392), (.160, -1.899, .445), (.160, -1.892, .476), (.158, -1.831, .540), (.155, -1.768, .584), (.150, -1.709, .612)]),
    ("F2", 3, [(.300, -1.760, .197), (.300, -1.778, .224), (.302, -1.865, .392), (.304, -1.876, .445), (.302, -1.869, .476), (.295, -1.812, .540), (.283, -1.752, .583), (.268, -1.702, .6115)]),
    ("F3", 4, [(.425, -1.733, .200), (.428, -1.750, .227), (.433, -1.829, .392), (.436, -1.838, .445), (.433, -1.831, .476), (.422, -1.778, .539), (.402, -1.724, .582), (.380, -1.690, .611)]),
    ("F4", 3, [(.610, -1.640, .204), (.618, -1.655, .232), (.640, -1.718, .392), (.648, -1.722, .445), (.646, -1.716, .476), (.636, -1.700, .537), (.588, -1.694, .580), (.520, -1.665, .608)]),
    ("BE", 5, [(.715, -1.530, .208), (.725, -1.538, .238), (.744, -1.556, .392), (.752, -1.560, .445), (.751, -1.560, .476), (.722, -1.606, .536), (.678, -1.640, .579), (.620, -1.640, .602)]),
    ("A0", 6, [(.768, F_, .210), (.776, F_, .240), (.789, F_, .392), (.797, F_, .445), (.800, Y0, ZA), (.800, -1.425, .570), (.747, -1.405, .656), (.646, -1.390, .680)]),
    ("AX", 6, [O_, O_, O_, O_, (.846, AXF, TOP), (.839, -1.130, .652), (.778, -1.125, .717), (.662, -1.120, .742)]),
    ("A1", 2, [(.788, G_, .150), (.806, G_, .240), (.830, G_, .392), (.837, G_, .445), (.841, Y1, ZA), (.843, -.830, .605), (.796, -.812, .722), (.674, -.800, .784)]),
    ("HR", 1, [(.785, -.665, .150), (.803, -.665, .240), (.827, -.665, .392), (.833, -.662, .445), (.835, -.660, .476), (.838, -.640, .606), (.800, -.560, .728), (.674, -.475, .794)]),
    ("WB", 1, [(.785, -.590, .150), (.802, -.590, .240), (.825, -.592, .392), (.831, -.593, .445), (.833, -.592, .476), (.836, -.570, .606), (.802, -.490, .730), (.700, -.405, .787)]),
    ("DF", 3, [(.785, -.488, .150), (.802, -.492, .240), (.824, -.512, .392), (.830, -.520, .445), (.832, -.520, .476), (.835, -.506, .606), (.806, -.455, .730), (.728, -.365, .776)]),
    ("D1", 4, [(.785, -.180, .150), (.802, -.180, .240), (.824, -.180, .392), (.830, -.180, .445), (.832, -.180, .476), (.835, -.180, .606), (.809, -.170, .726), (.730, -.160, .768)]),
    ("D2", 4, [(.785, .200, .150), (.802, .205, .240), (.824, .225, .392), (.830, .235, .445), (.832, .237, .476), (.836, .245, .606), (.810, .240, .725), (.730, .230, .767)]),
    ("DR", 2, [(.785, .505, .150), (.802, .515, .240), (.825, .575, .392), (.831, .597, .445), (.833, .605, .476), (.838, .624, .606), (.812, .612, .730), (.727, .588, .776)]),
    ("Q", 2, [(.786, .655, .150), (.804, .662, .240), (.828, .698, .392), (.835, .710, .445), (.838, .714, .476), (.842, .748, .610), (.812, .752, .739), (.718, .720, .787)]),
    ("B0", 6, [(.788, H_, .150), (.806, H_, .240), (.832, H_, .392), (.839, H_, .445), (.843, Y2, ZA), (.844, .885, .614), (.806, .905, .749), (.694, .862, .806)]),
    ("BX", 6, [O_, O_, O_, O_, (.846, AXR, TOP), (.838, 1.133, .656), (.782, 1.125, .763), (.650, 1.028, .826)]),
    ("B1", 2, [(.755, K_, .232), (.772, K_, .262), (.800, K_, .392), (.810, K_, .458), (.808, Y3, ZB), (.799, 1.425, .614), (.740, 1.372, .758), (.5520, 1.165, .838)]),
    ("LF", 3, [(.735, 1.578, .236), (.752, 1.582, .268), (.779, 1.594, .392), (.788, 1.590, .458), (.779, 1.566, .503), (.766, 1.548, .616), (.700, 1.500, .757), (.5510, 1.300, .836)]),
    ("TL", 3, [(.690, 1.690, .238), (.708, 1.698, .272), (.736, 1.720, .392), (.746, 1.726, .458), (.722, 1.690, .503), (.713, 1.672, .616), (.652, 1.636, .748), (.5500, 1.600, .816)]),
    ("TM", 2, [(.592, 1.806, .236), (.610, 1.824, .275), (.640, 1.878, .392), (.652, 1.892, .458), (.620, 1.806, .503), (.612, 1.789, .616), (.585, 1.762, .742), (.5490, 1.735, .799)]),
    ("RC", 5, [(.480, 1.862, .236), (.495, 1.884, .277), (.518, 1.938, .392), (.527, 1.954, .458), (.505, 1.868, .503), (.500, 1.852, .616), (.522, 1.822, .737), (.545, 1.803, .787)]),
    ("TI", 5, [(.320, 1.888, .236), (.325, 1.913, .278), (.334, 1.972, .392), (.338, 1.989, .458), (.330, 1.902, .503), (.325, 1.889, .616), (.330, 1.880, .722), (.340, 1.853, .797)]),
    ("R1", 6, [(.165, 1.898, .236), (.168, 1.925, .278), (.171, 1.991, .392), (.172, 2.008, .458), (.170, 1.914, .503), (.168, 1.903, .616), (.169, 1.895, .708), (.172, 1.876, .802)]),
    ("R0", 0, [(0, 1.902, .236), (0, 1.930, .278), (0, 1.997, .392), (0, 2.014, .458), (0, 1.919, .503), (0, 1.908, .616), (0, 1.900, .702), (0, 1.884, .804)]),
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
HARD = {"li": lambda c: .8, "bu": lambda c: 0, "st": keyed(("F0", .2), ("B1", .2), ("LF", .75), ("R0", .75)), "ar": keyed(("F0", .1), ("B1", .1), ("LF", 1), ("R0", 1)),
        "md": lambda c: 0, "hi": keyed(("F0", 0), ("TM", 0), ("TI", .5), ("R0", .6))}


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
    tan[-1] = (tan[-1] * 1.0 + Vector((-abs(tan[-1].x), tan[-1].y, tan[-1].z * .25)) * .8).normalized()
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
    even(0, NC - 1, RI["ar"], last, .012, (0, 1, 2), hold=(0, NC - 1))      # the whole upper body in one: no ripple from key point to key point
    even(0, CI["A0"], 0, RI["ar"], .03, (0, 1))
    even(CI["B1"], NC - 1, RI["li"], RI["st"], .03, (0, 1))
    even(CI["A1"], CI["B0"], 0, RI["ar"], .03, (0,))
    for r in range(NR):                                                     # the middle stays the middle
        for c in (0, NC - 1):
            G[r][c].x = 0.0
    for r in range(NR):                                                     # a slight roll of the wing out to the arch's edge
        for c in range(NC):
            p = G[r][c]
            if p is None or r > RI["hi"]:
                continue
            for ax in (AXF, AXR):
                d = math.hypot(p.y - ax, p.z - ZC) - RA
                if p.z > ZC - .06 and d < .075:
                    p.x += .0075 * (1 - sm(d / .075)) * sm((p.z - ZC + .06) / .12)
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


# ---- the top's three patches ----------------------------------------------------------------------------------------------
HOOD_Z = Spline(*zip(*[(-1.712, .612), (-1.60, .6530), (-1.50, .6860), (-1.40, .7140), (-1.30, .7380), (-1.20, .7580), (-1.10, .7740), (-1.00, .7865), (-.90, .7960), (-.80, .8030), (-.712, .8080), (-.655, .8100)]))
LID = CI["F3"]                                                   # the bonnet column the pop-up lamps' inner edge runs on
JS = list(range(NX, CI["WB"] + 1))
JD = list(range(CI["B1"], CI["RC"] + 1))
SCR = 8                                                          # rows of glass; then three to the header's rear edge


def crown(zc, ze, t, p):
    return zc + (ze - zc) * t ** p


def bulge(x, y):
    """The low oval dome in the bonnet's middle."""
    r = math.hypot(x / .200, (y + .760) / .600)
    return .0125 * (1 - sm(r)) * 1.0 if r < 1 else 0.0


def hood(G):
    """HOOD[j][i]: j over JS, i from the middle out: bonnet, then the cowl."""
    last = NR - 1
    c_hr, c_wb = CI["HR"], CI["WB"]
    f = [G[last][i] for i in range(NX + 1)]
    x1 = f[NX].x
    T = []
    for c in JS:
        E = G[last][c]
        row = []
        for i in range(NX + 1):
            t0 = f[i].x / x1
            if c <= c_hr:
                k = (E.y - f[NX].y) / (G[last][c_hr].y - f[NX].y)
                t = lerp(t0, i / NX, sm((k - .25) / .75))
                y = E.y + (f[i].y - f[NX].y) * (1 - k) - .238 * (1 - t ** 2.5) * k ** 2.6
                x = E.x * t
                z = crown(HOOD_Z(lerp(f[0].y, -.712, (y - f[i].y) / (-.712 + .238 * t ** 2.5 - f[i].y))), E.z, t, 2.3)
                z += (f[i].z - crown(HOOD_Z(f[0].y), f[NX].z, t, 2.3)) * (1 - k) ** 3 + bulge(x, y)
            else:
                k = (c - c_hr) / (c_wb - c_hr)
                t = i / NX
                y = lerp(-.712 + .238 * t ** 2.5, FOOT(t)[0], k)
                x = E.x * t
                z = lerp(crown(HOOD_Z(-.712), G[last][c_hr].z, t, 2.3) + bulge(x, y), FOOT(t)[1], k)
            row.append(Vector((x, y, z)))
        if c == NX:
            row = [p.copy() for p in f]
        row[NX] = E.copy()
        T.append(row)
    n = c_hr - NX + 1
    net = [T[j] for j in range(n)] + [[T[j][i] for j in range(n)] for i in range(NX + 1)]
    fix = T[0] + T[n - 1] + [T[j][NX] for j in range(n)]
    FAIRED.append(fair(net, fix, keep=.05, axes=(2,)))
    return T


FOOT = lambda t: (-.655 + .250 * t ** 2.5, .822 - .035 * t ** 2.3)          # the screen's foot (y, z) at share t of the half width
# the screen's upper end: front edge of the header, its two crest lines, its rear edge: (y middle, y side, z middle, z side, x side)
HEAD = [(-.092, -.052, 1.124, 1.056, .588), (-.062, -.024, 1.146, 1.076, .584), (-.012, .024, 1.153, 1.082, .580), (.018, .054, 1.140, 1.068, .578)]


def screen(H):
    """SCREEN[k][i]: from the foot (the cowl's last row) up to the header's rear edge."""
    foot = H[-1]
    out = []
    for k in range(SCR + len(HEAD)):
        row = []
        for i in range(NX + 1):
            t = i / NX
            q = HEAD[max(0, k - SCR)]
            hd = Vector((q[4] * t, lerp(q[0], q[1], t ** 2.4), crown(q[2], q[3], t, 2.6)))
            if k < SCR:
                f = k / SCR
                b = 4 * f * (1 - f)
                hd = foot[i].lerp(hd, f) + Vector((.012 * b * t, -.010 * b, .012 * b))
            row.append(hd)
        out.append(row)
    for _ in range(3):                                            # the frame turns from the pillar into the header in a curve
        e = [r[NX].copy() for r in out]
        for k in range(SCR - 2, SCR + 2):
            d = ((e[k - 1] + e[k + 1]) * .5 - e[k]) * .45
            for i in range(NX + 1):
                out[k][i] += d * (i / NX) ** 6
    return out


REAR = lambda t: (1.252 - .087 * t ** 3.6, .853 - .015 * t ** 2.0)           # the folded top's rear edge
DECK_Z = Spline(*zip(*[(1.250, .8530), (1.375, .8500), (1.60, .8350), (1.78, .8170), (1.884, .8040)]))


def deck(G):
    """DECK[j][i]: j over JD: the folded top's edge, the strip behind it, the boot lid."""
    last = NR - 1
    c1, cl, cr = CI["B1"], CI["LF"], CI["RC"]
    tail_ = [G[last][CI["R0"] - i] for i in range(NX + 1)]
    T = []
    for c in JD:
        E = G[last][c]
        k = (c - c1) / (cl - c1) if c <= cl else (E.y - G[last][cl].y) / (tail_[NX].y - G[last][cl].y)
        row = []
        for i in range(NX + 1):
            t = i / NX
            if c <= cl:
                ya, yb = REAR(t)[0], 1.375 - .075 * t ** 2.2
                y = lerp(ya, yb, k)
            else:
                ta = tail_[i].x / tail_[NX].x
                y = lerp(1.375 - .075 * t ** 2.2, tail_[i].y, k)
                t = lerp(t, ta, k)
            z = crown(DECK_Z(lerp(1.250, 1.884, min(1, max(0, (y - 1.250 + .08 * t ** 2.2) / .634)))), E.z, t, 2.3)
            if c > cl:
                z += (tail_[i].z - crown(tail_[0].z, tail_[NX].z, t, 2.3)) * k ** 3
            row.append(Vector((E.x * t, y, z)))
        if c == cr:
            row = [p.copy() for p in tail_]
        row[NX] = E.copy()
        T.append(row)
    net = T + [[T[j][i] for j in range(len(T))] for i in range(NX + 1)]
    fix = T[0] + T[-1] + [r[NX] for r in T]
    FAIRED.append(fair(net, fix, keep=.05, axes=(2,)))
    return T


def soften(skin):
    """Where three patches meet (the bonnet's and the boot lid's corners) their rows turn sharply: there the skin's points are drawn even
    between their neighbours, all patches together. Call it with every patch in and every crease named; moves millimetres."""
    near = {}
    for vs, *_ in skin.F:
        for a, b in zip(vs, vs[1:] + vs[:1]):
            near.setdefault(a, {}).setdefault(b, 0)
            near.setdefault(b, {}).setdefault(a, 0)
            near[a][b] += 1
            near[b][a] += 1
    V, far = skin.V, 0.0
    for (row, col), R in ((("be", "BE"), .16), (("be", "B1"), .15), (("be", "RC"), .10)):
        C = LINES[ROWK.index(row)][CI[col]]
        for sx in (1, -1):
            c = Vector((sx * C.x, C.y, C.z))
            pull = {i: 1 - sm((V[i] - c).length / R) for i in near if (V[i] - c).length < R}
            old = {i: V[i].copy() for i in pull}
            for _ in range(14):
                new = {}
                for i in pull:
                    rim = [j for j, n in near[i].items() if n == 1]           # an open edge only follows itself
                    js = rim or list(near[i])
                    new[i] = sum((V[j] for j in js), Vector()) / len(js)
                for i, q in new.items():
                    V[i] = V[i].lerp(q, .55 * pull[i])
            far = max([far] + [(V[i] - old[i]).length for i in pull])
    print("CORNERS evened, at most %.1f mm" % (far * 1000))
