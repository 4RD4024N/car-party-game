"""
The outer skin of the big-grilled coupe of 2020 (coupe-g22): two doors, a boot of its own, a bonnet that runs down to the lamps; measured off a
scaled four-view drawing (overall 4768 x 1852 x 1390 mm, wheelbase 2851, track 1573 / 1612, tyres 225/50 R17). One structured grid of
quads, as s13_shell.py: ring, top, side. Blender axes: Z up, nose -Y, the car's left +X.
"""
import math
from mathutils import Vector
from cargrid import Mono, Outline, Spline, fair, lerp, sm

AXF, AXR = -1.476, 1.375
WR = 0.329                      # tyre radius
ZC, RA = 0.332, 0.377           # wheel arch: centre height, radius


# ---- plan outline at the bumpers / the widest line ---------------------------------------------------------------------
_O = [(0, -2.3740), (.140, -2.3710), (.260, -2.3620), (.380, -2.3420), (.500, -2.3080), (.620, -2.2560), (.730, -2.1880), (.815, -2.1070), (.868, -2.0200),
      (.898, -1.9200), (.913, -1.8000), (.922, -1.6600), (.925, -1.5000), (.925, -1.3000), (.923, -1.1000), (.916, -.9000), (.908, -.7000), (.902, -.4500), (.899, -.1500),
      (.899, .2000), (.900, .5000), (.906, .7200), (.916, .8800), (.923, 1.0300), (.926, 1.2000), (.926, 1.4300), (.923, 1.6600), (.914, 1.8300), (.896, 1.9700),
      (.862, 2.0950), (.800, 2.2000), (.710, 2.2790), (.595, 2.3300), (.450, 2.3580), (.250, 2.3790), (0, 2.3860)]
_plan = Outline(_O, nose=1.15, tail=1.10, side=(.95, .95))
SMAX, outline, s_y, s_nose, s_tail = _plan.max, _plan.at, _plan.s_y, _plan.s_nose, _plan.s_tail


# ---- columns of the ring: name, s on the lower rows (a number or f(z)), where it meets the last row, segments to the next ---
def curve(*pts):
    m = Mono(sorted(pts))
    return lambda z: s_y(m(z))


def dr(d):
    """The door's rear edge, d behind it: round into the sill, up and back, over the shoulder forward again."""
    return curve(*[(z, y + d) for z, y in ((.170, .250), (.235, .300), (.300, .375), (.350, .440), (.504, .523), (.666, .580), (.750, .597), (.835, .588), (.920, .562))])


COLS = [
    ("F0", 0.0, ("n", 0.0), 3),
    ("F1", s_nose(.392), ("n", .372), 2),                       # the grille's side
    ("FG", s_nose(.470), ("n", .446), 2),                       # head lamp's inner end
    ("F2", s_nose(.640), ("n", .580), 3),
    ("FC", s_nose(.842), ("n", .752), 1),                       # the bonnet's side gap meets the lamp
    ("FE", s_y(-1.985), ("y", -1.850), 1),
    ("LE", curve((.17, -1.905), (.560, -1.900), (.640, -1.840), (.700, -1.790), (.76, -1.775)), ("y", -1.745), 3),   # the head lamp's tip
    ("A0", None, ("y", -1.640), 3),
    ("AX", None, ("y", -1.460), 3),
    ("A1", None, ("y", -1.240), 3),
    ("HR", s_y(-.945), ("y", -.850), 1),                        # bonnet's rear corner
    ("WB", s_y(-.860), ("y", -.790), 1),                        # windscreen's foot
    ("DF", curve((.17, -.725), (.30, -.738), (.50, -.746), (.75, -.744), (.86, -.722)), ("y", -.700), 2),
    ("GS", s_y(-.600), ("y", -.610), 4),                        # door glass begins
    ("WT", s_y(-.240), ("y", -.235), 5),                        # windscreen's upper corner
    ("BF", dr(-.060), ("y", .478), 1),
    ("DR", dr(0.0), ("y", .540), 5),
    ("B0", None, ("y", 1.010), 3),
    ("BX", None, ("y", 1.330), 4),                              # the side window's tip; over it the roof's rear corner
    ("B1", None, ("y", 1.800), 3),                              # rear window's lower corner
    ("LR", s_y(1.850), ("y", 1.900), 2),                        # the rear corner begins
    ("SR", curve((.20, 1.950), (.640, 1.950), (.780, 1.945), (.920, 1.925)), ("y", 2.030), 3),   # the tail lamp's tip
    ("RC", lambda z, m=Mono([(.17, .600), (.42, .590), (.60, .528), (.658, .528), (.692, .592), (.735, .628), (.800, .648), (.930, .668)]): s_tail(m(z)), ("t", .672), 3),                       # boot lid's side gap, round at its foot
    ("R2", s_tail(.500), ("t", .500), 3),
    ("R1", s_tail(.300), ("t", .300), 4),                       # tail lamp's inner end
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
    "lo": [.160, .160, .160, .162, .166, .170, .176, .178, .172, .170, .172, .176, .186, .190, .192, .194, .195, .195, .195],
    "li": [.196, .196, .196, .198, .203, .208, .214, .216, .212, .212, .216, .220, .224, .226, .228, .230, .231, .231, .231],
    "ml": [.325, .325, .325, .328, .334, .338, .340, .340, .318, .310, .432, .440, .360, .350, .348, .347, .346, .346, .346],
    "mb": [.420, .420, .420, .420, .420, .418, .414, .410, .420, .470, .520, .500, .430, .420, .420, .420, .420, .420, .420],
    "mt": [.480, .480, .478, .476, .474, .472, .468, .464, .480, .560, .590, .560, .510, .505, .505, .505, .505, .505, .505],
    "bt": [.530, .530, .528, .520, .518, .520, .522, .520, .540, .630, .650, .610, .570, .588, .606, .610, .612, .612, .612],
    "bi": [.560, .560, .556, .545, .545, .550, .556, .552, .570, .670, .690, .636, .590, .624, .650, .656, .656, .656, .656],
    "lb": [.662, .658, .642, .592, .612, .640, .690, .588, .610, .730, .750, .672, .668, .744, .790, .806, .818, .860, .866],
    "ch": [.712, .698, .682, .692, .742, .752, .732, .742, .780, .796, .814, .850, .896, .920, .932, .930, .916, .901, .901],
}
ROWA = {
    "lo": [.075, .075, .073, .070, .066, .062, .056, .056, .074, .076, .076, .060, .048, .046, .050, .070, .080, .084, .084],
    "li": [.034, .034, .034, .034, .034, .034, .032, .032, .036, .036, .036, .034, .026, .026, .030, .044, .050, .052, .052],
    "ml": [.010, .010, .010, .010, .012, .014, .016, .018, .018, .012, .010, .012, .014, .014, .016, .022, .026, .026, .026],
    "mb": [.004, .004, .004, .004, .006, .008, .012, .014, .018, .026, .022, .014, .010, .010, .010, .008, .006, .006, .006],
    "mt": [.002, .002, .002, .002, .003, .005, .009, .011, .014, .021, .018, .010, .006, .005, .004, .001, .000, .000, .000],
    "bt": [.006, .006, .006, .006, .007, .008, .008, .009, .010, .014, .012, .007, .004, .006, .010, .020, .026, .028, .028],
    "bi": [.010, .010, .010, .010, .012, .012, .010, .009, .008, .011, .010, .005, .003, .004, .006, .030, .046, .048, .048],
    "lb": [.036, .034, .028, .018, .022, .022, .016, .008, .006, .007, .008, .004, .002, .006, .020, .068, .090, .098, .100],
    "ch": [.146, .136, .108, .092, .082, .060, .024, .012, .022, .032, .034, .036, .046, .044, .042, .062, .072, .076, .076],
}
ROWK = ["lo", "li", "ml", "mb", "mt", "bt", "bi", "lb", "ch"]
SUB = [1, 3, 1, 1, 2, 1, 4, 3]                                    # segments between those rows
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
_ex = Mono([(-1.905, .752), (-1.850, .778), (-1.745, .800), (-1.640, .8110), (-1.460, .8200), (-1.240, .8250), (-1.05, .8240), (-.850, .8130), (-.790, .8120), (-.610, .8180),
            (-.235, .8170), (.150, .8100), (.540, .7980), (.860, .7820), (1.150, .7600), (1.330, .7360), (1.500, .7020), (1.650, .6620), (1.800, .6250), (1.900, .6260), (2.030, .6520),
            (2.120, .6660), (2.215, .6720)])
_ez = Mono([(-1.905, .7660), (-1.850, .7790), (-1.745, .8020), (-1.640, .8180), (-1.460, .8440), (-1.240, .8660), (-1.05, .8790), (-.850, .8870), (-.790, .8890), (-.610, .8960), (-.235, .9180),
            (.150, .9410), (.540, .9690), (.860, 1.0010), (1.150, 1.0330), (1.330, 1.0470), (1.500, 1.0550), (1.650, 1.0600), (1.800, 1.0620), (1.900, 1.0560), (2.030, 1.0420),
            (2.120, 1.0290), (2.215, 1.0140)])
NOSE_Y = lambda x: -2.105 + .200 * (abs(x) / .752) ** 3.6
_nz = Mono([(0, .7760), (.15, .7740), (.30, .7660), (.446, .7520), (.580, .7480), (.68, .7560), (.752, .7660)])
NOSE_Z = lambda x: _nz(abs(x))
TAIL_Y = lambda x: 2.328 - .113 * (abs(x) / .672) ** 2.6
TAIL_Z = lambda x: 1.036 - .022 * (abs(x) / .672) ** 2.4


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
            return 0.0070 * (1 - sm(d / 0.10)) * sm((z - ZC + .12) / .12)
    return 0.0


# the panel the tail lamps sit in, seen from above: flat across, then one round into the side, nowhere hollow
PANEL = Mono([(0, 2.2880), (.20, 2.2850), (.36, 2.2770), (.50, 2.2620), (.60, 2.2430), (.68, 2.2160), (.76, 2.1700), (.82, 2.1100), (.862, 2.0320), (.884, 1.9500)])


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
            if r >= RI["bi"] and c >= CI["SR"]:                  # the lid's hollow face and the lamps: a curve of its own, leaning back out to the lip
                up = (z - .656) / (.93 - .656)
                w = sm((c - CI["SR"]) / 3)
                G[r][c].y = lerp(G[r][c].y, PANEL(G[r][c].x) + .052 * (1 - sm(up / .55)) + .026 * sm((up - .45) / .60), w)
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
HOOD_Z = Spline(*zip(*[(-2.105, .7760), (-2.011, .8100), (-1.844, .8610), (-1.675, .9030), (-1.503, .9340), (-1.330, .9550), (-1.157, .9680), (-1.031, .9720)]))
ROOF_Z = Spline(*zip(*[(-.262, 1.3110), (-.180, 1.3410), (-.115, 1.3580), (.057, 1.3830), (.232, 1.3900), (.406, 1.3880), (.580, 1.3800), (.754, 1.3640), (.928, 1.3390), (1.050, 1.3180), (1.156, 1.2930)]))
ROOF_E = Spline(*zip(*[(-.235, (.604, 1.2660)), (-.100, (.582, 1.3110)), (.080, (.568, 1.3390)), (.260, (.562, 1.3500)), (.440, (.560, 1.3505)), (.630, (.561, 1.3425)),
                       (.810, (.565, 1.3240)), (.990, (.570, 1.2960)), (1.125, (.576, 1.2690))]))
DECK_Z = Spline(*zip(*[(1.872, 1.0790), (1.980, 1.0620), (2.120, 1.0490), (2.240, 1.0420), (2.328, 1.0360)]))
TOPY = {"WT": -.235, "BF": .585, "DR": .640, "B0": .920, "BX": 1.125}         # the roof's edge over the belt's columns
JS = list(range(NX, CI["RC"] + 1))                                                          # the ring's columns along the side: the top's rows
TI = {0: 0.0, 4: .41, 7: .70, 10: 1.0}
CREASE = 3                                                                                 # the bonnet's crease runs along this column


def col_t(i, y):
    """Share of the half width at which column i runs at y (the bonnet's crease leans out toward the screen)."""
    k = sm((y + 1.95) / 1.05)
    c = sm((y + .85) / .10) * (1 - sm((y - 1.80) / .20))                                     # over the cabin the last strip is the pillar
    a = [0, .165, .330, .495, .544, .593, .682, .771, .848, .924, 1.0]
    b = [0, .193, .387, .580, .620, .660, .730, .800, .868, .935, 1.0]
    g = [0, .149, .299, .448, .502, .555, .655, .745, .835, .9165, 1.0]
    u = lerp(a[i], b[i], k)
    u = lerp(u, g[i], c)
    if y > 1.80:
        d = [0, .1116, .2232, .3348, .4464, .5456, .6448, .744, .829, .914, 1.0]
        u = lerp(u, d[i], sm((y - 1.80) / .40))
    return u


def front_y(t):                                                                            # the curves across the car, at share t of the half width
    return NOSE_Y(t * .752)


def hood_rear(t):
    return -1.031 + .181 * t ** 3.0


def screen_foot(t):
    return -.915 + .125 * t ** 3.0, .9790 - .090 * t ** 3.0


def screen_head(t):
    return -.262 + .027 * t ** 2.2


def roof_rear(t):
    return 1.156 - .031 * t ** 2


def back_foot(t):
    return 1.872 - .072 * t ** 2.8, 1.079 - .017 * t ** 2.2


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
                z += (NOSE_Z(t * .752) - crown_z(HOOD_Z(front_y(0)), NOSE_Z(.752), t, 2.3)) * (1 - k) ** 3
                h = .0100 * sm(k * 1.02) ** 0.9 if k > 0 else 0.0                            # the raised middle between the creases
                if i <= CREASE:
                    z += h * (0.35 + 0.65 * (i / CREASE) ** 2) - h * 0.35
                elif i == CREASE + 1:
                    z -= h * 0.15
            elif c < c_wb:
                raise AssertionError
            elif c <= c_wt:                                                                 # windscreen
                k = (c - c_wb) / (c_wt - c_wb)
                k = (E.y + .790) / (.790 - .235)
                t = col_t(i, -.70 + .5 * k)
                y0, z0 = screen_foot(t)
                y1 = screen_head(t)
                z1 = crown_z(ROOF_Z(-.262), ROOF_E(-.235)[1], t, 2.5)
                xe = lerp(.812, ROOF_E(-.235)[0], k) + .010 * 4 * k * (1 - k)
                x = xe * t
                b = 4 * k * (1 - k)
                y = lerp(y0, y1, k) - .006 * b
                z = lerp(z0, z1, k) + .012 * b
            elif c <= c_bx:                                                                 # roof
                ye = top_edge_y(c)
                k = (ye - TOPY["WT"]) / (TOPY["BX"] - TOPY["WT"])
                t = col_t(i, ye)
                y = lerp(screen_head(t), roof_rear(t), k)
                xe, ze = ROOF_E(ye)
                x = xe * t
                p = 2.5
                z = crown_z(ROOF_Z(lerp(-.262, 1.156, k)), ze, t, p)
            elif c <= c_b1:                                                                 # rear window
                k = (c - c_bx) / (c_b1 - c_bx)
                t = col_t(i, lerp(1.140, 1.800, k))
                y0, z0 = roof_rear(t), crown_z(ROOF_Z(1.156), ROOF_E(1.125)[1], t, 2.5)
                y1, z1 = back_foot(t)
                b = 4 * k * (1 - k)
                xe = lerp(ROOF_E(1.125)[0], _ex(1.800), k) + .004 * b
                x = xe * t
                y = lerp(y0, y1, k) + .004 * b
                z = lerp(z0, z1, k) + .006 * b
            else:                                                                           # boot deck
                k = (E.y - back_foot(1)[0]) / (TAIL_Y(.672) - back_foot(1)[0])
                t = col_t(i, E.y)
                y = lerp(back_foot(t)[0], TAIL_Y(t * .672), k)
                x = E.x * t
                z = crown_z(DECK_Z(lerp(1.872, 2.328, k)), E.z, t, 2.2)
                z += (TAIL_Z(t * .672) - crown_z(DECK_Z(2.328), TAIL_Z(.672), t, 2.2)) * k ** 3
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
    far = fair(along + across, stay, .0012, (0,))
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
