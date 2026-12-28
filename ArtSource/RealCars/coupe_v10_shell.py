"""
The outer skin of the long-bonnet ten-cylinder coupe of the nineties (coupe-v10), read off a four-view drawing (scaled by its wheelbase,
2443, and checked against studio photographs): 4488 x 1923 x 1194 mm. As in coupe_fd_shell.py the ring is a net of given points, here twelve
heights for every key column. Blender axes: Z up, nose -Y, the car's left +X.

  ring    lo foot, li lower edge, l2 chin's tip / the sill's belly, sl chin's crease / the sill's top edge, m0 foot of the body, m1, m2, ar the
          clamshell's seam / the arches' corners / the tail panel's foot, wd, st, hi shoulder (tail: the neck under the lip), be the top's border
  top     bonnet, cowl, windscreen, double-bubble roof, hatch and the lip it runs out in: columns from the middle out
  side    between belt and roof: the door's window and the quarter; it closes to a point (BX) where the hatch's gap comes down to the belt
Part lines that are columns: HR the bonnet's rear edge (it takes the wings with it) down the scoop's S, DF and DR the door, RC the rear
wing's edge, which runs up from the bumper and round into the tail's lip.
"""
import math
from mathutils import Vector
from cargrid import Mono, Spline, fair, lerp, sm

AXF, AXR = -1.3335, 1.1095
WR = 0.330                      # tyre radius
ZC, RAF, RAR = 0.325, 0.370, 0.385                               # wheel arches: centre height, radii
RA = RAF
WIDE = 1.025                    # the drawing's body is that much too narrow against the factory's width

ROWK = ["lo", "li", "l2", "sl", "m0", "m1", "m2", "ar", "wd", "st", "hi", "be"]
FR = [[0], [0], [0, .5], [0], [0, .5], [0, .5], [0, .5], [0, .5], [0, .5], [0, .5], [0, .33, .66]]
RI, _i = {}, 0
for n_, f_ in zip(ROWK, FR + [[0]]):
    RI[n_] = _i
    _i += len(f_)
NR = _i

_c = lambda ax, ra, z, s: ax + s * math.sqrt(ra * ra - (z - ZC) ** 2)
Y0, Y1, Y2, Y3 = _c(AXF, RAF, .648, -1), _c(AXF, RAF, .50, 1), _c(AXR, RAR, .50, -1), _c(AXR, RAR, .53, 1)
F_, G_, H_, K_ = AXF - RAF, AXF + RAF, AXR - RAR, AXR + RAR
TF, TR = ZC + RAF, ZC + RAR
O_ = (0, 0, 0)


def _x(x, *yz):
    return [(x, y, z) for y, z in yz]


# name, segments to the next, twelve points (x, y, z)
COLS = [
    ("F0", 3, _x(0, (-2.160, .172), (-2.228, .170), (-2.2445, .205), (-2.178, 0.272), (-2.170, .345), (-2.200, .485), (-2.155, .556), (-2.020, .612), (-1.920, .664), (-1.855, .691), (-1.785, .717), (-1.660, .757))),
    ("F1", 3, _x(.230, (-2.152, .171), (-2.220, .169), (-2.236, .204), (-2.168, 0.272), (-2.160, .345), (-2.190, .485), (-2.145, .556), (-2.010, .612), (-1.912, .664), (-1.848, .691), (-1.780, .717), (-1.655, .757))),
    ("F2", 2, [(.420, -2.120, .167), (.440, -2.180, .165), (.445, -2.197, .201), (0.440, -2.129, 0.276), (.438, -2.122, .345), (.440, -2.148, .485), (.436, -2.104, .556), (.430, -1.977, .608), (.425, -1.890, .658), (.418, -1.832, .686), (.408, -1.768, .713), (.392, -1.648, .755)]),
    ("F3", 2, [(.590, -2.045, .158), (.612, -2.108, .156), (.620, -2.128, .197), (0.614, -2.065, 0.285), (.612, -2.058, .345), (.614, -2.072, .485), (.611, -2.028, .554), (.605, -1.932, .602), (.592, -1.855, .650), (.578, -1.800, .682), (.560, -1.742, .711), (.530, -1.632, .754)]),
    ("F4", 2, [(.705, -1.950, .146), (.732, -2.012, .144), (.742, -2.035, .193), (.738, -1.975, .302), (.736, -1.968, .352), (.738, -1.974, .485), (.734, -1.930, .553), (.724, -1.850, .601), (.708, -1.782, .651), (.690, -1.733, .684), (.665, -1.684, .713), (.615, -1.604, .754)]),
    ("F5", 2, [(.785, -1.820, .134), (.815, -1.872, .132), (.828, -1.890, .190), (.828, -1.842, .316), (.827, -1.838, .365), (.830, -1.840, .485), (.826, -1.808, .565), (.812, -1.752, .616), (.795, -1.695, .664), (.772, -1.655, .690), (.738, -1.622, .719), (.672, -1.577, .756)]),
    ("BE", 2, [(.815, -1.755, .127), (.848, -1.780, .125), (.862, -1.790, .189), (.864, -1.768, .332), (.864, -1.766, .378), (.867, -1.766, .485), (.864, -1.745, .585), (.853, -1.690, .634), (.838, -1.630, .678), (.815, -1.600, .710), (.778, -1.574, .732), (.704, -1.545, .762)]),
    ("A0", 5, [(.828, F_, .124), (.862, F_, .122), (.877, F_, .188), (.880, F_, .346), (.880, F_, .392), (.886, F_, .485), (.884, F_, .590), (.880, Y0, .648), (.868, -1.545, .694), (.845, -1.520, .728), (.803, -1.500, .757), (.713, -1.470, .781)]),
    ("AX", 5, [O_, O_, O_, O_, O_, O_, O_, (.901, AXF, TF), (.892, -1.3335, .731), (.868, -1.334, .762), (.822, -1.334, .787), (.716, -1.334, .806)]),
    ("A1", 2, [(.800, G_, .150), (.890, G_, .152), (.912, G_, .215), (.908, G_, .292), (.890, G_, .310), (.893, G_, .375), (.897, G_, .440), (.901, Y1, .50), (.901, -.985, .635), (.886, -.980, .722), (.838, -.975, .784), (.716, -.970, .824)]),
    ("V1", 2, [(.800, -.750, .150), (.892, -.750, .152), (.916, -.750, .215), (.911, -.750, .292), (.880, -.750, .310), (.886, -.765, .375), (.890, -.770, .440), (.893, -.765, .505), (.894, -.735, .625), (.881, -.700, .720), (.836, -.650, .785), (.716, -.610, .830)]),
    ("HR", 1, [(.800, -.470, .150), (.894, -.470, .152), (.920, -.470, .215), (.914, -.470, .292), (.862, -.478, .310), (.872, -.518, .380), (.879, -.534, .447), (.882, -.520, .515), (.880, -.440, .612), (.864, -.315, .700), (.820, -.185, .766), (.716, -.135, .822)]),
    ("WB", 1, [(.800, -.420, .150), (.894, -.420, .152), (.921, -.420, .215), (.915, -.420, .292), (.854, -.415, .310), (.858, -.450, .380), (.862, -.463, .447), (.864, -.452, .515), (.864, -.390, .612), (.856, -.285, .700), (.816, -.168, .766), (.717, -.100, .823)]),
    ("DF", 3, [(.800, -.365, .150), (.894, -.365, .152), (.922, -.365, .215), (.916, -.365, .292), (.848, -.358, .310), (.846, -.382, .380), (.847, -.392, .447), (.849, -.384, .515), (.853, -.338, .612), (.850, -.250, .700), (.812, -.150, .766), (.717, -.082, .814)]),
    ("WT", 3, [(.800, -.100, .150), (.896, -.100, .152), (.927, -.100, .215), (.921, -.100, .292), (.866, -.100, .311), (.868, -.100, .380), (.871, -.095, .447), (.874, -.085, .515), (.880, -.055, .618), (.872, -.005, .706), (.822, .045, .757), (.716, .100, .807)]),
    ("RM", 4, [(.800, .200, .150), (.898, .200, .152), (.931, .200, .215), (.925, .200, .292), (.884, .205, .311), (.886, .215, .380), (.889, .230, .447), (.893, .245, .515), (.899, .275, .625), (.888, .315, .718), (.832, .355, .772), (.714, .400, .819)]),
    ("DR", 2, [(.800, .470, .150), (.900, .470, .152), (.933, .470, .215), (.927, .470, .292), (.899, .474, .311), (.902, .524, .380), (.906, .572, .447), (.910, .620, .515), (.914, .698, .630), (.902, .762, .730), (.840, .815, .797), (.711, .856, .841)]),
    ("B0", 5, [(.800, H_, .150), (.898, H_, .152), (.931, H_, .215), (.926, H_, .292), (.904, H_, .311), (.910, H_, .375), (.915, H_, .440), (.920, Y2, .50), (.925, .800, .640), (.911, .845, .742), (.846, .880, .809), (.709, .910, .847)]),
    ("RT", 5, [O_, O_, O_, O_, O_, O_, O_, (.936, AXR, TR), (.931, 1.1100, .746), (.912, 1.122, .787), (.848, 1.140, .832), (.704, 1.155, .860)]),
    ("B1", 3, [(.740, K_, .187), (.830, K_, .205), (.886, K_, .250), (.909, K_, .300), (.919, K_, .360), (.925, K_, .430), (.928, K_, .490), (.928, Y3, .530), (.930, 1.450, .655), (.911, 1.455, .760), (.838, 1.465, .832), (.692, 1.475, .872)]),
    ("SB", 3, [(.700, 1.600, .202), (.798, 1.640, .222), (.862, 1.650, .266), (.889, 1.650, .315), (.903, 1.650, .372), (.911, 1.650, .438), (.911, 1.650, .495), (.908, 1.645, .532), (.912, 1.632, .660), (.893, 1.655, .772), (.814, 1.695, .845), (.668, 1.745, .880)]),
    ("RC", 1, [(.640, 1.700, .222), (.740, 1.780, .248), (.815, 1.822, .290), (.846, 1.837, .335), (.872, 1.848, .387), (.887, 1.853, .444), (.889, 1.853, .502), (.884, 1.843, .534), (.888, 1.797, .665), (.852, 1.862, .785), (.766, 1.962, .868), (.600, 2.062, .9140)]),
    ("E1", 2, [(.620, 1.715, .224), (.715, 1.800, .250), (.790, 1.846, .293), (.824, 1.863, .338), (.854, 1.877, .390), (.870, 1.887, .447), (.868, 1.883, .505), (.858, 1.800, .5365), (.857, 1.770, .660), (.820, 1.822, .770), (.734, 1.918, .846), (.553, 2.079, .9215)]),
    ("T5", 2, [(.560, 1.770, .232), (.650, 1.860, .262), (.720, 1.915, .303), (.752, 1.936, .346), (.785, 1.958, .396), (.806, 1.976, .450), (.802, 1.968, .510), (.772, 1.905, .537), (.765, 1.918, .655), (.740, 1.934, .750), (.664, 1.985, .816), (.472, 2.101, .9285)]),
    ("T4", 3, [(.470, 1.840, .242), (.550, 1.935, .276), (.600, 1.996, .316), (.628, 2.016, .355), (.665, 2.057, .403), (.700, 2.098, .455), (.696, 2.086, .515), (.662, 2.008, .5375), (.657, 2.020, .650), (.637, 2.022, .732), (.575, 2.046, .790), (.390, 2.119, .9315)]),
    ("T3", 2, [(.360, 1.895, .250), (.410, 2.000, .287), (.450, 2.068, .326), (.468, 2.083, .363), (.495, 2.137, .406), (.520, 2.184, .460), (.518, 2.172, .520), (.495, 2.085, .5375), (.490, 2.086, .640), (.476, 2.077, .720), (.433, 2.082, .777), (.293, 2.133, .9325)]),
    ("T2", 2, [(.240, 1.920, .256), (.275, 2.030, .294), (.300, 2.099, .331), (.315, 2.110, .367), (.333, 2.163, .408), (.350, 2.219, .463), (.349, 2.207, .523), (.335, 2.122, .5375), (.330, 2.116, .640), (.320, 2.101, .718), (.291, 2.100, .773), (.196, 2.142, .9330)]),
    ("T1", 2, [(.120, 1.930, .258), (.135, 2.045, .297), (.147, 2.110, .333), (.155, 2.120, .369), (.163, 2.175, .409), (.171, 2.239, .465), (.170, 2.227, .525), (.165, 2.138, .5375), (.163, 2.129, .640), (.158, 2.112, .718), (.144, 2.109, .771), (.098, 2.147, .9335)]),
    ("R0", 0, _x(0, (1.935, .258), (2.050, .298), (2.113, .334), (2.122, .369), (2.178, .409), (2.2445, .465), (2.232, .525), (2.142, .5375), (2.132, .640), (2.115, .718), (2.111, .770), (2.149, .9340))),
]
COLS = [(n, k, [(x * WIDE, y, z) for x, y, z in p]) for n, k, p in COLS]
NAMES = [c[0] for c in COLS]
CI, _i = {}, 0
for n_, k_, _p in COLS:
    CI[n_] = _i
    _i += k_
NC = _i + 1
NX = CI["BE"]
assert NX == CI["R0"] - CI["RC"], (NX, CI["R0"] - CI["RC"])
CI["BX"] = CI["B1"]
PT = {n: [Vector(p) for p in ps] for n, _k, ps in COLS}
ARCH = ((AXF, CI["A0"], CI["AX"], CI["A1"], "ar", RAF), (AXR, CI["B0"], CI["RT"], CI["B1"], "ar", RAR))
AR = ROWK.index("ar")
FAIRED = []


def _runs(r):
    """The key columns a row runs over in one smooth curve; the rear wing's edge is a fold in the rows above the bumper."""
    ks = [i for i in range(len(COLS)) if not (r < AR and NAMES[i] in ("AX", "RT"))]
    cut = ks.index(NAMES.index("RC"))
    if r > AR and r < len(ROWK) - 1:
        return [ks[:cut + 1], ks[cut:cut + 2], ks[cut + 1:]]
    return [ks]


def _lines():
    """Every key row as points over the dense columns: a smooth curve through the key points."""
    out = []
    for r in range(len(ROWK)):
        L = [None] * NC
        for ks in _runs(r):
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
    for ax, c0, _cm, c1, _r, ra in ARCH:                          # the openings' upper edges, on their circles
        z0, z1 = out[AR][c0].z, out[AR][c1].z
        t0, t1 = math.pi - math.asin((z0 - ZC) / ra), math.asin((z1 - ZC) / ra)
        for c in range(c0, c1 + 1):
            t = lerp(t0, t1, (c - c0) / (c1 - c0))
            out[AR][c] = Vector((out[AR][c].x, ax + ra * math.cos(t), ZC + ra * math.sin(t)))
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
HARD = {"li": lambda c: .6, "l2": keyed(("F0", 0), ("A0", .5), ("A1", .1), ("B0", .1), ("B1", 0), ("SB", 0), ("RC", .5), ("R0", .9)), "sl": keyed(("F0", .9), ("A0", .9), ("A1", .75), ("B0", .75), ("B1", 0), ("SB", 0), ("RC", .2), ("R0", .5)),
        "m0": keyed(("F0", .1), ("BE", .2), ("A0", .4), ("A1", 1), ("B0", 1), ("B1", 0), ("R0", .1)), "m1": lambda c: 0, "m2": keyed(("F0", 0), ("SB", 0), ("RC", .1), ("R0", .1)),
        "ar": keyed(("F0", 0), ("B1", 0), ("SB", .5), ("RC", 1), ("R0", 1)), "wd": lambda c: 0, "st": lambda c: 0, "hi": lambda c: 0}
# how level the last row is reached: where it runs on into the bonnet or the hatch, not under the window
LEVEL = keyed(("F0", 0), ("F5", 0), ("A0", .7), ("AX", .8), ("V1", .7), ("HR", .4), ("DF", .15), ("DR", .15), ("RT", .5), ("B1", .75), ("SB", .8), ("RC", 0), ("R0", 0))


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
    tan[-1] = (tan[-1] + Vector((-abs(tan[-1].x), tan[-1].y, tan[-1].z * .15)) * 1.4 * LEVEL(c)).normalized()
    if c >= CI["RC"]:                                             # the lip sweeps out in a hollow
        tan[-1] = (tan[-1] + Vector((0, .35, 0))).normalized()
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


LAST = NR - 1


def ring():
    """RING[r][c]: points of the ring (None inside the arches)."""
    G = [[None] * NC for _ in range(NR)]
    for c in range(NC):
        r0, col = section(c)
        for r, p in enumerate(col):
            G[r0 + r][c] = p
        for ax, c0, _cm, c1, _r, ra in ARCH:                      # the openings' sides: the circle, below its middle a little open
            if c in (c0, c1):
                lean = .12 if c == CI["A1"] else .30 if c in (CI["B0"], CI["B1"]) else .05
                for r in range(RI["ar"]):
                    p = G[r][c]
                    p.y = ax + (ra + lean * (ZC - p.z) if p.z <= ZC else math.sqrt(ra * ra - (p.z - ZC) ** 2)) * (1 if c == c1 else -1)

    def even(c0, c1, r0, r1, keep, axes, hold=()):
        rs, cs = range(r0, r1 + 1), range(c0, c1 + 1)
        net = [[G[r][c] for c in cs] for r in rs] + [[G[r][c] for r in rs] for c in cs]
        fix = [G[r][c] for r in rs for c in cs if r in (r0, r1) or c in hold or c in (c0, c1) and c not in (0, NC - 1)]
        FAIRED.append(fair(net, fix, keep=keep, axes=axes))
    even(0, CI["A0"], RI["m0"], RI["ar"], .05, (0, 1), hold=(0,))
    even(0, CI["A0"], RI["li"], RI["sl"], .05, (0, 1), hold=(0,))
    even(CI["A1"], CI["HR"], RI["m0"], LAST, .02, (0,))
    even(CI["DF"], CI["B0"], RI["m0"], LAST, .02, (0,))
    even(CI["B0"], CI["RC"], RI["ar"], LAST, .02, (0,))
    even(CI["B1"], NC - 1, RI["li"], RI["ar"], .05, (0, 1), hold=(NC - 1,))
    even(CI["E1"], NC - 1, RI["ar"], LAST, .05, (0, 1), hold=(NC - 1,))
    for c in range(CI["HR"], CI["B0"]):                           # the pipe's long bulge in the sill, a hollow over it
        for r, d in ((RI["li"], .008), (RI["l2"], .013), (RI["l2"] + 1, .002), (RI["sl"], -.007)):
            y = G[r][c].y
            G[r][c].x += d * sm((y + .44) / .10) * (1 - sm((y - .55) / .10))
    for r in range(NR):                                           # the middle stays the middle
        for c in (0, NC - 1):
            G[r][c].x = 0.0
    return G


def flare(G):
    """The wings roll out a little to the arches' edges."""
    for r in range(NR):
        for c in range(NC):
            p = G[r][c]
            if p is None or r > RI["hi"]:
                continue
            for ax, _a, _b, _c, _r, ra in ARCH:
                d = math.hypot(p.y - ax, p.z - ZC) - ra
                if p.z > ZC - .06 and d < .055:
                    p.x += .0060 * (1 - sm(d / .055)) * sm((p.z - ZC + .06) / .12)


_s = [0.0]
for _cc in range(1, NC):
    _d = [(LINES[k][_cc] - LINES[k][_cc - 1]).length for k in (AR, ROWK.index("hi"))]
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
HOOD_Z = Spline(*zip(*[(-1.660, .757), (-1.60, .776), (-1.50, .801), (-1.40, .820), (-1.30, .833), (-1.20, .841), (-1.10, .8455), (-1.00, .848), (-.90, .8485), (-.80, .847), (-.70, .843), (-.60, .837), (-.55, .833)]))
ROOF_Z = Spline(*zip(*[(.080, 1.1180), (.20, 1.1680), (.30, 1.1910), (.45, 1.2070), (.60, 1.2090), (.75, 1.1985), (.90, 1.1790), (1.000, 1.1620)]))
# the roof's edge (x, z), then the hatch's side gap down to the belt
ROOF_E = Spline(*zip(*[(.170, (.556, 1.0640)), (.300, (.544, 1.1080)), (.45, (.541, 1.1235)), (.60, (.544, 1.1215)), (.75, (.551, 1.1060)), (.88, (.564, 1.0770)), (1.000, (.588, 1.0260))]))
HATCH_E = Mono([(1.0, .588), (1.10, .614), (1.20, .640), (1.30, .665), (1.40, .691), (1.475, .7093)]), Mono([(1.0, 1.026), (1.10, .976), (1.20, .937), (1.30, .906), (1.40, .884), (1.475, .872)])
HATCH_Z = Spline(*zip(*[(1.000, 1.1620), (1.10, 1.1390), (1.30, 1.0890), (1.50, 1.0320), (1.70, .9660), (1.80, .9290), (1.90, .8980), (1.98, .8890), (2.06, .9040), (2.149, .9340)]))
TOPY = {"WT": .170, "RM": .420, "DR": .880, "B0": 1.000, "RT": 1.200, "B1": 1.475}          # the top's edge over the belt's columns
JS = list(range(NX, CI["RC"] + 1))


def crown(zc, ze, t, p):
    return zc + (ze - zc) * t ** p


def top_edge_y(c):
    n, f = key_of(c)
    return TOPY[n] if f == 0 else lerp(TOPY[n], TOPY[NAMES[NAMES.index(n) + 1]], f)


HOOD_END = lambda t: -.550 + .415 * t ** 2.7                      # the bonnet's rear edge, the screen's foot, its head
FOOT = lambda t: (-.482 + .382 * t ** 2.7, .8340 - .009 * t ** 2)
HEAD = lambda t: .080 + .090 * t ** 2.4


def bubble(x, y):
    """The valley between the roof's two domes, fading into screen and hatch."""
    return -.0190 * math.exp(-(x / .180) ** 2) * sm((y + .02) / .26) * (1 - sm((y - .95) / .55))


def top(G):
    """TOP[j][i]: j over JS (the ring's side columns), i from the middle out."""
    last = LAST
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
                t = lerp(f[i].x / f[NX].x, u, sm((k - .10) / .65))
                x = E.x * t
                y = E.y + (f[i].y - f[NX].y) * (1 - sm(k / .45)) + (HOOD_END(t) - HOOD_END(1)) * k ** 1.9
                kc = (y - f[i].y) / (HOOD_END(t) - f[i].y)
                z = crown(HOOD_Z(lerp(-1.660, -.550, kc)), E.z, t, 2.6)
                z += (f[i].z - crown(.757, f[NX].z, t, 2.6)) * (1 - k) ** 4
                p = Vector((x, y, z))
            elif c <= c_wt:                                                                 # cowl, windscreen
                e0, e1 = G[last][c_wb].y, G[last][c_wt].y
                k = (E.y - e0) / (e1 - e0)
                (y0, z0), (y1, z1) = FOOT(u), (HEAD(u), crown(ROOF_Z(.080), ROOF_E(.170)[1], u, 2.8) + bubble(ROOF_E(.170)[0] * u, .13))
                q = 4 * k * (1 - k)
                p = Vector(((lerp(G[last][c_wb].x, ROOF_E(.170)[0], k) + .010 * q) * u, lerp(y0, y1, k) - .006 * q, lerp(z0, z1, k) + .014 * q))
            elif c <= c_b0:                                                                 # roof
                ye = top_edge_y(c)
                k = (ye - TOPY["WT"]) / (TOPY["B0"] - TOPY["WT"])
                xe, ze = ROOF_E(ye)
                y = lerp(HEAD(u), 1.000, k)
                p = Vector((xe * u, y, crown(ROOF_Z(lerp(.080, 1.000, k)), ze, u, 3.4) + bubble(xe * u, max(y, .13))))
            else:                                                                           # the hatch
                X = E
                if c < c_bx:
                    ye = top_edge_y(c)
                    X = Vector((HATCH_E[0](ye), ye, HATCH_E[1](ye)))
                k = (X.y - 1.000) / (b[NX].y - 1.000)
                t = lerp(u, b[i].x / b[NX].x, sm((k - .45) / .55))
                y = X.y + (b[i].y - b[NX].y) * k ** 2
                yc = X.y + (b[0].y - b[NX].y) * k ** 2
                z = crown(HATCH_Z(yc), X.z, t, lerp(3.4, 2.8, sm(k / .4))) + bubble(X.x * t, y)
                z += (b[i].z - crown(b[0].z, b[NX].z, t, 2.8)) * k ** 4
                p = Vector((X.x * t, y, z))
            row.append(p)
        if c <= c_wb or c >= c_bx:
            row[NX] = E
        if c == NX:
            row = list(f)
        if c == c_rc:
            row = list(b)
        T.append(row)
    for mid, w, n in ((c_wt, 2, 2),):                                                       # the screen's edge turns into the roof's in a curve
        for _ in range(n):
            e = {c: T[c - NX][NX].copy() for c in range(mid - w - 1, mid + w + 2)}
            for c in range(mid - w, mid + w + 1):
                d = ((e[c - 1] + e[c + 1]) * .5 - e[c]) * (.45 * (1 - abs(c - mid) / (w + 1)))
                for i in range(NX + 1):
                    T[c - NX][i] = T[c - NX][i] + d * (i / NX) ** 8

    # the bonnet, the wings and the nose above the seam are one skin: evened out together across the ring's last row
    ar = RI["ar"]
    along = [[G[r][i] for r in range(ar, last)] + [T[c - NX][i] for c in range(NX, c_hr + 1)] for i in range(NX + 1)]
    cross = [T[c - NX] + [G[r][c] for r in range(last - 1, ar - 1, -1)] for c in range(NX, c_hr + 1)]
    rows = [[G[r][c] for c in range(0, c_hr + 1)] for r in range(ar, last)] + [[T[c - NX][i] for c in range(NX, c_hr + 1)] for i in range(NX + 1)]
    fix = [G[ar][c] for c in range(0, c_hr + 1)] + T[c_hr - NX] + [G[r][c_hr] for r in range(ar, last + 1)]
    FAIRED.append(fair(along + cross + rows, fix, keep=.004, axes=(0, 2)))
    # the hatch and the rear wings the same way
    cs = range(c_bx, c_rc + 1)
    cross = [T[c - NX] + [G[r][c] for r in range(last - 1, ar - 1, -1)] for c in cs]
    rows = [[G[r][c] for c in cs] for r in range(ar, last)] + [[T[c - NX][i] for c in range(c_b0, c_rc + 1)] for i in range(NX + 1)]
    fix = [G[ar][c] for c in cs] + T[c_b0 - NX] + T[c_rc - NX] + [G[r][c] for r in range(ar, last + 1) for c in (c_bx, c_rc)] + [T[c - NX][NX] for c in range(c_b0, c_bx + 1)]
    FAIRED.append(fair(cross + rows + [T[c - NX] for c in range(c_b0, c_bx)], fix, keep=.010, axes=(0, 2)))
    for c in JS:
        T[c - NX][0].x = 0.0
    for r in range(NR):
        G[r][0].x = G[r][NC - 1].x = 0.0
    return T


SK = 7                                                                                     # rows of the side windows' patch


def side(G, T):
    """SIDE[k][c - c_wb]: from the belt (k 0) to the top's edge (k SK - 1), from the windscreen's foot to where the hatch's gap meets the belt."""
    c0, c1 = CI["WB"], CI["BX"]
    S = [[None] * (c1 - c0 + 1) for _ in range(SK)]
    for c in range(c0, c1 + 1):
        A, B = G[LAST][c], T[c - NX][NX]
        h = (B - A).length
        lo, hi = min(.014, .12 * h), h - min(.030, .30 * h)
        ts = [0.0] + [lerp(lo, hi, j / (SK - 3)) / h if h > 1e-6 else 0.0 for j in range(SK - 2)] + [1.0]
        for k, t in enumerate(ts):
            q = 4 * t * (1 - t) * min(.022, .07 * h)
            S[k][c - c0] = A.lerp(B, t) + Vector((q * .85, 0, q * .5))
    return S


def build():
    G = ring()
    T = top(G)
    flare(G)
    return G, T, side(G, T)
