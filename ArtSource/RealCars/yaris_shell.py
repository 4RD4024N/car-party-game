"""
The outer skin of the small five-door hatchback of 2008 (yaris) as one structured grid of quads, measured off two four-view drawings laid
over each other and photographs (overall 3750 x 1695 x 1530 mm, wheelbase 2460, track 1470 / 1460). Blender axes: Z up, nose -Y, the
car's left +X.

Three patches share their border points (as s13_shell.py):
  ring    round the car from the nose's middle to the tail's: rows from the sill up over the wings to the bonnet's edge / the belt /
          the foot of the rear window
  top     bonnet, cowl, windscreen, roof, rear window: columns from the middle out
  side    the side windows and the rear pillar between the belt and the roof's edge; it closes to a point at the rear window's foot
The nose: one face from the lower lip to the bonnet's front edge, which lies far back between the lamps; column F1 is the prow's crease (it
goes on over the bonnet), column NX the lamp's inner edge. The lamp lies between the row "bt" and the bonnet's edge, the leaning column LE ends it.
The tail: the lamps are the body's, between the columns B1 and RC; RC is the hatch's side gap. The hatch stands on a ledge, the row "bt".
"""
import math
from mathutils import Vector
from cargrid import Mono, Outline, Spline, fair, lerp, sm

AXF, AXR = -1.145, 1.315
WR = 0.3015                     # tyre radius (185/60 R15)
ZC, RA = 0.306, 0.350           # wheel arch: centre height, radius

# ---- plan outline at the widest line ----------------------------------------------------------------------------------
_O = [(0, -1.8750), (.13, -1.8735), (.25, -1.8650), (.38, -1.8450), (.47, -1.8210), (.575, -1.7760), (.655, -1.7230), (.710, -1.6740), (.755, -1.6220), (.788, -1.5680),
      (.816, -1.495), (.833, -1.410), (.843, -1.300), (.8475, -1.145), (.8475, -.95), (.8465, -.70), (.8455, -.30), (.8455, .10), (.8460, .50), (.8470, .90),
      (.8475, 1.20), (.8475, 1.38), (.8440, 1.50), (.8330, 1.61), (.812, 1.700), (.778, 1.765), (.725, 1.808), (.650, 1.836), (.55, 1.8530), (.42, 1.8640), (.28, 1.8710), (.14, 1.8745), (0, 1.8750)]
_plan = Outline(_O, nose=.86, tail=.88, side=(.75, .75))
SMAX, outline, s_y, s_nose, s_tail = _plan.max, _plan.at, _plan.s_y, _plan.s_nose, _plan.s_tail


def curve(*pts):
    """A side column: (z, y) ..."""
    m = Mono(sorted(pts))
    return lambda z: s_y(m(z))


def nose_x(*pts):
    """A nose column: (z, x) ..."""
    m = Mono(sorted(pts))
    return lambda z: s_nose(m(z))


def tail_x(*pts):
    m = Mono(sorted(pts))
    return lambda z: s_tail(m(z))


def dr(d):
    """The front door's rear edge, d behind it."""
    return curve(*[(z, y + d) for z, y in ((.18, .312), (.30, .306), (.36, .298), (.45, .286), (.60, .280), (.80, .272), (.90, .275))])


def de(d):
    """The rear door's rear edge, d behind it: down before the wheel and round into the sill."""
    return curve(*[(z, y + d) for z, y in ((.18, .760), (.292, .808), (.320, .845), (.360, .874), (.42, .905), (.50, .944), (.60, 1.000), (.70, 1.058), (.80, 1.120), (.90, 1.180), (.97, 1.216))])


_bumper_edge = Mono([(.628, 1.4590), (.70, 1.506), (.79, 1.566), (.84, 1.573), (.95, 1.568), (1.0, 1.550), (1.05, 1.510)])          # the rear bumper's end, then the tail lamp's front edge

# ---- columns: name, s on the lower rows (a number or f(z)), where it meets the last row, segments to the next
#      "n": on the bonnet's front edge, a number: on the edge lines _ex / _ez at that y, "t": on the rear window's foot
COLS = [
    ("F0", 0.0, "n", 6),
    ("F1", nose_x((.18, .355), (.295, .362), (.425, .376), (.60, .395), (.72, .412), (.85, .432)), "n", 4),                     # the prow's crease
    ("NX", nose_x((.18, .455), (.425, .482), (.60, .500), (.657, .506), (.81, .522)), "n", 2),                                   # the head lamp's inner end
    ("FI", nose_x((.18, .530), (.295, .548), (.425, .548), (.60, .568), (.67, .590), (.80, .600)), -1.500, 3),                    # the fog lamp's inner end
    ("F3", nose_x((.18, .622), (.36, .640), (.60, .660), (.70, .678), (.80, .690)), -1.420, 3),
    ("F4", nose_x((.18, .722), (.36, .738), (.60, .738), (.72, .744), (.80, .750)), -1.340, 3),                                  # ... its outer end
    ("LE", curve((.18, -1.565), (.60, -1.520), (.745, -1.470), (.80, -1.400), (.86, -1.310), (.90, -1.240)), -1.262, 3),            # the head lamp's outer end
    ("A0", None, -1.205, 4),
    ("AX", None, -1.150, 4),
    ("A1", None, -1.110, 2),
    ("HR", curve((.18, -.768), (.32, -.772), (.62, -.905), (.80, -.930)), -1.075, 1),                                            # bonnet's rear corner
    ("WB", curve((.18, -.738), (.32, -.748), (.62, -.830), (.80, -.845)), -.985, 2),                                             # windscreen's foot
    ("DF", curve((.18, -.655), (.292, -.684), (.33, -.703), (.40, -.722), (.50, -.738), (.60, -.750), (.73, -.762), (.82, -.756)), -.742, 2),
    ("GS", curve((.18, -.560), (.62, -.590), (.80, -.585)), -.575, 5),                                                           # door glass begins
    ("WT", s_y(-.200), -.200, 4),                                                                                            # windscreen's upper corner
    ("BF", dr(-.075), .212, 1),
    ("DR", dr(0.0), .287, 1),
    ("BG", dr(.090), .372, 4),
    ("QM", curve((.18, .600), (.30, .620), (.62, .780), (.90, .890)), .900, 3),
    ("GE", de(-.050), 1.180, 1),                                                                                             # rear door's glass ends
    ("DE", de(0.0), 1.235, 2),
    ("B0", None, 1.330, 4),
    ("BX", None, 1.400, 4),
    ("B1", None, 1.475, 5),                                                                                                  # rear bumper's end, tail lamp's front edge, the roof's rear corner
    ("RC", tail_x((.18, .420), (.575, .425), (.612, .438), (.640, .458), (.680, .474), (.765, .505), (.87, .550), (1.0, .602), (1.06, .630)), "t", 3),      # the hatch's side gap, the tail lamp's inner edge
    ("R2", tail_x((.18, .330), (.60, .335), (.765, .375), (1.06, .400)), "t", 3),
    ("R1", s_tail(.200), "t", 4),
    ("R0", SMAX, "t", 0),
]
NAMES = [c[0] for c in COLS]
CI, _i = {}, 0
for n_, _a, _b, k_ in COLS:
    CI[n_] = _i
    _i += k_
NC = _i + 1
NX = CI["NX"]
assert NX == CI["R0"] - CI["RC"], (NX, CI["R0"] - CI["RC"])

# ---- rows: heights and insets from the outline, per key column --------------------------------------------------------
#   lo li: the lip / skirt; ml mt: the lower mouth, the fog lamps, the doors' lower crease; bb: the bumper's fullest line, over it the face leans back;
#   bt: the head lamp's lower edge, the arches' crown, at the back the hatch's lower edge; sh: the tail lamp's lower edge; lt: the shoulder line
KEYS = ["F0",  "F1",  "NX",  "FI",  "F3",  "F4",  "LE",  "A0",  "AX",  "A1",  "DF",  "DR",  "DE",  "B0",  "BX",  "B1",  "RC",  "R2",  "R0"]
ROWZ = {
    "lo": [.188, .188, .188, .188, .190, .192, .194, .198, .202, .204, .205, .207, .210, .212, .225, .245, .285, .296, .300],
    "li": [.246, .246, .247, .248, .249, .250, .250, .250, .250, .250, .250, .252, .256, .262, .290, .318, .344, .350, .350],
    "ml": [.296, .296, .297, .298, .299, .300, .300, .298, .295, .293, .292, .294, .298, .312, .345, .370, .385, .388, .388],
    "mt": [.426, .426, .427, .427, .427, .427, .426, .410, .385, .376, .374, .404, .432, .442, .456, .468, .472, .472, .472],
    "bb": [.548, .552, .578, .585, .588, .588, .584, .550, .535, .530, .530, .535, .545, .550, .560, .570, .574, .576, .576],
    "bt": [.655, .655, .657, .662, .682, .714, .745, .628, .628, .628, .630, .630, .630, .628, .628, .628, .612, .612, .612],
    "sh": [.690, .690, .700, .720, .740, .770, .800, .705, .700, .700, .715, .740, .762, .768, .780, .790, .768, .762, .760],
    "lt": [.750, .750, .760, .780, .800, .830, .862, .800, .805, .815, .835, .892, .945, .955, .963, .968, .968, .966, .965],
}
ROWA = {
    "lo": [.048, .048, .048, .046, .046, .046, .046, .048, .050, .050, .050, .050, .050, .046, .046, .094, .084, .078, .078],
    "li": [.010, .010, .012, .012, .014, .016, .018, .022, .028, .032, .034, .034, .034, .030, .034, .054, .036, .030, .030],
    "ml": [.003, .003, .004, .005, .006, .008, .010, .014, .020, .024, .026, .026, .026, .020, .018, .026, .010, .008, .008],
    "mt": [.000, .000, .001, .002, .003, .003, .004, .006, .010, .013, .015, .015, .015, .010, .008, .008, .003, .002, .002],
    "bb": [.003, .006, .014, .016, .014, .012, .010, .004, .002, .003, .003, .003, .003, .002, .000, .000, .000, .000, .000],
    "bt": [.031, .044, .080, .074, .072, .064, .045, .003, .000, .000, .000, .000, .000, .000, .000, .003, .044, .050, .050],
    "sh": [.050, .060, .090, .086, .084, .074, .052, .006, .001, .000, .000, .000, .000, .000, .006, .027, .060, .060, .058],
    "lt": [.075, .080, .110, .104, .100, .088, .062, .022, .014, .010, .006, .007, .010, .014, .028, .055, .084, .077, .072],
}
ROWK = ["lo", "li", "ml", "mt", "bb", "bt", "sh", "lt"]
SUB = [2, 1, 3, 3, 2, 3, 3]
NUP = 6                                                          # segments from "lt" to the last row
RI, _i = {}, 0
for n_, k_ in zip(ROWK, SUB + [NUP]):
    RI[n_] = _i
    _i += k_
NR = _i + 1
_kc = [CI[k] for k in KEYS]


def _col_s0(c):
    """A representative s of every dense column."""
    k = max(i for i, n in enumerate(NAMES) if CI[n] <= c)

    def v(i):
        n, s, _b, _k = COLS[i]
        if s is None:
            return s_y({"A0": AXF - .17, "AX": AXF, "A1": AXF + .17, "B0": AXR - .17, "BX": AXR, "B1": AXR + .17}[n])
        return s(.5) if callable(s) else s
    if CI[NAMES[k]] == c:
        return v(k)
    return lerp(v(k), v(k + 1), (c - CI[NAMES[k]]) / COLS[k][3])


_colpos = [_col_s0(c) for c in range(NC)]
assert all(b > a for a, b in zip(_colpos, _colpos[1:])), "columns cross"
ZT = {r: Mono([(_colpos[c], z) for c, z in zip(_kc, ROWZ[r])]) for r in ROWK}
AT = {r: Mono([(_colpos[c], a) for c, a in zip(_kc, ROWA[r])]) for r in ROWK}


def keyed(*t):
    """A value along the car from (column name, value) pairs."""
    m = Mono([(_colpos[CI[k]], v) for k, v in t])
    return lambda c: m(_colpos[c])


# how soft a row's corner is: kinks of the section at these rows only where the car has one
HARD = {"li": keyed(("F0", .6), ("R0", .8)), "ml": keyed(("F0", 0), ("R0", 0)), "mt": keyed(("F0", 0), ("A1", 0), ("DF", .35), ("DE", .35), ("B0", 0), ("R0", 0)),
        "bb": keyed(("F0", 0), ("LE", 0), ("A0", 0), ("BX", 0), ("B1", .2), ("RC", .35), ("R0", .45)), "bt": keyed(("F0", 0), ("BX", 0), ("B1", .3), ("RC", 1), ("R0", 1)),
        "sh": keyed(("F0", 0), ("R0", 0)), "lt": keyed(("F0", 0), ("AX", 0), ("A1", .8), ("BX", .8), ("R0", .3))}


def section(c):
    """The ring's lower rows at dense column c: [(z, a)]. Between the key rows a smooth curve, drawn toward the straight way beside a kink."""
    s = _colpos[c]
    zk, ak = [ZT[r](s) for r in ROWK], [AT[r](s) for r in ROWK]
    if CI["LE"] < c < CI["A0"]:                                  # the bumper's upper edge runs straight from the lamp to the arch
        q = (c - CI["LE"]) / (CI["A0"] - CI["LE"])
        zk[ROWK.index("bt")] = lerp(ROWZ["bt"][KEYS.index("LE")], ROWZ["bt"][KEYS.index("A0")], q)
    t = [0.0]
    for j in range(1, len(zk)):
        t.append(t[-1] + math.hypot(zk[j] - zk[j - 1], ak[j] - ak[j - 1]) + 1e-6)
    sz, sa = Mono(list(zip(t, zk))), Mono(list(zip(t, ak)))
    spl = Spline(t, list(zip(zk, ak)))
    out = []
    for j in range(len(ROWK) - 1):
        h0, h1 = (HARD[ROWK[j]](c) if ROWK[j] in HARD else 1), (HARD[ROWK[j + 1]](c) if ROWK[j + 1] in HARD else 1)
        for q in range(SUB[j]):
            f = q / SUB[j]
            tt = lerp(t[j], t[j + 1], f)
            hard = max(h0 * (1 - f), h1 * f)
            z, a = spl(tt)
            z, a = lerp(z, sz(tt), .5), lerp(a, sa(tt), .35)
            out.append((lerp(z, lerp(zk[j], zk[j + 1], f), hard), lerp(a, lerp(ak[j], ak[j + 1], f), hard)))
    out.append((zk[-1], ak[-1]))
    return out


# ---- lines along the car --------------------------------------------------------------------------------------------------
# the side view's outline on the middle line
_HOOD = Spline(*zip(*[(-1.690, .8500), (-1.650, .8690), (-1.600, .8900), (-1.500, .9260), (-1.400, .9570), (-1.300, .9860), (-1.200, 1.0130)]))
_OVER = Spline(*zip(*[(-1.080, 1.0360), (-.990, 1.0890), (-.900, 1.1410), (-.800, 1.1960), (-.700, 1.2490), (-.600, 1.2990), (-.500, 1.3460), (-.400, 1.3890), (-.300, 1.4260), (-.200, 1.4560), (-.100, 1.4800),
                      (.030, 1.5030), (.200, 1.5210), (.350, 1.5295), (.500, 1.5320), (.650, 1.5300), (.800, 1.5230), (1.000, 1.5080), (1.200, 1.4860), (1.305, 1.4720)]))
_REAR = Spline(*zip(*[(1.305, 1.4720), (1.420, 1.4400), (1.500, 1.3790), (1.600, 1.2600), (1.685, 1.1520), (1.765, 1.0450)]))


def SIL(y):
    return _HOOD(y) if y < -1.20 else _OVER(y) if y <= 1.305 else _REAR(y)


# the ring's last row along the sides: the bonnet's edge, the belt
XN, YN = .522, -1.600                                            # the bonnet's front corner
NOSE_Y = lambda x: -1.690 + .090 * (abs(x) / XN) ** 2.0
NOSE_Z = lambda x: .850 - .036 * (abs(x) / XN) ** 2.0
TAIL_Y = lambda x: 1.765 - .118 * (abs(x) / .636) ** 2 - .054 * (abs(x) / .636) ** 8
TAIL_Z = lambda x: 1.045 + .048 * (abs(x) / .636) ** 2.2
_ex = Mono([(YN, XN), (-1.500, .535), (-1.420, .558), (-1.340, .625), (-1.262, .688), (-1.205, .6885), (-1.150, .6860), (-1.110, .6830), (-1.075, .6780), (-.985, .6720), (-.900, .7480), (-.742, .7760),
            (-.575, .7820), (-.20, .7830), (.287, .7800), (.60, .7740), (.90, .7620), (1.180, .7400), (1.235, .7330), (1.330, .7190), (1.400, .7060), (1.475, .6860), (1.593, .6360)])
_ez = Mono([(YN, .814), (-1.500, .852), (-1.420, .8740), (-1.340, .8920), (-1.262, .9120), (-1.205, .9330), (-1.150, .9510), (-1.110, .9640), (-1.075, .9750), (-.985, 1.0140), (-.900, .9750), (-.742, .9140),
            (-.575, .9340), (-.20, .9840), (.287, 1.0370), (.60, 1.0600), (.90, 1.0740), (1.180, 1.0820), (1.235, 1.0830), (1.330, 1.0850), (1.400, 1.0860), (1.475, 1.0880), (1.593, 1.0930)])
# its slope where it arrives, height over the way out of the car
_em = Mono([(YN, -.16), (-1.340, -.18), (-1.205, -.24), (-1.075, -.32), (-.985, -.50), (-.900, -.90), (-.742, -1.5), (-.20, -1.7), (.60, -1.7), (1.180, -1.6), (1.400, -1.4), (1.593, -1.1)])
# the roof's edge over the side windows, then down the rear window's side: y -> x, z
_rx = Mono([(-.985, .672), (-.875, .6570), (-.750, .6340), (-.600, .6060), (-.400, .5680), (-.240, .5400), (0, .5160), (.300, .5000), (.60, .4920), (.90, .4880), (1.100, .4960), (1.200, .5060), (1.305, .5250), (1.345, .5380), (1.400, .5580), (1.460, .5880), (1.530, .6160), (1.593, .6360)])
_rz = Mono([(-.985, 1.014), (-.875, 1.0880), (-.750, 1.1700), (-.600, 1.2550), (-.400, 1.3510), (-.240, 1.4080), (0, 1.4620), (.300, 1.4910), (.50, 1.4950), (.80, 1.4860), (1.050, 1.4650), (1.200, 1.4420), (1.305, 1.4120), (1.345, 1.3880), (1.400, 1.3280), (1.460, 1.2470), (1.530, 1.1600), (1.593, 1.0930)])
TOPY = {"WB": -.985, "DF": -.720, "GS": -.545, "WT": -.240, "BF": .245, "DR": .320, "BG": .378, "QM": .850, "GE": .955, "DE": 1.010, "B0": 1.130, "BX": 1.220, "B1": 1.305}
REAR_E = [1.305, 1.345, 1.400, 1.460, 1.530, 1.593]                # the rear window's rows: their ends, their middles (the first: the hatch under the spoiler)
REAR_C = [1.305, 1.445, 1.525, 1.605, 1.685, 1.765]


def key_of(c):
    k = max(i for i, n in enumerate(NAMES) if CI[n] <= c)
    return NAMES[k], (c - CI[NAMES[k]]) / COLS[k][3] if COLS[k][3] else 0.0


def edge_point(c):
    """The ring's last row at column c."""
    n, f = key_of(c)
    k = NAMES.index(n)
    a = COLS[k][2]
    b = COLS[k + 1][2] if f else a
    if a == "n" and b == "n":                                    # (along the bonnet's front edge)
        x = XN * _TT["nose"][c]
        return Vector((x, NOSE_Y(x), NOSE_Z(x)))
    if a == "n":
        a = YN
    if a == "t":
        i = CI["R0"] - c
        x = .636 * _TT["foot"][i]
        return Vector((x, TAIL_Y(x), TAIL_Z(x)))
    if b == "t":
        b = 1.593
    y = lerp(a, b, f)
    return Vector((_ex(y), y, _ez(y)))


def arch_point(ax, c0, cm, c1, row, c):
    """The arch's crown between its two upper corners (dense columns c0..c1), on the circle."""
    z = ZT[row](_colpos[c0]), ZT[row](_colpos[c1])
    t0 = math.pi - math.asin((z[0] - ZC) / RA)
    t1 = math.asin((z[1] - ZC) / RA)
    t = lerp(t0, t1, (c - c0) / (c1 - c0))
    return ax + RA * math.cos(t), ZC + RA * math.sin(t)


ARCH = ((AXF, CI["A0"], CI["AX"], CI["A1"], "bt"), (AXR, CI["B0"], CI["BX"], CI["B1"], "bt"))


def in_arch(c):
    return next((a for a in ARCH if a[1] <= c <= a[3]), None)


def col_s(c, z):
    """s of dense column c at height z on the lower rows; the columns beside an arch end on its circle."""
    k = max(i for i, n in enumerate(NAMES) if CI[n] <= c)

    def v(i):
        n, s, _b, _k = COLS[i]
        if s is None:
            ax = AXF if n[0] == "A" else AXR
            if n == "AX":
                return s_y(ax - .005)
            if n == "BX":
                return s_y(ax + .30 * max(0.0, z - .66))
            zt = ZT["bt"](_colpos[CI[n]])
            if n == "B1" and z > zt:
                return s_y(_bumper_edge(z))
            zc = min(z, zt)
            h = math.sqrt(max(0.0, RA * RA - (zc - ZC) ** 2))
            up = max(0.0, z - zt)
            return s_y({"A0": ax - h + .28 * up, "A1": ax + h - .20 * up, "B0": ax - h + .55 * up, "B1": ax + h}[n])
        return s(z) if callable(s) else s
    if CI[NAMES[k]] == c:
        return v(k)
    return lerp(v(k), v(k + 1), (c - CI[NAMES[k]]) / COLS[k][3])


def lip(x, y, z):
    """A slight roll of the wing out to the arch's edge."""
    for ax in (AXF, AXR):
        d = math.hypot(y - ax, z - ZC) - RA
        if z > ZC - .12 and d < 0.10:
            return 0.0060 * (1 - sm(d / 0.10))
    return 0.0


# how steeply the skin leaves the row "lt" (degrees from level), and the handles of the curve up to the last row
RISE = keyed(("F1", 45), ("LE", 48), ("A0", 58), ("AX", 60), ("A1", 63), ("DF", 72), ("DR", 72), ("DE", 72), ("B0", 72), ("B1", 72), ("RC", 78))
LINE = keyed(("F0", 0), ("AX", 0), ("DF", .85), ("B0", .85), ("B1", 0), ("R0", 0))                                         # the shoulder line: how much of a crease the row "lt" is
HAND = {"p": keyed(("F1", .33), ("A0", .36), ("RC", .33)), "e": keyed(("F1", .33), ("A0", .40), ("HR", .42), ("DF", .33), ("RC", .33))}
# the tail over the row "lt": heights and insets, section by section (the rows up to the last but one are the lamps')
Z_LU = 1.060                                                     # the row over the tail lamp
_ta = {z: keyed(*t) for z, t in ((.968, (("BX", .028), ("B1", .055), ("RC", .084), ("R2", .077), ("R0", .072))), (1.01, (("BX", .058), ("B1", .078), ("RC", .108), ("R2", .092), ("R0", .084))),
                                 (Z_LU, (("BX", .088), ("B1", .110), ("RC", .142), ("R2", .114), ("R0", .100))))}
# the face over the row "bt" as far as the lamp's outer end: how far it stands out of the straight way to the bonnet's edge
FACE = keyed(("F0", .026), ("F1", .029), ("NX", .022), ("FI", .024), ("F3", .026), ("F4", .025), ("LE", .020))


def at_outline(s, a, z):
    x, y, nx, ny = outline(s)
    o = lip(x, y, z) - a
    return Vector((x + nx * o, y + ny * o, z))


def upper(c, P, E, below):
    """The rows over "lt" at column c: from P to E."""
    y = E.y
    d = P - E
    out_ = Vector((d.x, d.y, 0))
    L, w = d.length, out_.length
    u = out_ / w if w > 1e-6 else Vector((1, 0, 0))
    a = math.radians(RISE(c))
    way = -u * math.cos(a) + Vector((0, 0, math.sin(a)))
    way = way.lerp((P - below).normalized(), .5 * (1 - LINE(c))).normalized()
    P1 = P + way * (L * HAND["p"](c))
    m = _em(y)
    q = Vector((1, 0, m)).normalized() if abs(m) > .6 else (u + Vector((0, 0, m))).normalized()
    E1 = E + q * (L * HAND["e"](c))
    bez = [P * (1 - t) ** 3 + P1 * (3 * t * (1 - t) ** 2) + E1 * (3 * t * t * (1 - t)) + E * t ** 3 for t in [j / NUP for j in range(NUP + 1)]]
    k = sm((c - CI["B0"]) / (CI["B1"] - CI["B0"]))
    if k <= 0:
        return bez
    av = Mono([(z, _ta[z](c)) for z in sorted(_ta)])
    z0 = P.z
    tail = [P]
    for j in range(1, NUP):
        z = lerp(z0, Z_LU, j / (NUP - 1))
        tail.append(at_outline(col_s(c, z), av(z), z))
    tail.append(E)
    return [p.lerp(q_, k) for p, q_ in zip(bez, tail)]


def face_up(c, P, E, row):
    """The rows from "bt" to the last at column c of the nose and the lamp: evenly along one bowed line from P to E."""
    n = NR - 1 - RI["bt"]
    ch = E - P
    N = row.cross(ch).normalized()
    N = N if N.y - N.x * .2 < 0 else -N
    at = [j / (n - 1) * .968 for j in range(n)] + [1.0]          # the last row is thin: the seal between the lamp and the bonnet
    return [P + ch * t + N * (FACE(c) * 4 * t * (1 - t)) for t in at]


def ring():
    """RING[r][c]: points of the ring (None inside the arches)."""
    G = [[None] * NC for _ in range(NR)]
    rl, rb = RI["lt"], RI["bt"]
    for c in range(NC):
        sec = section(c)
        col = [at_outline(col_s(c, z), a, z) for z, a in sec]
        E = edge_point(c)
        if c > NX:
            col += upper(c, col[rl], E, col[rl - 1])[1:]
        if c < CI["A0"]:
            side_ = at_outline(col_s(c, sec[rb][0]) + .02, sec[rb][1], sec[rb][0]) - col[rb]
            up = face_up(c, col[rb], E, side_)
            k = sm((c - CI["LE"]) / (CI["A0"] - CI["LE"]))
            col = col[:rb] + (up if c <= CI["LE"] else [p.lerp(q, k) for p, q in zip(up, col[rb:])])
        ar = in_arch(c)
        inside = ar and ar[1] < c < ar[3]
        if inside:                                               # the section from the arch's edge on, its rows shared out as in the column before the arch
            y0, z0 = arch_point(*ar, c)
            run = []
            for p, q in zip(col[rb - 1:], col[rb:]):
                run += [p.lerp(q, i / 12) for i in range(12)]
            run.append(col[-1])
            k = next(i for i, q in enumerate(run) if q.z > z0)
            run = [run[k - 1].lerp(run[k], (z0 - run[k - 1].z) / (run[k].z - run[k - 1].z))] + run[k:]
            at = [0.0]
            for p, q in zip(run, run[1:]):
                at.append(at[-1] + (q - p).length)
            ref = [G[r][ar[1]] for r in range(rb, NR)]
            sh = [0.0]
            for p, q in zip(ref, ref[1:]):
                sh.append(sh[-1] + (q - p).length)
            x_, y_, nx, ny = outline(s_y(y0))
            a0 = Mono([(z, a) for z, a in sec])(z0)
            A = Vector((x_ + nx * (lip(x_, y0, z0) - a0), y0, z0))
            out = []
            for v in sh:
                d = v / sh[-1] * at[-1]
                i = min(max(0, next((n for n, q in enumerate(at) if q >= d - 1e-9), len(at) - 1) - 1), len(run) - 2)
                q = run[i].lerp(run[i + 1], (d - at[i]) / max(at[i + 1] - at[i], 1e-9))
                out.append(q + (A - run[0]) * (1 - v / sh[-1]) ** 2)
            for r, q in zip(range(rb, NR), out):
                G[r][c] = q
        else:
            for r in range(NR):
                G[r][c] = col[r]
    soft = even(G)
    print("FAIR sides and tail moved up to %.1f mm" % (soft * 1000))
    return G


def even(G):
    """Takes the ripples out of the wings, the flanks and the rear quarter; part lines keep their place along the car."""
    far = 0.0
    last = NR - 1
    rb, rl = RI["bt"], RI["lt"]
    # front wing and flank up to the rear wheel: rows from the waist to the edge
    for c0, c1, keep in ((CI["LE"], CI["B1"] - 1, .02),):
        cs = list(range(c0, c1 + 1))
        along = [[G[r][c] for c in cs] for r in range(rb, last)]
        across = [[G[r][c] for r in range(rb, last + 1)] for c in cs]
        stay = [G[last][c] for c in cs] + [G[r][c] for r in range(rb, last + 1) for c in (c0, c0 + 1, c1)]
        for a in ARCH:
            stay += [G[rb][c] for c in range(a[1], a[3] + 1)]
        far = max(far, fair(along + across, stay, keep, (0,)))
    # the bumpers' corners: their borders stay
    for c0, c1, r0, r1, keep in ((CI["F4"], CI["A0"], RI["mt"] - 1, rb, .010), (CI["B1"], CI["RC"], RI["ml"], RI["sh"], .010)):
        cs, rs = list(range(c0, c1 + 1)), list(range(r0, r1 + 1))
        along = [[G[r][c] for c in cs] for r in rs]
        across = [[G[r][c] for r in rs] for c in cs]
        stay = [G[r][c] for r in rs for c in (c0, c1)] + [G[r][c] for c in cs for r in (r0, r1)]
        far = max(far, fair(along + across, stay, keep, (0, 1)))
    return far


def rear_quarter(G, S, c_wb):
    """The rear pillar and the hip under it as one surface without ripples: the roof's edge, the lamp and the door's end stay."""
    last, lo = NR - 1, RI["lt"] + 1
    cs = list(range(CI["DE"], CI["RC"]))
    for c in cs:
        S[0][c - c_wb] = G[last][c]                              # one point for both patches
    across = [[G[r][c] for r in range(lo, last)] + [S[k][c - c_wb] for k in range(SK)] for c in cs]
    along = [[G[r][c] for c in cs] for r in range(lo, last)] + [[S[k][c - c_wb] for c in cs] for k in range(SK)]
    stay = [S[SK - 1][c - c_wb] for c in cs] + [G[lo][c] for c in cs] + [ln[i] for ln in across[:1] + across[-1:] for i in range(len(across[0]))]
    stay += [G[last - 1][c] for c in cs if c >= CI["B1"]]          # the lamp's head
    return fair(across + along, stay, .0010, (0, 2))


def wing(G):
    """The front wing once more in every direction, the arch's edge, the lamp's and the bonnet's staying."""
    last, rb = NR - 1, RI["bt"]
    cs = list(range(CI["LE"], CI["GS"] + 1))
    along = [[G[r][c] for c in cs] for r in range(rb, last)]
    across = [[G[r][c] for r in range(rb, last + 1)] for c in cs]
    stay = [G[last][c] for c in cs] + [G[rb][c] for c in cs] + [G[r][c] for r in range(rb, last) for c in (CI["LE"], CI["DF"], CI["DF"] + 1, CI["GS"])]
    return fair(along + across, stay, .004)


# ---- top ----------------------------------------------------------------------------------------------------------------
JS = list(range(NX, CI["RC"] + 1))                              # the ring's columns along the side: the top's rows
CREASE = 6                                                     # the bonnet's crease runs along this column
IGF, IGR = 7, 10                                               # the windscreen / the rear window ends at this column
_TT = {"nose": [0, .138, .276, .414, .552, .690, .828, .872, .915, .957, 1.0],
       "cowl": [0, .113, .226, .339, .452, .565, .677, .760, .840, .920, 1.0],
       "foot_f": [0, .13, .26, .39, .52, .65, .78, .930, .955, .978, 1.0],
       "head": [0, .13, .26, .39, .52, .65, .78, .925, .952, .977, 1.0],
       "roof": [0, .125, .25, .375, .50, .625, .75, .850, .915, .962, 1.0],
       "foot": [0, .0775, .155, .2325, .310, .415, .520, .625, .750, .875, 1.0]}


def col_t(i, y):
    """Share of the half width at which column i runs, y the row's end."""
    at = [(YN, "nose"), (-1.075, "cowl"), (-.985, "foot_f"), (-.24, "head"), (.10, "roof"), (1.305, "roof"), (1.593, "foot")]
    if y <= at[0][0]:
        return _TT["nose"][i]
    for (a, p), (b, q) in zip(at, at[1:]):
        if y <= b:
            return lerp(_TT[p][i], _TT[q][i], sm((y - a) / (b - a)))
    return _TT["foot"][i]


def top_edge_y(c):
    n, f = key_of(c)
    if c >= CI["B1"]:
        k = (c - CI["B1"]) / (CI["RC"] - CI["B1"]) * (len(REAR_E) - 1)
        i = min(int(k), len(REAR_E) - 2)
        return lerp(REAR_E[i], REAR_E[i + 1], k - i)
    return TOPY[n] if f == 0 else lerp(TOPY[n], TOPY[NAMES[NAMES.index(n) + 1]], f)


BOW = Mono([(-.985, .095), (-.60, .085), (-.24, .070), (.02, .025), (.25, 0.0), (1.305, 0.0)])      # how far a row's middle lies ahead of its ends
CROWN = Mono([(-.985, 2.2), (-.60, 2.3), (-.24, 2.5), (.10, 2.6), (1.00, 2.6), (1.305, 2.6), (1.45, 2.4), (1.593, 2.2)])      # how flat a row is across the middle


def bonnet(x, y, N0):
    """The bonnet's height: one field over the plan. Across the car a curve from the side view's outline to the bonnet's edge at the same y,
    arriving there with the wing's slope."""
    if y < N0.y:                                                 # ahead of the front corners the edge is the shield's
        e, m, zx = N0.x, _em(N0.y), N0.z - .50 * (N0.y - y)
    else:
        e, m, zx = _ex(y), _em(y), _ez(y)
    t = min(1.0, x / e)
    zc = _HOOD(y) if y < -1.20 else _HOOD(-1.20) + (y + 1.20) * .230
    d = zx - zc
    B = (m * e - 2 * d) / 2
    return zc + (d - B) * t * t + B * t ** 4


PROW = .0080


def proud(i):
    """How much of the crease's height column i has: the middle stands proud between the two."""
    return 1 - .25 * (i / CREASE) ** 2 if i <= CREASE else .75 * (1 - sm((i - CREASE) / (NX - CREASE)))


def face(G):
    """The nose over the lower mouth without ripples; the lamp's edge, the bonnet's and the arch's side stay."""
    last, rb, r0 = NR - 1, RI["bt"], RI["ml"]
    a0 = CI["A0"]
    along = [[G[r][c] for c in range(a0 + 1)] for r in range(r0, rb + 1)] + [[G[r][c] for c in range(NX + 1)] for r in range(rb + 1, last + 1)]
    across = [[G[r][c] for r in range(r0, (last if c <= NX else rb) + 1)] for c in range(a0 + 1)]
    stay = [G[r0][c] for c in range(a0 + 1)] + [G[rb][c] for c in range(NX, a0 + 1)] + [G[r][NX] for r in range(rb, last + 1)] + [G[last][c] for c in range(NX + 1)] + [G[r][c] for r in range(r0, rb + 1) for c in (a0 - 1, a0)]
    far = fair(along + across, stay, .012)
    for r in range(NR):
        G[r][0].x = 0.0                                          # the two halves meet in the middle
    return far


def crease(T):
    """The bonnet's two creases: the middle stands a little proud between them."""
    for c in JS[:CI["HR"] - NX + 1]:
        k = (c - NX) / (CI["HR"] - NX)
        h = PROW * (1 - .35 * k)
        for i in range(NX + 1):
            T[c - NX][i].z += h * proud(i)


def faired(G, T):
    """The bonnet and the front wings as one surface without ripples (G is changed too)."""
    last, lo = NR - 1, RI["lt"]
    cs = list(range(NX + 1, CI["HR"] + 1))
    for c in cs:
        T[c - NX][NX] = G[last][c]                               # one point for both patches
    across = [[T[c - NX][i] for i in range(NX + 1)] + [G[r][c] for r in range(last - 1, lo - 1, -1)] for c in cs]
    along = [[T[0][i]] + [T[c - NX][i] for c in cs] for i in range(NX + 1)]
    along += [[G[r][c] for c in cs + [CI["WB"]]] for r in range(lo, last)]
    stay = list(T[0]) + list(T[CI["HR"] - NX]) + [G[lo][c] for c in cs] + [G[r][c] for r in range(lo, last) for c in (CI["HR"], CI["WB"])]
    return fair(across + along, stay, .006, (2,))


def top(G):
    """TOP[j][i]: j over JS (the ring's side columns), i from the middle out."""
    last = NR - 1
    c_hr, c_wb, c_b1, c_rc = (CI[k] for k in ("HR", "WB", "B1", "RC"))
    T = []
    for c in JS:
        E = G[last][c]
        row = []
        for i in range(NX + 1):
            if c == NX:
                p = G[last][i].copy()
            elif c == c_rc:
                p = G[last][CI["R0"] - i].copy()
            elif c <= c_hr:                                                                 # bonnet
                N0 = G[last][NX]
                k = (E.y - N0.y) / (-1.075 - N0.y)
                t = col_t(i, E.y)
                yf = G[last][0].y + (N0.y - G[last][0].y) * t ** 2.0
                y = lerp(yf, -1.260 + .185 * t ** 2.4, k)
                p = Vector((E.x * t, y, bonnet(E.x * t, y, N0)))
            elif c <= c_b1:                                                                 # windscreen, roof
                ye = E.y if c == c_wb else top_edge_y(c)
                X = E if c == c_wb else Vector((_rx(ye), ye, _rz(ye)))
                t = col_t(i, ye)
                yc = ye - BOW(ye)
                y = ye + (yc - ye) * (1 - t ** 2.4)
                zc = SIL(yc)
                p = Vector((X.x * t, y, zc - (zc - X.z) * t ** CROWN(ye)))
            else:                                                                           # the hatch under the spoiler, the rear window
                j = c - c_b1
                ye, yc = REAR_E[j], REAR_C[j]
                t = col_t(i, ye)
                f = j / (c_rc - c_b1)
                w = (1 - t ** 2) * .69 + (1 - t ** 8) * .31
                y = ye + (yc - ye) * w
                zc = SIL(yc)
                zx = _rz(ye)
                p = Vector((_rx(ye) * t, y, zc - (zc - zx) * t ** CROWN(ye)))
            row.append(p)
        if c <= c_wb or c == c_rc:
            row[NX] = E.copy()
        T.append(row)
    print("FAIR face moved up to %.1f mm" % (face(G) * 1000))
    print("FAIR bonnet and wings moved up to %.1f mm" % (faired(G, T) * 1000))
    print("FAIR front wing moved up to %.1f mm" % (wing(G) * 1000))
    for c in range(NX, c_hr + 1):
        T[c - NX][NX] = G[last][c].copy()
    crease(T)
    for c in range(NX, c_hr + 1):
        G[last][c] = T[c - NX][NX].copy()
    for c in range(NX + 1):                                      # the same crease goes on down the face to the lower mouth
        for r in range(RI["ml"], last):
            h = PROW * sm((r - RI["ml"]) / (RI["bb"] - RI["ml"])) * proud(c)
            q = G[r][min(c + 1, NC - 1)] - G[r][max(c - 1, 0)]
            up = G[r + 1][c] - G[r - 1][c]
            n = q.cross(up)
            n = (Vector((0, n.y, n.z)) if c == 0 else n).normalized()
            G[r][c] += n * h
        G[last][c] = T[0][c].copy()
    return T


SK = 8                                                                                     # rows of the side windows' patch


def side(G, T):
    """SIDE[k][c - c_wb]: from the belt (k 0) to the roof's edge (k SK - 1) over the columns from the windscreen's foot to the rear window's."""
    c0, c1 = CI["WB"], CI["RC"]
    last = NR - 1
    S = [[None] * (c1 - c0 + 1) for _ in range(SK)]
    for c in range(c0, c1 + 1):
        A, B = G[last][c], T[c - NX][NX]
        h = (B - A).length
        lo, hi = min(.016, .12 * h) if c != c0 + 1 else .003, h - min(.074, .30 * h)                                      # over "hi" the roof's side, under it the door's frame, then the glass
        if c == c0 + 1:                                                                      # the black corner before the door runs out to a point
            hi = .016
        gl = hi - min(.034, .10 * h, .3 * hi)
        ts = [0.0] + [lerp(lo, gl, j / (SK - 4)) / h if h > 1e-6 else 0.0 for j in range(SK - 3)] + [hi / h if h > 1e-6 else 0.0, 1.0]
        swell = .115 * sm((c - CI["QM"]) / (CI["GE"] - CI["QM"])) * (1 - sm((c - CI["DE"]) / (CI["B1"] - CI["DE"])))      # the rear door's edge swings back over the belt
        full = lerp(1.0, 1.35, sm((c - CI["DE"]) / 5.0))                                         # the rear pillar is rounder than the glass
        for k, t in enumerate(ts):
            b = 4 * t * (1 - t) * min(.016, .05 * h) * full
            S[k][c - c0] = A.lerp(B, t) + Vector((b * .85, swell * 4 * t * (1 - t), b * .5))
    print("FAIR rear quarter moved up to %.1f mm" % (rear_quarter(G, S, c0) * 1000))
    return S
