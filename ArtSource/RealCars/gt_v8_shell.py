"""
The outer skin of the front-engined V8 coupe of 2018 (gt-v8) as one structured grid of quads, measured off a scaled four-view drawing and
photographs (overall 4465 x 1942 x 1273 mm, wheelbase 2704, tyres 255/40 and 295/35 R20). Blender axes: Z up, nose -Y, the car's left +X.

Three patches share their border points (as s13_shell.py):
  ring    round the car from the nose's middle to the tail's: rows from the black lip up to the bonnet's edge / the belt / the hip / the tail's lip
  top     bonnet, cowl, windscreen, roof, rear window, deck: columns from the middle out
  side    the side windows, between the belt and the roof's edge; it closes to a point behind the quarter window
The bonnet is a clamshell: the row "lb" is its seam all the way back, from the head lamp's tip over the wheel to the gill and the door. Behind, "lb"
is the rear bumper's seam and then the tail lamp's lower edge, which climbs to the thin line under the lip. Between the crest "pn" and that
edge the row "pl" is the seam under the lid's own panel.
"""
import math
from mathutils import Vector
from cargrid import Mono, Outline, Spline, fair, lerp, sm

AXF, AXR = -1.337, 1.367
WR = 0.356                      # tyre radius
ZC, RA = 0.356, 0.398           # wheel arch: centre height, radius

# ---- plan outline at the widest line ----------------------------------------------------------------------------------
_O = [(0, -2.2220), (.150, -2.2180), (.300, -2.2000), (.420, -2.1660), (.530, -2.1130), (.610, -2.0600), (.690, -1.9980), (.760, -1.9380), (.830, -1.8680), (.885, -1.7980),
      (.923, -1.7280), (.948, -1.6500), (.962, -1.560), (.968, -1.440), (.9695, -1.300), (.968, -1.150), (.962, -1.020), (.948, -.910), (.931, -.810), (.919, -.700), (.913, -.560),
      (.908, -.300), (.905, .050), (.903, .400), (.9035, .650), (.908, .790), (.920, .885), (.938, .965), (.955, 1.050), (.966, 1.150), (.971, 1.290), (.971, 1.450), (.967, 1.600),
      (.956, 1.720), (.932, 1.830), (.892, 1.925), (.835, 2.005), (.765, 2.070), (.680, 2.123), (.580, 2.165), (.460, 2.197), (.320, 2.2185), (.160, 2.2295), (0, 2.2325)]
_plan = Outline(_O, nose=1.20, tail=1.20, side=(.90, .90))
SMAX, outline, s_y, s_nose, s_tail = _plan.max, _plan.at, _plan.s_y, _plan.s_nose, _plan.s_tail


def curve(*pts):
    m = Mono(sorted(pts))
    return lambda z: s_y(m(z))


def dr(d):
    """The door's rear edge, d before it: up from the sill, back to the handle's height, forward again over the shoulder."""
    return curve(*[(z, y - d) for z, y in ((.230, .565), (.275, .590), (.361, .635), (.458, .675), (.544, .714), (.630, .748), (.728, .777), (.802, .788), (.859, .788), (.917, .771))])


# where the columns stand across the nose (the bonnet's front edge, then the lamp's upper edge) and across the tail
NXS = [0, .110, .220, .330, .435, .535, .600, .655, .710, .770, .830, .889]
TXS = [.660, .630, .600, .575, .530, .485, .440, .385, .310, .210, .105, 0]
NX = len(NXS) - 1

# ---- columns: name, s on the lower rows (a number or f(z)), where it meets the last row, segments to the next
#      "n": on the bonnet's front edge at x, "y": on the edge lines _ex / _ez at y, "t": on the lip at x
COLS = [
    ("F0", 0.0, ("n", 0.0), 5),
    ("F1", s_nose(.535), ("n", .535), 3),                       # the head lamp's inner end
    ("F2", lambda z: s_nose(lerp(.670, .710, sm((z - .40) / .18))), ("n", .710), 3),
    ("NX", lambda z: lerp(s_nose(.790), s_y(-1.752), sm((z - .32) / .33)), ("y", -1.752), 4),       # its tip on the wing
    ("A0", None, ("y", -1.500), 4),
    ("AX", None, ("y", -1.300), 4),
    ("A1", None, ("y", -1.090), 3),
    ("GT", s_y(-.905), ("y", -.850), 3),                        # the gill's tip
    ("HR", curve((.16, -.690), (.60, -.690), (.85, -.655)), ("y", -.605), 1),                       # bonnet's rear corner
    ("WB", curve((.16, -.645), (.60, -.648), (.85, -.600)), ("y", -.550), 1),                       # windscreen's foot
    ("DF", curve((.16, -.585), (.241, -.588), (.372, -.593), (.533, -.599), (.630, -.599), (.751, -.582), (.802, -.571), (.859, -.537)), ("y", -.495), 2),
    ("GS", s_y(-.400), ("y", -.385), 5),                        # door glass begins
    ("WT", s_y(.060), ("y", .080), 3),                          # windscreen's upper corner
    ("RM", s_y(.360), ("y", .400), 3),
    ("BF", dr(.055), ("y", .690), 1),
    ("DR", dr(0.0), ("y", .743), 4),                            # door, rear
    ("QG", s_y(.880), ("y", 1.060), 2),                         # the quarter window's glass ends
    ("QT", s_y(.925), ("y", 1.165), 1),                         # its frame's tip: the side patch closes
    ("B0", None, ("y", 1.250), 4),
    ("BX", None, ("y", 1.375), 4),
    ("B1", None, ("y", 1.500), 3),
    ("LT", lambda z: s_y(lerp(1.885, 1.735, sm((z - .42) / .28))), ("y", 1.690), 5),                        # the tail lamp's tip
    ("RC", s_tail(TXS[0]), ("t", TXS[0]), 6),
    ("R1", s_tail(TXS[6]), ("t", TXS[6]), 5),
    ("R0", SMAX, ("t", 0.0), 0),
]
NAMES = [c[0] for c in COLS]
CI, _i = {}, 0
for n_, _a, _b, k_ in COLS:
    CI[n_] = _i
    _i += k_
NC = _i + 1
assert NX == CI["NX"] and NX == CI["R0"] - CI["RC"]

# ---- rows: heights and insets from the outline, per key column --------------------------------------------------------
KEYS = ["F0", "F1", "F2", "NX", "A0", "A1", "GT", "DF", "WT", "DR", "QG", "B0", "B1", "LT", "RC", "R1", "R0"]
ROWZ = {
    "lo": [.175, .175, .175, .178, .182, .165, .165, .165, .165, .170, .172, .175, .225, .235, .240, .240, .240],
    "li": [.215, .215, .215, .215, .212, .212, .216, .240, .262, .272, .258, .250, .270, .278, .280, .280, .280],
    "lw": [.300, .300, .300, .300, .290, .250, .255, .290, .352, .366, .325, .295, .390, .395, .400, .400, .400],
    "md": [.400, .395, .395, .400, .410, .400, .395, .400, .455, .470, .450, .430, .500, .590, .597, .520, .410],
    "up": [.536, .518, .505, .510, .545, .545, .530, .510, .560, .590, .580, .575, .610, .650, .655, .660, .660],
    "pn": [.556, .540, .533, .588, .625, .625, .630, .640, .665, .690, .670, .650, .660, .695, .712, .724, .726],
    "pl": [.571, .556, .554, .632, .658, .658, .664, .700, .725, .750, .715, .688, .692, .732, .736, .795, .800],
    "lb": [.588, .574, .576, .660, .688, .688, .693, .753, .775, .795, .755, .720, .720, .766, .757, .815, .888],
}
ROWA = {
    "lo": [.060, .052, .048, .054, .064, .060, .055, .050, .048, .045, .045, .046, .050, .056, .076, .100, .108],
    "li": [.045, .034, .030, .036, .044, .036, .030, .024, .024, .022, .022, .028, .026, .036, .062, .086, .094],
    "lw": [.045, .025, .022, .025, .030, .024, .020, .008, -.003, -.009, .002, .014, .014, .022, .046, .066, .072],
    "md": [.030, .012, .010, .012, .014, .013, .013, .013, .014, .013, .010, .007, .006, .012, .028, .044, .048],
    "up": [.000, .000, .001, .003, .005, .005, .007, .009, .010, .008, .005, .003, .002, .003, .012, .020, .022],
    "pn": [.007, .005, .004, .004, .003, .002, .003, .005, .005, .003, .002, .001, .000, .000, .000, .000, .000],
    "pl": [.017, .012, .009, .005, .002, .001, .001, .002, .002, .001, .001, .000, .001, .002, .008, .036, .044],
    "lb": [.035, .024, .019, .008, .003, .001, .001, .001, .001, .001, .001, .001, .002, .006, .018, .047, .052],
}
ROWK = ["lo", "li", "lw", "md", "up", "pn", "pl", "lb"]
SUB = [1, 1, 2, 2, 2, 1, 2]
KINK = {"li", "pn", "pl", "lb"}
NUP = 8                                                          # segments from "lb" to the last row
NLT = 6                                                          # behind: this many of them are the tail lamp
RI, _i = {}, 0
for n_, k_ in zip(ROWK, SUB + [NUP]):
    RI[n_] = _i
    _i += k_
NR = _i + 1
RI["lt"] = RI["lb"] + NLT
_kc = [CI[k] for k in KEYS]

# across the tail: the lamp's lower edge, the lid panel's lower edge, the lip over the lamp; heights at x
LBZ = Mono([(0, .888), (.105, .887), (.210, .885), (.310, .876), (.385, .851), (.440, .815), (.485, .780), (.530, .762), (.575, .757), (.660, .757)])
PLZ = Mono([(0, .800), (.310, .800), (.385, .801), (.440, .807), (.485, .757), (.530, .741), (.575, .736), (.660, .736)])
INZ = Mono([(0, .4060), (.210, .4090), (.310, .4390), (.385, .4870), (.440, .5240), (.485, .5480), (.530, .5680), (.575, .5820), (.660, .5970)])       # just over the black lower part
TAIL_Z = Mono([(0, .9200), (.210, .9190), (.310, .9150), (.385, .9030), (.440, .8840), (.485, .8640), (.530, .8485), (.575, .8405), (.660, .8340)])
TAIL_Y = Mono([(0, 2.1950), (.165, 2.1920), (.282, 2.1840), (.430, 2.1610), (.547, 2.1240), (.660, 2.0660)])


def share(c, k):
    """How far dense column c lies between key columns k and k + 1."""
    return (c - CI[NAMES[k]]) / COLS[k][3]


def _k(c):
    return max(i for i, n in enumerate(NAMES) if CI[n] <= c)


def col_x(c):
    """The x a dense column of the nose or the tail stands at, None along the side."""
    return NXS[c] if c <= NX else TXS[c - CI["RC"]] if c >= CI["RC"] else None


def _col_s0(c):
    """A representative s of every dense column."""
    if c >= CI["RC"]:
        return s_tail(TXS[c - CI["RC"]]) if c < NC - 1 else SMAX
    k = _k(c)

    def v(i):
        n, s, _b, _q = COLS[i]
        if s is None:
            return s_y({"A0": AXF - .27, "AX": AXF, "A1": AXF + .27, "B0": AXR - .27, "BX": AXR, "B1": AXR + .27}[n])
        return s(.55) if callable(s) else s
    if CI[NAMES[k]] == c:
        return v(k)
    return lerp(v(k), v(k + 1), share(c, k))


_colpos = [_col_s0(c) for c in range(NC)]
at = lambda *t: Mono([(_colpos[CI[k]], v) for k, v in t])          # a value along the car, given at columns
ZT = {r: Mono([(_colpos[c], z) for c, z in zip(_kc, ROWZ[r])]) for r in ROWK}
AT = {r: Mono([(_colpos[c], a) for c, a in zip(_kc, ROWA[r])]) for r in ROWK}


def section(c):
    """The ring's lower rows at dense column c: [(z, a)]."""
    s = _colpos[c]
    zk = [ZT[r](s) for r in ROWK]
    ak = [AT[r](s) for r in ROWK]
    if c >= CI["RC"]:
        x = TXS[c - CI["RC"]]
        zk[-1], zk[-2] = LBZ(x), PLZ(x)
        zk[3] = INZ(x)
        zk[2] = (zk[1] + zk[3]) / 2
    out, i0 = [], 0
    for i in range(1, len(ROWK)):
        if ROWK[i] in KINK or i == len(ROWK) - 1:
            idx = list(range(i0, i + 1))
            t = [0.0]
            for j in idx[1:]:
                t.append(t[-1] + math.hypot(zk[j] - zk[j - 1], ak[j] - ak[j - 1]) + 1e-6)
            mz, ma = Mono(list(zip(t, [zk[j] for j in idx]))), Mono(list(zip(t, [ak[j] for j in idx])))
            for n, j in enumerate(idx[:-1]):
                for q in range(SUB[j]):
                    tt = lerp(t[n], t[n + 1], q / SUB[j])
                    out.append((mz(tt), ma(tt)))
            i0 = i
    out.append((zk[-1], ak[-1]))
    return out


# ---- lines along the car --------------------------------------------------------------------------------------------------
# the side view's outline on the middle line: bonnet (without its bulge), then windscreen, roof, rear window, deck
_HOOD = Spline(*zip(*[(-2.110, .6400), (-2.040, .6800), (-1.971, .7080), (-1.846, .7510), (-1.721, .7880), (-1.598, .8210), (-1.475, .8490), (-1.355, .8730), (-1.237, .8920), (-1.120, .9070), (-1.000, .9190),
                      (-.889, .9280), (-.786, .9340)]))
_OVER = Spline(*zip(*[(-.720, .9280), (-.600, .9680), (-.492, 1.0130), (-.379, 1.0630), (-.266, 1.1130), (-.152, 1.1600), (-.039, 1.2005), (.076, 1.2320), (.189, 1.2540), (.302, 1.2670), (.415, 1.2720),
                      (.528, 1.2700), (.641, 1.2620), (.754, 1.2490), (.868, 1.2310), (.982, 1.2090), (1.097, 1.1840), (1.214, 1.1560), (1.331, 1.1250), (1.451, 1.0900), (1.572, 1.0510), (1.696, 1.0080),
                      (1.780, .9800), (1.860, .9590), (1.960, .9410), (2.060, .9300), (2.130, .9245), (2.195, .9200)]))


def SIL(y):
    return _HOOD(y) if y < -.76 else _OVER(y)


# the ring's last row along the sides: over the wing, the belt, the haunch down to the lip's corner
_ex = Mono([(-1.752, .889), (-1.690, .880), (-1.630, .869), (-1.560, .858), (-1.500, .850), (-1.450, .845), (-1.355, .838), (-1.200, .833), (-1.000, .826), (-.800, .814), (-.605, .803), (-.550, .800),
            (-.495, .7985), (-.200, .794), (-.040, .789), (.190, .774), (.360, .759), (.530, .744), (.743, .720), (.925, .690), (1.060, .659), (1.165, .632), (1.250, .632), (1.375, .637), (1.500, .643),
            (1.690, .653), (1.850, .660), (2.000, .664), (2.066, .660)])
_ez = Mono([(-1.752, .6860), (-1.690, .7170), (-1.630, .7470), (-1.560, .7800), (-1.500, .8040), (-1.450, .8210), (-1.355, .8470), (-1.200, .8730), (-1.000, .8890), (-.800, .8995), (-.605, .9060), (-.550, .9080),
            (-.495, .9095), (-.100, .9180), (.132, .9230), (.360, .9290), (.584, .9370), (.743, .9460), (.811, .9560), (.925, .9800), (1.060, 1.0110), (1.165, 1.0320), (1.250, 1.0080), (1.375, .9790),
            (1.500, .9530), (1.690, .9150), (1.850, .8840), (2.000, .8520), (2.066, .8340)])
# its slope where it arrives, height over the way out of the car
_em = Mono([(-2.110, -.55), (-1.752, -.58), (-1.500, -.52), (-1.355, -.36), (-1.200, -.27), (-1.000, -.22), (-.600, -.22), (0, -.22), (.743, -.34), (1.000, -.62), (1.165, -.86), (1.300, -.72), (1.500, -.52), (1.690, -.36),
            (1.850, -.24), (2.066, -.12)])
# the roof's edge over the side windows: x, z
_rx = Mono([(-.550, .800), (-.435, .776), (-.322, .757), (-.209, .738), (-.096, .708), (.018, .682), (.189, .652), (.359, .632), (.528, .621), (.754, .6155), (.900, .6150), (.982, .6155), (1.060, .6200), (1.165, .632)])
_rz = Mono([(-.550, .908), (-.435, .954), (-.322, 1.003), (-.209, 1.048), (-.096, 1.089), (.018, 1.126), (.132, 1.156), (.246, 1.177), (.359, 1.187), (.472, 1.187), (.584, 1.179), (.698, 1.164), (.794, 1.146),
            (.925, 1.115), (1.040, 1.080), (1.115, 1.052), (1.165, 1.032)])
TOPY = {"WB": -.550, "DF": -.470, "GS": -.340, "WT": .100, "RM": .430, "BF": .735, "DR": .800, "QG": 1.040, "QT": 1.165}      # the roof's edge over the belt's columns
# the line inside the rail: the windscreen's side, the roof panel's, the hatch's gap round the rear window and out to the lamps; x, z
HW = Mono([(-.560, .786), (-.435, .7500), (-.209, .6940), (.018, .6420), (.115, .6200), (.350, .5930), (.584, .5710), (1.011, .5290), (1.272, .4900), (1.450, .4560), (1.540, .4390), (1.610, .4460), (1.680, .4760), (1.750, .5200),
           (1.820, .5560), (1.900, .5760), (2.000, .5800), (2.070, .5760), (2.121, .5750)])
_hz = Mono([(-.560, .9110), (-.435, .9760), (-.266, 1.0540), (-.152, 1.1030), (-.040, 1.1480), (.076, 1.1860), (.190, 1.2110), (.360, 1.2290), (.470, 1.2300), (.584, 1.2230), (.811, 1.2010), (.980, 1.1760),
            (1.155, 1.1430), (1.330, 1.1030), (1.510, 1.0560), (1.640, 1.0110)])

LAMP_Y = Mono([(0, -2.1100), (.220, -2.1090), (.330, -2.1040), (.435, -2.0920), (.535, -2.0680), (.600, -2.0170), (.655, -1.9680), (.710, -1.9180), (.770, -1.8640), (.830, -1.8090), (.889, -1.7520)])      # the bonnet's front edge
_FZ = Mono([(0, .6400), (.220, .6395), (.330, .6380), (.435, .6345), (.535, .6365), (.600, .6510), (.655, .6640), (.710, .6780), (.770, .6890), (.830, .6920), (.889, .6860)])


def bulge(x, y):
    """What is pressed into the bonnet: a wide raised middle that begins in a horseshoe behind the nose and runs out toward the windscreen, and the
    shallow valley between it and the wing."""
    x = abs(x)
    xu = .285 + (y + 1.840) * .300                               # the horseshoe's side
    front = sm((y + 1.985 - .10 * (x / .28) ** 3) / .110)
    up = .0240 * front * (1 - sm((x - xu + .030) / .060)) * (1 - sm((y + 1.35) / .50))
    xv = .435 + (y + 1.850) * .235
    dip = .0110 * math.exp(-((x - xv) / .070) ** 2) * lerp(.35, 1, sm((y + 2.09) / .20)) * (1 - sm((y + .95) / .30))
    return up - dip


def _field(x, y):
    ye = max(y, -1.752)
    e, m, zx = _ex(ye), _em(ye), _ez(ye)
    if y < -1.752:                                               # ahead of the lamps' tips the edge is only drawn
        e, zx = .889, .686 + (y + 1.752) * .40
    t = x / e
    zc = _HOOD(y) if y < -.786 else _HOOD(-.786) + (y + .786) * .05
    d = zx - zc
    B = (m * e - 2 * d) / 2
    B = max(-.11, min(.11, B))
    return zc + (d - B) * t * t + B * t ** 4


def bonnet(x, y):
    """The bonnet's height: one field over the plan. Across the car a curve from the side view's outline to the wing's edge, arriving there with the
    wing's slope; at its front edge it meets the drawn line over the lamps."""
    x = abs(x)
    y0 = LAMP_Y(min(x, .889))
    k = 1 - sm((y - y0) / .340)
    z = _field(x, y)
    return z + (_FZ(min(x, .889)) - _field(x, y0)) * k


def key_of(c):
    k = _k(c)
    return NAMES[k], share(c, k) if COLS[k][3] else 0.0


def edge(c):
    """(the last row's point, its slope) at dense column c."""
    if c <= NX:
        x = NXS[c]
        return Vector((x, LAMP_Y(x), _FZ(x))), -.55
    if c >= CI["RC"]:
        x = TXS[c - CI["RC"]]
        return Vector((x, TAIL_Y(x), TAIL_Z(x))), -.12
    n, f = key_of(c)
    k = NAMES.index(n)
    v, (kind2, v2) = COLS[k][2][1], COLS[k + 1][2]
    y = lerp(v, TAIL_Y(v2) if kind2 == "t" else v2, f)
    return Vector((_ex(y), y, _ez(y))), _em(y)


ARCH = ((AXF, CI["A0"], CI["AX"], CI["A1"], "lb"), (AXR, CI["B0"], CI["BX"], CI["B1"], "lb"))


def in_arch(c):
    return next((a for a in ARCH if a[1] <= c <= a[3]), None)


def arch_point(ax, c0, cm, c1, row, c):
    """The arch's crown between its two upper corners (dense columns c0..c1), on the circle."""
    z = ZT[row](_colpos[c0]), ZT[row](_colpos[c1])
    t0 = math.pi - math.asin((z[0] - ZC) / RA)
    t1 = math.asin((z[1] - ZC) / RA)
    t = lerp(t0, t1, (c - c0) / (c1 - c0))
    return ax + RA * math.cos(t), ZC + RA * math.sin(t)


def col_s(c, z):
    """s of dense column c at height z on the lower rows; the columns beside an arch end on its circle."""
    if c >= CI["RC"]:
        return _colpos[c]
    k = _k(c)

    def v(i):
        n, s, _b, _q = COLS[i]
        if s is None:
            ax = AXF if n[0] == "A" else AXR
            if n in ("AX", "BX"):
                return s_y(ax)
            zc = min(z, ZT["lb"](_colpos[CI[n]]))
            h = math.sqrt(max(0.0, RA * RA - (zc - ZC) ** 2))
            return s_y(ax - h if n in ("A0", "B0") else ax + h)
        return s(z) if callable(s) else s
    if CI[NAMES[k]] == c:
        return v(k)
    return lerp(v(k), v(k + 1), share(c, k))


def lip(x, y, z):
    """A slight roll of the wing out to the arch's edge."""
    for ax in (AXF, AXR):
        d = math.hypot(y - ax, z - ZC) - RA
        if z > ZC - .12 and d < 0.08:
            return 0.0045 * (1 - sm(d / 0.08))
    return 0.0


# how steeply the skin leaves the row "lb" (degrees from level), and the handles of the curve up to the last row
RISE = at(("F0", 47), ("F1", 44), ("F2", 48), ("NX", 62), ("A0", 86), ("AX", 89), ("B1", 89), ("LT", 87), ("RC", 80), ("R1", 84), ("R0", 84))
HP = at(("F0", .33), ("NX", .34), ("A0", .42), ("AX", .42), ("DF", .44), ("DR", .42), ("B0", .34), ("BX", .34), ("B1", .36), ("LT", .34), ("RC", .33), ("R0", .33))
HE = at(("F0", .33), ("NX", .34), ("A0", .42), ("AX", .46), ("DF", .50), ("DR", .52), ("B0", .50), ("BX", .50), ("B1", .50), ("LT", .48), ("RC", .33), ("R0", .33))
LT_Z = Mono([(1.735, .790), (1.800, .805), (1.900, .819), (2.000, .826), (2.066, .8285)])        # the lamp's upper edge on the side, at the last row's y


def scoop(y, z):
    """The door's hollow behind the gill: deepest at its front edge, with a crisp brow, gone past the handle."""
    if not -.62 < y < .42:
        return 0.0
    k = 1 - sm((y + .60) / 1.0)
    lo, hi = lerp(.515, .560, sm((y + .6) / .9)), lerp(.758, .785, sm((y + .6) / .7))
    t = (z - lo) / (hi - lo)
    if not 0 < t < 1:
        return 0.0
    return .026 * k * (sm(t / .60) if t < .60 else 1 - sm((t - .60) / .40) ** 1.6)


def proud(x, y, z):
    """The nose's middle stands out a little between the mouth's upper corners; its edge runs up from there toward the lamps' inner ends."""
    if y > -1.9 or z < .44:
        return 0.0
    xe = lerp(.350, .440, sm((z - .50) / .12))
    return .016 * (1 - sm((x - xe + .045) / .090)) * sm((z - .45) / .06)


def ring():
    """RING[r][c]: points of the ring (None inside the arches)."""
    G = [[None] * NC for _ in range(NR)]
    rl = RI["lb"]
    for c in range(NC):
        sec = section(c)
        ar = in_arch(c)
        inside = ar and ar[1] < c < ar[3]
        for r in range(rl + 1):
            z, a = sec[r]
            if inside:
                if r < rl:
                    continue
                s = s_y(arch_point(*ar, c)[0])
            else:
                s = col_s(c, z)
            x, y, nx, ny = outline(s)
            o = lip(x, y, z) + proud(x, y, z) - a - (scoop(y, z) if CI["DF"] <= c < CI["DR"] else 0)
            G[r][c] = Vector((x + nx * o, y + ny * o, z))
        P = G[rl][c]
        E, m = edge(c)
        d = Vector((P.x - E.x, P.y - E.y, 0))
        L, w = (P - E).length, d.length
        u = d / w if w > 1e-6 else Vector((1, 0, 0))
        ang = math.radians(RISE(_colpos[c]))
        way = -u * math.cos(ang) + Vector((0, 0, math.sin(ang)))
        P1 = P + way * (L * HP(_colpos[c]))
        E1 = E + (u + Vector((0, 0, m))) * (w * HE(_colpos[c]))
        bez = lambda t: P * (1 - t) ** 3 + P1 * (3 * t * (1 - t) ** 2) + E1 * (3 * t * t * (1 - t)) + E * t ** 3
        way_, at_ = [bez(k / 80) for k in range(81)], [0.0]
        if inside:                                               # the wing's section, walked from the arch's edge on
            y0, z0 = arch_point(*ar, c)
            if way_[0].z < z0:
                k = next(i for i, q in enumerate(way_) if q.z > z0)
                way_ = [way_[k - 1].lerp(way_[k], (z0 - way_[k - 1].z) / (way_[k].z - way_[k - 1].z))] + way_[k:]
            way_[0] = Vector((way_[0].x + lip(way_[0].x, y0, z0), y0, z0))
        for q, v in zip(way_, way_[1:]):
            at_.append(at_[-1] + (v - q).length)
        sh = [j / NUP for j in range(NUP + 1)]
        if c > CI["B1"]:                                         # behind, the lamp's upper edge has a height of its own; it fades into even rows along the wing
            k = sm((c - CI["B1"]) / (CI["LT"] - CI["B1"]))
            if c >= CI["RC"]:
                f = .93
            else:
                zt = LT_Z(max(1.735, E.y))
                i = next((i for i, q in enumerate(way_) if q.z > zt), 80)
                f = at_[i] / at_[-1]
            own = [f * j / NLT for j in range(NLT + 1)] + [f + (1 - f) * j / (NUP - NLT) for j in range(1, NUP - NLT + 1)]
            sh = [lerp(a, b, k) for a, b in zip(sh, own)]
        for j in range(NUP + 1):
            v = sh[j] * at_[-1]
            i = min(max(0, next((n for n, q in enumerate(at_) if q >= v - 1e-9), len(at_) - 1) - 1), len(way_) - 2)
            G[rl + j][c] = way_[i].lerp(way_[i + 1], (v - at_[i]) / max(at_[i + 1] - at_[i], 1e-9))
        G[NR - 1][c] = E.copy()
    return G


# ---- top ----------------------------------------------------------------------------------------------------------------
JS = list(range(NX, CI["RC"] + 1))                              # the ring's columns along the side: the top's rows
IH, IG = 8, 7                                                    # the hatch / its window ends at this column; the windscreen at IH
CF, CG0, CG1 = CI["QG"], CI["QG"] + 1, CI["LT"] - 1             # rows: the hatch's front gap, the rear window's head and foot
# the columns' places over the bonnet, metres, at y: the third and fifth run along the horseshoe and the valley
_BX = {-1.752: [0, .100, .205, .300, .385, .470, .545, .620, .690, .760, .830, .889], -1.200: [0, .160, .320, .475, .530, .590, .640, .690, .730, .770, .805, .833],
       -.605: [0, .115, .230, .340, .440, .535, .615, .690, .786, .792, .7975, .803]}
_BM = [Mono([(y, _BX[y][i] / _BX[y][-1]) for y in sorted(_BX)]) for i in range(NX + 1)]
GW = lambda y: min(HW(y) - .020, lerp(1.0, .425, sm((y - 1.40) / .10)))


def col_t(i, y, half):
    """Share of the half width at which column i runs, y the row's end, half: that half width."""
    if y < -.60:
        return _BM[i](y)
    h = min(.985, HW(y) / half)
    if y > 1.165:                                                # the row bows: the hatch's gap is met where the row crosses it in plan
        for _ in range(12):
            h = .5 * h + .5 * min(.985, HW(y - BOW(y) * (1 - h ** 2.4)) / half)
    g = GW(y) / half if y <= 1.165 else (h - .020 / half if y - BOW(y) * (1 - h ** 2.4) < 1.54 else min(h - .020 / half, .425 / half))
    b = g * i / IG if i <= IG else h if i == IH else h + (1 - h) * (i - IH) / (NX - IH)
    if y > 1.60:
        b = lerp(b, TXS[NX - i] / .660, sm((y - 1.86) / .20))
    return b


# how far the middle of a row lies ahead of its ends (+) or behind (-), by the row's end y
BOW = Mono([(-.605, .190), (-.550, .150), (-.470, .125), (-.340, .090), (.100, .006), (.430, .000), (.800, .000), (1.040, .020), (1.165, .010), (1.375, -.060), (1.500, -.140), (1.627, -.200), (1.690, -.200), (1.850, -.165), (2.066, -.129)])


def over(x, y, ze, xe, me):
    """The height of roof, windows and deck: from the middle line to the rail's inner line, from there round to the outer edge (xe, ze) with the slope me."""
    x = abs(x)
    zc, h = SIL(y), HW(min(y, 1.640))
    zh = _hz(min(y, 1.640))
    p = lerp(2.0, 2.5, sm((y + .4) / .8))
    if x <= h:
        a = zc - (zc - zh) * (x / h) ** p
    else:
        m0, w = -p * (zc - zh) / h, max(xe - h, 1e-6)
        t = min(1, (x - h) / w)
        a = zh * (1 + 2 * t) * (1 - t) ** 2 + m0 * w * t * (1 - t) ** 2 + ze * t * t * (3 - 2 * t) + me * w * t * t * (t - 1)
    if y > 1.40:                                                 # the deck: one curve from the middle to the haunch
        t = x / xe
        d = ze - zc
        B = (me * xe - 2 * d) / 2
        a = lerp(a, zc + (d - B) * t * t + B * t ** 4, sm((y - 1.45) / .33))
    return a


def top_edge_y(c):
    n, f = key_of(c)
    return TOPY[n] if f == 0 else lerp(TOPY[n], TOPY[NAMES[NAMES.index(n) + 1]], f)


def top(G):
    """TOP[j][i]: j over JS (the ring's side columns), i from the middle out."""
    last = NR - 1
    c_hr, c_wb, c_qt, c_rc = (CI[k] for k in ("HR", "WB", "QT", "RC"))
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
                k = (E.y + 1.752) / (1.752 - .605)
                t = lerp(NXS[i] / NXS[-1], col_t(i, E.y, E.x), sm(k / .10))
                y0 = LAMP_Y(NXS[i])
                y = lerp(y0, -.795 + .190 * t ** 2.3, k)
                soft = -2.110 + .358 * (NXS[i] / .889) ** 2.2       # the lamp's notch is gone a hand behind the lamps: the rows run in one easy bow
                y += (soft - y0) * (1 - k) * sm(k / .25)
                p = Vector((E.x * t, y, bonnet(E.x * t, y)))
            else:
                hip = c >= c_qt or c == c_wb
                ye = E.y if hip else top_edge_y(c)
                X = E if hip else Vector((_rx(ye), ye, _rz(ye)))
                t = col_t(i, ye, X.x)
                y = ye - BOW(ye) * (1 - t ** 2.4)
                m = lerp(-1.5, _em(ye), sm((ye - 1.05) / .16)) if ye > 0 else -1.5
                if c > c_qt:                                     # the edge the row's own y belongs to
                    yy = min(y, 2.066)
                    p = Vector((X.x * t, y, over(X.x * t, y, _ez(yy) if i < NX else X.z, _ex(yy) if i < NX else X.x, _em(yy))))
                else:
                    yy = max(-.550, min(1.165, y))
                    p = Vector((X.x * t, y, over(X.x * t, y, _rz(yy), _rx(yy), m)))
            row.append(p)
        if c <= c_wb or c >= c_qt:
            row[NX] = E.copy()
        else:
            row[NX] = X.copy()
        T.append(row)
    # the hatch's front corners are round
    print("FAIR moved up to %.1f mm" % (faired(G, T) * 1000))
    for row in T[:CI["HR"] - NX + 1]:                            # what is pressed into the bonnet comes after, or it would be taken for a ripple
        for p in row[:NX]:
            p.z += bulge(p.x, p.y) * sm((p.y - LAMP_Y(min(p.x, .889))) / .06)
    return T


def faired(G, T):
    """The wings with the bonnet, and the haunch with the deck, each as one surface without ripples; only heights move above, so the part lines stay."""
    last, lb = NR - 1, RI["lb"]
    far = 0.0
    c_hr, c_qt, c_rc = CI["HR"], CI["QT"], CI["RC"]
    for c in list(range(NX + 1, c_hr + 1)) + list(range(c_qt, c_rc + 1)):
        T[c - NX][NX] = G[last][c]                               # one point for both patches
    cs = list(range(NX + 1, c_hr + 1))                           # the clamshell
    across = [[T[c - NX][i] for i in range(NX + 1)] + [G[r][c] for r in range(last - 1, lb - 1, -1)] for c in cs]
    along = [[T[0][i]] + [T[c - NX][i] for c in cs] for i in range(NX + 1)]
    along += [[G[r][c] for c in [NX] + cs + list(range(c_hr + 1, CI["GS"] + 1))] for r in range(lb, last)]
    stay = list(T[0]) + list(T[c_hr - NX]) + [G[r][c] for c in cs for r in (lb,)] + [G[r][c] for r in range(lb, last) for c in [NX] + list(range(c_hr, CI["GS"] + 1))]
    far = max(far, fair(across + along, stay, .04, (2,)))
    cs = list(range(c_qt + 1, c_rc))                             # the haunch, the pillar's foot and the deck
    across = [[T[c - NX][i] for i in range(NX + 1)] + [G[r][c] for r in range(last - 1, lb - 1, -1)] for c in cs]
    along = [[T[c - NX][i] for c in [c_qt - 2, c_qt - 1, c_qt] + cs + [c_rc]] for i in range(NX + 1)]
    along += [[G[r][c] for c in [c_qt - 2, c_qt - 1, c_qt] + cs + [c_rc]] for r in range(RI["lt"], last)]
    fix = [T[c - NX][i] for c in (c_qt - 2, c_qt - 1, c_qt, c_rc) for i in range(NX + 1)] + [G[r][c] for r in range(lb, last + 1) for c in (c_qt - 2, c_qt - 1, c_qt, c_rc)]
    fix += [G[r][c] for c in cs for r in range(lb, lb + 3)] + [G[r][c] for c in cs if c >= CI["LT"] - 1 for r in range(lb, RI["lt"] + 1)]
    far = max(far, fair(across + along, fix, .03, (2,)))
    for c in list(range(NX + 1, c_hr + 1)) + list(range(c_qt, c_rc + 1)):
        T[c - NX][NX] = T[c - NX][NX].copy()
    return far


SK = 7                                                                                     # rows of the side windows' patch


def side(G, T):
    """SIDE[k][c - c_wb]: from the belt (k 0) to the roof's edge (k SK - 1) over the columns from the windscreen's foot to the quarter window's tip."""
    c0, c1 = CI["WB"], CI["QT"]
    last = NR - 1
    S = [[None] * (c1 - c0 + 1) for _ in range(SK)]
    for c in range(c0, c1 + 1):
        A, B = G[last][c], T[c - NX][NX]
        h = (B - A).length
        lo, hi = min(.012, .12 * h), h - min(.016, .20 * h)
        ts = [0.0] + [lerp(lo, hi, j / (SK - 3)) / h if h > 1e-6 else 0.0 for j in range(SK - 2)] + [1.0]
        for k, t in enumerate(ts):
            b = 4 * t * (1 - t) * min(.012, .05 * h)
            q = A.lerp(B, t) + Vector((b * .85, 0, b * .5))
            S[k][c - c0] = q if 0 < t < 1 else A.copy() if t == 0 else B.copy()
    return S
