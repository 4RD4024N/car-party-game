"""
The outer skin of the five-door hot hatch of 2005 (golf-mk5) as one structured grid of quads, measured off a scaled four-view
drawing and photographs (overall 4216 x 1759 x 1469 mm, wheelbase 2578, track 1539 / 1528). Blender axes: Z up, nose -Y, the
car's left +X.

Three patches share their border points (as s13_shell.py):
  ring    round the car from the nose's middle to the tail's: rows from the sill up over the wings to the bonnet's edge / the belt /
          the foot of the rear window
  top     bonnet, cowl, windscreen, roof, rear window: columns from the middle out
  side    the side windows and the rear pillar between the belt and the roof's edge; it closes to a point at the rear window's foot
The nose: from the shield's upper corner (column F1) inward the bonnet stands on the bumper, so the rows above "lt" close up there; the
head lamp lies between the rows "bt" and "lt", the bonnet's gap leaves it at that corner.
The tail: a ledge over the bumper ("bt" to "sh"), the hatch above it, the lamps between "lt" and the last row but one.
"""
import math
from mathutils import Vector
from cargrid import Mono, Outline, Spline, fair, lerp, sm

AXF, AXR = -1.250, 1.328
WR = 0.316                      # tyre radius (225/45 R17)
ZC, RA = 0.318, 0.366           # wheel arch: centre height, radius

# ---- plan outline at the widest line ----------------------------------------------------------------------------------
_O = [(0, -2.1080), (.14, -2.1060), (.28, -2.0980), (.40, -2.0830), (.50, -2.0600), (.60, -2.0230), (.685, -1.9700), (.750, -1.9000), (.795, -1.8100), (.826, -1.7000),
      (.853, -1.580), (.869, -1.460), (.8775, -1.320), (.8795, -1.18), (.8775, -1.02), (.872, -.86), (.868, -.60), (.866, -.20), (.866, .25), (.867, .65), (.870, .95),
      (.876, 1.15), (.8795, 1.33), (.8785, 1.50), (.871, 1.65), (.855, 1.77), (.828, 1.870), (.785, 1.955), (.725, 2.015), (.640, 2.055), (.52, 2.078), (.36, 2.094), (.18, 2.1045), (0, 2.1080)]
_plan = Outline(_O, nose=.95, tail=.95, side=(.80, .80))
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
    return curve(*[(z, y + d) for z, y in ((.18, .262), (.30, .240), (.36, .226), (.60, .222), (.80, .232), (.90, .240))])


def de(d, k=1.0):
    """The rear door's rear edge, d behind it: down before the wheel and round into the sill."""
    return curve(*[(z, y + d) for z, y in ((.18, .640), (.300, .705), (.340, .790), (.400, .852), (.480, .902), (.62, .985), (.76, 1.072), (.90, 1.165))])


_bumper_edge = Mono([(.62, 1.5287), (.70, 1.600), (.80, 1.690), (.92, 1.738), (1.06, 1.752)])          # the rear bumper's end, then the tail lamp's front edge

# ---- columns: name, s on the lower rows (a number or f(z)), where it meets the last row, segments to the next
#      "n": on the bonnet's front edge, a number: on the edge lines _ex / _ez at that y, "t": on the rear window's foot
COLS = [
    ("F0", 0.0, "n", 10),
    ("F1", nose_x((.18, .262), (.285, .276), (.40, .302), (.50, .325), (.60, .354), (.66, .378), (.727, .412)), "n", 3),       # the shield's edge
    ("FI", nose_x((.18, .345), (.285, .358), (.44, .400), (.62, .500), (.80, .580)), -1.870, 3),                              # the side intake's inner end
    ("F3", nose_x((.18, .600), (.44, .610), (.62, .650), (.80, .712)), -1.760, 3),
    ("F4", nose_x((.18, .738), (.44, .742), (.62, .760), (.80, .787)), -1.640, 3),                                                                                         # ... its outer end
    ("LE", curve((.18, -1.790), (.55, -1.825), (.62, -1.828), (.70, -1.800), (.80, -1.742)), -1.520, 3),                         # the head lamp's outer end
    ("A0", None, -1.390, 4),
    ("AX", None, -1.225, 4),
    ("A1", None, -1.085, 2),
    ("HR", curve((.18, -.860), (.32, -.862), (.62, -.960), (.80, -.975)), -.985, 1),                                             # bonnet's rear corner
    ("WB", curve((.18, -.836), (.32, -.838), (.62, -.888), (.80, -.885)), -.870, 1),                                             # windscreen's foot
    ("DF", curve((.18, -.800), (.30, -.806), (.60, -.822), (.76, -.812)), -.785, 2),
    ("GS", curve((.18, -.680), (.62, -.690), (.80, -.680)), -.665, 5),                                                           # door glass begins
    ("WT", s_y(-.250), -.220, 4),                                                                                            # windscreen's upper corner
    ("BF", dr(-.070), .182, 1),
    ("DR", dr(0.0), .252, 1),
    ("BG", dr(.100), .355, 4),
    ("QM", curve((.18, .430), (.30, .460), (.62, .640), (.90, .790)), .810, 3),
    ("GE", de(-.038), 1.227, 1),                                                                                             # rear door's glass ends
    ("DE", de(0.0), 1.265, 2),
    ("B0", None, 1.400, 4),
    ("BX", None, 1.580, 4),
    ("B1", None, 1.755, 5),                                                                                                  # rear bumper's end, tail lamp's front edge, the roof's rear corner
    ("RC", tail_x((.18, .520), (.535, .535), (.668, .550), (.700, .568), (.740, .602), (.80, .632), (1.045, .672)), "t", 3),      # the hatch's side gap, the two lamps' parting
    ("R2", tail_x((.18, .400), (.70, .440), (.80, .462), (1.045, .470)), "t", 3),                                                # tail lamp's inner end
    ("R1", s_tail(.215), "t", 4),
    ("R0", SMAX, "t", 0),
]
NAMES = [c[0] for c in COLS]
CI, _i = {}, 0
for n_, _a, _b, k_ in COLS:
    CI[n_] = _i
    _i += k_
NC = _i + 1
NX = CI["F1"]
assert NX == CI["R0"] - CI["RC"], (NX, CI["R0"] - CI["RC"])

# ---- rows: heights and insets from the outline, per key column --------------------------------------------------------
#   lo li: the black lip / skirt; ml mt: the intakes, at the back the black lower bumper's edge; bt: the bumper's upper edge, the lamp's lower;
#   sh: in front the lamp's middle, at the back the ledge's inner edge, the hatch's lower; lt: the head lamp's upper edge, the tail lamp's lower
KEYS = ["F0",  "F1",  "FI",  "F3",  "F4",  "LE",  "A0",  "AX",  "A1",  "DF",  "DR",  "DE",  "B0",  "BX",  "B1",  "RC",  "R2",  "R0"]
ROWZ = {
    "lo": [.172, .172, .172, .173, .176, .180, .182, .182, .182, .184, .190, .196, .198, .204, .212, .212, .212, .212],
    "li": [.246, .246, .247, .249, .252, .256, .260, .270, .278, .284, .292, .298, .300, .300, .300, .285, .280, .280],
    "ml": [.278, .279, .282, .285, .288, .292, .296, .300, .304, .306, .314, .320, .324, .340, .350, .345, .340, .340],
    "mt": [.452, .452, .448, .444, .440, .440, .440, .442, .446, .450, .456, .462, .470, .490, .508, .528, .534, .536],
    "bt": [.612, .612, .614, .616, .618, .620, .620, .620, .620, .620, .620, .620, .620, .620, .620, .660, .668, .670],
    "sh": [.668, .668, .690, .704, .708, .708, .690, .690, .690, .690, .690, .692, .694, .700, .708, .700, .693, .691],
    "lt": [.712, .727, .772, .797, .802, .797, .765, .760, .760, .760, .765, .772, .780, .790, .800, .800, .800, .800],
}
ROWA = {
    "lo": [.052, .052, .050, .046, .044, .042, .046, .050, .052, .052, .052, .052, .050, .050, .056, .085, .096, .100],
    "li": [.012, .012, .012, .010, .010, .012, .018, .022, .026, .028, .028, .028, .026, .020, .016, .028, .034, .036],
    "ml": [.018, .018, .018, .016, .014, .014, .017, .020, .024, .025, .025, .025, .022, .016, .011, .016, .018, .018],
    "mt": [.004, .004, .004, .004, .004, .006, .008, .010, .012, .012, .012, .012, .010, .007, .003, .000, .000, .000],
    "bt": [.018, .020, .026, .030, .028, .016, .003, .000, .001, .003, .003, .002, .000, .000, .000, .010, .013, .014],
    "sh": [.064, .068, .100, .108, .078, .040, .010, .005, .007, .010, .010, .008, .004, .003, .006, .080, .098, .102],
    "lt": [.100, .134, .196, .212, .148, .080, .028, .020, .024, .030, .030, .026, .019, .016, .018, .100, .112, .116],
}
ROWK = ["lo", "li", "ml", "mt", "bt", "sh", "lt"]
SUB = [2, 1, 4, 3, 3, 3]
KINK = {"li", "ml", "mt", "bt", "sh", "lt"}
NUP = 7                                                          # segments from "lt" to the last row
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
            return s_y({"A0": AXF - .17, "AX": AXF, "A1": AXF + .17, "B0": AXR - .17, "BX": AXR, "B1": AXR + .20}[n])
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
HARD = {"li": keyed(("F0", 1), ("R0", 1)), "ml": keyed(("F0", 0), ("R0", 0)), "mt": keyed(("F0", 0), ("B0", 0), ("B1", .4), ("RC", 1), ("R0", 1)),
        "bt": keyed(("F0", .5), ("LE", .5), ("A0", 0), ("B1", 0), ("RC", 1), ("R0", 1)), "sh": keyed(("F0", 0), ("BX", 0), ("B1", .2), ("RC", 1), ("R0", 1)),
        "lt": keyed(("F0", 0), ("R0", 0))}


def section(c):
    """The ring's lower rows at dense column c: [(z, a)]. Between the key rows a smooth curve, drawn toward the straight way beside a kink."""
    s = _colpos[c]
    zk, ak = [ZT[r](s) for r in ROWK], [AT[r](s) for r in ROWK]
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
_HOOD = Spline(*zip(*[(-1.988, .712), (-1.950, .741), (-1.900, .7665), (-1.830, .7930), (-1.740, .8210), (-1.600, .8570), (-1.420, .8960), (-1.240, .9300), (-1.090, .9560)]))
_OVER = Spline(*zip(*[(-1.045, .9750), (-.960, 1.0290), (-.875, 1.0820), (-.692, 1.1920), (-.500, 1.2960), (-.347, 1.3630), (-.147, 1.4110), (.035, 1.4340), (.200, 1.4480), (.400, 1.4610), (.650, 1.4680),
                      (.890, 1.4660), (1.210, 1.4490), (1.470, 1.4260)]))
_REAR = Spline(*zip(*[(1.470, 1.4260), (1.585, 1.3640), (1.705, 1.2790), (1.825, 1.1860), (1.945, 1.0850)]))


def SIL(y):
    return _HOOD(y) if y < -1.06 else _OVER(y) if y <= 1.47 else _REAR(y)


# the ring's last row along the sides: the bonnet's edge, the belt
NOSE_Y = lambda x: -1.988 + .040 * (abs(x) / .412) ** 2.2
NOSE_Z = lambda x: .712 + .015 * (abs(x) / .412) ** 2.0
TAIL_Y = lambda x: 1.945 - .060 * (abs(x) / .705) ** 2 - .055 * (abs(x) / .705) ** 8
TAIL_Z = lambda x: 1.085 - .016 * (abs(x) / .705) ** 2.2
_ex = Mono([(-1.948, .412), (-1.870, .437), (-1.760, .459), (-1.640, .479), (-1.520, .497), (-1.390, .516), (-1.225, .540), (-1.085, .565), (-.985, .598), (-.870, .700), (-.785, .738),
            (-.665, .7495), (-.40, .7545), (.25, .7530), (.81, .7490), (1.190, .7440), (1.400, .7440), (1.580, .7435), (1.755, .7330), (1.830, .7050)])
_ez = Mono([(-1.948, .727), (-1.870, .768), (-1.760, .805), (-1.640, .836), (-1.520, .861), (-1.390, .884), (-1.225, .9085), (-1.085, .9250), (-.985, .9310), (-.870, .8980), (-.785, .8790),
            (-.665, .8880), (-.40, .9080), (.25, .9570), (.81, .9990), (1.190, 1.0280), (1.400, 1.0430), (1.580, 1.0560), (1.755, 1.0670), (1.830, 1.0690)])
# its slope where it arrives, height over the way out of the car
_em = Mono([(-1.948, -.10), (-1.760, -.10), (-1.520, -.10), (-1.225, -.12), (-.985, -.22), (-.870, -.45), (-.785, -.90), (-.40, -1.15), (.25, -1.2), (1.190, -1.2), (1.580, -1.1), (1.830, -1.0)])
# the roof's edge over the side windows, then down the rear window's side: y -> x, z
_rx = Mono([(-.870, .700), (-.740, .7330), (-.600, .7020), (-.420, .6520), (-.220, .6080), (-.050, .5840), (.180, .5670), (.60, .5600), (1.00, .5570), (1.290, .5540), (1.470, .5500), (1.530, .5640), (1.630, .6020), (1.730, .6520), (1.830, .7050)])
_rz = Mono([(-.870, .898), (-.740, .9930), (-.600, 1.0930), (-.420, 1.2000), (-.220, 1.2950), (-.050, 1.3440), (.180, 1.3780), (.45, 1.3900), (.80, 1.3920), (1.090, 1.3870), (1.290, 1.3780), (1.470, 1.3660), (1.530, 1.3330), (1.630, 1.2520), (1.730, 1.1630), (1.830, 1.0690)])
TOPY = {"WB": -.870, "DF": -.740, "GS": -.600, "WT": -.220, "BF": .285, "DR": .350, "BG": .420, "QM": .790, "GE": 1.068, "DE": 1.105, "B0": 1.265, "BX": 1.390, "B1": 1.470}
REAR_E = [1.470, 1.530, 1.605, 1.680, 1.755, 1.830]                # the rear window's rows: their ends, their middles (the first: the hatch under the spoiler)
REAR_C = [1.470, 1.585, 1.675, 1.765, 1.855, 1.945]


def key_of(c):
    k = max(i for i, n in enumerate(NAMES) if CI[n] <= c)
    return NAMES[k], (c - CI[NAMES[k]]) / COLS[k][3] if COLS[k][3] else 0.0


def edge_point(c):
    """The ring's last row at column c."""
    n, f = key_of(c)
    k = NAMES.index(n)
    a = COLS[k][2]
    b = COLS[k + 1][2] if f else a
    if a == "n" and b == "n":                                    # (the shield's columns: even along the bonnet's edge)
        x = .412 * (c / NX)
        return Vector((x, NOSE_Y(x), NOSE_Z(x)))
    if a == "n":
        a = -1.948
    if a == "t":
        i = CI["R0"] - c
        x = .705 * _TT["foot"][i]
        return Vector((x, TAIL_Y(x), TAIL_Z(x)))
    if b == "t":
        b = 1.830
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
                return s_y(ax + .02 * sm((z - .68) / .2))
            if n == "BX":
                return s_y(ax + .63 * max(0.0, z - .66))
            zt = ZT["bt"](_colpos[CI[n]])
            if n == "B1" and z > zt:
                return s_y(_bumper_edge(z))
            zc = min(z, zt)
            h = math.sqrt(max(0.0, RA * RA - (zc - ZC) ** 2))
            up = max(0.0, z - zt)
            return s_y({"A0": ax - h - .10 * up, "A1": ax + h + .05 * up, "B0": ax - h + .65 * up, "B1": ax + h}[n])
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
RISE = keyed(("F1", 30), ("FI", 30), ("F3", 32), ("F4", 40), ("LE", 52), ("A0", 66), ("AX", 70), ("A1", 70), ("DF", 70), ("DR", 70), ("DE", 72), ("B0", 74), ("B1", 74), ("RC", 78))
HAND = {"p": keyed(("F1", .33), ("A0", .36), ("AX", .36), ("DF", .36), ("B1", .36), ("RC", .33)),
        "e": keyed(("F1", .33), ("F4", .40), ("A0", .46), ("AX", .48), ("HR", .46), ("DF", .40), ("B1", .36), ("RC", .33))}
# the tail over the row "lt": heights and insets, section by section (the rows up to the last but one are the lamps')
Z_LU = 1.044
_ta = {z: keyed(*t) for z, t in ((.80, (("BX", .016), ("B1", .018), ("RC", .100), ("R2", .112), ("R0", .116))), (.92, (("BX", .050), ("B1", .054), ("RC", .108), ("R2", .121), ("R0", .126))),
                                 (Z_LU, (("BX", .118), ("B1", .120), ("RC", .134), ("R2", .146), ("R0", .150))))}


def at_outline(s, a, z):
    x, y, nx, ny = outline(s)
    o = lip(x, y, z) - a
    return Vector((x + nx * o, y + ny * o, z))


def upper(c, P, E, below):
    """The rows over "lt" at column c: from P to E."""
    if c <= NX:
        return [P.lerp(E, j / NUP) for j in range(NUP + 1)]
    y = E.y
    d = P - E
    out_ = Vector((d.x, d.y, 0))
    L, w = d.length, out_.length
    u = out_ / w if w > 1e-6 else Vector((1, 0, 0))
    a = math.radians(RISE(c))
    way = -u * math.cos(a) + Vector((0, 0, math.sin(a)))
    way = way.lerp((P - below).normalized(), .5).normalized()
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


def ring():
    """RING[r][c]: points of the ring (None inside the arches)."""
    G = [[None] * NC for _ in range(NR)]
    rl, rb = RI["lt"], RI["bt"]
    for c in range(NC):
        sec = section(c)
        col = [at_outline(col_s(c, z), a, z) for z, a in sec]
        E = edge_point(c)
        if c <= NX:                                              # the bonnet stands on the shield: the rows over "bt" run up to its edge
            P0 = col[rb]
            for r in range(rb + 1, rl + 1):
                f = (r - rb) / (rl - rb)
                col[r] = col[r].lerp(P0.lerp(E, f), sm(f))
            col[rl] = E.copy()
        col += upper(c, col[rl], E, col[rl - 1])[1:]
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
    for c0, c1, r0, r1, keep in ((CI["F1"] + 1, CI["A0"], RI["mt"] - 2, rb, .004), (CI["B1"], CI["R2"], RI["mt"] - 2, rb, .004)):
        cs, rs = list(range(c0, c1 + 1)), list(range(r0, r1 + 1))
        along = [[G[r][c] for c in cs] for r in rs]
        across = [[G[r][c] for r in rs] for c in cs]
        stay = [G[r][c] for r in rs for c in (c0, c1)] + [G[r][c] for c in cs for r in (r0, r1)]
        far = max(far, fair(along + across, stay, keep, (0, 1)))
    return far


def rear_quarter(G, S, c_wb):
    """The rear pillar and the hip under it as one surface without ripples: the roof's edge, the lamp and the door's end stay."""
    last, lo = NR - 1, RI["lt"]
    cs = list(range(CI["DE"], CI["B1"] + 1))
    for c in cs:
        S[0][c - c_wb] = G[last][c]                              # one point for both patches
    across = [[G[r][c] for r in range(lo, last)] + [S[k][c - c_wb] for k in range(SK)] for c in cs]
    along = [[G[r][c] for c in cs] for r in range(lo, last)] + [[S[k][c - c_wb] for c in cs] for k in range(SK)]
    stay = [S[SK - 1][c - c_wb] for c in cs] + [G[lo][c] for c in cs] + [ln[i] for ln in across[:1] + across[-1:] for i in range(len(across[0]))]
    return fair(across + along, stay, .004)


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
_TT = {"nose": [k / 10 for k in range(11)],
       "cowl": [0, .115, .23, .345, .46, .575, .69, .80, .87, .935, 1.0],
       "foot_f": [0, .13, .26, .39, .52, .65, .78, .900, .935, .968, 1.0],
       "head": [0, .125, .25, .375, .50, .625, .75, .850, .915, .962, 1.0],
       "roof": [0, .125, .25, .375, .50, .625, .75, .850, .915, .962, 1.0],
       "foot": [0, .0775, .155, .2325, .310, .415, .520, .625, .750, .875, 1.0]}


def col_t(i, y):
    """Share of the half width at which column i runs, y the row's end."""
    at = [(-1.948, "nose"), (-.985, "cowl"), (-.870, "foot_f"), (-.22, "head"), (.10, "roof"), (1.47, "roof"), (1.83, "foot")]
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


BOW = Mono([(-.870, .175), (-.60, .125), (-.22, .062), (.02, .018), (.25, 0.0), (1.47, 0.0)])      # how far a row's middle lies ahead of its ends
CROWN = Mono([(-.870, 2.2), (-.60, 2.5), (-.22, 4.8), (.10, 6.2), (1.00, 6.2), (1.47, 5.2), (1.60, 3.0), (1.83, 2.2)])      # how flat a row is across the middle


def bonnet(x, y, N0):
    """The bonnet's height: one field over the plan. Across the car a curve from the side view's outline to the bonnet's edge at the same y,
    arriving there with the wing's slope."""
    if y < N0.y:                                                 # ahead of the front corners the edge is the shield's
        e, m, zx = N0.x, _em(N0.y), N0.z - .50 * (N0.y - y)
    else:
        e, m, zx = _ex(y), _em(y), _ez(y)
    t = min(1.0, x / e)
    zc = _HOOD(y) if y < -1.09 else _HOOD(-1.09) + (y + 1.09) * .165
    d = zx - zc
    B = (m * e - 2 * d) / 2
    return zc + (d - B) * t * t + B * t ** 4


def crease(T):
    """The bonnet's two creases: the middle stands a little proud between them."""
    for c in JS[1:CI["HR"] - NX + 1]:
        k = (c - NX) / (CI["HR"] - NX)
        h = .0110 * sm(k / .35) * (1 - .40 * k)
        for i in range(NX + 1):
            T[c - NX][i].z += h * (1 - .30 * (i / CREASE) ** 2 if i <= CREASE else .70 * max(0.0, 1 - (i - CREASE) / 3) ** 2)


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
                k = (E.y - N0.y) / (-.985 - N0.y)
                t = col_t(i, E.y)
                yf = G[last][0].y + (N0.y - G[last][0].y) * t ** 2.2
                y = lerp(yf, -1.090 + .105 * t ** 2.4, k)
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
                w = (1 - t ** 2) * .5 + (1 - t ** 8) * .5 if True else 0
                y = ye + (yc - ye) * w
                zc = SIL(yc)
                zx = _rz(ye)
                p = Vector((_rx(ye) * t, y, zc - (zc - zx) * t ** CROWN(ye)))
            row.append(p)
        if c <= c_wb or c == c_rc:
            row[NX] = E.copy()
        T.append(row)
    print("FAIR bonnet and wings moved up to %.1f mm" % (faired(G, T) * 1000))
    print("FAIR front wing moved up to %.1f mm" % (wing(G) * 1000))
    for c in range(NX, c_hr + 1):
        T[c - NX][NX] = G[last][c].copy()
    crease(T)
    for c in range(NX, c_hr + 1):
        G[last][c] = T[c - NX][NX].copy()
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
        lo, hi = min(.016, .12 * h), h - min(.030, .25 * h)
        ts = [0.0] + [lerp(lo, hi, j / (SK - 3)) / h if h > 1e-6 else 0.0 for j in range(SK - 2)] + [1.0]
        swell = .085 * sm((c - CI["QM"]) / (CI["GE"] - CI["QM"])) * (1 - sm((c - CI["DE"]) / (CI["B1"] - CI["DE"])))      # the rear door's edge swings back over the belt
        full = lerp(1.0, 1.35, sm((c - CI["DE"]) / 5.0))                                         # the rear pillar is rounder than the glass
        for k, t in enumerate(ts):
            b = 4 * t * (1 - t) * min(.016, .05 * h) * full
            S[k][c - c0] = A.lerp(B, t) + Vector((b * .85, swell * 4 * t * (1 - t), b * .5))
    print("FAIR rear quarter moved up to %.1f mm" % (rear_quarter(G, S, c0) * 1000))
    return S
