"""
The outer skin of the rally sedan (rally-sedan): an own design, not a drawing of any one car. Four doors, a notchback, wide wheel arches;
published size of its class's rally-bred saloon: 4415 x 1740 x 1440 mm, wheelbase 2540,
track 1490 / 1495, tyres 225/45 R17 (the overhangs, 905 / 970, are chosen). One structured grid of quads, as s13_shell.py: ring, top, side; the rear door's columns
are added (BG QM GE DE). Blender axes: Z up, nose -Y, the car's left +X.
"""
import math
from mathutils import Vector
from cargrid import Mono, Outline, Spline, fair, lerp, sm

AXF, AXR = -1.3025, 1.2375
WR = 0.317                      # tyre radius
ZC, RA = 0.322, 0.375           # wheel arch: centre height, radius


# ---- plan outline at the bumpers / the widest line ---------------------------------------------------------------------
_O = [(0, -2.200), (.14, -2.1975), (.28, -2.190), (.48, -2.164), (.605, -2.132), (.685, -2.093), (.737, -2.042), (.769, -1.970),
      (.795, -1.885), (.819, -1.79), (.842, -1.66), (.855, -1.52), (.861, -1.33), (.861, -.95), (.859, -.3), (.860, .3), (.862, .85), (.862, 1.15),
      (.857, 1.42), (.845, 1.65), (.831, 1.83), (.816, 1.965), (.797, 2.056), (.762, 2.117), (.697, 2.155), (.56, 2.175), (.305, 2.193), (0, 2.200)]
_O = [(x * .987, y * 2.2075 / 2.200) for x, y in _O]
_plan = Outline(_O)
SMAX, outline, s_y, s_nose, s_tail = _plan.max, _plan.at, _plan.s_y, _plan.s_nose, _plan.s_tail


# ---- columns of the ring: name, s on the lower rows (a number or f(z)), where it meets the last row, segments to the next ---
def curve(*pts):
    m = Mono(sorted(pts))
    return lambda z: s_y(m(z))


def dr(d):
    """The front door's rear edge, d behind it."""
    return curve(*[(z, y + d) for z, y in ((.19, .225), (.30, .212), (.45, .205), (.70, .210), (.90, .222))])


def de(d):
    """The rear door's rear edge, d behind it: down before the wheel and round into the sill."""
    return curve(*[(z, y + d) for z, y in ((.19, .710), (.30, .760), (.40, .806), (.50, .856), (.62, .932), (.76, 1.025), (.90, 1.105))])


S_FC, S_RC = s_nose(.681), s_tail(.697)
COLS = [
    ("F0", 0.0, ("n", 0.0), 4),
    ("F1", lambda z: s_nose(lerp(.318, .350, max(0.0, min(1.0, (z - .50) / .20)))), ("n", .350), 3),                        # grille / head lamp
    ("F2", s_nose(.515), ("n", .500), 3),
    ("FC", S_FC, ("n", .640), 1),                               # the bonnet's side gap
    ("FE", S_FC + .042, ("y", -1.945), 1),
    ("FD", S_FC + .100, ("y", -1.895), 1),
    ("SE", s_y(-1.862), ("y", -1.825), 1),
    ("LE", curve((.2, -1.800), (.58, -1.800), (.66, -1.755), (.78, -1.715)), ("y", -1.690), 3),   # bumper's end, the head lamp's tip
    ("A0", None, ("y", -1.455), 3),
    ("AX", None, ("y", -1.290), 3),
    ("A1", None, ("y", -1.115), 3),
    ("HR", s_y(-.900), ("y", -.830), 1),                        # bonnet's rear corner
    ("WB", s_y(-.842), ("y", -.780), 1),                        # windscreen's foot
    ("DF", curve((.19, -.745), (.30, -.765), (.45, -.780), (.70, -.775)), ("y", -.690), 2),
    ("GS", s_y(-.640), ("y", -.545), 4),                        # door glass begins
    ("WT", s_y(-.270), ("y", -.240), 4),                        # windscreen's upper corner
    ("BF", dr(-.062), ("y", .172), 1),
    ("DR", dr(0.0), ("y", .235), 1),
    ("BG", dr(.075), ("y", .312), 4),
    ("QM", curve((.19, .500), (.30, .520), (.62, .610), (.90, .690)), ("y", .715), 3),
    ("GE", de(-.040), ("y", 1.085), 1),                         # rear door's glass ends
    ("DE", de(0.0), ("y", 1.130), 2),
    ("B0", None, ("y", 1.232), 3),
    ("BX", None, ("y", 1.338), 3),                              # roof's rear corner
    ("B1", None, ("y", 1.450), 4),                              # rear window's lower corner
    ("LR", s_y(1.850), ("y", 1.790), 2),                        # the rear corner begins
    ("SR", curve((.24, 1.915), (.660, 1.915), (.722, 1.978), (.890, 1.978)), ("y", 1.865), 2),   # rear bumper's end, the tail lamp's tip
    ("RC", S_RC, ("t", .700), 3),                               # boot lid's side gap
    ("R2", s_tail(.560), ("t", .555), 3),
    ("R1", s_tail(.420), ("t", .420), 4),                       # tail lamp's inner end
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
KEYS = ["F0", "F1", "F2", "FC", "FE", "FD", "SE", "LE", "A0", "A1", "B0", "B1", "LR", "SR", "RC", "R2", "R1", "R0"]
ROWZ = {
    "lo": [.190, .190, .190, .190, .191, .192, .195, .200, .205, .205, .205, .235, .245, .248, .258, .268, .270, .270],
    "li": [.232, .232, .232, .232, .233, .234, .236, .240, .246, .246, .246, .272, .282, .285, .295, .305, .308, .308],
    "ml": [.300, .300, .300, .305, .310, .315, .325, .335, .345, .345, .350, .385, .395, .400, .410, .415, .415, .415],
    "mb": [.440, .440, .440, .440, .440, .440, .440, .440, .440, .440, .450, .465, .475, .480, .490, .495, .495, .495],
    "mt": [.500, .500, .500, .500, .500, .500, .500, .500, .500, .500, .510, .525, .535, .540, .550, .555, .555, .555],
    "bt": [.552, .552, .548, .546, .548, .552, .562, .576, .575, .575, .590, .610, .622, .625, .629, .631, .632, .632],
    "bi": [.568, .566, .562, .562, .565, .570, .582, .600, .605, .610, .632, .645, .652, .654, .656, .657, .658, .658],
    "lb": [.580, .578, .574, .575, .579, .586, .602, .626, .630, .638, .664, .670, .694, .702, .702, .702, .702, .702],
    "ch": [.722, .722, .726, .728, .738, .748, .757, .772, .672, .674, .760, .780, .882, .904, .908, .909, .909, .909],
}
ROWA = {
    "lo": [.078, .078, .075, .062, .058, .054, .046, .046, .046, .048, .046, .034, .026, .026, .034, .040, .042, .042],
    "li": [.050, .050, .048, .038, .036, .034, .030, .034, .034, .034, .032, .022, .016, .016, .022, .028, .030, .030],
    "ml": [.022, .022, .020, .016, .016, .016, .018, .020, .020, .020, .018, .014, .012, .012, .014, .014, .014, .014],
    "mb": [.000, .000, .000, .000, .002, .004, .008, .010, .012, .012, .010, .007, .004, .003, .000, .000, .000, .000],
    "mt": [.000, .000, .000, .000, .002, .003, .007, .008, .010, .010, .008, .005, .003, .002, .000, .000, .000, .000],
    "bt": [.014, .014, .014, .013, .012, .011, .009, .008, .006, .006, .004, .003, .004, .006, .014, .016, .016, .016],
    "bi": [.050, .050, .048, .040, .034, .028, .018, .009, .004, .004, .003, .002, .009, .020, .066, .082, .085, .085],
    "lb": [.058, .058, .056, .048, .042, .036, .024, .010, .003, .003, .002, .002, .012, .024, .074, .095, .100, .100],
    "ch": [.108, .108, .108, .098, .084, .068, .048, .020, .000, .000, .000, .000, .013, .030, .085, .108, .113, .113],
}
ROWK = ["lo", "li", "ml", "mb", "mt", "bt", "bi", "lb", "ch"]
SUB = [1, 3, 2, 1, 3, 2, 1, 3]                                    # segments between those rows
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
_ex = Spline(*zip(*[(-1.985, .640), (-1.90, .672), (-1.76, .702), (-1.56, .724), (-1.29, .742), (-.95, .757), (-.49, .772), (.18, .778), (.70, .776), (1.20, .765), (1.50, .744),
                    (1.85, .715), (1.995, .700)]))
_ez = Spline(*zip(*[(-1.985, .742), (-1.90, .775), (-1.76, .812), (-1.56, .856), (-1.29, .898), (-1.00, .921), (-.78, .929), (-.60, .934), (0.0, .950), (.50, .966), (1.07, .985), (1.45, .998),
                    (1.80, 1.000), (1.995, .992)]))
NOSE_Y = lambda x: -1.979 - .006 * (abs(x) / .640) ** 2.3
NOSE_Z = lambda x: .775 - .033 * (abs(x) / .640) ** 2.2
TAIL_Y = lambda x: 2.075 - .080 * (abs(x) / .700) ** 2.6
TAIL_Z = lambda x: 1.022 - .030 * (abs(x) / .700) ** 2.2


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
FULL = Mono([(_colpos[CI[k]], v) for k, v in (("F0", .21), ("F2", .22), ("FC", .34), ("FE", .50), ("SE", .70), ("LE", .76), ("A0", .83), ("A1", .84), ("HR", .72), ("DF", .50),
                                              ("DR", .34), ("B0", .50), ("B1", .78), ("LR", .87), ("SR", .88), ("RC", .91), ("R0", .92))])


def arch_point(ax, c0, cm, c1, row, c):
    """The arch's crown between its two upper corners (dense columns c0..c1), on the circle."""
    z = ZT[row](_colpos[c0]), ZT[row](_colpos[c1])
    t0 = math.pi - math.asin((z[0] - ZC) / RA)
    t1 = math.asin((z[1] - ZC) / RA)
    t = lerp(t0, t1, (c - c0) / (c1 - c0))
    return ax + RA * math.cos(t), ZC + RA * math.sin(t)


# axle, columns of the opening's upper corners and middle, the row it reaches up to (in front it cuts the waist line, behind not)
ARCH = ((AXF, CI["A0"], CI["AX"], CI["A1"], "ch"), (AXR, CI["B0"], CI["BX"], CI["B1"], "lb"))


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
            zc = min(z, ZT["ch" if n[0] == "A" else "lb"](_colpos[CI[n]]))      # above the opening's corner the column runs straight up
            h = math.sqrt(max(0.0, RA * RA - (zc - ZC) ** 2))
            up = max(0.0, z - zc)
            return s_y({"A0": ax - h, "A1": ax + h, "B0": ax - h + .42 * up, "B1": ax + h}[n])
        return s(z) if callable(s) else s
    if CI[NAMES[k]] == c:
        return v(k)
    return lerp(v(k), v(k + 1), (c - CI[NAMES[k]]) / COLS[k][3])


def lip(x, y, z):
    """The wide wheel arches: the wing swells out to the arch's edge."""
    for ax in (AXF, AXR):
        d = math.hypot(y - ax, z - ZC) - RA
        if z > ZC - .12 and d < 0.17:
            return 0.0200 * (1 - sm(d / 0.17)) * sm((z - ZC + .12) / .12)
    return 0.0


# the panel the tail lamps sit in, seen from above: flat across, then one round into the side, nowhere hollow
PANEL = Mono([(0, 2.1000), (.20, 2.0985), (.37, 2.0950), (.53, 2.0890), (.615, 2.0810), (.675, 2.0680), (.730, 2.0400), (.780, 1.9850), (.800, 1.9350), (.818, 1.8750)])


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
            if r >= RI["bi"] and c >= CI["SR"] - 1:              # (its rows lean: their place on the car's middle line)
                lean = ROWA["lb"][-1] - lerp(ROWA["lb"][-1], ROWA["ch"][-1], (r - RI["lb"]) / (rch - RI["lb"])) if r > RI["bi"] else .008
                G[r][c].y = PANEL(G[r][c].x) + lean * (1 - sm((G[r][c].x - .615) / .17))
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
HOOD_Z = Spline(*zip(*[(-1.979, .7750), (-1.78, .8380), (-1.50, .8930), (-1.20, .9300), (-1.005, .9500)]))
ROOF_Z = Spline(*zip(*[(-.285, 1.360), (-.15, 1.394), (.00, 1.4200), (.18, 1.4350), (.36, 1.4400), (.56, 1.4350), (.79, 1.4170), (1.020, 1.3830)]))
ROOF_E = Spline(*zip(*[(-.240, (.574, 1.321)), (-.150, (.5725, 1.349)), (-.020, (.570, 1.3750)), (.150, (.568, 1.3900)), (.350, (.567, 1.3950)), (.600, (.566, 1.3910)),
                       (.820, (.565, 1.3750)), (1.045, (.563, 1.3440))]))
DECK_Z = Spline(*zip(*[(1.640, 1.0350), (1.78, 1.0360), (1.92, 1.0320), (2.075, 1.0220)]))
TOPY = {"WT": -.240, "BF": .262, "DR": .318, "BG": .380, "QM": .640, "GE": .875, "DE": .910, "B0": .975, "BX": 1.045}         # the roof's edge over the belt's columns
JS = list(range(NX, CI["RC"] + 1))                                                          # the ring's columns along the side: the top's rows
TI = {0: 0.0, 4: .41, 7: .70, 10: 1.0}
CREASE = 5                                                                                 # the bonnet's crease runs along this column


def col_t(i, y):
    """Share of the half width at which column i runs at y (the bonnet's crease leans out toward the screen)."""
    k = sm((y + 1.95) / 1.05)
    c = sm((y + .84) / .10) * (1 - sm((y - 1.49) / .22))                                     # over the cabin the last strip is the pillar
    # nose: 0 .10 .20 .30 | .405 .50 ... 1
    a = [0, .102, .204, .305, .405, .504, .602, .700, .800, .900, 1.0]
    b = [0, .112, .224, .336, .448, .560, .620, .715, .810, .905, 1.0]
    g = [0, .112, .224, .336, .448, .555, .655, .745, .835, .9165, 1.0]
    u = lerp(a[i], b[i], k)
    u = lerp(u, g[i], c)
    if y > 1.49:
        d = [0, .079, .158, .236, .315, .425, .535, .645, .763, .882, 1.0]
        u = lerp(u, d[i], sm((y - 1.49) / .50))
    return u


def front_y(t):                                                                            # the curves across the car, at share t of the half width
    return NOSE_Y(t * .640)


def hood_rear(t):
    return -1.005 + .175 * t ** 2.6


def screen_foot(t):
    return -.900 + .120 * t ** 2.6, .940 - .011 * t ** 2.2


def screen_head(t):
    return -.285 + .045 * t ** 2.2


def roof_rear(t):
    return 1.020 + .025 * t ** 2


def back_foot(t):
    return 1.640 - .190 * t ** 2.8, 1.035 - .037 * t ** 2.2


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
                z += (NOSE_Z(t * .640) - crown_z(HOOD_Z(front_y(0)), NOSE_Z(.640), t, 2.3)) * (1 - k) ** 3
                h = .0165 * sm(k * 1.02) ** 0.9 if k > 0 else 0.0                            # the raised middle between the creases
                if i <= CREASE:
                    z += h * (0.35 + 0.65 * (i / CREASE) ** 2) - h * 0.35
                elif i == CREASE + 1:
                    z -= h * 0.15
            elif c < c_wb:
                raise AssertionError
            elif c <= c_wt:                                                                 # windscreen
                k = (c - c_wb) / (c_wt - c_wb)
                k = (E.y + .780) / (.780 - .240)
                t = col_t(i, -.70 + .5 * k)
                y0, z0 = screen_foot(t)
                y1 = screen_head(t)
                z1 = crown_z(ROOF_Z(-.285), ROOF_E(-.240)[1], t, 2.5)
                xe = lerp(.764, ROOF_E(-.240)[0], k) + .010 * 4 * k * (1 - k)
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
                z = crown_z(ROOF_Z(lerp(-.285, 1.020, k)), ze, t, p)
            elif c <= c_b1:                                                                 # rear window
                k = (c - c_bx) / (c_b1 - c_bx)
                t = col_t(i, lerp(1.035, 1.450, k))
                y0, z0 = roof_rear(t), crown_z(ROOF_Z(1.020), ROOF_E(1.045)[1], t, 2.5)
                y1, z1 = back_foot(t)
                b = 4 * k * (1 - k)
                xe = lerp(ROOF_E(1.045)[0], _ex(1.450), k) + .010 * b
                x = xe * t
                y = lerp(y0, y1, k) + .004 * b
                z = lerp(z0, z1, k) + lerp(.029, .011, t * t) * b
            else:                                                                           # boot deck
                k = (E.y - back_foot(1)[0]) / (TAIL_Y(.700) - back_foot(1)[0])
                t = col_t(i, E.y)
                y = lerp(back_foot(t)[0], TAIL_Y(t * .700), k)
                x = E.x * t
                z = crown_z(DECK_Z(lerp(1.640, 2.075, k)), E.z, t, 2.2)
                z += (TAIL_Z(t * .700) - crown_z(DECK_Z(2.075), TAIL_Z(.700), t, 2.2)) * k ** 3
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
    """The bonnet and the front wings' shoulders as one surface without ripples (G is changed too); only heights move."""
    last, lo = NR - 1, RI["ch"]
    cs = list(range(NX + 1, CI["HR"] + 1))
    for c in cs:
        T[c - NX][NX] = G[last][c]                               # one point for both patches
    across = [[T[c - NX][i] for i in range(NX + 1)] + [G[r][c] for r in range(last - 1, lo - 1, -1)] for c in cs]
    along = [[T[0][i]] + [T[c - NX][i] for c in cs] for i in range(NX + 1)] + [[G[r][c] for c in cs + [CI["WB"]]] for r in range(lo, last)]
    stay = list(T[0]) + list(T[CI["HR"] - NX]) + [G[lo][c] for c in cs] + [G[r][c] for r in range(lo, last) for c in (CI["HR"], CI["WB"])]
    far = fair(across + along, stay, .006, (2,))
    for c in cs:
        T[c - NX][NX] = G[last][c].copy()
    return far


SHOULDER = RI["ch"] + 2                                           # the ring row the shoulder line runs on


def flanks(G, T):
    """The sides from the front wing to the rear corner, over the arches: only their width moves; the belt and the waist stay."""
    last, lo = NR - 1, RI["ch"]
    cs = list(range(CI["LE"], CI["LR"] + 1))
    along = [[G[r][c] for c in cs] for r in range(lo, last)]
    across = [[G[r][c] for r in range(lo, last + 1)] for c in cs]
    stay = [G[last][c] for c in cs] + [G[lo][c] for c in cs] + [G[r][c] for r in range(lo, last) for c in (cs[0], cs[1], cs[-2], cs[-1])]
    far = fair(along + across, stay, .006, (0,))
    for c in cs:                                                 # the shoulder: one line from the lamp to the tail, the skin standing out to it
        k = sm((c - CI["LE"]) / 5) * (1 - sm((c - CI["BX"]) / (CI["LR"] - CI["BX"])))
        for r, d in ((SHOULDER - 1, .0030), (SHOULDER, .0095), (SHOULDER + 1, .0020)):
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
            b = 4 * t * (1 - t) * min(.014, .06 * h)
            S[k][c - c0] = A.lerp(B, t) + Vector((b * .85, 0, b * .5))
    return S
