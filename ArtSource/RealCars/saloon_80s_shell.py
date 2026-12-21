"""
The outer skin of saloon-80s: a compact four-door saloon of the early eighties, read off a measured four-view drawing (2.394 mm a pixel;
length 4430 and height 1384 came out against the published 4420 x 1678 x 1390, wheelbase 2665, track 1428 / 1415), tyres 185/65 R15.
One structured grid of quads, as rally_sedan_shell.py: ring, top, side. Its own: a grille's edge and the lamp's inner end are two columns
(F1 FG), for the grille stands higher than the lamps; the rear bumper ends behind the arch (SR); a waist line at a height of its own (WAIST).
Blender axes: Z up, nose -Y, the car's left +X.
"""
import math
from mathutils import Vector
from cargrid import Mono, Outline, Spline, fair, lerp, sm

AXF, AXR = -1.4535, 1.2115
WR = 0.311                      # tyre radius
ZC, RA = 0.316, 0.358           # wheel arch: centre height, radius


# ---- plan outline at the bumpers / the widest line ---------------------------------------------------------------------
_O = [(0, -2.210), (.15, -2.203), (.30, -2.184), (.45, -2.157), (.58, -2.124), (.665, -2.092), (.730, -2.050), (.772, -1.995),
      (.796, -1.925), (.808, -1.84), (.814, -1.74), (.818, -1.60), (.822, -1.45), (.827, -1.10), (.832, -.70), (.837, -.20), (.839, .30), (.838, .80),
      (.834, 1.20), (.822, 1.50), (.801, 1.75), (.780, 1.92), (.758, 2.02), (.722, 2.100), (.662, 2.153), (.56, 2.184), (.35, 2.202), (0, 2.210)]
_plan = Outline(_O)
SMAX, outline, s_y, s_nose, s_tail = _plan.max, _plan.at, _plan.s_y, _plan.s_nose, _plan.s_tail


# ---- columns of the ring: name, s on the lower rows (a number or f(z)), where it meets the last row, segments to the next ---
def curve(*pts):
    m = Mono(sorted(pts))
    return lambda z: s_y(m(z))


def dr(d):
    """The front door's rear edge, d behind it."""
    return curve(*[(z, y + d) for z, y in ((.19, .205), (.30, .198), (.40, .178), (.50, .170), (.73, .163), (.90, .175))])


def de(d):
    """The rear door's rear edge, d behind it: down before the wheel and round into the sill."""
    return curve(*[(z, y + d) for z, y in ((.19, .775), (.30, .797), (.46, .855), (.57, .908), (.64, .966), (.70, 1.040), (.75, 1.095), (.81, 1.135), (.93, 1.165))])


S_FC, S_RC = s_nose(.690), s_tail(.590)
COLS = [
    ("F0", 0.0, ("n", 0.0), 4),
    ("F1", s_nose(.340), ("n", .335), 1),                       # the grille's edge
    ("FG", s_nose(.374), ("n", .372), 2),                       # the head lamp's inner end
    ("F2", s_nose(.515), ("n", .510), 3),
    ("FC", S_FC, ("n", .672), 1),                               # the bonnet's side gap
    ("FE", S_FC + .042, ("y", -1.918), 1),
    ("FD", S_FC + .095, ("y", -1.885), 1),
    ("SE", s_y(-1.935), ("y", -1.845), 1),
    ("LE", curve((.2, -1.866), (.52, -1.864), (.735, -1.852)), ("y", -1.800), 3),                  # the head lamp's tip
    ("A0", None, ("y", -1.630), 3),
    ("AX", None, ("y", -1.4535), 3),
    ("A1", None, ("y", -1.270), 3),
    ("HR", s_y(-.945), ("y", -.905), 1),                        # bonnet's rear corner
    ("WB", s_y(-.895), ("y", -.855), 1),                        # windscreen's foot
    ("DF", curve((.19, -.783), (.30, -.790), (.46, -.815), (.60, -.838), (.74, -.850), (.90, -.835)), ("y", -.757), 2),
    ("GS", s_y(-.660), ("y", -.600), 4),                        # door glass begins
    ("WT", s_y(-.300), ("y", -.280), 4),                        # windscreen's upper corner
    ("BF", dr(-.062), ("y", .113), 1),
    ("DR", dr(0.0), ("y", .175), 1),
    ("BG", dr(.075), ("y", .250), 4),
    ("QM", curve((.19, .480), (.30, .490), (.62, .560), (.90, .680)), ("y", .690), 3),
    ("GE", de(-.050), ("y", 1.090), 1),                         # rear door's glass ends
    ("DE", de(0.0), ("y", 1.165), 2),
    ("B0", None, ("y", 1.275), 3),
    ("BX", None, ("y", 1.390), 3),                              # roof's rear corner
    ("B1", None, ("y", 1.549), 4),                              # rear window's lower corner
    ("LR", s_y(1.780), ("y", 1.800), 2),                        # the rear corner begins
    ("SR", curve((.27, 1.935), (.545, 1.955), (.612, 1.985), (.752, 2.022), (.90, 2.030)), ("y", 1.920), 2),   # rear bumper's end, the tail lamp's tip
    ("RC", S_RC, ("t", .600), 3),                               # boot lid's side gap
    ("R2", s_tail(.430), ("t", .440), 3),
    ("R1", s_tail(.275), ("t", .270), 4),                       # tail lamp's inner end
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
KEYS = ["F0", "F1", "FG", "F2", "FC", "FE", "FD", "SE", "LE", "A0", "A1", "B0", "B1", "LR", "SR", "RC", "R2", "R1", "R0"]
ROWZ = {
    "lo": [.215, .215, .215, .215, .212, .210, .208, .205, .203, .200, .185, .185, .265, .275, .280, .318, .320, .320, .320],
    "li": [.240, .240, .240, .240, .238, .236, .234, .232, .230, .226, .222, .225, .295, .305, .310, .336, .338, .338, .338],
    "ml": [.385, .385, .385, .385, .383, .380, .376, .368, .360, .345, .335, .340, .375, .385, .390, .405, .405, .405, .405],
    "mb": [.406, .406, .406, .406, .406, .408, .412, .422, .435, .460, .486, .490, .502, .506, .480, .432, .430, .430, .430],
    "mt": [.470, .470, .470, .470, .470, .472, .474, .480, .487, .500, .512, .516, .528, .532, .520, .505, .505, .505, .505],
    "bt": [.506, .506, .506, .506, .506, .507, .508, .510, .512, .517, .560, .565, .575, .556, .540, .534, .534, .534, .534],
    "bi": [.520, .520, .520, .520, .520, .521, .522, .523, .525, .531, .590, .600, .605, .575, .553, .547, .547, .547, .547],
    "lb": [.556, .556, .560, .560, .560, .561, .562, .564, .567, .600, .615, .650, .655, .632, .612, .610, .610, .610, .610],
    "ch": [.795, .795, .735, .735, .733, .732, .731, .730, .728, .650, .652, .700, .712, .745, .752, .752, .752, .752, .752],
}
ROWA = {
    "lo": [.190, .180, .175, .160, .120, .105, .090, .070, .055, .045, .050, .046, .035, .030, .035, .100, .115, .118, .118],
    "li": [.140, .135, .130, .118, .085, .075, .065, .050, .040, .034, .036, .032, .024, .022, .026, .072, .086, .088, .088],
    "ml": [.024, .024, .024, .022, .018, .017, .016, .015, .015, .015, .014, .012, .010, .010, .014, .020, .022, .022, .022],
    "mb": [.005, .005, .005, .005, .004, .004, .004, .004, .004, .005, .005, .004, .003, .003, .003, .003, .004, .004, .004],
    "mt": [.000, .000, .000, .000, .000, .000, .000, .000, .002, .004, .005, .004, .003, .003, .001, .000, .000, .000, .000],
    "bt": [.010, .010, .010, .010, .010, .010, .010, .008, .006, .008, .008, .007, .006, .006, .006, .010, .012, .012, .012],
    "bi": [.098, .096, .085, .080, .062, .052, .042, .030, .020, .010, .006, .005, .005, .006, .009, .050, .058, .060, .060],
    "lb": [.102, .100, .100, .098, .074, .060, .048, .034, .022, .006, .003, .002, .002, .005, .010, .054, .062, .064, .064],
    "ch": [.146, .142, .114, .110, .084, .070, .056, .040, .026, .003, .000, .000, .000, .006, .015, .058, .066, .068, .068],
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
_ex = Spline(*zip(*[(-1.950, .672), (-1.80, .688), (-1.55, .699), (-1.25, .707), (-.905, .722), (-.757, .742), (-.50, .760), (.00, .771), (.50, .772), (.95, .764), (1.165, .748),
                    (1.36, .708), (1.549, .660), (1.80, .636), (1.96, .614), (2.043, .600)]))
_ez = Spline(*zip(*[(-1.950, .742), (-1.80, .775), (-1.55, .812), (-1.25, .842), (-.905, .866), (-.757, .872), (-.40, .885), (0.0, .899), (.50, .914), (1.00, .929), (1.30, .947),
                    (1.549, .964), (1.80, .960), (2.043, .938)]))
NOSE_Y = lambda x: -2.030 + .080 * (abs(x) / .672) ** 2
NOSE_Z = lambda x, k=0.0: lerp(.818 - .010 * (abs(x) / .34) ** 2, .752 - .010 * (abs(x) / .672) ** 2, sm((abs(x) - .322) / (.105 + .5 * k)))      # up over the grille, down over the lamps; k: how far back, the step grows soft
TAIL_Y = lambda x: 2.098 - .055 * (abs(x) / .600) ** 2.4
TAIL_Z = lambda x: .958 - .020 * (abs(x) / .600) ** 2.2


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
FULL = Mono([(_colpos[CI[k]], v) for k, v in (("F0", .30), ("F2", .30), ("FC", .40), ("FE", .55), ("SE", .72), ("LE", .78), ("A0", .84), ("A1", .85), ("HR", .72), ("DF", .50),
                                              ("DR", .36), ("DE", .50), ("B0", .66), ("B1", .86), ("LR", .90), ("SR", .90), ("RC", .90), ("R0", .90))])
WAIST = Mono([(-1.63, .706), (-1.00, .738), (-.85, .746), (0, .763), (1.18, .794), (1.60, .800), (2.05, .806)])          # the crease along the flanks: y -> height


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
            return s_y({"A0": ax - h, "A1": ax + h, "B0": ax - h + 1.0 * up, "B1": ax + h}[n])
        return s(z) if callable(s) else s
    if CI[NAMES[k]] == c:
        return v(k)
    return lerp(v(k), v(k + 1), (c - CI[NAMES[k]]) / COLS[k][3])


def lip(x, y, z):
    """The arches' edge stands a little proud."""
    for ax in (AXF, AXR):
        d = math.hypot(y - ax, z - ZC) - RA
        if z > ZC - .12 and d < 0.075:
            return 0.0065 * (1 - sm(d / 0.075)) * sm((z - ZC + .12) / .12)
    return 0.0


# the tail between the lamps, seen from above: flat across, then one round into the side, nowhere hollow
PANEL = Mono([(0, 2.1500), (.20, 2.1485), (.37, 2.1440), (.50, 2.1350), (.58, 2.1220), (.645, 2.1000), (.695, 2.0640), (.730, 2.0130), (.752, 1.9500), (.768, 1.8700), (.785, 1.7800)])


WROW = 2                                                          # rows from "ch" up to the crease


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
                G[r][c].y = lerp(G[r][c].y, PANEL(G[r][c].x) + lean * (1 - sm((G[r][c].x - .600) / .15)), sm((.750 - G[r][c].x) / .060))
        P = G[rch][c]
        q = FULL(_colpos[c])
        mid = (P + E) * 0.5
        box = Vector((P.x, P.y, E.z))
        C = mid.lerp(box, q)
        ts, w = WROW / NUP, sm((c - CI["LE"]) / 3) * (1 - sm((c - CI["LR"]) / 3))
        if w > 0:                                                # the crease's row at its height
            lo, hi = .12, .72
            for _ in range(30):
                m = .5 * (lo + hi)
                h = P.z * (1 - m) ** 2 + C.z * 2 * m * (1 - m) + E.z * m * m
                lo, hi = (m, hi) if h < WAIST(E.y) else (lo, m)
            ts = lerp(ts, lo, w)
        for j in range(1, NUP + 1):
            t = ts * j / WROW if j <= WROW else lerp(ts, 1, (j - WROW) / (NUP - WROW))
            G[rch + j][c] = P * (1 - t) ** 2 + C * (2 * t * (1 - t)) + E * (t * t)
            tail_ = sm((c - CI["B1"]) / (CI["SR"] - CI["B1"]))
            if tail_ > 0:                                        # the tail stands upright and turns into the lid in one tight round
                a_, n_ = j / NUP * math.pi / 2, 3.4
                u_, v_ = math.sin(a_) ** (2 / n_), 1 - max(0.0, math.cos(a_)) ** (2 / n_)
                G[rch + j][c] = G[rch + j][c].lerp(Vector((lerp(P.x, E.x, v_), lerp(P.y, E.y, v_), lerp(P.z, E.z, u_))), tail_)
    return G


# ---- top ----------------------------------------------------------------------------------------------------------------
HOOD_Z = Spline(*zip(*[(-2.030, .8180), (-1.80, .8500), (-1.57, .8770), (-1.30, .9050), (-1.094, .9260), (-1.012, .9340)]))
ROOF_Z = Spline(*zip(*[(-.363, 1.338), (-.28, 1.3590), (-.15, 1.3765), (.05, 1.3880), (.25, 1.3900), (.46, 1.3850), (.70, 1.3700), (.92, 1.3460), (1.130, 1.3120)]))
ROOF_E = Spline(*zip(*[(-.280, (.548, 1.300)), (-.150, (.557, 1.319)), (.000, (.563, 1.329)), (.200, (.566, 1.333)), (.500, (.565, 1.328)),
                       (.800, (.557, 1.308)), (1.070, (.537, 1.272))]))
DECK_Z = Spline(*zip(*[(1.668, 1.0050), (1.80, .9990), (1.95, .9830), (2.098, .9580)]))
TOPY = {"WT": -.280, "BF": .165, "DR": .2226, "BG": .285, "QM": .540, "GE": .745, "DE": .815, "B0": .950, "BX": 1.070}         # the roof's edge over the belt's columns
JS = list(range(NX, CI["RC"] + 1))                                                          # the ring's columns along the side: the top's rows
CREASE = 5                                                                                 # the bonnet's crease runs along this column


def col_t(i, y):
    """Share of the half width at which column i runs at y (the bonnet's crease leans out toward the screen)."""
    k = sm((y + 1.95) / 1.05)
    c = sm((y + .87) / .10) * (1 - sm((y - 1.56) / .16))                                     # over the cabin the last strip is the pillar
    a = [0, .125, .249, .374, .4985, .5536, .656, .759, .839, .920, 1.0]
    b = [0, .156, .312, .468, .624, .780, .824, .868, .912, .956, 1.0]
    g = [0, .112, .224, .336, .448, .555, .655, .745, .835, .9165, 1.0]
    u = lerp(a[i], b[i], k)
    u = lerp(u, g[i], c)
    if y > 1.56:
        d = [0, .1125, .225, .3375, .450, .550, .650, .7333, .822, .911, 1.0]
        u = lerp(u, d[i], sm((y - 1.56) / .40))
    return u


def front_y(t):                                                                            # the curves across the car, at share t of the half width
    return NOSE_Y(t * .672)


def hood_rear(t):
    return -1.012 + .107 * t ** 2.4


def screen_foot(t):
    return -.918 + .063 * t ** 2.4, .930 - .061 * t ** 2.4


def screen_head(t):
    return -.363 + .083 * t ** 2.2


def roof_rear(t):
    return 1.130 - .060 * t ** 2


def back_foot(t):
    return 1.668 - .119 * t ** 2.4, 1.005 - .041 * t ** 2.2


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
                k = max(0.0, min(1.0, (E.y - front_y(1)) / (hood_rear(1) - front_y(1))))
                t = col_t(i, E.y)
                y = lerp(front_y(t), hood_rear(t), k)
                x = E.x * t
                zc = HOOD_Z(lerp(front_y(0), hood_rear(0), k))
                z = crown_z(zc, E.z, t, 2.3)
                z += (NOSE_Z(t * .672, k) - crown_z(HOOD_Z(front_y(0)), NOSE_Z(.672), t, 2.3)) * (1 - k) ** 1.8
                h = .0100 * sm(k * 1.02) ** 0.9 if k > 0 else 0.0                            # the raised middle between the creases
                if i <= CREASE:
                    z += h * (0.35 + 0.65 * (i / CREASE) ** 2) - h * 0.35
                elif i == CREASE + 1:
                    z -= h * 0.15
            elif c < c_wb:
                raise AssertionError
            elif c <= c_wt:                                                                 # windscreen
                k = (c - c_wb) / (c_wt - c_wb)
                k = (E.y + .855) / (.855 - .280)
                t = col_t(i, -.76 + .48 * k)
                y0, z0 = screen_foot(t)
                y1 = screen_head(t)
                z1 = crown_z(ROOF_Z(-.363), ROOF_E(-.280)[1], t, 2.5)
                xe = lerp(_ex(-.855), ROOF_E(-.280)[0], k) + .010 * 4 * k * (1 - k)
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
                z = crown_z(ROOF_Z(lerp(-.363, 1.130, k)), ze, t, p)
            elif c <= c_b1:                                                                 # rear window
                k = (c - c_bx) / (c_b1 - c_bx)
                t = col_t(i, lerp(1.070, 1.549, k))
                y0, z0 = roof_rear(t), crown_z(ROOF_Z(1.130), ROOF_E(1.070)[1], t, 2.5)
                y1, z1 = back_foot(t)
                b = 4 * k * (1 - k)
                xe = lerp(ROOF_E(1.070)[0], _ex(1.549), k) + .010 * b
                x = xe * t
                y = lerp(y0, y1, k) + .004 * b
                z = lerp(z0, z1, k) + lerp(.010, .006, t * t) * b
            else:                                                                           # boot deck
                k = (E.y - back_foot(1)[0]) / (TAIL_Y(.600) - back_foot(1)[0])
                t = col_t(i, E.y)
                y = lerp(back_foot(t)[0], TAIL_Y(t * .600), k)
                x = E.x * t
                z = crown_z(DECK_Z(lerp(1.668, 2.098, k)), E.z, t, 2.2)
                z += (TAIL_Z(t * .600) - crown_z(DECK_Z(2.098), TAIL_Z(.600), t, 2.2)) * k ** 3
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
    for c in cs[2:-1]:                                           # the bonnet's two creases, from the grille's corners out to the screen
        k = sm((c - cs[2]) / 5)
        for i, d in ((CREASE - 1, .0022), (CREASE, .0050), (CREASE + 1, .0008)):
            T[c - NX][i].z += d * k
    return far


SHOULDER = RI["ch"] + WROW                                           # the ring row the shoulder line runs on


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
        for r, d in ((SHOULDER - 1, .0025), (SHOULDER, .0085), (SHOULDER + 1, .0012)):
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
