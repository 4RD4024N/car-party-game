"""
The S13 coupe's outer skin as one structured grid of quads, measured off the factory four-view drawing and photographs
(overall 4470 x 1690 x 1290 mm, wheelbase 2475, track 1465 / 1460). Blender axes: Z up, nose -Y, the car's left +X.

Every part line of the car (bonnet, lamps, bumpers, doors, boot, glass, wheel arches) is a line of the grid, so parts come
off along edge loops and nothing is cut. Three patches share their border points:
  ring    round the car from the nose's middle to the tail's: rows from the sill up to the belt / bonnet edge
  top     bonnet, cowl, windscreen, roof, rear window, boot deck: columns from the middle out to the ring's last row
  side    the side windows between the belt and the roof's edge
"""
import math
import numpy as np
from mathutils import Vector

AXF, AXR = -1.289, 1.186
WR = 0.310                      # tyre radius
ZC, RA = 0.318, 0.372           # wheel arch: centre height, radius
HALF = 0.845


def sm(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3 - 2 * t)


def lerp(a, b, t):
    return a + (b - a) * t


class Spline:
    """Natural cubic through (x, y...) points (x rising)."""

    def __init__(self, x, y):
        self.x = np.array(x, float)
        y = np.array(y, float)
        self.y = y if y.ndim > 1 else y[:, None]
        n = len(self.x)
        h = np.diff(self.x)
        A = np.eye(n)
        r = np.zeros_like(self.y)
        for i in range(1, n - 1):
            A[i, i - 1], A[i, i], A[i, i + 1] = h[i - 1], 2 * (h[i - 1] + h[i]), h[i]
            r[i] = 6 * ((self.y[i + 1] - self.y[i]) / h[i] - (self.y[i] - self.y[i - 1]) / h[i - 1])
        self.m = np.linalg.solve(A, r)
        self.h = h

    def __call__(self, t):
        i = int(np.clip(np.searchsorted(self.x, t) - 1, 0, len(self.h) - 1))
        h = self.h[i]
        a, b = (self.x[i + 1] - t) / h, (t - self.x[i]) / h
        v = a * self.y[i] + b * self.y[i + 1] + ((a ** 3 - a) * self.m[i] + (b ** 3 - b) * self.m[i + 1]) * h * h / 6
        return v if len(v) > 1 else float(v[0])


class Mono:
    """Monotone cubic (no overshoot) through (x, y) points."""

    def __init__(self, pts):
        self.x = [p[0] for p in pts]
        self.y = [p[1] for p in pts]
        n = len(pts)
        d = [(self.y[i + 1] - self.y[i]) / (self.x[i + 1] - self.x[i]) for i in range(n - 1)]
        m = [d[0]] + [0.0 if d[i - 1] * d[i] <= 0 else 2 * d[i - 1] * d[i] / (d[i - 1] + d[i]) for i in range(1, n - 1)] + [d[-1]]
        self.m = m

    def __call__(self, t):
        x, y, m = self.x, self.y, self.m
        t = max(x[0], min(x[-1], t))
        i = 0
        while i < len(x) - 2 and t > x[i + 1]:
            i += 1
        h = x[i + 1] - x[i]
        s = (t - x[i]) / h
        return ((1 + 2 * s) * (1 - s) ** 2 * y[i] + s * (1 - s) ** 2 * h * m[i] + s * s * (3 - 2 * s) * y[i + 1] + s * s * (s - 1) * h * m[i + 1])


# ---- plan outline at the bumpers / the widest line ---------------------------------------------------------------------
_O = [(0, -2.235), (.14, -2.2325), (.276, -2.225), (.476, -2.199), (.600, -2.168), (.675, -2.132), (.722, -2.083), (.752, -2.012),
      (.777, -1.925), (.803, -1.82), (.827, -1.68), (.840, -1.52), (.845, -1.32), (.845, -.9), (.843, -.3), (.844, .3), (.8455, .8), (.845, 1.1),
      (.838, 1.4), (.825, 1.65), (.812, 1.85), (.799, 1.99), (.782, 2.085), (.748, 2.150), (.685, 2.189), (.55, 2.209), (.3, 2.228), (0, 2.235)]
_s = [0.0]
for a, b in zip(_O, _O[1:]):
    _s.append(_s[-1] + math.hypot(b[0] - a[0], b[1] - a[1]))
_sp = Spline(_s, _O)
SMAX = _s[-1]
_S = np.linspace(0, SMAX, 3001)
_P = np.array([_sp(s) for s in _S])


def outline(s):
    """(x, y, outward nx, ny) of the plan outline at arc length s."""
    p = _sp(s)
    e = 1e-3
    q0, q1 = _sp(max(0, s - e)), _sp(min(SMAX, s + e))
    t = q1 - q0
    t = t / np.linalg.norm(t)
    if s < 1e-6 or s > SMAX - 1e-6:
        t = np.array([1.0, 0.0]) if s < 1 else np.array([-1.0, 0.0])
    return p[0], p[1], t[1], -t[0]


def s_y(y):
    k = (_S > 0.75) & (_S < SMAX - 0.70)
    return float(np.interp(y, _P[k, 1], _S[k]))


def s_nose(x):
    k = _S < 0.80
    return float(np.interp(x, _P[k, 0], _S[k]))


def s_tail(x):
    k = _S > SMAX - 0.78
    return float(np.interp(-x, -_P[k, 0], _S[k]))


# ---- columns of the ring: name, s on the lower rows (a number or f(z)), where it meets the last row, segments to the next ---
def curve(*pts):
    m = Mono(sorted(pts))
    return lambda z: s_y(m(z))


S_FC, S_RC = s_nose(.688), s_tail(.690)
COLS = [
    ("F0", 0.0, ("n", 0.0), 4),
    ("F1", lambda z: s_nose(lerp(.256, .279, max(0.0, min(1.0, (z - .553) / .095)))), ("n", .272), 3),                       # head lamp's inner end, the bonnet crease's start
    ("F2", s_nose(.470), ("n", .470), 3),
    ("FC", S_FC, ("n", .641), 1),                               # head lamp / corner lamp, the bonnet's side gap
    ("FE", S_FC + .042, ("y", -1.986), 1),                      # the rub strip begins
    ("FD", S_FC + .100, ("y", -1.938), 1),
    ("SE", s_y(-1.893), ("y", -1.868), 1),                      # front bumper's end
    ("LE", curve((.2, -1.846), (.555, -1.846), (.645, -1.792), (.7, -1.79)), ("y", -1.785), 3),   # corner lamp's tip
    ("A0", None, ("y", -1.450), 3),
    ("AX", None, ("y", -1.285), 3),
    ("A1", None, ("y", -1.110), 3),
    ("HR", s_y(-.862), ("y", -.787), 1),                        # bonnet's rear corner
    ("WB", s_y(-.800), ("y", -.740), 1),                        # windscreen's foot
    ("DF", curve((.19, -.700), (.30, -.722), (.45, -.740), (.66, -.742), (.70, -.738)), ("y", -.640), 2),    # door, front
    ("GS", s_y(-.590), ("y", -.490), 4),                        # door glass begins
    ("WT", s_y(-.260), ("y", -.160), 3),                        # windscreen's upper corner
    ("RM", s_y(.080), ("y", .180), 4),
    ("BF", curve((.19, .245), (.27, .278), (.36, .332), (.50, .375), (.68, .412), (.72, .420)), ("y", .467), 1),
    ("DR", curve((.19, .345), (.27, .378), (.36, .432), (.50, .472), (.68, .512), (.72, .520)), ("y", .537), 3),   # door, rear
    ("B0", None, ("y", 1.070), 3),                              # quarter window's end
    ("BX", None, ("y", 1.175), 3),                              # roof's rear corner
    ("B1", None, ("y", 1.317), 4),                              # rear window's lower corner
    ("LR", s_y(1.890), ("y", 1.780), 2),                        # the rear corner begins
    ("SR", curve((.29, 1.946), (.600, 1.946), (.655, 2.012), (.790, 2.012)), ("y", 1.850), 2),   # rear bumper's end, the tail lamp's tip
    ("RC", S_RC, ("t", .682), 3),                               # boot lid's side gap
    ("R2", s_tail(.440), ("t", .440), 3),
    ("R1", s_tail(.205), ("t", .215), 4),                       # tail lamp's inner end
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
    "lo": [.238, .238, .238, .232, 0.231, .231, .229, .229, .229, .205, .205, .282, .300, .303, .322, .345, .350, .350],
    "li": [.278, .278, .278, .272, 0.271, .270, .268, .268, .268, .245, .246, .318, .335, .338, .350, .372, .377, .377],
    "ml": [.398, .398, .398, .392, 0.378, .370, .360, .358, .355, .345, .350, .400, .415, .420, .435, .440, .440, .440],
    "mb": [.436, .436, .436, .436, 0.424, .424, .424, .424, .424, .427, .446, .460, .474, .476, .486, .490, .490, .490],
    "mt": [.500, .500, .500, .500, 0.450, .450, .450, .450, .450, .453, .472, .486, .500, .502, .512, .516, .516, .516],
    "bt": [.532, .532, .532, .532, 0.532, .531, .532, .535, .540, .548, .568, .575, .580, .582, .586, .588, .588, .588],
    "bi": [.546, .546, .546, .547, 0.547, .547, .547, .548, .575, .592, .614, .616, .612, .612, .612, .613, .613, .613],
    "lb": [.553, .553, .553, .554, 0.554, .554, .554, .555, .602, .624, .655, .658, .655, .655, .655, .655, .655, .655],
    "ch": [.648, .648, .648, .647, 0.647, .646, .645, .644, .652, .670, .724, .740, .772, .779, .785, .786, .786, .786],
}
ROWA = {
    "lo": [.150, .150, .145, .105, 0.095, .090, .062, .052, .046, .048, .046, .040, .040, .044, .070, .085, .088, .088],
    "li": [.118, .118, .112, .080, 0.070, .066, .046, .040, .036, .036, .034, .030, .030, .032, .050, .060, .062, .062],
    "ml": [.030, .030, .026, .020, 0.019, .018, .020, .022, .020, .020, .018, .014, .012, .012, .014, .014, .014, .014],
    "mb": [.000, .000, .000, .000, 0.002, .004, .010, .012, .012, .012, .010, .007, .004, .003, .000, .000, .000, .000],
    "mt": [.000, .000, .000, .000, 0.002, .003, .009, .010, .010, .010, .008, .005, .003, .002, .000, .000, .000, .000],
    "bt": [.016, .016, .016, .015, 0.013, .012, .009, .008, .006, .006, .004, .003, .004, .006, .014, .016, .016, .016],
    "bi": [.094, .094, .092, .068, 0.052, .036, .020, .009, .004, .004, .003, .002, .009, .022, .080, .108, .112, .112],
    "lb": [.100, .100, .098, .074, 0.058, .041, .025, .010, .003, .003, .002, .002, .012, .026, .087, .116, .120, .120],
    "ch": [.128, .128, .126, .098, 0.079, .060, .040, .016, .000, .000, .000, .000, .013, .030, .098, .128, .133, .133],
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
_ex = Spline(*zip(*[(-2.018, .641), (-1.90, .6775), (-1.76, .7030), (-1.56, .7225), (-1.285, .739), (-.95, .7485), (-.49, .7605), (.18, .765), (.70, .762), (1.175, .743), (1.50, .717),
                    (1.85, .697), (1.975, .684)]))
_ez = Spline(*zip(*[(-2.018, .659), (-1.90, .7010), (-1.76, .7420), (-1.56, .7895), (-1.285, .829), (-.95, .848), (-.60, .8555), (0.0, .8695), (.537, .8815), (1.07, .8915), (1.50, .8935),
                    (1.85, .8900), (1.975, .885)]))
NOSE_Y = lambda x: -2.012 - .006 * (abs(x) / .641) ** 2.3
NOSE_Z = lambda x: .7035 - .0445 * (abs(x) / .641) ** 2.2
TAIL_Y = lambda x: 2.052 - .077 * (abs(x) / .682) ** 2.6
TAIL_Z = lambda x: .904 - .019 * (abs(x) / .682) ** 2.2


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
                                              ("RM", .34), ("B0", .50), ("B1", .78), ("LR", .87), ("SR", .88), ("RC", .91), ("R0", .92))])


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
            return s_y(ax - h if n in ("A0", "B0") else ax + h)
        return s(z) if callable(s) else s
    if CI[NAMES[k]] == c:
        return v(k)
    return lerp(v(k), v(k + 1), (c - CI[NAMES[k]]) / COLS[k][3])


def lip(x, y, z):
    """A slight roll of the wing out to the arch's edge."""
    for ax in (AXF, AXR):
        d = math.hypot(y - ax, z - ZC) - RA
        if z > ZC - .12 and d < 0.11:
            return 0.0055 * (1 - sm(d / 0.11))
    return 0.0


# the panel the tail lamps sit in, seen from above: flat across, then one round into the side, nowhere hollow
PANEL = Mono([(0, 2.1150), (.20, 2.1135), (.36, 2.1100), (.52, 2.1040), (.60, 2.0975), (.66, 2.0860), (.71, 2.0600), (.765, 2.0020), (.785, 1.9490), (.800, 1.8890)])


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
                G[r][c].y = PANEL(G[r][c].x) + lean * (1 - sm((G[r][c].x - .60) / .17))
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
HOOD_Z = Spline(*zip(*[(-2.012, .7035), (-1.80, .7740), (-1.50, .8375), (-1.20, .8735), (-.963, .8850)]))
ROOF_Z = Spline(*zip(*[(-.205, 1.243), (-.10, 1.264), (.03, 1.2785), (.18, 1.2865), (.32, 1.2890), (.52, 1.2830), (.70, 1.2665), (.835, 1.2470)]))
# the roof's edge (x, z): it runs a hand above the glass, so the roof between the two edges is nearly flat
ROOF_E = Spline(*zip(*[(-.160, (.5260, 1.2120)), (-.100, (.5255, 1.2310)), (-.030, (.5245, 1.2470)), (.080, (.5230, 1.2555)), (.300, (.5225, 1.2580)), (.520, (.5225, 1.2560)),
                       (.680, (.5225, 1.2460)), (.860, (.5230, 1.2260))]))
DECK_Z = Spline(*zip(*[(1.531, .9200), (1.70, .9180), (1.90, .9130), (2.052, .9040)]))
TOPY = {"WT": -.160, "RM": .120, "BF": .505, "DR": .565, "B0": .715, "BX": .860}         # the roof's edge over the belt's columns
JS = list(range(NX, CI["RC"] + 1))                                                          # the ring's columns along the side: the top's rows
TI = {0: 0.0, 4: .41, 7: .70, 10: 1.0}
CREASE = 5                                                                                 # the bonnet's crease runs along this column


def col_t(i, y):
    """Share of the half width at which column i runs at y (the bonnet's crease leans out toward the screen)."""
    k = sm((y + 1.98) / 1.05)
    c = sm((y + .80) / .10) * (1 - sm((y - 1.36) / .25))                                     # over the cabin the last strip is the pillar
    # nose: 0 .10 .20 .30 | .405 .50 ... 1
    a = [0, .102, .204, .305, .405, .504, .602, .700, .800, .900, 1.0]
    b = [0, .112, .224, .336, .448, .560, .620, .715, .810, .905, 1.0]
    g = [0, .112, .224, .336, .448, .555, .655, .745, .835, .9165, 1.0]
    u = lerp(a[i], b[i], k)
    u = lerp(u, g[i], c)
    if y > 1.36:
        d = [0, .079, .158, .236, .315, .425, .535, .645, .763, .882, 1.0]
        u = lerp(u, d[i], sm((y - 1.36) / .60))
    return u


def front_y(t):                                                                            # the curves across the car, at share t of the half width
    return NOSE_Y(t * .641)


def hood_rear(t):
    return -.963 + .176 * t ** 2.6


def screen_foot(t):
    return -.862 + .122 * t ** 2.6, .866 - .015 * t ** 2.2


def screen_head(t):
    return -.205 + .045 * t ** 2.2


def roof_rear(t):
    return .835 + .025 * t ** 2


def back_foot(t):
    return 1.531 - .214 * t ** 2.8, .920 - .027 * t ** 2.2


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
                z += (NOSE_Z(t * .641) - crown_z(HOOD_Z(front_y(0)), NOSE_Z(.641), t, 2.3)) * (1 - k) ** 3
                h = .0165 * sm(k * 1.02) ** 0.9 if k > 0 else 0.0                            # the raised middle between the creases
                if i <= CREASE:
                    z += h * (0.35 + 0.65 * (i / CREASE) ** 2) - h * 0.35
                elif i == CREASE + 1:
                    z -= h * 0.15
            elif c < c_wb:
                raise AssertionError
            elif c <= c_wt:                                                                 # windscreen
                k = (c - c_wb) / (c_wt - c_wb)
                k = (E.y + .740) / (.740 - .160)
                t = col_t(i, -.70 + .5 * k)
                y0, z0 = screen_foot(t)
                y1 = screen_head(t)
                z1 = crown_z(ROOF_Z(-.205), ROOF_E(-.160)[1], t, 2.5)
                xe = lerp(.752, ROOF_E(-.160)[0], k) + .010 * 4 * k * (1 - k)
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
                z = crown_z(ROOF_Z(lerp(-.205, .835, k)), ze, t, p)
            elif c <= c_b1:                                                                 # rear window
                k = (c - c_bx) / (c_b1 - c_bx)
                t = col_t(i, lerp(.85, 1.317, k))
                y0, z0 = roof_rear(t), crown_z(ROOF_Z(.835), ROOF_E(.86)[1], t, 2.5)
                y1, z1 = back_foot(t)
                b = 4 * k * (1 - k)
                xe = lerp(ROOF_E(.86)[0], .7275, k) + .010 * b
                x = xe * t
                y = lerp(y0, y1, k) + .004 * b
                z = lerp(z0, z1, k) + lerp(.029, .011, t * t) * b
            else:                                                                           # boot deck
                k = (E.y - back_foot(1)[0]) / (TAIL_Y(.682) - back_foot(1)[0])
                t = col_t(i, E.y)
                y = lerp(back_foot(t)[0], TAIL_Y(t * .682), k)
                x = E.x * t
                z = crown_z(DECK_Z(lerp(1.531, 2.052, k)), E.z, t, 2.2)
                z += (TAIL_Z(t * .682) - crown_z(DECK_Z(2.052), TAIL_Z(.682), t, 2.2)) * k ** 3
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
    # the cowl's front edge is the bonnet's rear, its rear the windscreen's foot: both are rows already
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
        lo, hi = min(.016, .12 * h), h - min(.040, .30 * h)
        ts = [0.0] + [lerp(lo, hi, j / (SK - 3)) / h if h > 1e-6 else 0.0 for j in range(SK - 2)] + [1.0]
        for k, t in enumerate(ts):
            b = 4 * t * (1 - t) * min(.014, .06 * h)
            S[k][c - c0] = A.lerp(B, t) + Vector((b * .85, 0, b * .5))
    return S
