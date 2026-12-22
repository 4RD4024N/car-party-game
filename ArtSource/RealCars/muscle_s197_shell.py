"""
The outer skin of the long-bonneted American coupe of 2013 (muscle-s197): two doors, small side windows behind them, a boot with a tail lip;
measured off a side elevation true to the factory's length and wheelbase, a front and rear elevation and a plan (overall 4788 x 1877 x 1417 mm,
wheelbase 2720, track 1575 / 1590, tyres 255/40 R19). One structured grid of quads, as coupe_g22_shell.py: ring, top, side.
Blender axes: Z up, nose -Y, the car's left +X.
"""
import math
from mathutils import Vector
from cargrid import Mono, Outline, Spline, fair, lerp, sm

AXF, AXR = -1.424, 1.296
WR = 0.343                      # tyre radius
ZC, RA = 0.350, 0.400           # wheel arch: centre height, radius


# ---- plan outline at the bumpers / the widest line ---------------------------------------------------------------------
_O = [(0, -2.3920), (.150, -2.3890), (.300, -2.3750), (.420, -2.3520), (.540, -2.3120), (.640, -2.2600), (.725, -2.1930), (.790, -2.1130), (.836, -2.0200),
      (.868, -1.9100), (.895, -1.7900), (.917, -1.6500), (.931, -1.5000), (.9355, -1.3500), (.9340, -1.1500), (.9300, -.9500), (.9265, -.7000), (.9245, -.4500), (.9235, -.1500),
      (.9235, .2000), (.9250, .5000), (.9290, .7200), (.9345, .9200), (.9375, 1.1000), (.9385, 1.3000), (.9350, 1.5000), (.9230, 1.6700), (.9030, 1.8200), (.8720, 1.9600),
      (.8240, 2.0900), (.7550, 2.2000), (.6600, 2.2800), (.5300, 2.3350), (.3600, 2.3690), (.1800, 2.3870), (0, 2.3930)]
_plan = Outline(_O, nose=1.15, tail=1.10, side=(.85, .95))
SMAX, outline, s_y, s_nose, s_tail = _plan.max, _plan.at, _plan.s_y, _plan.s_nose, _plan.s_tail


# ---- columns of the ring: name, s on the lower rows (a number or f(z)), where it meets the last row, segments to the next ---
def curve(*pts):
    m = Mono(sorted(pts))
    return lambda z: s_y(m(z))


def dr(d):
    """The door's rear edge, d behind it: round into the sill, up and back, over the shoulder forward again."""
    return curve(*[(z, y + d) for z, y in ((.150, .440), (.285, .500), (.370, .540), (.550, .592), (.750, .652), (.840, .660), (.920, .655))])


COLS = [
    ("F0", 0.0, ("n", 0.0), 3),
    ("F1", s_nose(.505), ("n", .440), 2),                       # the grille's side; over it the bonnet's crease begins
    ("FG", lambda z, m=Mono([(.135, .552), (.550, .566), (.760, .536), (.850, .530)]): s_nose(m(z)), ("n", .500), 2),                       # head lamp's inner end
    ("F2", s_nose(.680), ("n", .600), 3),
    ("FC", s_nose(.800), ("n", .715), 1),                       # the bonnet's side gap meets the lamp
    ("FE", s_y(-2.045), ("y", -1.920), 1),
    ("LE", curve((.17, -1.955), (.560, -1.950), (.640, -1.945), (.750, -1.985), (.80, -1.975)), ("y", -1.830), 3),   # the head lamp's tip
    ("A0", None, ("y", -1.660), 3),
    ("AX", None, ("y", -1.420), 3),
    ("A1", None, ("y", -1.200), 3),
    ("HR", s_y(-.890), ("y", -.800), 1),                        # bonnet's rear corner
    ("WB", s_y(-.800), ("y", -.735), 1),                        # windscreen's foot
    ("DF", curve((.15, -.595), (.285, -.612), (.45, -.658), (.70, -.686), (.86, -.680)), ("y", -.645), 2),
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
    "lo": [.135, .135, .137, .142, .150, .158, .165, .168, .150, .148, .150, .158, .235, .242, .248, .252, .262, .268, .268],
    "li": [.195, .195, .195, .197, .202, .208, .212, .214, .190, .188, .190, .198, .270, .278, .285, .288, .292, .294, .294],
    "ml": [.250, .250, .252, .258, .270, .285, .300, .310, .455, .462, .505, .500, .360, .360, .365, .370, .372, .372, .372],
    "mb": [.325, .325, .327, .332, .345, .360, .380, .390, .520, .530, .565, .550, .420, .420, .428, .432, .434, .434, .434],
    "mt": [.405, .405, .407, .410, .420, .435, .455, .465, .570, .600, .635, .600, .500, .500, .512, .520, .520, .520, .520],
    "bt": [.470, .470, .472, .475, .482, .495, .515, .530, .595, .680, .715, .625, .555, .565, .635, .650, .650, .650, .650],
    "bi": [.545, .545, .546, .548, .552, .562, .575, .580, .610, .745, .770, .637, .580, .592, .752, .760, .760, .760, .760],
    "lb": [.592, .594, .602, .614, .624, .632, .640, .624, .630, .790, .805, .650, .655, .680, .785, .785, .784, .784, .784],
    "gt": [.774, .757, .742, .731, .723, .720, .722, .715, .745, .815, .835, .790, .800, .835, .950, .955, .956, .956, .956],
    "ch": [.810, .794, .776, .763, .755, .752, .758, .790, .820, .838, .858, .888, .928, .952, .982, .988, .990, .990, .990],
}
ROWA = {
    "lo": [.060, .060, .058, .056, .054, .050, .046, .046, .060, .062, .062, .050, .050, .050, .056, .075, .085, .088, .088],
    "li": [.028, .028, .028, .028, .028, .028, .026, .026, .026, .030, .030, .026, .028, .028, .030, .046, .050, .052, .052],
    "ml": [.016, .016, .016, .016, .016, .016, .016, .016, .012, .010, .008, .010, .014, .014, .016, .024, .026, .026, .026],
    "mb": [.010, .010, .010, .010, .011, .012, .013, .014, .014, .018, .018, .012, .009, .009, .009, .012, .013, .013, .013],
    "mt": [.006, .006, .006, .006, .007, .008, .010, .011, .014, .028, .029, .011, .006, .005, .004, .004, .004, .004, .004],
    "bt": [.003, .003, .003, .004, .005, .007, .009, .010, .013, .029, .031, .010, .004, .003, .002, .000, .000, .000, .000],
    "bi": [.002, .002, .002, .003, .005, .008, .010, .010, .012, .025, .026, .009, .003, .004, .016, .028, .032, .032, .032],
    "lb": [.048, .046, .042, .036, .032, .028, .022, .008, .009, .016, .015, .008, .003, .006, .030, .055, .066, .066, .066],
    "gt": [.062, .060, .056, .054, .050, .042, .030, .010, .010, .015, .014, .012, .012, .020, .050, .095, .110, .110, .110],
    "ch": [.085, .082, .076, .068, .062, .052, .036, .014, .016, .020, .020, .022, .026, .034, .060, .110, .125, .125, .125],
}
ROWK = ["lo", "li", "ml", "mb", "mt", "bt", "bi", "lb", "gt", "ch"]
SUB = [1, 3, 1, 2, 1, 2, 2, 3, 1]                                 # segments between those rows
KINK = {"li", "bt", "bi", "lb", "ch"}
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
_ex = Mono([(-1.985, .715), (-1.920, .728), (-1.830, .741), (-1.745, .751), (-1.660, .7600), (-1.420, .7790), (-1.200, .7930), (-1.00, .8010), (-.800, .8050), (-.735, .8060),
            (-.545, .8110), (-.170, .8150), (.200, .8130), (.640, .8030), (.800, .7960), (.980, .7830), (1.180, .7620), (1.380, .7330), (1.550, .6980), (1.720, .6600), (1.860, .6480),
            (2.030, .6500), (2.130, .6500)])
_ez = Mono([(-1.985, .7850), (-1.920, .8080), (-1.830, .8360), (-1.745, .8600), (-1.660, .8790), (-1.420, .9170), (-1.200, .9400), (-1.00, .9520), (-.800, .9600), (-.735, .9620),
            (-.545, .9670), (-.170, .9760), (.200, .9870), (.640, 1.0050), (.800, 1.0190), (.980, 1.0360), (1.180, 1.0510), (1.380, 1.0610), (1.550, 1.0660), (1.720, 1.0680), (1.860, 1.0680),
            (2.030, 1.0620), (2.130, 1.0520)])
HX = .715                                                         # half the bonnet's width at its front corners
NOSE_Y = lambda x: -2.245 + .260 * (abs(x) / HX) ** 3.2
_nz = Mono([(0, .8320), (.20, .8290), (.34, .8180), (.440, .8020), (.500, .7900), (.600, .7820), (.715, .7850)])
NOSE_Z = lambda x: _nz(abs(x))
TX = .650
TAIL_Y = lambda x: 2.250 - .120 * (abs(x) / TX) ** 2.4
TAIL_Z = lambda x: 1.062 - .010 * (abs(x) / TX) ** 2.4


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


# the panel the tail lamps sit in, seen from above: flat across, then one round into the side, nowhere hollow
PANEL = Mono([(0, 2.2970), (.20, 2.2930), (.40, 2.2780), (.55, 2.2540), (.65, 2.2260), (.72, 2.1900), (.76, 2.1550), (.80, 2.1000), (.84, 2.0200), (.88, 1.9200)])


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
            if r >= RI["lb"] and c >= CI["SR"]:                  # the lamps' panel: a curve of its own, its head leaning forward
                up = (z - .785) / (.990 - .785)
                w = sm((c - CI["SR"]) / 3)
                G[r][c].y = lerp(G[r][c].y, PANEL(G[r][c].x) + .030 - .065 * up, w)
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
HOOD_Z = Spline(*zip(*[(-2.245, .8320), (-2.184, .8540), (-2.089, .8830), (-1.993, .9100), (-1.898, .9350), (-1.803, .9500), (-1.707, .9660), (-1.612, .9790), (-1.420, .9950), (-1.230, 1.0090), (-1.040, 1.0170), (-.935, 1.0190)]))
ROOF_Z = Spline(*zip(*[(-.190, 1.3270), (-.087, 1.3660), (.009, 1.3870), (.104, 1.4010), (.295, 1.4140), (.390, 1.4160), (.485, 1.4140), (.676, 1.4020), (.867, 1.3790), (.960, 1.3620)]))
ROOF_E = Spline(*zip(*[(-.170, (.628, 1.2880)), (-.050, (.607, 1.3310)), (.120, (.593, 1.3600)), (.300, (.587, 1.3730)), (.480, (.585, 1.3740)), (.660, (.586, 1.3660)), (.840, (.589, 1.3490)), (.970, (.592, 1.3310))]))
DECK_Z = Spline(*zip(*[(1.800, 1.0780), (1.900, 1.0830), (2.020, 1.0830), (2.140, 1.0750), (2.250, 1.0620)]))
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
    return -.800 + .065 * t ** 3.0, .9840 - .022 * t ** 3.0


def screen_head(t):
    return -.190 + .020 * t ** 2.2


def roof_rear(t):
    return .960 + .010 * t ** 2


def back_foot(t):
    return 1.800 - .080 * t ** 2.8, 1.078 - .010 * t ** 2.2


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
                xe = lerp(.806, ROOF_E(-.170)[0], k) + .010 * 4 * k * (1 - k)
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
                z = crown_z(DECK_Z(lerp(1.800, 2.250, k)), E.z, t, 2.2)
                z += (TAIL_Z(t * TX) - crown_z(DECK_Z(2.250), TAIL_Z(TX), t, 2.2)) * k ** 3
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
            T[c - NX][i].z += .0220 * sm(k / .80) * (1.0 if i < CREASE else dome.get(i, 0.0))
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
