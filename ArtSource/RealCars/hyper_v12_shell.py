"""
The outer skin of the mid-engined V12 hybrid of 2013 (hyper-v12) as one structured grid of quads, read off a scaled four-view drawing
(200.7 px a metre) and photographs: 4702 x 1992 x 1116 mm, wheelbase 2650. Blender axes: Z up, nose -Y, the car's left +X.

Three patches share their border points:
  ring    round the car from the nose's middle to the tail's. Its rows are the car's own long lines: foot, the scoop's lower edge, its floor,
          its upper edge (at the nose the lip over the mouth, over the wheels the arches' edge, at the tail the deck's edge), the wing's crest,
          the valley beside it, and last the bonnet's edge / the windscreen's / the belt / the engine cover's
  top     bonnet, windscreen, roof, engine cover: columns from the middle out
  side    the side window between the belt and the roof's edge
What has no plain formula (the nose's top, the rear deck) is a thin plate bent over points of the drawing (Plate).
"""
import math
import numpy as np
from mathutils import Vector
from cargrid import Mono, Outline, Spline, fair, lerp, sm

AXF, AXR = -1.325, 1.325
WR = .340                                                          # the real tyres are .320 and .357: the game wants four alike
ZF, RF = .340, .368                                                # the wheel openings: centre height, radius
ZR, RR = .345, .390


class Plate:
    """The smoothest height over a plan through given points (x, y, z), alike on both sides of the car."""

    def __init__(self, pts, soft=1e-5):
        P = {}
        for x, y, z in pts:
            for s in ((1, -1) if abs(x) > 1e-6 else (1,)):
                P[(round(s * x, 4), round(y, 4))] = z
        self.p = np.array(list(P))
        z = np.array(list(P.values()))
        n = len(z)
        K = self._u(self.p[:, None, :] - self.p[None, :, :]) + soft * np.eye(n)
        Q = np.hstack([np.ones((n, 1)), self.p])
        A = np.block([[K, Q], [Q.T, np.zeros((3, 3))]])
        self.w = np.linalg.solve(A, np.concatenate([z, np.zeros(3)]))

    @staticmethod
    def _u(d):
        r2 = (d ** 2).sum(-1)
        return .5 * r2 * np.log(np.maximum(r2, 1e-12))

    def __call__(self, x, y):
        q = np.array((x, y))
        return float(self._u(q[None] - self.p) @ self.w[:-3] + self.w[-3] + self.w[-2] * x + self.w[-1] * y)


class Line:
    """A long line of the car: x and z over y."""

    def __init__(self, *pts):
        y = [p[0] for p in pts]
        self.c = Spline(y, [(p[1], p[2]) for p in pts])
        self.y0, self.y1 = y[0], y[-1]
        self.knots = [Vector((p[1], p[0], p[2])) for p in pts]

    def __call__(self, y):
        x, z = self.c(max(self.y0, min(self.y1, y)))
        return Vector((x, y, z))


# ---- plan at the widest line, nose's middle to tail's ---------------------------------------------------------------------
_O = [(0, -2.525), (.10, -2.510), (.20, -2.476), (.30, -2.434), (.40, -2.384), (.50, -2.327), (.60, -2.260), (.70, -2.176), (.78, -2.086), (.843, -1.985),
      (.890, -1.880), (.925, -1.770), (.950, -1.660), (.968, -1.540), (.980, -1.420), (.985, -1.300), (.984, -1.180), (.978, -1.060), (.968, -.940), (.959, -.800), (.955, -.620),
      (.956, -.350), (.961, -.080), (.969, .200), (.979, .450), (.988, .700), (.994, .950), (.996, 1.200), (.996, 1.450), (.992, 1.600), (.977, 1.720), (.945, 1.825),
      (.895, 1.910), (.830, 1.970), (.750, 2.010), (.650, 2.043), (.500, 2.078), (.300, 2.103), (.150, 2.112), (0, 2.115)]
_plan = Outline(_O, nose=1.05, tail=1.05, side=(.85, .80))
SMAX, outline, s_y, s_nose, s_tail = _plan.max, _plan.at, _plan.s_y, _plan.s_nose, _plan.s_tail

# ---- columns: name, segments to the next ----------------------------------------------------------------------------------
COLS = [("N0", 4), ("NC", 5), ("HC", 2), ("C4", 2), ("M", 2), ("C6", 2), ("C7", 2), ("C8", 2), ("C9", 2), ("A0", 7), ("AX", 7), ("A1", 1), ("FE", 1), ("VE", 2), ("V2", 3), ("V3", 3), ("V4", 3),
        ("DR", 2), ("IN", 2), ("IE", 2), ("P1", 2), ("B0", 7), ("BX", 7), ("B1", 2), ("LP", 2), ("LO", 3), ("H", 2), ("H2", 4), ("R0", 0)]
NAMES = [c[0] for c in COLS]
CI, _i = {}, 0
for _n, _k in COLS:
    CI[_n] = _i
    _i += _k
NC = _i + 1
NX = CI["HC"]
assert NX == CI["R0"] - CI["LO"], (NX, CI["R0"] - CI["LO"])

ROWK = ["lo", "m0", "m1", "sl", "sb", "su", "sh", "cr", "ci", "va", "la"]
SUB = [1, 2, 2, 3, 3, 2, 2, 2, 2, 3]
RI, _i = {}, 0
for _n, _k in zip(ROWK, SUB + [0]):
    RI[_n] = _i
    _i += _k
NR = _i + 1
ARCH = ((AXF, CI["A0"], CI["AX"], CI["A1"], "su"), (AXR, CI["B0"], CI["BX"], CI["B1"], "su"))


def in_arch(c):
    return next((a for a in ARCH if a[1] < c < a[3]), None)


def along(tab):
    """{column name: value} -> f(dense column), straight between them."""
    ks = sorted((CI[n], v) for n, v in tab.items())
    return lambda c: np.interp(c, [k for k, _v in ks], [v for _k, v in ks])


def flow(tab):
    """The same, bending without a kink."""
    m = Mono(sorted((CI[n], v) for n, v in tab.items()))
    return lambda c: m(c)


# ---- the lower rows: height and inset from the plan ----------------------------------------------------------------------
_sn = lambda x: s_nose(x)
# by arc length: nose x = 0, .3, .6, .74, corner, side, ... (the front, up to the wing's trailing edge)
_st = [0.0, _sn(.05), _sn(.12), _sn(.30), _sn(.60), _sn(.74), _sn(.843), s_y(-1.80), s_y(-1.62), s_y(-1.325), s_y(-1.05), s_y(-.90)]
FZ = {"lo": (.205, .205, .205, .205, .200, .182, .166, .158, .154, .146, .138, .136), "m0": (.240, .240, .240, .240, .238, .228, .218, .212, .210, .205, .200, .200),
      "m1": (.300, .300, .303, .303, .308, .306, .300, .295, .295, .300, .310, .320), "sl": (.352, .352, .360, .360, .372, .376, .380, .390, .410, .450, .500, .530),
      "sb": (.382, .382, .398, .398, .417, .430, .446, .465, .485, .505, .528, .542), "su": (.402, .402, .421, .421, .443, .464, .489, .518, .537, .548, .555, .556)}
FA = {"lo": (.062, .062, .155, .155, .165, .150, .110, .066, .050, .045, .042, .042), "m0": (.052, .052, .125, .125, .135, .118, .080, .046, .036, .032, .030, .030),
      "m1": (.036, .036, .080, .080, .085, .075, .050, .028, .022, .018, .016, .015), "sl": (.022, .022, .040, .040, .042, .036, .024, .014, .010, .008, .005, .003),
      "sb": (.013, .013, .013, .013, .014, .013, .009, .005, .004, .003, .002, .002), "su": (0,) * 12}
# x of the widest line less this, and height, over y (from the wing's trailing edge back to the rear wheel and on to the lamp)
_low = {
    "lo": ([(-.90, .042), (-.5, .040), (.5, .042), (1.0, .040), (1.55, .040), (1.9, .045)], [(-.90, .136), (.9, .134), (1.70, .140), (1.9, .146)]),
    "m0": ([(-.90, .030), (-.5, .024), (.5, .028), (1.0, .028), (1.55, .028), (1.9, .035)], [(-.90, .200), (-.5, .185), (.5, .195), (1.0, .200), (1.70, .230), (1.9, .238)]),
    "m1": ([(-.90, .015), (-.5, .008), (.5, .012), (1.0, .014), (1.55, .012), (1.9, .020)], [(-.90, .320), (-.65, .270), (-.4, .240), (.0, .245), (.5, .290), (1.0, .330), (1.55, .440), (1.70, .500), (1.9, .570)]),
    "sl": ([(-.90, .003), (-.5, .003), (.5, .002), (1.0, .002), (1.55, .002), (1.9, .002)],
           [(-.90, .530), (-.80, .476), (-.70, .418), (-.60, .362), (-.50, .318), (-.40, .293), (-.30, .286), (-.10, .297), (.10, .326), (.30, .369), (.50, .413), (.70, .452), (.98, .505), (1.55, .634), (1.9, .708)])}
LOW = {k: (Mono(a), Spline(*zip(*z)) if k == "sl" else Mono(z)) for k, (a, z) in _low.items()}

# ---- the long lines above, (y, x, z) ----------------------------------------------------------------------------------------
FLOOR = Line((-.90, .742, .572), (-.72, .752, .520), (-.45, .775, .462), (-.13, .796, .452), (.17, .806, .455), (.375, .812, .440), (.44, .85, .434))
SCOOP = Line((-.90, .738, .628), (-.72, .782, .657), (-.45, .833, .678), (-.28, .863, .686), (-.13, .890, .684), (.0, .918, .670), (.10, .937, .640), (.20, .954, .596), (.30, .967, .546), (.41, .977, .490), (.50, .982, .450), (.535, .984, .444))
SH = Line((-1.86, .884, .560), (-1.72, .920, .613), (-1.58, .945, .666), (-1.45, .957, .702), (-1.325, .962, .722), (-1.20, .960, .720), (-1.08, .956, .700), (-.955, .950, .650))
CR = Line((-2.0, .755, .556), (-1.9, .797, .599), (-1.8, .828, .640), (-1.7, .851, .676), (-1.6, .867, .706), (-1.5, .878, .729), (-1.4, .885, .743), (-1.3, .888, .749), (-1.2, .887, .745), (-1.1, .884, .729), (-.99, .880, .694))
CIN = Line((-2.0, .640, .575), (-1.9, .660, .612), (-1.8, .680, .647), (-1.7, .698, .679), (-1.6, .715, .705), (-1.5, .733, .725), (-1.4, .750, .737), (-1.3, .765, .740), (-1.2, .777, .735), (-1.1, .787, .720), (-1.01, .796, .695))
VA = Line((-2.0, .540, .580), (-1.9, .549, .611), (-1.8, .553, .637), (-1.6, .565, .671), (-1.4, .598, .689), (-1.2, .656, .691), (-1.1, .695, .686), (-1.02, .717, .682))
LA = Line((-2.268, .300, .508), (-2.15, .345, .550), (-2.0, .400, .600), (-1.8, .470, .660), (-1.65, .515, .696), (-1.5, .533, .722), (-1.37, .517, .738), (-1.262, .490, .746))
GLASS = Line((-1.262, .490, .746), (-1.2, .530, .747), (-1.1, .589, .743), (-1.0, .634, .738), (-.90, .664, .736))                     # the windscreen's edge on the body
BELT = Line((-.90, .664, .736), (-.72, .692, .747), (-.45, .711, .766), (-.28, .714, .780), (-.12, .708, .798), (.0, .697, .820), (.10, .675, .850), (.20, .640, .884), (.265, .605, .904),
            (.36, .553, .940), (.44, .512, .968), (.52, .474, .988), (.60, .446, .992), (.70, .424, .981), (.80, .404, .966), (1.0, .360, .934), (1.2, .314, .901), (1.4, .264, .871), (1.56, .220, .850), (1.66, .186, .838))
QSH = Line((-.90, .724, .652), (-.72, .765, .682), (-.45, .814, .704), (-.13, .868, .714), (.05, .916, .706), (.215, .957, .670), (.40, .981, .630), (.60, .988, .655), (.80, .991, .715), (1.0, .991, .765), (1.15, .990, .792), (1.325, .989, .805),
           (1.55, .980, .796), (1.70, .955, .789), (1.86, .895, .787))
QCR = Line((-.91, .710, .682), (-.72, .747, .704), (-.45, .794, .727), (-.13, .840, .745), (.05, .880, .752), (.235, .918, .752), (.40, .938, .755), (.60, .940, .790), (.80, .927, .826), (1.0, .915, .853), (1.325, .898, .877), (1.55, .884, .864), (1.70, .866, .847), (1.86, .826, .824))
QCI = Line((-.92, .695, .703), (-.72, .729, .720), (-.45, .767, .743), (-.13, .802, .769), (.05, .820, .787), (.245, .820, .805), (.42, .800, .822), (.60, .790, .826), (.80, .770, .833), (1.0, .750, .845), (1.325, .715, .861), (1.55, .680, .846), (1.75, .630, .820))
QVA = Line((-.92, .680, .720), (-.72, .711, .735), (-.45, .739, .756), (-.13, .756, .786), (.05, .752, .812), (.255, .712, .850), (.43, .662, .873), (.60, .628, .872), (.80, .592, .845), (1.0, .545, .830), (1.2, .490, .822), (1.4, .440, .816), (1.60, .390, .812), (1.75, .340, .811))
ROOF = Line((-.90, .664, .736), (-.80, .659, .803), (-.70, .645, .863), (-.60, .627, .917), (-.50, .608, .961), (-.40, .589, .994), (-.30, .573, 1.017), (-.15, .554, 1.033), (.05, .535, 1.036), (.20, .519, 1.028), (.35, .496, 1.014), (.48, .472, 1.001), (.60, .446, .992))
# the middle line over the windscreen, the roof and the engine
SIL = Spline(*zip(*[(-1.51, .728), (-1.40, .760), (-1.20, .812), (-1.00, .874), (-.80, .952), (-.60, 1.025), (-.50, 1.056), (-.40, 1.081), (-.30, 1.099), (-.20, 1.110), (-.10, 1.115), (0, 1.1155), (.20, 1.106), (.40, 1.081), (.60, 1.045),
                    (.80, 1.002), (1.0, .958), (1.2, .917), (1.4, .881), (1.6, .851), (1.8, .828)]))
SEAM = Spline(*zip(*[(0, (-2.345, .488)), (.10, (-2.338, .490)), (.20, (-2.312, .497)), (.30, (-2.268, .508))]))                     # the bonnet's front edge: y, z over x
EDGE = Spline(*zip(*[(0, (2.092, .817)), (.2, (2.082, .812)), (.4, (2.050, .793)), (.55, (2.008, .770)), (.655, (1.962, .748))]))   # the deck's edge

# ---- the nose's top and the rear deck, bent over the drawing's points -------------------------------------------------------
_lip = []
for _x in (0, .1, .2, .3, .4, .5, .6, .7, .78, .843):
    _s = _sn(_x) if _x else 0.0
    _q = outline(_s)
    _lip.append((_q[0], _q[1], float(np.interp(_s, _st, FZ["su"])) + .006))
_pts = list(_lip) + [(x, *SEAM(x)) for x in (0, .1, .2, .3)]
_pts += [(.50, -2.165, .521), (.63, -2.105, .530)]                 # the seam runs on to the lamp
_pts += [(LA(y).x * k, y, LA(y).z + d) for y in (-2.15, -2.0, -1.8, -1.65, -1.5, -1.37) for k, d in ((1, 0), (.62, .004))]
for _l in (CR, CIN, VA):
    _pts += [(p.x, p.y, p.z) for p in _l.knots]
_pts += [(p.x, p.y, p.z) for p in GLASS.knots] + [(0, -1.51, .738), (.25, -1.47, .740)]
NOSE = Plate(_pts, 2e-4)
_pts = [(x, *EDGE(x)) for x in (0, .1, .2, .3, .4, .5, .6, .655)] + [(0, 1.80, .828), (.10, 1.775, .829), (.150, 1.72, .833)]
for _l in (QCR, QCI, QVA, BELT):
    _pts += [(p.x, p.y, p.z) for p in _l.knots if p.y > .55]
_pts += [(.775, 1.915, .815)]
DECK = Plate(_pts, 1e-4)

# where the columns meet the rows: y on the side, for the front's rows above the lip
YY = {"cr": along(dict(C7=-1.99, C8=-1.87, C9=-1.74, A0=-1.60, AX=-1.325, A1=-1.10, FE=-.99)),
      "ci": along(dict(C7=-1.96, C8=-1.83, C9=-1.70, A0=-1.56, AX=-1.305, A1=-1.09, FE=-1.01)),
      "va": along(dict(C7=-1.90, C8=-1.77, C9=-1.64, A0=-1.52, AX=-1.285, A1=-1.08, FE=-1.02)),
      "sh": along(dict(C7=-2.06, C8=-1.93, C9=-1.80, A0=-1.65, AX=-1.325, A1=-1.02, FE=-.955)),
      "la": along(dict(HC=-2.268, C4=-2.16, M=-2.05, C6=-1.93, C7=-1.81, C8=-1.69, C9=-1.57, A0=-1.46, AX=-1.262, A1=-1.045, FE=-.975, VE=-.90))}
SHARE = {"sh": .05, "cr": .30, "ci": .55, "va": .78}
_wl = along(dict(N0=0, M=0, C6=.15, C7=.6, C8=1, FE=1))
LIP_S = along(dict(N0=0.0, NC=_sn(.066), HC=_sn(.33), C4=_sn(.46), M=_sn(.585), C6=_sn(.70), C7=_sn(.80), C8=s_y(-1.93), C9=s_y(-1.80), A0=s_y(-1.655)))
# the mouth's end leans outward down to the foot, the columns behind it stand up again by and by
FOOT_S = along(dict(N0=0.0, NC=_sn(.066), HC=_sn(.36), C4=_sn(.55), M=_sn(.765), C6=_sn(.835), C7=s_y(-1.915), C8=s_y(-1.83), C9=s_y(-1.745), A0=s_y(-1.690)))
# y of the columns from the wing's trailing edge back, on each key row
AFT = {"lo": dict(VE=-.885, V2=-.72, V3=-.45, V4=-.16, DR=.070, IN=.32, IE=.54, P1=.76), "m0": dict(VE=-.885, V2=-.72, V3=-.45, V4=-.16, DR=.088, IN=.32, IE=.54, P1=.76),
       "m1": dict(VE=-.885, V2=-.72, V3=-.45, V4=-.15, DR=.106, IN=.33, IE=.54, P1=.76), "sl": dict(VE=-.885, V2=-.72, V3=-.45, V4=-.14, DR=.130, IN=.362, IE=.535, P1=.76),
       "sb": dict(VE=-.880, V2=-.72, V3=-.45, V4=-.13, DR=.166, IN=.382, IE=.535, P1=.76), "su": dict(VE=-.885, V2=-.72, V3=-.45, V4=-.12, DR=.200, IN=.412, IE=.535, P1=.76),
       "sh": dict(VE=-.89, V2=-.72, V3=-.45, V4=-.12, DR=.215, IN=.42, IE=.56, P1=.78, B0=.98, BX=1.325, B1=1.56, LP=1.72, LO=1.86),
       "cr": dict(VE=-.90, V2=-.72, V3=-.45, V4=-.12, DR=.235, IN=.42, IE=.57, P1=.79, B0=1.0, BX=1.325, B1=1.56, LP=1.71, LO=1.86),
       "ci": dict(VE=-.90, V2=-.72, V3=-.45, V4=-.12, DR=.245, IN=.42, IE=.58, P1=.79, B0=1.02, BX=1.32, B1=1.54, LP=1.67, LO=1.80),
       "va": dict(VE=-.90, V2=-.72, V3=-.45, V4=-.12, DR=.256, IN=.42, IE=.59, P1=.80, B0=1.03, BX=1.315, B1=1.52, LP=1.63, LO=1.74),
       "la": dict(VE=-.90, V2=-.72, V3=-.45, V4=-.12, DR=.265, IN=.42, IE=.60, P1=.80, B0=1.04, BX=1.31, B1=1.50, LP=1.585, LO=1.66)}
AFTY = {k: along(v) for k, v in AFT.items()}
STRIP = .024                                                       # the black line from the scoop to the rear wheel and on to the lamp

# the tail, by columns from the lamp's outer edge to the middle: (x, z) on the lower rows; the plan gives y
TX = {"lo": dict(LO=.905, H=.835, H2=.610, R0=0), "m0": dict(LO=.915, H=.828, H2=.600, R0=0), "m1": dict(LO=.915, H=.700, H2=.500, R0=0), "sl": dict(LO=.905, H=.648, H2=.470, R0=0),
      "sb": dict(LO=.905, H=.655, H2=.470, R0=0), "su": dict(LO=.905, H=.655, H2=.470, R0=0)}
TZ = {"lo": dict(LO=.150, H=.146, H2=.142, R0=.142), "m0": dict(LO=.240, H=.236, H2=.230, R0=.230), "m1": dict(LO=.560, H=.588, H2=.600, R0=.600), "sl": dict(LO=.701, H=.692, H2=.692, R0=.692)}
TI = {"lo": .060, "m0": .036, "m1": .012, "sl": 0.0}                 # how far in from the plan
_tz = {k: flow(v) for k, v in TZ.items()}


def tail_x(k, c):
    return float(along(TX[k])(c))


def lower_front(c):
    """The seven lower key points of a column at the nose or the front wheel."""
    out = []
    for i, k in enumerate(ROWK[:6]):
        s = lerp(FOOT_S(c), LIP_S(c), [0, .14, .38, .62, .84, 1][i]) if c <= CI["A0"] else None
        if c > CI["A0"]:                                           # A1, FE
            z = FZ[k][-2] if c == CI["A1"] else FZ[k][-1]
            y = AXF + math.sqrt(max(0, RF ** 2 - (z - ZF) ** 2)) if c == CI["A1"] else lerp(-.905, -.900, i / 5)
            s = s_y(y)
        a = float(np.interp(s, _st, FA[k]))
        z = float(np.interp(s, _st, FZ[k]))
        if c == CI["A0"]:
            s = s_y(AXF - math.sqrt(max(0, RF ** 2 - (z - ZF) ** 2)))
        x, y, nx, ny = outline(s)
        out.append(Vector((x - nx * a, y - ny * a, z)))
    if c == 0:
        for p in out:
            p.x = 0.0
    return out


def upper_front(c, su):
    E = la(c)
    out = []
    for k in ("sh", "cr", "ci", "va"):
        t = SHARE[k]
        a = Vector((lerp(su.x, E.x, t), lerp(su.y, E.y, t), 0))
        a.z = NOSE(a.x, a.y)
        if k == "sh":
            a.z = lerp(su.z, a.z, .92)
        w = float(_wl(c))
        if w > 0:
            y = float(YY[k](c))
            ln = dict(sh=SH, cr=CR, ci=CIN, va=VA)[k]
            b = ln(y) if y >= ln.y0 else ln(ln.y0) + Vector((0, y - ln.y0, 0))
            if k == "sh" and y < SH.y0:
                b = a
            elif k != "sh":
                b.z = NOSE(b.x, b.y)
            a = a.lerp(b, w)
            if k != "sh":
                a.z = NOSE(a.x, a.y)
        out.append(a)
    return out


def la(c):
    """The ring's last row."""
    if c <= NX:
        x = [0, .026, .056, .080, .105, .145, .185, .225, .264, .300][c]
        y, z = SEAM(x)
        return Vector((x, y, z))
    if c >= CI["LO"]:
        return Vector(REAR_END[c - CI["LO"]])
    y = float(YY["la"](c)) if c <= CI["VE"] else float(AFTY["la"](c))
    return LA(y) if c <= CI["AX"] else GLASS(y) if c <= CI["VE"] else BELT(y)


_re = Spline([0, .14, .28, .42, .56, .70, .82, .92, 1.0], [(.186, 1.66, .838), (.166, 1.712, .8335), (.139, 1.752, .831), (.108, 1.776, .8295), (.078, 1.789, .829), (.050, 1.796, .8285), (.029, 1.799, .828), (.012, 1.800, .828), (0, 1.8, .828)])
REAR_END = [tuple(_re(k / NX)) for k in range(NX + 1)]


def lower_aft(c):
    """... of a column between the front wing's trailing edge and the lamp."""
    out = []
    for i, k in enumerate(ROWK[:6]):
        if c <= CI["P1"]:
            y = float(AFTY[k](c))
        elif c == CI["B0"]:
            y = .98
        elif c < CI["B0"]:
            y = lerp(.76, .935, (c - CI["P1"]) / 2)
        elif c == CI["B1"]:
            y = 1.56
        else:
            y = float(np.interp(c, [CI["B1"], CI["LP"], CI["LO"]], [(1.70, 1.70, 1.66, 1.56, 1.558, 1.555)[i], (1.79, 1.79, 1.77, 1.73, 1.73, 1.73)[i], (1.87, 1.87, 1.88, 1.89, 1.89, 1.89)[i]]))

        def at(y):
            if k in LOW:
                a, z = LOW[k][0](y), LOW[k][1](y)
                x, _y, nx, _ny = outline(s_y(y))
                return Vector((x - a, y, z))
            if y >= .535:                                          # the black line
                x = outline(s_y(y))[0]
                z = LOW["sl"][1](y) + STRIP * (1 if k == "su" else .5) * 1.0
                return Vector((x - (.003 if k == "su" else .004), y, z))
            p = (FLOOR if k == "sb" else SCOOP)(min(y, .44) if k == "sb" else y)
            if k == "sb" and y > .44:
                e = at(.5351)
                p = FLOOR(.44).lerp(e, (y - .44) / .095)
            return Vector((p.x, y, p.z))
        p = at(y)
        if c in (CI["B0"], CI["B1"]):                              # onto the circle
            sg = -1 if c == CI["B0"] else 1
            for _ in range(12):
                y = AXR + sg * math.sqrt(max(0, RR ** 2 - (p.z - ZR) ** 2))
                p = at(y)
        out.append(p)
    return out


def upper_aft(c):
    out = []
    for k, ln in (("sh", QSH), ("cr", QCR), ("ci", QCI), ("va", QVA)):
        p = ln(float(AFTY[k](c)))
        if k != "sh" and p.y > .60:
            w = sm((p.y - .60) / .2)
            p.z = lerp(p.z, DECK(p.x, p.y), w)
        out.append(p)
    return out


_tsh = {"x": along(dict(LO=.895, H=.655, H2=.468, R0=0)), "y": None}


def tail(c):
    """A column of the tail: the lower face, the deck's edge, over the deck to the engine cover's end."""
    out = []
    for k in ROWK[:4]:
        x = tail_x(k, c)
        s = s_tail(x)
        X, Y, nx, ny = outline(s)
        a = TI[k] * sm((c - CI["LO"]) / 2 + .35) + .0
        a0 = {"lo": .045, "m0": .035, "m1": .020, "sl": .002}[k]
        a = max(a, a0)
        out.append(Vector((X - nx * a, Y - ny * a, _tz[k](c))))
    x = tail_x("su", c)
    t = min(1, (c - CI["LO"]) / (CI["H"] - CI["LO"]))
    ye, ze = EDGE(min(x, .655))
    X, Y, nx, ny = outline(s_tail(min(.905, x)))
    e = Vector((X - nx * .003, Y - ny * .003, lerp(LOW["sl"][1](1.89) + STRIP, .752, t)))
    if t >= 1:
        e = Vector((x, ye, ze))
    elif t > 0:
        e = e.lerp(Vector((x, 1.962 - (x - .655) * .25, .752)), t)
    b = Vector((lerp(out[3].x, e.x, .8), lerp(out[3].y, e.y, .8), e.z - .020 if t >= 1 else lerp(out[3].z, e.z, .5)))
    if t >= 1:
        b.y = e.y - .004
        out[3].y = min(out[3].y, e.y - .030)                  # the flap hangs under its own edge
        b.y = e.y - .008
    out += [b, e]
    E = la(c)
    if t < 1:                                                      # over the lamp the wing stands as a brow
        q = QSH(1.86)
        s_ = Spline([0, .5, 1], [tuple(q), (.780, 1.938, .813), (.655, 1.940, .772)])(t)
        sh = Vector(s_)
    else:
        sh = Vector((e.x * .995, e.y - .016, e.z + .0045))
    out.append(sh)
    lo_ = [ln(float(AFTY[k](CI["LO"]))) for k, ln in (("cr", QCR), ("ci", QCI), ("va", QVA))]
    for j, f in enumerate((.26, .55, .80)):
        p = Vector((lerp(sh.x, E.x, f), lerp(sh.y, E.y, f), 0))
        k = 1 - sm(t * 1.0)
        p = p.lerp(Vector((lo_[j].x, lo_[j].y, 0)), k)
        p.z = DECK(p.x, p.y)
        out.append(p)
    out.append(E)
    if c == CI["R0"]:
        for p in out:
            p.x = 0.0
    return out


def spline3(P):
    t = [0.0]
    for a, b in zip(P, P[1:]):
        t.append(t[-1] + max(1e-5, (b - a).length) ** .75)
    return Spline(t, [tuple(p) for p in P]), t


W_LIP = along(dict(N0=1, C6=1, C8=.75, A0=.15, AX=0, FE=0, VE=1, V4=1, DR=1, IE=1, P1=.5, B0=.12, BX=0, B1=.2, LO=.6, H=1, R0=1))     # how sharp the row "su" is
W_LOW = along(dict(N0=0, FE=0, VE=.35, V2=.5, V4=.6, IN=.9, IE=.9, P1=.6, B0=.3, B1=.2, LO=.3, H=1, R0=1))                              # and "sl"


def section(K, c):
    """All rows through a column's key points."""
    n = len(K)
    whole, tw = spline3(K)
    cuts = [0, RK["sl"], RK["su"], n - 1]
    parts = []
    for a, b in zip(cuts, cuts[1:]):
        parts.append((a, b) + spline3(K[a:b + 1]))
    wl, wu = float(W_LOW(c)), float(W_LIP(c))
    out = []
    for i in range(n - 1):
        for j in range(SUB[i]):
            f = j / SUB[i]
            p = Vector(whole(lerp(tw[i], tw[i + 1], f)))
            a, b, sp, tt = next(q for q in parts if q[0] <= i < q[1])
            q = Vector(sp(lerp(tt[i - a], tt[i - a + 1], f)))
            w = wl if i < RK["sl"] else max(wl, wu) if i < RK["su"] else wu
            out.append(p.lerp(q, w))
    out.append(K[-1].copy())
    return out


RK = {k: i for i, k in enumerate(ROWK)}


def keys(c):
    if c <= CI["A0"] or c in (CI["A1"], CI["FE"]):
        L = lower_front(c)
        K = L + upper_front(c, L[-1]) + [la(c)]
        if c == CI["FE"]:                                          # the wing's trailing edge
            K[RK["sh"]] = Vector((.952, -.945, .632))
            K[RK["cr"]] = Vector((.893, -.985, .689))
            K[RK["ci"]] = Vector((.800, -1.012, .692))
        return K
    if c < CI["LO"]:
        return lower_aft(c) + upper_aft(c) + [la(c)]
    return tail(c)


def ring():
    G = [[None] * NC for _ in range(NR)]
    for c in range(NC):
        if in_arch(c):
            continue
        for r, p in enumerate(section(keys(c), c)):
            G[r][c] = p
    r0 = RI["su"]
    for ax, c0, _cm, c1, _k in ARCH:                               # over a wheel: the wing's own section, begun at the arch's edge
        zc, ra = (ZF, RF) if ax < 0 else (ZR, RR)
        a, b = G[r0][c0], G[r0][c1]
        t0, t1 = math.atan2(a.z - zc, a.y - ax), math.atan2(b.z - zc, b.y - ax)
        ref = [[G[r][c] for r in range(r0, NR)] for c in (c0, c1)]
        sh_ = []
        for R in ref:
            w = [0.0]
            for p, q in zip(R[:RI["cr"] - r0 + 1], R[1:RI["cr"] - r0 + 1]):
                w.append(w[-1] + (q - p).length)
            sh_.append([v / w[-1] for v in w])
        for c in range(c0 + 1, c1):
            f = (c - c0) / (c1 - c0)
            t = lerp(t0, t1, f)
            y, z = ax + ra * math.cos(t), zc + ra * math.sin(t)
            if ax < 0:
                U = [SH(y)] + upper_front(c, Vector((0, 0, 0)))[1:] + [la(c)]
            else:
                U = [QSH(y)] + upper_aft(c)[1:] + [la(c)]
            x0 = outline(s_y(y))[0] - .003
            low = [Vector((x0 - .012, y, .42)), Vector((x0 - .003, y, .55)), Vector((x0, y, .64))]
            low = [p for p in low if p.z < U[0].z - .05]
            sp, tt = spline3(low + U)
            n_ = len(low)
            run = [Vector(sp(u)) for u in np.linspace(0, tt[n_ + 1], 160)]
            k = next(i for i, q in enumerate(run) if q.z >= z)
            run = run[k:]
            run[0].y, run[0].z = y, z
            d = [0.0]
            for p, q in zip(run, run[1:]):
                d.append(d[-1] + (q - p).length)
            for j in range(RI["cr"] - r0 + 1):
                v = lerp(sh_[0][j], sh_[1][j], f) * d[-1]
                i = min(len(run) - 2, max(0, int(np.searchsorted(d, v)) - 1))
                G[r0 + j][c] = run[i].lerp(run[i + 1], (v - d[i]) / max(1e-9, d[i + 1] - d[i]))
            for i in range(1, 4):
                for j in range(SUB[RK["cr"] + i - 1]):
                    G[RI["cr"] + (0 if i == 1 else SUB[RK["cr"]] if i == 2 else SUB[RK["cr"]] + SUB[RK["ci"]]) + j][c] = \
                        Vector(sp(lerp(tt[n_ + i], tt[n_ + i + 1], j / SUB[RK["cr"] + i - 1]))) if (i > 1 or j) else G[RI["cr"]][c]
            G[NR - 1][c] = la(c)
    smooth(G)
    cs = range(CI["BX"], CI["H2"] + 1)                             # the deck between the wing, the exit and the lamp: heights only
    r0, r1 = RI["cr"] - 1, NR - 1
    net = [[G[r][c] for r in range(r0, r1 + 1)] for c in cs] + [[G[r][c] for c in cs] for r in range(r0, r1 + 1)]
    stay = [G[r][c] for r in (r0, r1) for c in cs] + [G[r][c] for c in (cs[0], cs[-1]) for r in range(r0, r1 + 1)]
    print("FAIR deck moved up to %.1f mm" % (fair(net, stay, .03, (2,)) * 1000))
    dent(G)
    return G


def smooth(G):
    """Takes the ripples out of the wings and the deck; the car's own lines stay."""
    r0, cr, last = RI["su"], RI["cr"], NR - 1
    for a, b in ((CI["M"], CI["FE"]), (CI["VE"], CI["LO"])):
        cs = range(a, b + 1)
        net = [[G[r][c] for r in range(r0, last + 1)] for c in cs] + [[G[r][c] for c in cs] for r in range(r0, last + 1)]
        stay = [G[r][c] for r in (r0, last) for c in cs] + [G[r][c] for c in (a, b) for r in range(r0, last + 1)] + [G[r][c] for r in (last - 1,) for c in cs]
        print("FAIR wings %d-%d moved up to %.1f mm" % (a, b, fair(net, stay, .02) * 1000))
    for c in range(CI["B1"], CI["H2"] + 1):                        # behind the wheel and over the lamp the wing keeps its height
        w = sm((c - CI["B1"] + 1) / 3) * (1 - sm((c - CI["H"]) / (CI["H2"] - CI["H"])))
        for r in range(cr, RI["va"]):
            p = G[r][c]
            p.z = lerp(p.z, DECK(p.x, p.y), w)
        if CI["LO"] < c < CI["H"]:
            G[RI["sh"]][c].z = .815
            G[RI["sh"] + 1][c].z = max(G[RI["sh"] + 1][c].z, .5 * (.815 + G[cr][c].z))
    cs = range(CI["VE"], CI["IN"] + 1)
    lo_, hi_ = RI["sl"], RI["su"]
    net = [[G[r][c] for r in range(lo_, hi_ + 1)] for c in cs] + [[G[r][c] for c in cs] for r in range(lo_ + 1, hi_)]
    stay = [G[r][c] for r in (lo_, hi_) for c in cs] + [G[r][c] for c in (CI["VE"], CI["IN"]) for r in range(lo_, hi_ + 1)]
    print("FAIR scoop moved up to %.1f mm" % (fair(net, stay, .02) * 1000))


def dent(G):
    """The rear wings' air exits: behind a slanting edge the skin drops and comes up again by and by."""
    for r in range(RI["cr"], NR - 1):
        for c in range(CI["BX"], CI["H"] + 1):
            p = G[r][c]
            k = sm((p.x - VENT_X0) / .10) * (1 - sm((p.x - VENT_X1 + .05) / .10))
            f = p.y - vent_y(p.x)
            if f > 0 and k > 0:
                p.z -= .030 * k * sm(f / .055) * (1 - sm((f - .055) / .34))


VENT_X0, VENT_X1 = .40, .74
vent_y = lambda x: 1.52 - (x - .60) * .35


# ---- bonnet, windscreen, roof, engine cover ---------------------------------------------------------------------------------
JS = list(range(NX, CI["LO"] + 1))
C_GC, C_HD, C_EC = CI["AX"], CI["V3"], CI["IE"]                     # the windscreen's lower corner, its upper edge, the engine cover's front edge
FLUTE = 4                                                          # the bonnet's channel runs inside this column
_xe = Mono([(-2.525, .066), (-2.345, .105), (-2.268, .121), (-1.86, .202), (-1.50, .287), (-1.2, .30)])
_deep = Mono([(-2.50, 0), (-2.345, .005), (-2.18, .019), (-2.00, .038), (-1.87, .046), (-1.70, .034), (-1.50, .013), (-1.40, .008)])
BOW = Mono([(-1.262, .248), (-1.045, .235), (-.90, .215), (-.72, .180), (-.45, .105), (-.12, .015), (.10, 0), (1.66, 0)])
CROWN = Mono([(-1.262, 2.6), (-.90, 2.5), (-.45, 2.7), (-.12, 3.0), (.30, 3.0), (.60, 2.8), (.9, 2.6), (1.66, 2.2)])


def flute(x, y):
    """How deep the bonnet's middle lies at (x, y)."""
    e = _xe(y)
    return _deep(y) * sm((e - abs(x)) / .018) if y < -1.35 else 0.0


def top(G):
    """T[c - NX][i], i from the middle out."""
    T = []
    last = NR - 1
    for c in JS:
        E = G[last][c].copy()
        row = []
        if c == NX:
            row = [G[last][i].copy() for i in range(NX + 1)]
        elif c <= C_GC:                                            # bonnet: bowed rows, the flute's edge along a column
            k = (c - NX) / (C_GC - NX)
            yc = lerp(-2.345, -1.51, k)
            for i in range(NX + 1):
                yx = lambda t: E.y + (yc - E.y) * (1 - t ** 2.1)
                t = i / NX
                for _ in range(4):
                    y = yx(t)
                    e = _xe(y)
                    x = [0, .40 * e, .78 * e, e - .018, e][i] if i <= 4 else lerp(e, E.x, (i - 4) / (NX - 4))
                    t = x / E.x
                row.append(Vector((x, yx(t), NOSE(x, yx(t)) + (0 if c < C_GC else 0))))
        else:
            if c >= CI["VE"] and c < C_EC:
                E = ROOF(E.y)
            ex = CROWN(E.y)
            t_ = flow_t(c)
            for i in range(NX + 1):
                t = t_[i]
                y = E.y - BOW(E.y) * (1 - t ** 2.2)
                zc = SIL(E.y - BOW(E.y))
                row.append(Vector((E.x * t, y, zc - (zc - E.z) * t ** ex)))
        if c > NX:
            row[NX] = E.copy()
        T.append(row)
    n = C_GC - NX
    foot = T[n]                                                    # the windscreen stands on the bonnet's end; the bonnet bends to it
    for i in range(NX + 1):
        z = SIL(-1.51) + (E_GC.z - SIL(-1.51)) * (foot[i].x / E_GC.x) ** 2.2
        d = z - foot[i].z
        for j in range(1, n + 1):
            T[j][i].z += d * sm((j / n - .45) / .55) if i < NX else 0
    for row in T[:n + 1]:
        for p in row[:FLUTE + 1]:
            p.z -= flute(p.x, p.y)
    for r in range(RI["su"], last + 1):                            # the flute begins in the bumper
        for c in range(FLUTE + 1):
            G[r][c].z -= flute(G[r][c].x, G[r][c].y)
    for i in range(NX + 1):
        T[0][i] = G[last][i].copy()
    T[-1] = [G[last][CI["R0"] - i].copy() for i in range(NX + 1)]
    return T


E_GC = GLASS(-1.262)


def flow_t(c):
    """Shares of the half width at which the columns run behind the bonnet."""
    e = G_LA(c)
    a = [0, .115, .26, .40, .54, .66, .77, .87, .95, 1.0]
    b = [i / NX for i in range(NX + 1)]
    k = sm((e - 1.0) / .6)
    return [lerp(p, q, k * .8) for p, q in zip(a, b)]


G_LA = lambda c: la(c).y
SK = 7


def side(G, T):
    """S[k][c - VE]: from the belt (k 0) to the roof's edge."""
    c0, c1 = CI["VE"], C_EC
    S = [[None] * (c1 - c0 + 1) for _ in range(SK)]
    for c in range(c0, c1 + 1):
        A, B = G[NR - 1][c], T[c - NX][NX]
        h = (B - A).length
        lo, hi = min(.020, .16 * h), h - min(.034, .28 * h)
        ts = [0.0] + [lerp(lo, hi, j / (SK - 3)) / h if h > 1e-6 else 0.0 for j in range(SK - 2)] + [1.0]
        for k, t in enumerate(ts):
            b = 4 * t * (1 - t) * min(.014, .06 * h)
            S[k][c - c0] = A.lerp(B, t) + Vector((b * .85, 0, b * .5)) if 0 < t < 1 else (A if t == 0 else B).copy()
    return S


def col_s(c, z):
    """The place of column c at height z along the plan (the lower rows)."""
    K = COLK[c]
    r = max(0, min(len(K) - 2, next((i for i, p in enumerate(K) if p[1] >= z), len(K)) - 1))
    a, b = K[r], K[r + 1]
    return lerp(a[0], b[0], (z - a[1]) / max(1e-6, b[1] - a[1]))


COLK = {}
