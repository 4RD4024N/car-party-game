"""
The outer skin of the wide-winged Japanese coupe of 1999 (coupe-r34), read off a four-view drawing laid under a 10 cm grid and photographs:
4600 x 1785 x 1360 mm, wheelbase 2665, track 1480 / 1490. Blender axes: Z up, nose -Y, the car's left +X.

One plan outline (the widest line of the car, wings and bumpers) and, for every place along it, a section that says how far the skin lies inside it
at each height (depth()). The rows of the grid are only places on that surface, so it runs on evenly over the wheels where the rows crowd
together. Two things are not sections: the front wing's round flare (flare()) and the lamps' and bonnet's front edge, which is a line in space (EDGE).
  ring    round the car from the nose's middle to the tail's: rows from the sill up to the belt / bonnet edge
  top     bonnet, cowl, windscreen, roof, rear window, boot deck: columns from the middle out to the ring's last row
  side    the side windows between the belt and the roof's edge
"""
import math
from mathutils import Vector
from cargrid import fair, Mono, Outline, Spline, lerp, sm

AXF, AXR = -1.375, 1.290
WR = 0.327                      # tyre radius
ZC, RA = 0.335, 0.372           # wheel arch: centre height, radius
LIP = .036                       # how wide the rolled lip round the rear opening is
ZF, ZR = .605, .620             # where the bumpers' upper edge meets the arches: over that the opening runs on its circle

# ---- plan outline at the bumpers / the widest line ---------------------------------------------------------------------
_O = [(0, -2.285), (.15, -2.283), (.30, -2.271), (.42, -2.247), (.54, -2.208), (.64, -2.164), (.705, -2.122), (.748, -2.073), (.776, -2.005), (.800, -1.925), (.835, -1.83),
      (.866, -1.74), (.884, -1.63), (.8915, -1.48), (.8925, -1.36), (.8905, -1.20), (.886, -1.06), (.875, -.94), (.858, -.82), (.852, -.60), (.852, -.20), (.852, .25), (.854, .52), (.868, .70), (.8855, .90), (.8915, 1.08),
      (.8925, 1.27), (.8885, 1.46), (.876, 1.66), (.857, 1.84), (.837, 1.98), (.815, 2.085), (.782, 2.158), (.725, 2.205), (.63, 2.236), (.48, 2.262), (.26, 2.278), (0, 2.284)]
_plan = Outline(_O, nose=.84, tail=.86, side=(.80, .80))
SMAX, outline, s_y, s_nose, s_tail = _plan.max, _plan.at, _plan.s_y, _plan.s_nose, _plan.s_tail


# ---- columns of the ring: name, s on the lower rows (a number or f(z)), where it meets the last row, segments to the next ---
def curve(*pts):
    m = Mono(sorted(pts))
    return lambda z: s_y(m(z))


def nose_x(*pts):
    m = Mono(sorted(pts))
    return lambda z: s_nose(m(z))


def tail_x(*pts):
    m = Mono(sorted(pts))
    return lambda z: s_tail(m(z))


COLS = [
    ("F0", 0.0, ("n", 0.0), 4),
    ("FO", nose_x((.48, .385), (.57, .345)), ("n", .322), 1),                       # the openings' side
    ("FQ", nose_x((.48, .398), (.57, .376)), ("n", .356), 1),                       # the edge of the proud middle
    ("FP", nose_x((.48, .410), (.57, .398)), ("n", .385), 3),                       # the head lamp's inner end, the bonnet crease's start
    ("F2", s_nose(.575), ("n", .555), 3),
    ("FC", s_nose(.722), ("n", .700), 3),                       # the bonnet's side gap
    ("LE", curve((.2, -1.965), (.56, -1.960), (.66, -1.935), (.75, -1.925)), ("y", -1.795), 2),          # the head lamp's outer end
    ("BS", s_y(-1.800), ("y", -1.690), 2),
    ("A0", None, ("y", -1.560), 4),
    ("AX", None, ("y", -1.360), 4),
    ("A1", None, ("y", -1.140), 3),
    ("HR", s_y(-.880), ("y", -.800), 1),                        # bonnet's rear corner
    ("WB", s_y(-.835), ("y", -.755), 1),                        # windscreen's foot
    ("DF", curve((.20, -.700), (.305, -.715), (.34, -.752), (.45, -.782), (.60, -.795), (.76, -.785), (.86, -.745), (.92, -.700)), ("y", -.655), 2),    # door, front
    ("GS", s_y(-.590), ("y", -.500), 4),                        # door glass begins
    ("WT", s_y(-.240), ("y", -.160), 3),                        # windscreen's upper corner
    ("RM", s_y(.080), ("y", .150), 4),
    ("BF", curve((.20, .270), (.305, .300), (.40, .390), (.53, .455), (.75, .490), (.92, .470)), ("y", .458), 1),
    ("DR", curve((.20, .350), (.305, .385), (.34, .430), (.40, .478), (.53, .545), (.65, .570), (.76, .578), (.86, .568), (.93, .550)), ("y", .546), 4),   # door, rear
    ("BD", None, ("y", .955), 1),                               # beside the rear opening: where its lip ends
    ("B0", None, ("y", .990), 4),                               # quarter window's end
    ("BX", None, ("y", 1.190), 4),                              # roof's rear corner
    ("B1", None, ("y", 1.430), 1),                              # rear window's lower corner
    ("BE", None, ("y", 1.490), 2),
    ("LR", s_y(1.800), ("y", 1.690), 2),
    ("TS", s_y(2.005), ("y", 1.900), 3),                        # the tail panel begins
    ("RC", tail_x((.3, .752), (.62, .748), (.70, .735), (.96, .712)), ("t", .680), 2),
    ("R3", tail_x((.3, .655), (.60, .655), (.70, .640), (.96, .628)), ("t", .610), 1),
    ("R2", tail_x((.3, .634), (.60, .634), (.70, .5455), (.96, .5455)), ("t", .572), 3),       # between the two round lamps
    ("R1", tail_x((.3, .345), (.70, .345), (.80, .350), (.89, .368), (.96, .455)), ("t", .535), 6),        # the boot lid's side gap
    ("R0", SMAX, ("t", 0.0), 0),
]
NAMES = [c[0] for c in COLS]
CI = {}                                                          # name -> dense column index
_i = 0
for n_, _a, _b, k_ in COLS:
    CI[n_] = _i
    _i += k_
NC = _i + 1
NX = CI["FC"]
assert NX == CI["R0"] - CI["RC"], (NX, CI["R0"] - CI["RC"])

# ---- the sections: heights z and depths a inside the outline, per key column; between them monotone along the car ----------
# lo foot | li lip's gap, sill | db openings' foot, door's foot | cr | wa crease | sh shoulder | le behind it | gb bumpers' upper gap | lt, tp folds | ch waist
KEYS = ["F0", "FO", "FQ", "FP", "F2", "FC", "LE", "BS", "A0", "AX", "A1", "HR", "DF", "RM", "DR", "B0", "BX", "B1", "LR", "TS", "RC", "R3", "R2", "R1", "R0"]
ROWZ = {
    #      F0    FO    FQ    FP    F2    FC    LE    BS    A0    AX    A1    HR    DF    RM    DR    B0    BX    B1    LR    TS    RC    R3    R2    R1    R0
    "lo": [.150, .150, .150, .150, .150, .150, .150, .150, .152, .180, .200, .200, .200, .200, .200, .200, .215, .245, .272, .290, .300, .303, .425, .425, .425],
    "li": [.240, .240, .240, .240, .240, .240, .240, .240, .240, .245, .250, .250, .250, .250, .250, .250, .260, .280, .306, .325, .335, .338, .438, .438, .438],
    "db": [.268, .268, .268, .268, .268, .268, .268, .268, .270, .290, .305, .305, .305, .305, .305, .305, .310, .325, .350, .368, .378, .380, .452, .452, .452],
    "cr": [0.392, 0.392, 0.392, 0.392, 0.392, 0.392, 0.392, 0.392, 0.372, 0.380, 0.390, 0.390, 0.390, 0.390, 0.390, 0.390, 0.390, 0.400, 0.415, 0.425, 0.430, 0.432, 0.470, 0.470, 0.470],
    "wa": [.470, .470, .470, .470, .470, .470, .472, .476, .480, .500, .515, .518, .521, .526, .530, .532, .532, .532, .540, .550, .555, .555, .555, .555, .555],
    "sh": [.520, .520, .520, .520, .522, .525, .530, .538, .550, .555, .560, .570, .578, .580, .582, .582, .582, .580, .606, .626, .640, .642, .642, .642, .642],
    "le": [.546, .546, .546, .548, .552, .556, .562, .570, .580, .582, .585, .600, .605, .605, .605, .605, .603, .602, .628, .648, .668, .670, .670, .670, .670],
    "gb": [.566, .566, .568, .574, .580, .584, .589, .596, ZF,   .605, .605, .625, .632, .635, .635, ZR,   .620, .620, .642, .662, .700, .702, .702, .702, .702],
    "lt": [0.640, 0.640, 0.636, 0.630, 0.634, 0.640, 0.645, 0.650, 0.660, 0.757, 0.690, 0.690, 0.690, 0.720, 0.785, 0.795, 0.795, 0.795, 0.800, 0.832, 0.790, 0.790, 0.790, 0.790, 0.790],
    "tp": [0.670, 0.670, 0.668, 0.660, 0.670, 0.690, 0.690, 0.705, 0.720, 0.785, 0.770, 0.770, 0.775, 0.782, 0.830, 0.846, 0.850, 0.852, 0.858, 0.864, 0.880, 0.880, 0.880, 0.880, 0.880],
    "ch": [0.704, 0.703, 0.700, 0.694, 0.716, 0.740, 0.728, 0.748, 0.775, 0.815, 0.828, 0.842, 0.850, 0.856, 0.885, 0.902, 0.914, 0.938, 0.950, 0.956, 0.955, 0.957, 0.959, 0.960, 0.962],
}
ROWA = {
    #      F0    FO    FQ    FP    F2    FC    LE    BS    A0    AX    A1    HR    DF    RM    DR    B0    BX    B1    LR    TS    RC    R3    R2    R1    R0
    "lo": [.052, .052, .052, .052, .046, .040, .034, .028, .016, .016, .018, .008, .006, .006, .006, .016, .020, .020, .028, .034, .040, .042, .050, .050, .050],
    "li": [.034, .034, .034, .034, .030, .025, .020, .014, .008, .006, .004, .000, .000, .000, .000, .008, .012, .014, .018, .022, .024, .024, .042, .042, .042],
    "db": [.046, .046, .046, .052, .044, .036, .028, .018, .010, .014, .020, 0.027, 0.031, 0.031, 0.030, .020, .010, .012, .012, .013, .014, .014, .032, .032, .032],
    "cr": [.028, .028, .028, .036, .028, .020, .015, .009, .004, .006, .012, 0.021, 0.025, 0.025, 0.024, .012, .006, .007, .006, .006, .006, .006, .020, .020, .020],
    "wa": [.007, .007, .007, .010, .007, .004, .003, .002, .001, .002, .004, 0.003, 0.001, 0.001, 0.001, .004, .004, .003, .002, .002, .002, .002, .004, .004, .004],
    "sh": [.000, .000, .000, .001, .000, .000, .000, .000, .000, .002, .003, 0.003, 0.003, 0.003, 0.003, .002, .002, .003, .000, .000, .000, .000, .000, .000, .000],
    "le": [.012, .012, .014, .046, .042, .034, 0.012, .020, .022, .030, .022, .003, .001, .001, .001, .002, .002, .004, .006, .012, .052, .056, .060, .060, .060],
    "gb": [.014, .014, .017, .052, .048, .040, 0.016, .025, 0.056, .048, .028, .002, .000, .000, .000, .001, .002, .005, .010, .020, .064, .068, .072, .074, .074],
    "lt": [0.026, 0.026, 0.030, 0.070, 0.090, 0.070, 0.022, .034, 0.066, 0.083, 0.036, 0.003, 0.000, 0.002, 0.016, 0.070, 0.084, 0.066, 0.018, 0.013, 0.067, 0.071, 0.076, 0.078, 0.078],
    "tp": [0.032, 0.032, 0.036, 0.080, 0.110, 0.100, 0.024, .040, 0.080, 0.095, 0.052, 0.016, 0.011, 0.010, 0.040, 0.094, 0.108, 0.100, 0.064, 0.028, 0.074, 0.078, 0.083, 0.086, 0.086],
    "ch": [0.080, 0.080, 0.085, 0.110, 0.150, 0.140, 0.030, .054, 0.092, 0.110, 0.078, 0.044, 0.040, 0.040, 0.060, 0.108, 0.122, 0.114, 0.092, 0.062, 0.092, 0.092, 0.096, 0.098, 0.098],
}
ROWK = ["lo", "li", "db", "cr", "wa", "sh", "le", "gb", "lt", "tp", "ch"]
SUB = [2, 1, 2, 2, 2, 1, 1, 2, 2, 1]                               # segments between those rows
KINK = {"li", "sh", "le", "ch"}
NUP = 4                                                           # segments from "ch" up to the last row
RI = {}
_i = 0
for n_, k_ in zip(ROWK, SUB + [NUP]):
    RI[n_] = _i
    _i += k_
NR = _i + 1                                                       # rows of the ring; the last is the belt / bonnet edge
_kc = [CI[k] for k in KEYS]


def _col_s0(c):
    """A representative s of every dense column."""
    k = max(i for i, n in enumerate(NAMES) if CI[n] <= c)

    def v(i):
        n, s, _b, _k = COLS[i]
        if s is None:
            w = .255                                              # (at the opening's corners)
            return s_y({"A0": AXF - w, "AX": AXF, "A1": AXF + w, "BD": AXR - w - LIP, "B0": AXR - w, "BX": AXR, "B1": AXR + w, "BE": AXR + w + LIP}[n])
        return s(.6) if callable(s) else s
    if CI[NAMES[k]] == c:
        return v(k)
    return lerp(v(k), v(k + 1), (c - CI[NAMES[k]]) / COLS[k][3])


_colpos = [_col_s0(c) for c in range(NC)]
ZT = {r: Mono([(_colpos[c], z) for c, z in zip(_kc, ROWZ[r])]) for r in ROWK}
AT = {r: Mono([(_colpos[c], a) for c, a in zip(_kc, ROWA[r])]) for r in ROWK}
_cache = {}


def _section(s):
    k = round(s, 6)
    if k not in _cache:
        zk, ak = [ZT[r](s) for r in ROWK], [AT[r](s) for r in ROWK]
        i0, spans = 0, []
        for i in range(1, len(ROWK)):
            if ROWK[i] in KINK or i == len(ROWK) - 1:
                spans.append((zk[i], Mono([(zk[j], ak[j]) for j in range(i0, i + 1)])))
                i0 = i
        _cache[k] = spans
    return _cache[k]


ZW = .795                       # the edge of the rear wing's flat-topped bulge
RF = .425                       # the edge of the front wing's flare: a circle round the axle
TUCK = .034                     # how far the skin between the axles is drawn in, so that both wings stand out of it


def fall(t):
    """An edge at 0, then a hollow slope that runs out at 1."""
    return 1.0 if t <= 0 else max(0.0, 1 - t) ** 2


def rolled(d):
    """The lip round an opening: the skin falls back a little behind it."""
    return .007 * sm((d - RA - .008) / (LIP - .008))


def wings(y, z, a):
    """Depth a of the plain section with the wings in it."""
    tuck = sm((y + 1.04) / .46) * (1 - sm((y - 1.05) / .35))
    if tuck:
        a += TUCK * tuck * sm((z - .255) / .05) * (1 - sm((z - .80) / .14))
    if z > .3 and y < -.80:                                      # front: round the wheel
        d = math.hypot(y - AXF, z - ZC)
        wide = lerp(.075, .150, sm((y - AXF - .20) / .22) * sm((.70 - z) / .15))      # behind the wheel it runs out slowly, down to the sill
        return lerp(a, rolled(d) + .003, fall((d - RF) / wide))
    if z > .3 and y > .3:                                        # rear: from the door's rear part to the tail, straight along the top
        b = sm((y - .42) / .50) * (1 - sm((y - 1.60) / .38))
        d = math.hypot(y - AXR, z - ZC)
        q = .002 + .009 * max(0.0, (z - .60) / (ZW - .60)) ** 2 + rolled(d)
        return lerp(a, q, b * fall((z - ZW) / .046))
    return a


def scoop(y, z):
    """The hollow before the front wheel, under the bumper's shoulder."""
    y0 = -1.905 + .16 * (z - .28)
    t = (y - y0) / (-1.735 - y0)
    if not 0 < t < 1 or not .27 < z < .497:
        return 0.0
    return .024 * min(1.0, t / .16) * (1 - t) ** 1.2 * sm((z - .268) / .02) * sm((.497 - z) / .016)


def depth(s, y, z):
    """How far the skin lies inside the outline at arc length s, height z."""
    sp = _section(s)
    a = next((m for zt, m in sp if z <= zt), sp[-1][1])(z)
    if s > .8:
        a = wings(y, z, a) + (scoop(y, z) if y < -.80 else 0.0)
    return a


# ---- the ring's last row: bonnet edge, belt, boot edge ------------------------------------------------------------------
_ex = Spline(*zip(*[(-1.905, .700), (-1.76, .7080), (-1.56, .7180), (-1.30, .7290), (-1.05, .7370), (-.80, .7440), (-.66, .7500), (-.30, .7560), (.18, .7560), (.60, .7500), (1.00, .7350),
                    (1.43, .7110), (1.70, .6980), (1.90, .6900), (2.02, .683)]))
_ez = Spline(*zip(*[(-1.905, .7560), (-1.76, .7900), (-1.56, .8330), (-1.30, .8740), (-1.05, .8980), (-.80, .9120), (-.66, .9160), (-.30, .9200), (.18, .9340), (.60, .9560), (1.00, .9790),
                    (1.43, .9980), (1.70, 1.0060), (1.90, 1.0085), (2.02, 1.007)]))
# the line under the bonnet's front edge, which is also the head lamps' upper edge: it runs back from the grille to the wing (x along it, y, z)
EDGE = {"F0": (0, -2.212, .708), "FO": (.330, -2.196, .704), "FQ": (.362, -2.188, .699), "FP": (.394, -2.166, .692), "F2": (.560, -2.052, .716), "FC": (.706, -1.944, .742), "LE": (.777, -1.922, .726)}
_ek = [k for k in NAMES if k in EDGE]
EDGE_P = [Mono([(CI[k], EDGE[k][d]) for k in _ek]) for d in range(3)]
_ny = Mono([(0, -2.158), (.322, -2.143), (.385, -2.118), (.555, -2.004), (.700, -1.905)])
_nz = Mono([(0, .7320), (.322, .7285), (.385, .7230), (.555, .7420), (.700, .7575)])
NOSE_Y, NOSE_Z = (lambda x: _ny(abs(x))), (lambda x: _nz(abs(x)))
TAIL_Y = lambda x: 2.140 - .112 * (abs(x) / .680) ** 2.8
TAIL_Z = lambda x: 1.036 - .029 * (abs(x) / .680) ** 2.4


def edge_point(c):
    k = max(i for i, n in enumerate(NAMES) if CI[n] <= c)
    n, _s, (kind, v), seg = COLS[k]
    f = (c - CI[n]) / seg if seg else 0.0
    if f:
        kind2, v2 = COLS[k + 1][2]
        if kind == "n" and kind2 == "y":
            kind, v = "y", lerp(NOSE_Y(v), v2, f)
        elif kind == "y" and kind2 == "t":
            v = lerp(v, TAIL_Y(v2), f)
        else:
            v = lerp(v, v2, f)
    if kind == "n":
        return Vector((v, NOSE_Y(v), NOSE_Z(v)))
    if kind == "t":
        return Vector((v, TAIL_Y(v), TAIL_Z(v)))
    return Vector((_ex(v), v, _ez(v)))


# how full the round between the waist and the last row is: so that it arrives there with the slope of the bonnet / the boot lid
FULL = Mono([(_colpos[CI[k]], v) for k, v in (("F0", .55), ("FP", .55), ("F2", .50), ("FC", .50), ("LE", .55), ("BS", .55), ("A0", .55), ("A1", .55), ("HR", .52), ("DF", .45),
                                              ("RM", .40), ("DR", .42), ("B0", .55), ("B1", .72), ("LR", .78), ("TS", .80), ("RC", .85), ("R0", .85))])


def arch_point(ax, c0, cm, c1, row, c, out=0.0):
    """The arch's crown between its two upper corners (dense columns c0..c1), on the circle or 'out' outside it."""
    z = ZT[row](_colpos[c0]), ZT[row](_colpos[c1])
    t0 = math.pi - math.asin((z[0] - ZC) / RA)
    t1 = math.asin((z[1] - ZC) / RA)
    t = lerp(t0, t1, (c - c0) / (c1 - c0))
    return ax + (RA + out) * math.cos(t), ZC + (RA + out) * math.sin(t)


# axle, columns of the opening's upper corners and middle, the row it reaches up to
ARCH = ((AXF, CI["A0"], CI["AX"], CI["A1"], "gb"), (AXR, CI["B0"], CI["BX"], CI["B1"], "gb"))


def in_arch(c):
    return next((a for a in ARCH if a[1] <= c <= a[3]), None)


def col_s(c, z):
    """s of dense column c at height z on the lower rows; the columns beside an arch end on its circle."""
    k = max(i for i, n in enumerate(NAMES) if CI[n] <= c)

    def v(i):
        n, s, _b, _k = COLS[i]
        if s is None:
            ax, rad = (AXF if n[0] == "A" else AXR), RA + (LIP if n in ("BD", "BE") else 0)
            if n in ("AX", "BX"):
                return s_y(ax)
            zc = min(z, ZT["gb"](_colpos[CI[n]]))                # above the opening's corner the column runs straight up
            h = math.sqrt(max(0.0, rad * rad - (zc - ZC) ** 2))
            return s_y(ax - h if n in ("A0", "BD", "B0") else ax + h)
        return s(z) if callable(s) else s
    if CI[NAMES[k]] == c:
        return v(k)
    return lerp(v(k), v(k + 1), (c - CI[NAMES[k]]) / COLS[k][3])


# the panel the tail lamps sit in, seen from above: nearly flat across, then one round into the side, nowhere hollow
PANEL = Mono([(0, 2.2130), (.20, 2.2110), (.36, 2.2030), (.50, 2.1880), (.60, 2.1700), (.68, 2.1440), (.735, 2.1120), (.775, 2.0700), (.800, 2.0200), (.815, 1.9700), (.83, 1.92)])


def ring():
    """RING[r][c]: points of the ring (None inside the arches)."""
    G = [[None] * NC for _ in range(NR)]
    rch, rgb = RI["ch"], RI["gb"]

    def zrow(c):
        """The rows' heights at a column; on the rear wing they stand close to its edge on both sides."""
        w = sm((c - CI["RM"]) / 4)
        near = {"gb": lerp(.5, .78, w), "lt": lerp(.5, .32, w)}
        return [lerp(ZT[a](_colpos[c]), ZT[b](_colpos[c]), near[a] if q and a in near else q / k) for a, b, k in zip(ROWK, ROWK[1:], SUB) for q in range(k)] + [ZT["ch"](_colpos[c])]
    for c in range(NC):
        zs = zrow(c)
        ar = in_arch(c)
        inside = ar and ar[1] < c < ar[3]
        for r in range(rch + 1):
            z = zs[r]
            if ar and ar[0] == AXF and r >= rgb:                  # front: the rows lie round the wheel up to the flare's edge
                f = min(1.0, (r - rgb) / (RI["lt"] - rgb))
                y, z = arch_point(*ar, c, (RF - RA) * f)
                s = s_y(y)
                if r > RI["lt"]:
                    f = (r - RI["lt"]) / (rch - RI["lt"])
                    s, z = lerp(s, col_s(c, zs[rch]), f), lerp(z, zs[rch], f)
            elif inside:
                if r < rgb:
                    continue
                y, z0 = arch_point(*ar, c)
                f = (r - rgb) / (rch - rgb)
                if r <= RI["lt"]:
                    z = lerp(z0, zs[RI["lt"]], (r - rgb) / (RI["lt"] - rgb))
                s = lerp(s_y(y), col_s(c, zs[rch]), f)
            else:
                s = col_s(c, z)
            x, y, nx, ny = outline(s)
            a = depth(s, y, z)
            G[r][c] = Vector((x - nx * a, y - ny * a, z))
            if r >= rgb and c >= CI["TS"]:                       # the tail panel: its own line across the car, leaning forward
                w = sm((c - CI["TS"]) / 2)
                q = Vector((G[r][c].x, PANEL(G[r][c].x) - .085 * max(0.0, z - .72) ** 1.15, z))
                G[r][c] = G[r][c].lerp(q, w)
        # the front: bonnet's edge and the lamps' faces
        if c <= CI["LE"]:
            top_ = Vector(tuple(m(c) for m in EDGE_P))
            G[rch][c] = top_
            if c >= CI["FP"]:
                g0 = G[rgb][c]
                for r in range(rgb + 1, rch):
                    f = (zs[r] - zs[rgb]) / (zs[rch] - zs[rgb])
                    d = (top_ - g0)
                    n = Vector((outline(_colpos[c])[2], outline(_colpos[c])[3], .35)).normalized()
                    G[r][c] = g0 + d * f + n * .010 * 4 * f * (1 - f) * min(1.0, (CI["LE"] - c) / 3)
        P, E = G[rch][c], edge_point(c)
        mid = (P + E) * 0.5
        box = Vector((P.x, P.y, E.z))
        C = mid.lerp(box, FULL(_colpos[c]))
        for j in range(1, NUP + 1):
            t = j / NUP
            G[rch + j][c] = P * (1 - t) ** 2 + C * (2 * t * (1 - t)) + E * (t * t)
    rlt = RI["lt"]
    net = [[G[r][c] for c in range(CI["LE"], CI["A0"] + 1)] for r in range(rgb, NR)]        # between the head lamp and the wheel there is no edge
    print("FAIR behind the lamp: %.4f" % fair(net + [list(q) for q in zip(*net)], net[0] + net[-1] + [p for r in net for p in (r[0], r[-1])], .01, (0,)))
    for c0, c1, k0, k1, keep in ((CI["BS"], CI["DF"] + 2, 1, 3, .3), (CI["DR"] - 2, CI["TS"], 3, 2, .8)):
        # the rows crowd together over the wheels: what is left of ripples is made fair, on either side of the wings' edge, sideways only
        for r0, r1 in ((rgb, rlt), (rlt, NR - 1)):
            net = [[G[r][c] for c in range(c0, c1 + 1)] for r in range(r0, r1 + 1)]
            lines = net + [list(q) for q in zip(*net)]
            stay = net[0] + net[-1] + [p for r in net for p in r[:k0] + r[-k1:]]
            print("FAIR columns %d-%d: moved by up to %.4f" % (c0, c1, fair(lines, stay, keep, (0,))))
    return G


# ---- top ----------------------------------------------------------------------------------------------------------------
HOOD_Z = Spline(*zip(*[(-2.158, .7320), (-2.08, .7660), (-1.95, .8060), (-1.75, .8530), (-1.50, .8980), (-1.25, .9300), (-1.05, .9470), (-.965, .9510)]))
ROOF_Z = Spline(*zip(*[(-.250, 1.300), (-.16, 1.3200), (-.02, 1.3400), (.15, 1.3520), (.32, 1.3560), (.52, 1.3525), (.70, 1.3430), (.905, 1.3180)]))
# the roof's edge (x, z): a hand above the glass, so the roof between the two edges is nearly flat
ROOF_E = Spline(*zip(*[(-.180, (.5330, 1.2720)), (-.100, (.5310, 1.2930)), (0.00, (.5280, 1.3100)), (.150, (.5250, 1.3230)), (.320, (.5230, 1.3280)), (.520, (.5220, 1.3240)),
                       (.700, (.5220, 1.3120)), (.885, (.5240, 1.2860))]))
DECK_Z = Spline(*zip(*[(1.645, 1.0520), (1.80, 1.0530), (1.98, 1.0480), (2.140, 1.0360)]))
TOPY = {"WT": -.180, "RM": .130, "BF": .385, "DR": .500, "BD": .735, "B0": .760, "BX": .885}         # the roof's edge over the belt's columns
JS = list(range(NX, CI["RC"] + 1))                                                          # the ring's columns along the side: the top's rows
CREASE = CI["FP"]                                                                          # the bonnet's crease runs along this column
LID = CI["R0"] - CI["R1"]                                                                 # ... and the boot lid's side gap along this one
_t0 = [i / 4 * .460 for i in range(4)] + [.460, .5086, .550] + [lerp(.550, .793, k / 3) for k in (1, 2, 3)] + [lerp(.793, 1, k / 3) for k in (1, 2)] + [1.0]          # at the nose
_t1 = [i / 6 * .810 for i in range(7)] + [.838, .866, .894, .930, .965, 1.0]                 # at the bonnet's rear
_t2 = [i / 6 * .800 for i in range(7)] + [.823, .846, .870, .893, .9165, 1.0]                # over the cabin: the last strip is the pillar
_t3 = [i / 6 * .905 for i in range(7)] + [.920, .935, .950, .965, .982, 1.0]                 # behind the rear window
_t4 = [abs(COLS[NAMES.index("R0")][2][1])] + [None] * 12
_t4 = [i / 6 * .7868 for i in range(7)] + [lerp(.7868, .8412, k / 3) for k in (1, 2, 3)] + [.8971, .9486, 1.0]         # at the tail
assert len(_t0) == NX + 1 and len(_t4) == NX + 1, (len(_t0), len(_t4), NX)


def col_t(i, y):
    """Share of the half width at which column i runs at y."""
    u = lerp(_t0[i], _t1[i], sm((y + 2.10) / 1.10) * .5 + .5 * max(0.0, min(1.0, (y + 2.10) / 1.10)))
    u = lerp(u, _t2[i], sm((y + .80) / .10))
    if y > 1.43:
        u = lerp(u, _t3[i], sm((y - 1.43) / .16))
        u = lerp(u, _t4[i], max(0.0, min(1.0, (y - 1.62) / .40)))
    return u


def hood_rear(t):
    return -.965 + .165 * t ** 2.8


def screen_foot(t):
    return -.900 + .145 * t ** 2.7, .938 - .022 * t ** 2.2


def screen_head(t):
    return -.250 + .070 * t ** 2.2


def roof_rear(t):
    return .905 - .020 * t ** 2


def back_foot(t):
    return 1.645 - .215 * t ** 2.7, 1.052 - .054 * t ** 3.2


def crown_z(zc, ze, t, p):
    return zc + (ze - zc) * t ** p


def key_of(c):
    k = max(i for i, n in enumerate(NAMES) if CI[n] <= c)
    n = NAMES[k]
    return n, (c - CI[n]) / COLS[k][3] if COLS[k][3] else 0.0


def top_edge_y(c):
    """y of the roof's edge over dense column c (between the screens' upper corners)."""
    n, f = key_of(c)
    if f == 0:
        return TOPY[n]
    return lerp(TOPY[n], TOPY[NAMES[NAMES.index(n) + 1]], f)


def bonnet_z(t, k, ze):
    """The bonnet over share t of the half width, k from its front edge to its rear: raised between two creases, falling to the wings outside them."""
    zc = HOOD_Z(lerp(-2.158, -.965, k))
    tc = lerp(_t0[CREASE], _t1[CREASE], k)
    drop = zc - ze
    q = lerp(.34, .22, k) * drop                                 # how much of the fall lies inside the crease
    if t <= tc:
        return zc - q * (t / tc) ** 2.4
    u = (t - tc) / (1 - tc)
    return zc - q - (drop - q) * (1.6 * u - .6 * u * u)


def top(G):
    """TOP[j][i]: j over JS (the ring's side columns), i from the middle out."""
    last = NR - 1
    c_hr, c_wb, c_wt, c_bx, c_b1, c_rc = (CI[k] for k in ("HR", "WB", "WT", "BX", "B1", "RC"))
    T = []
    for c in JS:
        E = G[last][c]
        row = []
        for i in range(NX + 1):
            if c <= c_hr:                                                                   # bonnet
                k = (E.y - NOSE_Y(.700)) / (hood_rear(1) - NOSE_Y(.700))
                t = col_t(i, lerp(-2.10, -1.0, k))
                y0 = NOSE_Y(t * .700)
                y = lerp(y0, hood_rear(t), k)
                z = bonnet_z(t, k, E.z)
                z += (NOSE_Z(t * .700) - bonnet_z(t, 0, NOSE_Z(.700))) * (1 - k) ** 4
                x = E.x * t
            elif c <= c_wt:                                                                 # windscreen
                k = (E.y + .755) / (.755 - .160)
                t = col_t(i, -.70 + .5 * k)
                y0, z0 = screen_foot(t)
                y1 = screen_head(t)
                z1 = crown_z(ROOF_Z(-.250), ROOF_E(-.180)[1], t, 2.5)
                b = 4 * k * (1 - k)
                x = (lerp(.7465, ROOF_E(-.180)[0], k) + .008 * b) * t
                y = lerp(y0, y1, k) - .006 * b
                z = lerp(z0, z1, k) + .010 * b
            elif c <= c_bx:                                                                 # roof
                ye = top_edge_y(c)
                k = (ye - TOPY["WT"]) / (TOPY["BX"] - TOPY["WT"])
                t = col_t(i, 0)
                y = lerp(screen_head(t), roof_rear(t), k)
                xe, ze = ROOF_E(ye)
                x = xe * t
                z = crown_z(ROOF_Z(lerp(-.250, .905, k)), ze, t, 2.8)
            elif c <= c_b1:                                                                 # rear window
                k = (c - c_bx) / (c_b1 - c_bx)
                t = col_t(i, 1.0)
                y0, z0 = roof_rear(t), crown_z(ROOF_Z(.905), ROOF_E(.885)[1], t, 2.8)
                y1, z1 = back_foot(t)
                b = 4 * k * (1 - k)
                x = (lerp(ROOF_E(.885)[0], .711, k) + .006 * b) * t
                y = lerp(y0, y1, k) + .004 * b
                z = lerp(z0, z1, k) + lerp(.012, .006, t * t) * b
            else:                                                                           # boot deck
                k = (E.y - back_foot(1)[0]) / (TAIL_Y(.680) - back_foot(1)[0])
                t = col_t(i, lerp(1.43, 2.03, k))
                y = lerp(back_foot(t)[0], TAIL_Y(t * .680), k)
                x = E.x * t
                zf = crown_z(DECK_Z(lerp(1.645, 2.140, k)), E.z, t, 2.8)
                z = zf + (back_foot(t)[1] - crown_z(DECK_Z(1.645), G[last][c_b1].z, t, 2.8)) * (1 - k) ** 3
                z += (TAIL_Z(t * .680) - crown_z(DECK_Z(2.140), TAIL_Z(.680), t, 2.8)) * k ** 3
            row.append(Vector((x, y, z)))
        # borders exactly on the ring where the two meet
        if c <= c_wb or c >= c_b1:
            row[NX] = E.copy()
        if c == NX:
            row = [G[last][i].copy() for i in range(NX + 1)]
        if c == c_rc:
            row = [G[last][CI["R0"] - i].copy() for i in range(NX + 1)]
        T.append(row)
    # the roof's edge runs round the screens' upper corners in a curve, not a corner
    for mid, w in ((c_wt, 2), (c_bx, 2)):
        for _ in range(2):
            e = {c: T[c - NX][NX].copy() for c in range(mid - w - 1, mid + w + 2)}
            for c in range(mid - w, mid + w + 1):
                d = (e[c - 1] + e[c + 1]) * .5 - e[c]
                d *= .4 * (1 - abs(c - mid) / (w + 1))
                for i in range(NX + 1):
                    T[c - NX][i] += d * (i / NX) ** 8
    return T


SK = 7                                                                                     # rows of the side windows' patch


def side(G, T):
    """SIDE[k][c - c_wb]: from the belt (k 0) to the roof's edge (k SK - 1) over the columns between the screens' feet."""
    c0, c1 = CI["WB"], CI["B1"]
    last = NR - 1
    S = [[None] * (c1 - c0 + 1) for _ in range(SK)]
    for c in range(c0, c1 + 1):
        A, B = G[last][c], T[c - NX][NX]
        h = (B - A).length
        lo, hi = min(.014, .12 * h), h - min(.040, .30 * h)
        ts = [0.0] + [lerp(lo, hi, j / (SK - 3)) / h if h > 1e-6 else 0.0 for j in range(SK - 2)] + [1.0]
        for k, t in enumerate(ts):
            b = 4 * t * (1 - t) * min(.014, .06 * h)
            S[k][c - c0] = A.lerp(B, t) + Vector((b * .85, 0, b * .5))
    return S
