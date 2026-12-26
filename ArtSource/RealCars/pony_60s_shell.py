"""
The outer skin of the pony-60s: a design of our own in the class of the late sixties' American pony coupes. Two doors, a long bonnet, a short
boot, an upright nose with the grille and the lamps in one band, the sides straight with one shoulder line that climbs over the rear wheel.
4.69 x 1.84 x 1.30 m, wheelbase 2.745, tyres 0.33 m. One structured grid of quads, as muscle_s197_shell.py: ring, top, side.
Blender axes: Z up, nose -Y, the car's left +X.
"""
import math
from mathutils import Vector
from cargrid import Mono, Outline, Spline, fair, lerp, sm

AXF, AXR = -1.420, 1.325
WR = 0.330                      # tyre radius
ZC, RA = 0.335, 0.375           # wheel arch: centre height, radius


# ---- plan outline at the widest line (the chrome bumpers stand 5 cm outside it) -------------------------------------------
_O = [(0, -2.3000), (.150, -2.2985), (.300, -2.2920), (.420, -2.2830), (.540, -2.2680), (.640, -2.2480), (.725, -2.2150), (.790, -2.1620), (.832, -2.0850),
      (.856, -1.9800), (.872, -1.8500), (.886, -1.6800), (.895, -1.5000), (.899, -1.3500), (.9005, -1.1500), (.9010, -.9500), (.9020, -.7000), (.9035, -.4500), (.9060, -.1500),
      (.9090, .2000), (.9130, .5000), (.9165, .7200), (.9195, .9200), (.9210, 1.1000), (.9210, 1.3000), (.9180, 1.5000), (.9100, 1.6700), (.8960, 1.8200), (.8740, 1.9600),
      (.8380, 2.0850), (.7800, 2.1800), (.6900, 2.2400), (.5500, 2.2720), (.3700, 2.2880), (.1850, 2.2950), (0, 2.2970)]
_plan = Outline(_O, nose=1.15, tail=1.10, side=(.85, .95))
SMAX, outline, s_y, s_nose, s_tail = _plan.max, _plan.at, _plan.s_y, _plan.s_nose, _plan.s_tail


# ---- columns of the ring: name, s on the lower rows (a number or f(z)), where it meets the last row, segments to the next ---
def curve(*pts):
    m = Mono(sorted(pts))
    return lambda z: s_y(m(z))


def dr(d):
    """The door's rear edge, d behind it: round into the sill, up and back, over the shoulder forward again."""
    return curve(*[(z, y + d) for z, y in ((.150, .560), (.260, .588), (.370, .602), (.550, .614), (.700, .624), (.800, .630), (.880, .632))])


COLS = [
    ("F0", 0.0, ("n", 0.0), 3),
    ("F1", s_nose(.470), ("n", .440), 2),                       # the grille's side; over it the bonnet's crease begins
    ("FG", s_nose(.525), ("n", .490), 2),                       # the lamp's square begins
    ("F2", s_nose(.645), ("n", .600), 3),
    ("FC", s_nose(.765), ("n", .715), 1),                       # its outer side; the bonnet's side gap comes down to it
    ("FE", s_y(-2.090), ("y", -2.020), 1),
    ("LE", s_y(-1.950), ("y", -1.850), 3),
    ("A0", None, ("y", -1.660), 3),
    ("AX", None, ("y", -1.420), 3),
    ("A1", None, ("y", -1.200), 3),
    ("HR", s_y(-.890), ("y", -.800), 1),                        # bonnet's rear corner
    ("WB", s_y(-.800), ("y", -.735), 1),                        # windscreen's foot
    ("DF", curve((.15, -.600), (.285, -.612), (.45, -.624), (.70, -.636), (.86, -.640)), ("y", -.645), 2),
    ("GS", s_y(-.540), ("y", -.545), 4),                        # door glass begins
    ("WT", s_y(-.190), ("y", -.170), 5),                        # windscreen's upper corner
    ("BF", dr(-.055), ("y", .595), 1),
    ("DR", dr(0.0), ("y", .640), 2),
    ("QF", dr(.150), ("y", .800), 3),                           # the painted pillar ends, the small side window begins
    ("B0", None, ("y", .980), 3),
    ("BX", None, ("y", 1.380), 4),                              # the side window's tip; over it the roof's rear corner
    ("B1", None, ("y", 1.720), 3),                              # rear window's lower corner
    ("LR", s_y(1.915), ("y", 1.860), 2),                        # the rear corner begins
    ("SR", s_tail(.775), ("y", 2.030), 3),                      # the tail lamp's outer end
    ("RC", s_tail(.655), ("t", .650), 3),                       # boot lid's side gap
    ("R2", s_tail(.410), ("t", .410), 3),                       # tail lamp's inner end
    ("R1", s_tail(.200), ("t", .200), 4),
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
assert NX == CI["R0"] - CI["RC"]

# ---- rows: heights z and insets a from the outline, per key column; between them monotone along the car ------------------
KEYS = ["F0", "F1", "FG", "F2", "FC", "FE", "LE", "A0", "A1", "DF", "DR", "B0", "B1", "LR", "SR", "RC", "R2", "R1", "R0"]
ROWZ = {
    "lo": [.215, .215, .215, .214, .212, .208, .204, .200, .190, .188, .188, .195, .250, .262, .275, .285, .290, .290, .290],
    "li": [.255, .255, .255, .254, .252, .250, .246, .240, .225, .222, .222, .230, .290, .302, .315, .322, .325, .325, .325],
    "ml": [.305, .305, .305, .305, .304, .302, .302, .305, .400, .410, .415, .410, .345, .350, .358, .365, .368, .368, .368],
    "mb": [.350, .350, .350, .350, .350, .352, .356, .362, .480, .490, .495, .485, .405, .405, .405, .408, .410, .410, .410],
    "mt": [.400, .400, .400, .400, .400, .404, .412, .425, .545, .560, .565, .545, .460, .455, .450, .450, .450, .450, .450],
    "bt": [.445, .445, .445, .445, .445, .448, .458, .475, .575, .630, .640, .575, .510, .505, .500, .498, .498, .498, .498],
    "bi": [.475, .475, .475, .475, .475, .480, .495, .520, .590, .690, .700, .592, .540, .545, .545, .545, .545, .545, .545],
    "lb": [.500, .500, .500, .500, .500, .510, .540, .565, .605, .735, .745, .610, .605, .600, .588, .580, .580, .580, .580],
    "gt": [.700, .700, .700, .700, .700, .702, .708, .715, .735, .768, .778, .748, .758, .762, .766, .766, .766, .766, .766],
    "ch": [.735, .735, .735, .736, .738, .745, .755, .770, .790, .806, .816, .836, .846, .845, .836, .826, .823, .822, .822],
}
ROWA = {
    "lo": [.070, .070, .070, .068, .064, .058, .052, .046, .050, .052, .052, .046, .050, .052, .060, .070, .072, .072, .072],
    "li": [.048, .048, .048, .046, .043, .038, .034, .030, .030, .032, .032, .028, .032, .034, .042, .050, .052, .052, .052],
    "ml": [.032, .032, .032, .031, .029, .026, .023, .021, .015, .016, .016, .014, .021, .023, .030, .036, .038, .038, .038],
    "mb": [.022, .022, .022, .021, .020, .018, .016, .014, .008, .009, .009, .007, .013, .015, .021, .026, .028, .028, .028],
    "mt": [.015, .015, .015, .014, .013, .012, .010, .009, .004, .005, .005, .004, .007, .009, .014, .018, .020, .020, .020],
    "bt": [.010, .010, .010, .010, .009, .008, .006, .005, .003, .001, .001, .002, .004, .005, .010, .013, .014, .014, .014],
    "bi": [.008, .008, .008, .008, .007, .005, .004, .003, .002, .000, .000, .001, .002, .003, .007, .010, .011, .011, .011],
    "lb": [.006, .006, .006, .006, .005, .004, .002, .001, .001, .001, .001, .000, .000, .001, .005, .008, .009, .009, .009],
    "gt": [.006, .006, .006, .006, .006, .006, .006, .006, .007, .006, .006, .004, .004, .006, .013, .020, .022, .022, .022],
    "ch": [.013, .013, .013, .014, .015, .016, .016, .016, .016, .016, .015, .012, .012, .015, .023, .030, .032, .032, .032],
}
ROWK = ["lo", "li", "ml", "mb", "mt", "bt", "bi", "lb", "gt", "ch"]
SUB = [1, 3, 1, 2, 1, 2, 2, 3, 1]                                 # segments between those rows
KINK = {"li", "ch"}
NUP = 6                                                           # segments from "ch" up to the last row
RI = {}
_i = 0
for n_, k_ in zip(ROWK, SUB + [NUP]):
    RI[n_] = _i
    _i += k_
NR = _i + 1                                                       # rows of the ring; the last is the belt / bonnet edge
_kc = [CI[k] for k in KEYS]
# along the car the tables run over a length that is even near the nose and the tail
_colpos = []


def _col_s0(c):
    """A representative s of every dense column."""
    k = max(i for i, n in enumerate(NAMES) if CI[n] <= c)
    def v(i):
        n, s, _b, _k = COLS[i]
        if s is None:
            return s_y({"A0": AXF - .17, "AX": AXF, "A1": AXF + .17, "B0": AXR - .17, "BX": AXR, "B1": AXR + .17}[n])       # (mid-height)
        return s(.5) if callable(s) else s
    if CI[NAMES[k]] == c:
        return v(k)
    return lerp(v(k), v(k + 1), (c - CI[NAMES[k]]) / COLS[k][3])


_colpos = [_col_s0(c) for c in range(NC)]
ZT = {r: Mono([(_colpos[c], z) for c, z in zip(_kc, ROWZ[r])]) for r in ROWK}
AT = {r: Mono([(_colpos[c], a) for c, a in zip(_kc, ROWA[r])]) for r in ROWK}


def section(c):
    """The ring's lower rows at dense column c: [(z, a)]."""
    s = _colpos[c]
    zk = [ZT[r](s) for r in ROWK]
    ak = [AT[r](s) for r in ROWK]
    out = []
    # spans between kinks, each a monotone curve a(z) ... the shelf over a bumper is flat, so it runs on z + a
    i0 = 0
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


# ---- the ring's last row: bonnet edge, belt, boot edge ------------------------------------------------------------------
_ex = Mono([(-2.162, .715), (-2.020, .729), (-1.850, .741), (-1.660, .752), (-1.420, .764), (-1.200, .772), (-1.00, .778), (-.800, .782), (-.735, .784),
            (-.545, .788), (-.170, .792), (.200, .792), (.640, .786), (.800, .780), (.980, .768), (1.180, .748), (1.380, .722), (1.550, .694), (1.720, .668), (1.860, .656),
            (2.030, .651), (2.165, .650)])
_ez = Mono([(-2.162, .7720), (-2.020, .7900), (-1.850, .8060), (-1.660, .8220), (-1.420, .8410), (-1.200, .8560), (-1.00, .8660), (-.800, .8740), (-.735, .8760),
            (-.545, .8800), (-.170, .8840), (.200, .8890), (.640, .9000), (.800, .9090), (.980, .9200), (1.180, .9300), (1.380, .9350), (1.550, .9340), (1.720, .9300), (1.860, .9230),
            (2.030, .9040), (2.165, .8740)])
HX = .715                                                         # half the bonnet's width at its front corners
NOSE_Y = lambda x: -2.262 + .100 * (abs(x) / HX) ** 3.2
_nz = Mono([(0, .7850), (.20, .7840), (.34, .7810), (.440, .7780), (.500, .7760), (.600, .7740), (.715, .7720)])
NOSE_Z = lambda x: _nz(abs(x))
TX = .650
TAIL_Y = lambda x: 2.235 - .070 * (abs(x) / TX) ** 2.4
TAIL_Z = lambda x: .880 - .006 * (abs(x) / TX) ** 2.4


def edge_point(c):
    k = max(i for i, n in enumerate(NAMES) if CI[n] <= c)
    n, _s, (kind, v), seg = COLS[k]
    f = (c - CI[n]) / seg if seg else 0.0
    if f == 0:
        pass
    else:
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
FULL = Mono([(_colpos[CI[k]], v) for k, v in (("F0", .25), ("F2", .28), ("FC", .40), ("FE", .55), ("LE", .66), ("A0", .72), ("A1", .74), ("HR", .55), ("DF", .40),
                                              ("DR", .36), ("B0", .55), ("B1", .72), ("LR", .74), ("SR", .74), ("RC", .60), ("R0", .55))])


def arch_point(ax, c0, cm, c1, row, c):
    """The arch's crown between its two upper corners (dense columns c0..c1), on the circle."""
    z = ZT[row](_colpos[c0]), ZT[row](_colpos[c1])
    t0 = math.pi - math.asin((z[0] - ZC) / RA)
    t1 = math.asin((z[1] - ZC) / RA)
    t = lerp(t0, t1, (c - c0) / (c1 - c0))
    return ax + RA * math.cos(t), ZC + RA * math.sin(t)


# axle, columns of the opening's upper corners and middle, the row it reaches up to (in front it cuts the waist line, behind not)
ARCH = ((AXF, CI["A0"], CI["AX"], CI["A1"], "lb"), (AXR, CI["B0"], CI["BX"], CI["B1"], "lb"))


def in_arch(c):
    return next((a for a in ARCH if a[1] <= c <= a[3]), None)


def col_s(c, z):
    """s of dense column c at height z on the lower rows; the columns beside an arch end on its circle."""
    k = max(i for i, n in enumerate(NAMES) if CI[n] <= c)

    def v(i):
        n, s, _b, _k = COLS[i]
        if s is None:
            ax = AXF if n[0] == "A" else AXR
            if n in ("AX", "BX"):
                return s_y(ax)
            zc = min(z, ZT["lb"](_colpos[CI[n]]))      # above the opening's corner the column runs straight up
            zc = max(zc, ZC - .06)                       # and below the axle it falls straight, clear of the tyre
            h = math.sqrt(max(0.0, RA * RA - (zc - ZC) ** 2))
            up = max(0.0, z - zc)
            return s_y({"A0": ax - h + .10 * up, "A1": ax + h, "B0": ax - h + .20 * up, "B1": ax + h + .25 * up}[n])
        return s(z) if callable(s) else s
    if CI[NAMES[k]] == c:
        return v(k)
    return lerp(v(k), v(k + 1), (c - CI[NAMES[k]]) / COLS[k][3])


def lip(x, y, z):
    """The wheel arches' roll: the wing swells a little out to the arch's edge."""
    for ax in (AXF, AXR):
        d = math.hypot(y - ax, z - ZC) - RA
        if z > ZC - .12 and d < 0.10:
            return 0.0095 * (1 - sm(d / 0.10)) * sm((z - ZC + .12) / .12)
    return 0.0


def ring():
    """RING[r][c]: points of the ring (None inside the arches)."""
    G = [[None] * NC for _ in range(NR)]
    rch = RI["ch"]
    for c in range(NC):
        sec = section(c)
        ar = in_arch(c)
        E = edge_point(c)
        inside = ar and ar[1] < c < ar[3]
        for r in range(rch + 1):
            z, a = sec[r]
            if inside:
                r0 = RI[ar[4]]
                if r < r0:
                    continue
                y, z0 = arch_point(*ar, c)
                f = (r - r0) / (rch - r0) if rch > r0 else 0.0
                s = lerp(s_y(y), col_s(c, sec[rch][0]), f) if f else s_y(y)
                z = lerp(z0, sec[rch][0], f)
                a = lerp(0.0 if r0 == rch else sec[r0][1], a, f) if f else sec[r0][1]
            else:
                s = col_s(c, z)
            x, y, nx, ny = outline(s)
            o = lip(x, y, z) - a
            G[r][c] = Vector((x + nx * o, y + ny * o, z))
        P = G[rch][c]
        q = FULL(_colpos[c])
        mid = (P + E) * 0.5
        box = Vector((P.x, P.y, E.z))
        C = mid.lerp(box, q)
        for j in range(1, NUP + 1):
            t = j / NUP
            G[rch + j][c] = P * (1 - t) ** 2 + C * (2 * t * (1 - t)) + E * (t * t)
    return G


# ---- top ----------------------------------------------------------------------------------------------------------------
HOOD_Z = Spline(*zip(*[(-2.262, .7850), (-2.100, .8110), (-1.900, .8370), (-1.700, .8590), (-1.420, .8850), (-1.200, .9010), (-1.040, .9110), (-.935, .9150)]))
ROOF_Z = Spline(*zip(*[(-.190, 1.2180), (-.087, 1.2530), (.009, 1.2720), (.104, 1.2850), (.295, 1.2980), (.390, 1.3000), (.485, 1.2985), (.676, 1.2880), (.867, 1.2680), (.960, 1.2530)]))
ROOF_E = Spline(*zip(*[(-.170, (.612, 1.1830)), (-.050, (.594, 1.2210)), (.120, (.582, 1.2460)), (.300, (.576, 1.2580)), (.480, (.574, 1.2590)), (.660, (.575, 1.2520)), (.840, (.578, 1.2360)), (.970, (.581, 1.2180))]))
DECK_Z = Spline(*zip(*[(1.800, .9420), (1.900, .9440), (2.020, .9360), (2.140, .9120), (2.235, .8800)]))
TOPY = {"WT": -.170, "BF": .655, "DR": .700, "QF": .830, "B0": .890, "BX": .970}         # the roof's edge over the belt's columns
JS = list(range(NX, CI["RC"] + 1))                                                          # the ring's columns along the side: the top's rows
TI = {0: 0.0, 4: .41, 7: .70, 10: 1.0}
CREASE = 3                                                                                 # the bonnet's crease runs along this column


def col_t(i, y):
    """Share of the half width at which column i runs at y (the bonnet's crease leans out toward the screen)."""
    k = sm((y + 1.95) / 1.05)
    c = sm((y + .80) / .10) * (1 - sm((y - 1.72) / .20))                                     # over the cabin the last strip is the pillar
    a = [0, .205, .410, .615, .657, .699, .769, .839, .893, .946, 1.0]
    b = [0, .240, .480, .720, .755, .790, .835, .880, .920, .960, 1.0]
    g = [0, .149, .299, .448, .502, .555, .655, .745, .835, .9165, 1.0]
    u = lerp(a[i], b[i], k)
    u = lerp(u, g[i], c)
    if y > 1.72:
        d = [0, .077, .154, .231, .308, .415, .523, .631, .754, .877, 1.0]
        u = lerp(u, d[i], sm((y - 1.72) / .40))
    return u


def front_y(t):                                                                            # the curves across the car, at share t of the half width
    return NOSE_Y(t * HX)


def hood_rear(t):
    return -.935 + .135 * t ** 3.0


def screen_foot(t):
    return -.800 + .065 * t ** 3.0, .8900 - .014 * t ** 3.0


def screen_head(t):
    return -.190 + .020 * t ** 2.2


def roof_rear(t):
    return .960 + .010 * t ** 2


def back_foot(t):
    return 1.800 - .080 * t ** 2.8, .942 - .012 * t ** 2.2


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
                k = (E.y - front_y(1)) / (hood_rear(1) - front_y(1))
                t = col_t(i, E.y)
                y = lerp(front_y(t), hood_rear(t), k)
                x = E.x * t
                zc = HOOD_Z(lerp(front_y(0), hood_rear(0), k))
                z = crown_z(zc, E.z, t, 2.3)
                z += (NOSE_Z(t * HX) - crown_z(HOOD_Z(front_y(0)), NOSE_Z(HX), t, 2.3)) * (1 - k) ** 3
            elif c < c_wb:
                raise AssertionError
            elif c <= c_wt:                                                                 # windscreen
                k = (c - c_wb) / (c_wt - c_wb)
                k = (E.y + .735) / (.735 - .170)
                t = col_t(i, -.70 + .5 * k)
                y0, z0 = screen_foot(t)
                y1 = screen_head(t)
                z1 = crown_z(ROOF_Z(-.190), ROOF_E(-.170)[1], t, 2.5)
                xe = lerp(.784, ROOF_E(-.170)[0], k) + .010 * 4 * k * (1 - k)
                x = xe * t
                b = 4 * k * (1 - k)
                y = lerp(y0, y1, k) - .006 * b
                z = lerp(z0, z1, k) + .005 * b
            elif c <= c_bx:                                                                 # roof
                ye = top_edge_y(c)
                k = (ye - TOPY["WT"]) / (TOPY["BX"] - TOPY["WT"])
                t = col_t(i, ye)
                y = lerp(screen_head(t), roof_rear(t), k)
                xe, ze = ROOF_E(ye)
                x = xe * t
                p = 2.5
                z = crown_z(ROOF_Z(lerp(-.190, .960, k)), ze, t, p)
            elif c <= c_b1:                                                                 # rear window
                k = (c - c_bx) / (c_b1 - c_bx)
                t = col_t(i, lerp(1.000, 1.720, k))
                y0, z0 = roof_rear(t), crown_z(ROOF_Z(.960), ROOF_E(.970)[1], t, 2.5)
                y1, z1 = back_foot(t)
                b = 4 * k * (1 - k)
                xe = lerp(ROOF_E(.970)[0], _ex(1.720), k) + .004 * b
                x = xe * t
                y = lerp(y0, y1, k) + .004 * b
                z = lerp(z0, z1, k) + (.024 + .016 * t ** 3) * b                       # the pillars stand a little higher than the glass between them
            else:                                                                           # boot deck
                k = (E.y - back_foot(1)[0]) / (TAIL_Y(TX) - back_foot(1)[0])
                t = col_t(i, E.y)
                y = lerp(back_foot(t)[0], TAIL_Y(t * TX), k)
                x = E.x * t
                z = crown_z(DECK_Z(lerp(1.800, 2.235, k)), E.z, t, 2.2)
                z += (TAIL_Z(t * TX) - crown_z(DECK_Z(2.235), TAIL_Z(TX), t, 2.2)) * k ** 3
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
    for mid, w in ((c_wt, 3), (c_bx, 2)):
        for _ in range(3):
            e = {c: T[c - NX][NX].copy() for c in range(mid - w - 1, mid + w + 2)}
            for c in range(mid - w, mid + w + 1):
                d = (e[c - 1] + e[c + 1]) * .5 - e[c]
                d *= .5 * (1 - abs(c - mid) / (w + 1))
                for i in range(NX + 1):
                    T[c - NX][i] += d * (i / NX) ** 8
    print("FAIR bonnet and wings moved up to %.1f mm, flanks up to %.1f mm" % (faired(G, T) * 1000, flanks(G, T) * 1000))
    dome = {CREASE: 1.0, CREASE + 1: .22}                                                   # the bonnet's raised middle, put on after the fairing: a clear step along the crease
    for c in range(NX + 1, c_hr + 1):
        k = (T[c - NX][0].y - front_y(0)) / (hood_rear(0) - front_y(0))
        for i in range(NX + 1):
            T[c - NX][i].z += .0150 * sm(k / .80) * (1.0 if i < CREASE else dome.get(i, 0.0))
    return T


def faired(G, T):
    """The bonnet, its roll down to the gap over the grille and the lamps, and the front wings' shoulders as one surface without ripples
    (G is changed too); only heights move."""
    last, lo = NR - 1, RI["ch"]
    cs = list(range(NX + 1, CI["HR"] + 1))
    for i in range(NX + 1):
        T[0][i] = G[last][i]                                     # one point for both patches
    for c in cs:
        T[c - NX][NX] = G[last][c]
    across = [[T[c - NX][i] for i in range(NX + 1)] + [G[r][c] for r in range(last - 1, lo - 1, -1)] for c in cs]
    along = [[G[r][i] for r in range(lo, last)] + [T[0][i]] + [T[c - NX][i] for c in cs] for i in range(NX + 1)]
    along += [[G[r][c] for c in range(0, CI["WB"] + 1)] for r in range(lo + 1, last + 1)]
    stay = [G[lo][c] for c in range(CI["WB"] + 1)] + list(T[CI["HR"] - NX]) + [G[r][c] for r in range(lo, last + 1) for c in (CI["HR"], CI["WB"])]
    far = fair(across + along, stay, .004, (2,))
    for i in range(NX + 1):
        T[0][i] = G[last][i].copy()
    for c in cs:
        T[c - NX][NX] = G[last][c].copy()
    return far


def flanks(G, T):
    """The sides over the wheel arches, from the lamp's tip to the tail lamp's: only their width moves; the belt and the row the arches cut stay."""
    last, lo, ch = NR - 1, RI["lb"], RI["ch"]
    cs = list(range(CI["LE"], CI["SR"] + 1))
    mb, a1, b0 = RI["mb"], CI["A1"], CI["B0"]
    along = [[G[r][c] for c in cs] for r in range(lo, last)] + [[G[r][c] for c in range(a1, b0 + 1)] for r in range(mb, lo)]
    across = [[G[r][c] for r in range(mb if a1 <= c <= b0 else lo, last + 1)] for c in cs]
    stay = [G[last][c] for c in cs] + [G[lo][c] for c in cs if c <= a1 or c >= b0] + [G[r][c] for r in range(lo, last) for c in (cs[0], cs[1], cs[-2], cs[-1])]
    stay += [G[mb][c] for c in range(a1, b0 + 1)] + [G[r][c] for r in range(mb, lo) for c in (a1, b0)]
    far = fair(along + across, stay, .012, (0,))
    for c in cs:                                                 # the shoulder line, from behind the front wheel to the tail lamp: the skin stands out to it
        k = sm((c - CI["A1"]) / 5) * (1 - sm((c - CI["LR"]) / (CI["SR"] - CI["LR"])))
        for r, d in ((ch - 1, -.0015), (ch, .0050), (ch + 1, -.0020)):
            G[r][c].x += d * k
    return far


SK = 7                                                                                     # rows of the side windows' patch


def side(G, T):
    """SIDE[k][c - c_wb]: from the belt (k 0) to the roof's edge (k SK - 1) over the columns between the screens' feet."""
    c0, c1 = CI["WB"], CI["B1"]
    last = NR - 1
    S = [[None] * (c1 - c0 + 1) for _ in range(SK)]
    for c in range(c0, c1 + 1):
        A, B = G[last][c], T[c - NX][NX]
        h = (B - A).length
        lo, hi = min(.016, .12 * h), h - min(.040, .30 * h)
        ts = [0.0] + [lerp(lo, hi, j / (SK - 3)) / h if h > 1e-6 else 0.0 for j in range(SK - 2)] + [1.0]
        for k, t in enumerate(ts):
            b = 4 * t * (1 - t) * min(.026, .09 * h)
            S[k][c - c0] = A.lerp(B, t) + Vector((b * .85, 0, b * .5))
    return S
