"""
The outer skin of muscle-70: a wide, low two-door hardtop of the class of 1970. A long bonnet with a raised middle, one mouth over the whole
nose for four round lamps, a sharp line along the side that dips in the door and climbs over the rear wheel, a sunk panel across the tail.
4.86 x 1.93 x 1.29 m, wheelbase 2.794, tyres 0.33 m. One structured grid of quads, as pony_60s_shell.py: ring, top, side.
Blender axes: Z up, nose -Y, the car's left +X.
"""
import math
from mathutils import Vector
from cargrid import Mono, Outline, Spline, fair, lerp, sm

AXF, AXR = -1.397, 1.397
WR = 0.330                      # tyre radius
ZC, RA = 0.282, 0.382           # wheel arch: centre height (under the axle: the arch comes down close over the tyre), radius


# ---- plan outline at the widest line (the chrome bumpers stand outside it) ------------------------------------------------
_O = [(0, -2.3500), (.150, -2.3480), (.300, -2.3420), (.450, -2.3320), (.580, -2.3190), (.690, -2.3040), (.770, -2.2890), (.822, -2.2700), (.855, -2.2380),
      (.8715, -2.1920), (.8800, -2.1300), (.8890, -2.0300), (.9010, -1.9000), (.9125, -1.7600), (.9250, -1.6040), (.9370, -1.4400), (.9455, -1.2970), (.9510, -1.1490),
      (.9550, -.9500), (.9580, -.7000), (.9610, -.3000), (.9630, .1000), (.9650, .5000), (.9665, .8000), (.9670, 1.0000), (.9655, 1.2300), (.9620, 1.4000), (.9570, 1.5400),
      (.9495, 1.6900), (.9405, 1.8300), (.9280, 1.9800), (.9130, 2.1200), (.8970, 2.2400), (.8840, 2.3150), (.8650, 2.3680), (.8280, 2.4000), (.7650, 2.4160), (.6500, 2.4270),
      (.5000, 2.4340), (.3000, 2.4385), (.1500, 2.4397), (0, 2.4400)]
_plan = Outline(_O, nose=.96, tail=.93, side=(.88, .88))
SMAX, outline, s_y, s_nose, s_tail = _plan.max, _plan.at, _plan.s_y, _plan.s_nose, _plan.s_tail


# ---- columns of the ring: name, s on the lower rows (a number or f(z)), where it meets the last row, segments to the next ---
def curve(*pts):
    m = Mono(sorted(pts))
    return lambda z: s_y(m(z))


def dr(d):
    """The door's rear edge, d behind it: round into the sill, up and back to the side's line, over the shoulder forward again."""
    return curve(*[(z, y + d) for z, y in ((.150, .600), (.235, .625), (.300, .660), (.340, .690), (.390, .714), (.470, .737), (.600, .754), (.700, .757))])


COLS = [
    ("F0", 0.0, ("n", 0.0), 3),
    ("F1", s_nose(.250), ("n", .250), 3),                       # the bonnet's raised middle
    ("F2", s_nose(.465), ("n", .465), 2),                       # the grille's side
    ("FG", s_nose(.560), ("n", .560), 2),
    ("FC", s_nose(.655), ("n", .655), 3),                       # the bonnet's side gap: it comes down between the two lamps
    ("FL", s_nose(.861), ("y", -2.225), 2),                     # the mouth's cells end here
    ("FE", s_y(-2.110), ("y", -2.110), 2),
    ("LE", s_y(-1.950), ("y", -1.950), 3),
    ("A0", None, ("y", -1.660), 3),
    ("AX", None, ("y", -1.397), 3),
    ("A1", None, ("y", -1.140), 3),
    ("HR", s_y(-.880), ("y", -.800), 1),                        # bonnet's rear corner
    ("DF", curve((.15, -.550), (.235, -.572), (.30, -.606), (.34, -.636), (.42, -.676), (.55, -.712), (.70, -.722)), ("y", -.700), 2),
    ("WB", s_y(-.540), ("y", -.600), 1),                        # windscreen's lower corner, behind the door's front edge
    ("GS", s_y(-.460), ("y", -.545), 4),                        # door glass begins
    ("WT", s_y(-.140), ("y", -.190), 5),                        # windscreen's upper corner
    ("BF", dr(-.045), ("y", .656), 1),
    ("DR", dr(0.0), ("y", .680), 2),
    ("QF", dr(.070), ("y", .703), 3),                           # the small side window begins right behind the door
    ("B0", None, ("y", .960), 3),
    ("BX", None, ("y", 1.340), 4),                              # over it the roof's rear corner
    ("B1", None, ("y", 1.585), 3),                              # rear window's lower corner
    ("LR", s_y(2.030), ("y", 1.930), 2),
    ("TE", s_y(2.270), ("y", 2.140), 2),                        # the rear corner begins
    ("SR", s_tail(.845), ("y", 2.250), 3),                      # the sunk panel's outer end
    ("RC", s_tail(.715), ("t", .715), 4),                       # boot lid's side gap
    ("R2", s_tail(.420), ("t", .420), 3),
    ("R1", s_tail(.155), ("t", .155), 3),                       # tail lamp's inner end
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

# ---- rows: heights z, insets a from the outline along its normal, per key column; between them monotone along the car ----
KEYS = ["F0", "FC", "FL", "FE", "LE", "A0", "A1", "DF", "DR", "B0", "BX", "B1", "LR", "TE", "SR", "RC", "R0"]
ROWZ = {
    "lo": [.290, .290, .290, .288, .282, .270, .215, .205, .205, .215, .240, .285, .330, .350, .360, .362, .362],
    "li": [.325, .325, .324, .322, .316, .302, .246, .236, .236, .246, .272, .318, .360, .380, .390, .392, .392],
    "ml": [.360, .360, .358, .355, .350, .338, .310, .296, .296, .312, .330, .355, .392, .412, .420, .422, .422],
    "mb": [.395, .395, .394, .392, .390, .384, .384, .390, .390, .386, .388, .398, .426, .444, .450, .452, .452],
    "mt": [.430, .430, .430, .430, .432, .432, .446, .466, .466, .448, .442, .444, .462, .478, .482, .482, .482],
    "bt": [.465, .465, .466, .468, .474, .480, .500, .534, .534, .502, .494, .492, .500, .512, .514, .514, .514],
    "bi": [.498, .498, .500, .506, .514, .524, .540, .588, .588, .542, .540, .538, .540, .548, .550, .550, .550],
    "lb": [.530, .530, .534, .544, .554, .566, .574, .630, .630, .576, .578, .580, .584, .588, .590, .590, .590],
    "gt": [.762, .762, .746, .706, .680, .674, .672, .670, .672, .690, .702, .704, .706, .724, .776, .784, .786],
    "ch": [.781, .780, .765, .730, .712, .705, .703, .701, .703, .720, .742, .746, .744, .756, .800, .808, .810],
}
_side = lambda *v: list(v)
ROWA = {
    "lo": [.000, .002, .022, .040, .050, .054, .060, .062, .062, .060, .060, .058, .050, .034, .014, .002, .000],
    "li": [.000, .002, .018, .034, .040, .042, .046, .048, .048, .046, .046, .044, .040, .027, .011, .002, .000],
    "ml": [.000, .002, .014, .026, .031, .034, .040, .042, .042, .040, .038, .036, .031, .021, .009, .001, .000],
    "mb": [.000, .001, .010, .018, .022, .024, .028, .028, .028, .028, .028, .027, .023, .015, .006, .001, .000],
    "mt": [.000, .001, .006, .011, .014, .015, .015, .013, .013, .015, .017, .017, .015, .010, .004, .000, .000],
    "bt": [.000, .000, .003, .006, .008, .008, .006, .004, .004, .006, .008, .009, .008, .006, .002, .000, .000],
    "bi": [.000, .000, .001, .003, .004, .004, .003, .001, .001, .003, .004, .004, .004, .003, .001, .000, .000],
    "lb": [.000, .000, .000, .001, .001, .002, .001, .000, .000, .001, .002, .002, .002, .001, .000, .000, .000],
    "gt": [.000, .000, .001, .001, .001, .001, .001, .001, .001, .001, .001, .001, .001, .001, .001, .000, .000],
    "ch": [.002, .002, .003, .002, .001, .001, .001, .001, .001, .001, .001, .001, .001, .002, .003, .002, .002],
}
ROWK = ["lo", "li", "ml", "mb", "mt", "bt", "bi", "lb", "gt", "ch"]
# how far the nose and the tail stand back along the car at a height (their corners are too tight to be drawn in along the normal)
TUCK_F = Mono([(.285, .235), (.325, .180), (.360, .132), (.395, .092), (.430, .058), (.465, .036), (.498, .021), (.530, .012), (.640, .004), (.757, .000), (.780, .002)])
TUCK_R = Mono([(.330, .310), (.362, .275), (.392, .215), (.422, .160), (.452, .110), (.482, .070), (.514, .040), (.550, .018), (.590, .004), (.640, .000), (.700, .014), (.786, .048), (.812, .064)])


def tuck(s, z):
    """How much further along the car (+ toward the tail) the skin stands than the plan outline, at arc length s and height z."""
    return TUCK_F(z) * sm((s_y(-1.86) - s) / (s_y(-1.86) - s_nose(.80))) - TUCK_R(z) * sm((s - s_y(1.95)) / (s_tail(.80) - s_y(1.95)))


SUB = [1, 2, 1, 2, 1, 2, 1, 3, 1]                                 # segments between those rows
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
_ex = Mono([(-2.320, .655), (-2.110, .660), (-1.950, .665), (-1.660, .677), (-1.397, .686), (-1.140, .695), (-.950, .702), (-.800, .716), (-.700, .800), (-.600, .843),
            (-.545, .847), (-.190, .850), (.200, .852), (.640, .853), (.725, .853), (.850, .851), (.960, .847), (1.150, .832), (1.340, .803), (1.585, .764), (1.770, .741),
            (1.930, .732), (2.140, .724), (2.250, .719), (2.320, .715)])
_ez = Mono([(-2.320, .7990), (-2.225, .8130), (-2.110, .8300), (-1.950, .8480), (-1.800, .8620), (-1.660, .8730), (-1.397, .8870), (-1.140, .8960), (-.950, .9010), (-.800, .9050), (-.700, .9070),
            (-.600, .9090), (-.190, .9080), (.200, .9070), (.500, .9085), (.640, .9130), (.725, .9190), (.850, .9340), (.960, .9470), (1.150, .9620), (1.340, .9680), (1.585, .9580), (1.770, .9450),
            (1.930, .9300), (2.140, .9010), (2.250, .8790), (2.320, .8620)])
HX = .655                                                         # half the bonnet's width at its front corners
NOSE_Y = lambda x: -2.338 + .043 * (abs(x) / HX) ** 2.2
_nz = Mono([(0, .8030), (.25, .8025), (.465, .8010), (.655, .7990)])
NOSE_Z = lambda x: _nz(abs(x))
TX = .715
TAIL_Y = lambda x: 2.338 - .020 * (abs(x) / TX) ** 2.4
TAIL_Z = lambda x: .8610 - .0010 * (abs(x) / TX) ** 2.4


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
FULL = Mono([(_colpos[CI[k]], v) for k, v in (("F0", .30), ("FC", .32), ("FL", .62), ("FE", .72), ("LE", .80), ("A0", .84), ("A1", .84), ("HR", .72), ("DF", .40), ("GS", .30),
                                              ("DR", .32), ("B0", .55), ("BX", .72), ("B1", .76), ("LR", .78), ("TE", .74), ("SR", .60), ("RC", .40), ("R0", .36))])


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
            return s_y({"A0": ax - h + .06 * up, "A1": ax + h, "B0": ax - h + .10 * up, "B1": ax + h + .10 * up}[n])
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
            y += tuck(s, z)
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
HOOD_Z = Spline(*zip(*[(-2.338, .8030), (-2.200, .8380), (-2.050, .8660), (-1.900, .8850), (-1.700, .9030), (-1.450, .9190), (-1.200, .9300), (-1.000, .9360), (-.930, .9380)]))
ROOF_Z = Spline(*zip(*[(-.235, 1.2200), (-.142, 1.2620), (-.043, 1.2820), (.057, 1.2895), (.255, 1.2930), (.450, 1.2900), (.650, 1.2800), (.850, 1.2580), (.950, 1.2410), (1.050, 1.2170), (1.154, 1.1840)]))
ROOF_E = Spline(*zip(*[(-.190, (.690, 1.1880)), (-.050, (.690, 1.2220)), (.120, (.688, 1.2350)), (.300, (.687, 1.2380)), (.500, (.685, 1.2320)), (.660, (.681, 1.2170)), (.850, (.671, 1.1880)), (1.000, (.657, 1.1560)), (1.154, (.638, 1.1140))]))
DECK_Z = Spline(*zip(*[(1.585, .9690), (1.740, .9570), (1.940, .9380), (2.136, .9110), (2.250, .8860), (2.338, .8610)]))
TOPY = {"WT": -.190, "BF": .562, "DR": .585, "QF": .607, "B0": .860, "BX": 1.154}        # the roof's edge over the belt's columns
JS = list(range(NX, CI["RC"] + 1))                                                          # the ring's columns along the side: the top's rows
CREASE = 3                                                                                 # the bonnet's raised middle ends along this column
T_NOSE = [x / HX for x in (0, .08333, .16667, .250, .32167, .39333, .465, .5125, .560, .6075, .655)]
T_HOOD = [0, .250, .500, .745, .800, .845, .880, .912, .942, .971, 1.0]
T_CAB = [0, .150, .300, .450, .560, .660, .745, .812, .868, .930, 1.0]
T_DECK = [x / TX for x in (0, .05167, .10333, .155, .24333, .33167, .420, .49375, .5675, .64125, .715)]


def mixed(a, b, k):
    return [lerp(p, q, k) for p, q in zip(a, b)]


def front_y(t):                                                                            # the curves across the car, at share t of the half width
    return NOSE_Y(t * HX)


def hood_rear(t):
    return -.965 + .165 * t ** 3.0


def screen_foot(t):
    return -.774 + .174 * t ** 2.4, .9480 - .0390 * t ** 2.6


def screen_head(t):
    return -.235 + .045 * t ** 2.2


def roof_rear(t):
    return 1.154


def back_foot(t):
    return 1.585, .9690 - .0110 * t ** 2.2


P_ROOF = 6.0                                                                                # the roof is flat and rolls over at its edge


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

    def bonnet(E, i):
        k = (E.y - front_y(1)) / (hood_rear(1) - front_y(1))
        yc = lerp(front_y(0), hood_rear(0), k)
        t = lerp(T_NOSE[i], T_HOOD[i], sm((yc + 1.76) / .34))
        z = crown_z(HOOD_Z(yc), E.z, t, 2.6)
        z += (NOSE_Z(t * HX) - crown_z(HOOD_Z(front_y(0)), NOSE_Z(HX), t, 2.6)) * (1 - k) ** 3
        return Vector((E.x * t, lerp(front_y(t), hood_rear(t), k), z))

    def screen(E, i, k):
        t = T_CAB[i]
        y0, z0 = screen_foot(t)
        y1, z1 = screen_head(t), crown_z(ROOF_Z(-.235), ROOF_E(-.190)[1], t, 3.0)
        b = 4 * k * (1 - k)
        xe = lerp(_ex(-.600), ROOF_E(-.190)[0], k) + .010 * b
        return Vector((xe * t, lerp(y0, y1, k) - .006 * b, lerp(z0, z1, k) + .005 * b))
    T = []
    for c in JS:
        E = G[last][c]
        row = []
        for i in range(NX + 1):
            if c <= c_hr:                                                                   # bonnet
                p = bonnet(E, i)
            elif c < c_wb:                                                                  # the cowl
                a_, b_ = bonnet(G[last][c_hr], i), screen(None, i, 0.0)
                p = a_.lerp(b_, (E.y - G[last][c_hr].y) / (G[last][c_wb].y - G[last][c_hr].y))
            elif c <= c_wt:                                                                 # windscreen
                p = screen(E, i, (E.y + .600) / .410)
            elif c <= c_bx:                                                                 # roof
                ye = top_edge_y(c)
                k = (ye - TOPY["WT"]) / (TOPY["BX"] - TOPY["WT"])
                t = T_CAB[i]
                xe, ze = ROOF_E(ye)
                z = crown_z(ROOF_Z(lerp(-.235, 1.154, k)), ze, t, lerp(3.0, P_ROOF, sm(k / .16)))
                p = Vector((xe * t, lerp(screen_head(t), roof_rear(t), k), z))
            elif c <= c_b1:                                                                 # rear window
                k = (c - c_bx) / (c_b1 - c_bx)
                t = T_CAB[i]
                y0, z0 = roof_rear(t), crown_z(ROOF_Z(1.154), ROOF_E(1.154)[1], t, P_ROOF)
                y1, z1 = back_foot(t)
                b = 4 * k * (1 - k)
                xe = lerp(ROOF_E(1.154)[0], _ex(1.585), k) + .004 * b
                p = Vector((xe * t, lerp(y0, y1, k) + .002 * b, lerp(z0, z1, k) + (.006 + .012 * t ** 3) * b))
            else:                                                                           # boot deck
                k = (E.y - back_foot(1)[0]) / (TAIL_Y(TX) - back_foot(1)[0])
                t = lerp(T_CAB[i], T_DECK[i], sm(k / .75))
                yc = lerp(1.585, 2.338, k)
                z = crown_z(DECK_Z(yc), E.z, t, 2.2)
                z += (TAIL_Z(t * TX) - crown_z(DECK_Z(2.338), TAIL_Z(TX), t, 2.2)) * k ** 3
                z += (.0070 if i == 0 else 0.0) * sm(k / .30) * (1 - sm((k - .90) / .10))      # the ridge along the lid's middle
                p = Vector((E.x * t, lerp(back_foot(t)[0], TAIL_Y(t * TX), k), z))
            row.append(p)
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
    dome = {CREASE: .94, CREASE + 1: .10}                                                   # the bonnet's raised middle, put on after the fairing: a clear step along its edge
    for c in range(NX + 1, c_hr + 1):
        k = (T[c - NX][0].y - front_y(0)) / (hood_rear(0) - front_y(0))
        for i in range(NX + 1):
            T[c - NX][i].z += (.0060 * sm(k / .25) + .0270 * sm((k - .22) / .34)) * (1.0 if i < CREASE else dome.get(i, 0.0))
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
    stay = [G[lo][c] for c in range(CI["WB"] + 1)] + list(T[CI["HR"] - NX]) + [G[r][c] for r in range(lo, last + 1) for c in range(CI["HR"], CI["WB"] + 1)]
    far = fair(across + along, stay, .004, (2,))
    for i in range(NX + 1):
        T[0][i] = G[last][i].copy()
    for c in cs:
        T[c - NX][NX] = G[last][c].copy()
    return far


def flanks(G, T):
    """The sides over the wheel arches, from the lamp's tip to the tail lamp's: only their width moves; the belt and the row the arches cut stay."""
    last, lo, ch = NR - 1, RI["lb"], RI["ch"]
    cs = list(range(CI["LE"], CI["TE"] + 1))
    mb, a1, b0 = RI["mb"], CI["A1"], CI["B0"]
    along = [[G[r][c] for c in cs] for r in range(lo, last)] + [[G[r][c] for c in range(a1, b0 + 1)] for r in range(mb, lo)]
    across = [[G[r][c] for r in range(mb if a1 <= c <= b0 else lo, ch + 1)] for c in cs] + [[G[r][c] for r in range(ch, last + 1)] for c in cs]   # the side's line stays a line
    stay = [G[last][c] for c in cs] + [G[lo][c] for c in cs if c <= a1 or c >= b0] + [G[r][c] for r in range(lo, last) for c in (cs[0], cs[1], cs[-2], cs[-1])]
    stay += [G[mb][c] for c in range(a1, b0 + 1)] + [G[r][c] for r in range(mb, lo) for c in (a1, b0)]
    far = fair(along + across, stay, .012, (0,))
    for c in cs:                                                 # the side's line: the skin stands out to it
        k = sm((c - CI["LE"]) / 4) * (1 - sm((c - CI["LR"]) / (CI["SR"] - CI["LR"])))
        for r, d in ((ch - 1, -.0010), (ch, .0040), (ch + 1, -.0015)):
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
