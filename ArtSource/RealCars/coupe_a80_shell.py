"""
The outer skin of the straight-six coupe of 1993 (coupe-a80) as one structured grid of quads, measured off a scaled four-view drawing and
photographs (overall 4515 x 1810 x 1275 mm, wheelbase 2550, track 1520 / 1525). Blender axes: Z up, nose -Y, the car's left +X.

Three patches share their border points (as s13_shell.py):
  ring    round the car from the nose's middle to the tail's: rows from the black lip up to the bonnet's edge / the belt / the hip / the deck
  top     bonnet, cowl, windscreen, roof, hatch: columns from the middle out
  side    the side windows and the foot of the rear pillar, between the belt and the roof's edge; it closes to a point behind the pillar
In front of the head lamps the bonnet stands on the lamps and the bumper; behind, the hatch comes down over the tail lamps' upper half.
The row "lb" is the bumpers' upper edge all the way round: under the head lamps to the front wheel, under the tail lamps to the wing.
"""
import math
from mathutils import Vector
from cargrid import Mono, Outline, Spline, fair, lerp, sm

AXF, AXR = -1.2975, 1.2525
WR = 0.320                      # tyre radius
ZC, RA = 0.320, 0.372           # wheel arch: centre height, radius

# ---- plan outline at the widest line ----------------------------------------------------------------------------------
_O = [(0, -2.2575), (.170, -2.2510), (.300, -2.2330), (.400, -2.2060), (.500, -2.1680), (.590, -2.1130), (.665, -2.0480), (.727, -1.9730), (.787, -1.8680), (.830, -1.7550),
      (.864, -1.6300), (.884, -1.5000), (.897, -1.360), (.904, -1.200), (.9045, -1.040), (.902, -.900), (.894, -.720), (.885, -.500), (.879, -.250), (.877, .050), (.879, .300),
      (.884, .550), (.892, .750), (.900, .950), (.905, 1.120), (.905, 1.330), (.899, 1.500), (.878, 1.640), (.841, 1.780), (.785, 1.920), (.735, 2.018), (.680, 2.085),
      (.600, 2.140), (.500, 2.180), (.380, 2.2150), (.250, 2.2390), (.120, 2.2540), (0, 2.2575)]
_plan = Outline(_O, nose=1.05, tail=1.05, side=(.70, .70))
SMAX, outline, s_y, s_nose, s_tail = _plan.max, _plan.at, _plan.s_y, _plan.s_nose, _plan.s_tail


def curve(*pts):
    m = Mono(sorted(pts))
    return lambda z: s_y(m(z))


def lean(x0, x1, z0=.46, z1=.55):
    """A nose column that stands at x0 below and at x1 at the lamp's foot."""
    return lambda z: s_nose(lerp(x0, x1, sm((z - z0) / (z1 - z0))))


def dr(d):
    """The door's rear edge, d before it: down the B pillar, round by the intake into the sill."""
    return curve(*[(z, y - d) for z, y in ((.230, .47), (.300, .540), (.326, .567), (.396, .614), (.460, .645), (.5245, .672), (.629, .701), (.7226, .707), (.80, .695))])


# ---- columns: name, s on the lower rows (a number or f(z)), where it meets the last row, segments to the next
#      "n": on the bonnet's front edge at x, a number: on the edge lines _ex / _ez at y, "t": on the deck's rear edge at x
COLS = [
    ("F0", 0.0, ("n", 0.0), 4),
    ("F1", s_nose(.330), ("n", .345), 6),                       # the head lamp's inner end
    ("NX", lambda z: lerp(s_nose(.655), s_y(-1.895), sm((z - .30) / .25)), ("y", -1.868), 4),       # its outer end, the bonnet's front corner
    ("A0", None, ("y", -1.560), 4),
    ("AX", None, ("y", -1.2975), 4),
    ("A1", None, ("y", -1.035), 4),
    ("HR", s_y(-.725), ("y", -.660), 1),                        # bonnet's rear corner
    ("WB", s_y(-.690), ("y", -.605), 1),                        # windscreen's foot
    ("DF", curve((.23, -.572), (.315, -.5807), (.4545, -.639), (.618, -.656), (.70, -.648), (.769, -.627)), ("y", -.560), 2),
    ("GS", s_y(-.470), ("y", -.462), 5),                        # door glass begins
    ("WT", s_y(-.030), ("y", .010), 3),                         # windscreen's upper corner
    ("RM", s_y(.260), ("y", .300), 3),
    ("BF", dr(.060), ("y", .580), 1),
    ("DR", dr(0.0), ("y", .640), 5),                            # door, rear
    ("B0", None, ("y", .985), 4),                               # quarter window's tip
    ("BX", None, ("y", 1.200), 4),                              # the pillar's foot closes
    ("B1", None, ("y", 1.440), 3),
    ("LR", s_y(1.760), ("y", 1.640), 3),                        # rear window's foot
    ("SR", s_y(1.985), ("y", 1.880), 2),                        # rear bumper's front edge
    ("RC", s_tail(.690), ("t", .650), 6),                       # tail lamp's outer end, the hatch's corner
    ("R1", s_tail(.172), ("t", .172), 4),                       # its inner end
    ("R0", SMAX, ("t", 0.0), 0),
]
NAMES = [c[0] for c in COLS]
CI, _i = {}, 0
for n_, _a, _b, k_ in COLS:
    CI[n_] = _i
    _i += k_
NC = _i + 1
NX = CI["NX"]
assert NX == CI["R0"] - CI["RC"]

# ---- rows: heights and insets from the outline, per key column --------------------------------------------------------
KEYS = ["F0", "F1", "NX", "A0", "A1", "DF", "DR", "B0", "B1", "SR", "RC", "R1", "R0"]
ROWZ = {
    "lo": [.195, .193, .182, .160, .165, .165, .165, .168, .235, .255, .275, .285, .285],
    "li": [.262, .262, .258, .250, .233, .233, .236, .240, .297, .302, .318, .335, .338],
    "lw": [.300, .300, .298, .295, .287, .291, .312, .320, .360, .362, .375, .392, .395],
    "md": [.385, .385, .385, .380, .375, .380, .395, .400, .455, .475, .490, .500, .500],
    "up": [.475, .475, .478, .475, .470, .475, .480, .486, .545, .640, .685, .700, .700],
    "lb": [.549, .549, .572, .578, .578, .578, .574, .574, .605, .780, .780, .780, .780],
}
ROWA = {
    "lo": [.040, .040, .040, .050, .055, .055, .055, .050, .050, .050, .070, .080, .080],
    "li": [.024, .024, .022, .028, .040, .040, .038, .034, .030, .030, .034, .030, .030],
    "lw": [.018, .018, .016, .020, .030, .030, .028, .024, .012, .008, .004, .003, .003],
    "md": [.006, .006, .006, .012, .020, .022, .022, .016, .003, .002, .006, .010, .010],
    "up": [.000, .000, .001, .005, .010, .012, .012, .008, .001, .002, .003, .004, .004],
    "lb": [.036, .052, .052, .004, .002, .002, .002, .002, .001, .012, .064, .086, .088],
}
ROWK = ["lo", "li", "lw", "md", "up", "lb"]
SUB = [1, 2, 2, 2, 3]
KINK = {"li", "lb"}
NUP = 9                                                          # segments from "lb" to the last row
NLT = 4                                                          # behind: this many of them are the tail lamp
RI, _i = {}, 0
for n_, k_ in zip(ROWK, SUB + [NUP]):
    RI[n_] = _i
    _i += k_
NR = _i + 1
RI["lt"] = RI["lb"] + NLT
_kc = [CI[k] for k in KEYS]


# across the tail the first two columns stand close beside the lamp's outer end: the hatch's edge comes down along the second
TAILF = [0, .03, .065, .325, .55, .775, 1.0]


def share(c, k):
    """How far dense column c lies between key columns k and k + 1."""
    i = c - CI[NAMES[k]]
    return TAILF[i] if NAMES[k] == "RC" else i / COLS[k][3]


def _col_s0(c):
    """A representative s of every dense column."""
    k = max(i for i, n in enumerate(NAMES) if CI[n] <= c)

    def v(i):
        n, s, _b, _k = COLS[i]
        if s is None:
            return s_y({"A0": AXF - .27, "AX": AXF, "A1": AXF + .27, "B0": AXR - .27, "BX": AXR, "B1": AXR + .25}[n])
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
# the side view's outline on the middle line: bonnet, (cowl), windscreen, roof, hatch, deck
_HOOD = Spline(*zip(*[(-2.090, .6640), (-2.050, .6890), (-1.965, .7340), (-1.835, .7820), (-1.690, .8190), (-1.490, .8550), (-1.257, .8790), (-1.024, .8960), (-.872, .9060)]))
_OVER = Spline(*zip(*[(-.800, .8900), (-.700, .9100), (-.600, .9590), (-.500, 1.0080), (-.400, 1.0560), (-.300, 1.1035), (-.200, 1.1500), (-.100, 1.1940), (0, 1.2320), (.090, 1.2540), (.200, 1.2690),
                      (.380, 1.2780), (.520, 1.2760), (.684, 1.2620), (.812, 1.2420), (.917, 1.2210), (1.103, 1.1790), (1.336, 1.1240), (1.5695, 1.0660), (1.800, 1.0070), (1.920, .9760),
                      (2.000, .9590), (2.066, .9500)]))


def SIL(y):
    return _HOOD(y) if y < -.86 else _OVER(y)


# the ring's last row along the sides: the bonnet's edge, the belt, the pillar's foot on the hip, the deck's corner.
# Ahead of -1.868 it is only drawn: the lamp's upper edge lies on the bonnet's surface run on that far
_ex = Mono([(-2.110, .555), (-2.000, .597), (-1.868, .638), (-1.723, .669), (-1.490, .710), (-1.257, .740), (-1.024, .756), (-.849, .760), (-.660, .752), (-.605, .750), (-.462, .757), (0, .760),
            (.300, .757), (.640, .743), (.812, .735), (.985, .727), (1.200, .714), (1.440, .702), (1.640, .690), (1.860, .667), (1.990, .650)])
_ez = Mono([(-2.110, .580), (-2.000, .645), (-1.868, .714), (-1.723, .766), (-1.490, .815), (-1.257, .838), (-1.024, .848), (-.849, .854), (-.660, .862), (-.605, .865), (-.462, .873), (0, .888),
            (.300, .899), (.640, .910), (.812, .917), (.985, .925), (1.200, .934), (1.440, .938), (1.640, .936), (1.860, .922), (1.990, .905)])
# its slope where it arrives, height over the way out of the car
_em = Mono([(-2.110, -.62), (-1.868, -.62), (-1.560, -.42), (-1.2975, -.32), (-1.035, -.36), (-.660, -.52), (0, -.66), (.640, -.56), (.985, -.34), (1.200, -.20), (1.440, -.17), (1.640, -.20), (1.860, -.30), (1.990, -.40)])
# the roof's edge over the side windows: x, z
_rx = Mono([(-.605, .750), (-.4755, .727), (-.300, .682), (-.150, .634), (0, .584), (.100, .553), (.200, .532), (.310, .522), (.520, .524), (.660, .541), (.812, .575), (.928, .610), (1.000, .634),
            (1.100, .672), (1.200, .714)])
_rz = Mono([(-.605, .865), (-.4755, .928), (-.300, 1.028), (-.150, 1.110), (0, 1.178), (.100, 1.210), (.200, 1.230), (.310, 1.238), (.520, 1.226), (.660, 1.200), (.812, 1.151), (.928, 1.096), (1.000, 1.055),
            (1.100, .996), (1.200, .934)])
TOPY = {"WB": -.605, "DF": -.540, "GS": -.470, "WT": .000, "RM": .280, "BF": .560, "DR": .620, "B0": .930, "BX": 1.200}      # the roof's edge over the belt's columns

LAMP_Y = Mono([(0, -2.0820), (.200, -2.0800), (.330, -2.0690), (.365, -2.0420), (.400, -2.0000), (.450, -1.9680), (.520, -1.9330), (.590, -1.8960), (.638, -1.8680)])      # the bonnet's front edge
TAIL_Y = lambda x: 2.066 - .076 * (abs(x) / .650) ** 2.4
TAIL_Z = lambda x: .950 - .045 * (abs(x) / .650) ** 2.3


def bonnet(x, y):
    """The bonnet's height: one field over the plan. Across the car a curve from the side view's outline to the bonnet's edge at the same y,
    arriving there with the wing's slope."""
    e, m, zx = _ex(y), _em(y), _ez(y)
    t = x / e
    zc = _HOOD(y) if y < -.872 else _HOOD(-.872) + (y + .872) * .06
    d = zx - zc
    B = (m * e - 2 * d) / 2
    return zc + (d - B) * t * t + B * t ** 4


def key_of(c):
    k = max(i for i, n in enumerate(NAMES) if CI[n] <= c)
    return NAMES[k], share(c, k) if COLS[k][3] else 0.0


def edge(c):
    """(the last row's point, its slope) at dense column c."""
    n, f = key_of(c)
    k = NAMES.index(n)
    kind, v = COLS[k][2]
    if f:
        kind2, v2 = COLS[k + 1][2]
        if kind == "n" and kind2 == "y":
            v = lerp(v, .638, f)
        elif kind == "y" and kind2 == "t":
            y = lerp(v, TAIL_Y(v2), f)
            return Vector((_ex(y), y, _ez(y))), _em(y)
        else:
            v = lerp(v, v2, f)
    if kind == "n":
        y = LAMP_Y(v)
        return Vector((v, y, bonnet(v, y))), -.62
    if kind == "t":
        return Vector((v, TAIL_Y(v), TAIL_Z(v))), -.40
    return Vector((_ex(v), v, _ez(v))), _em(v)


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
    k = max(i for i, n in enumerate(NAMES) if CI[n] <= c)

    def v(i):
        n, s, _b, _k = COLS[i]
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
        if z > ZC - .12 and d < 0.10:
            return 0.0050 * (1 - sm(d / 0.10))
    return 0.0


# how steeply the skin leaves the row "lb" (degrees from level), and the handles of the curve up to the last row
RISE = at(("F0", 58), ("F1", 56), ("NX", 62), ("A0", 86), ("AX", 90), ("B1", 90), ("LR", 86), ("SR", 80), ("RC", 70), ("R0", 68))
HP = at(("F0", .33), ("NX", .36), ("A0", .46), ("AX", .52), ("DF", .56), ("DR", .56), ("B0", .58), ("BX", .58), ("B1", .55), ("SR", .42), ("RC", .34), ("R0", .34))
HE = at(("F0", .33), ("NX", .36), ("A0", .42), ("AX", .44), ("DF", .42), ("DR", .44), ("B0", .52), ("BX", .56), ("B1", .55), ("SR", .45), ("RC", .36), ("R0", .34))


def scoop(y, z):
    """How far the side is pressed in on its way to the intake before the rear wheel: from nothing in the door's middle to its deepest at the
    mouth (y .70), and out again behind the mouth."""
    if not -.45 < y < .79:
        return 0.0
    along_ = sm((y + .45) / 1.15) ** 1.7 if y < .70 else 1 - sm((y - .70) / .09)
    mid = lerp(.400, .418, sm((y + .4) / 1.1))
    up, dn = .125, .085
    k = (z - mid) / (up if z > mid else dn)
    return .050 * along_ * (1 - sm(abs(k))) if abs(k) < 1 else 0.0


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
            o = lip(x, y, z) - a - (scoop(y, z) if CI["DF"] < c < CI["B0"] else 0)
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
            ref = [G[r][ar[1]] for r in range(rl, NR)]           # the shares at which the column before the arch has its rows
            way_[0] = Vector((way_[0].x + lip(way_[0].x, y0, z0), y0, z0))
        for q, v in zip(way_, way_[1:]):
            at_.append(at_[-1] + (v - q).length)
        sh = [j / NUP for j in range(NUP + 1)]
        if not inside:
            # behind, the lamp's upper edge has a height of its own; it fades into even rows along the wing
            k = sm((c - CI["B1"]) / (CI["RC"] - CI["B1"]))
            if k > 0:
                zt = LT_Z(E.x) if c >= CI["RC"] else LT_Z(.65)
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


LT_Z = lambda x: .886 - .012 * (abs(x) / .65) ** 3

# ---- top ----------------------------------------------------------------------------------------------------------------
JS = list(range(NX, CI["RC"] + 1))                              # the ring's columns along the side: the top's rows
IH, IG = 8, 7                                                    # the hatch / its window ends at this column
CF, CG0, CG1 = CI["DR"] + 3, CI["B0"], CI["LR"]                 # rows: the hatch's front gap, the rear window's head and foot
_T = {"cowl": [0, .105, .210, .315, .420, .525, .625, .725, .820, .915, 1.0],
      "head": [0, .110, .220, .330, .440, .550, .650, .745, .840, .925, 1.0]}
HW = Mono([(.600, .440), (.812, .492), (.930, .553), (1.100, .592), (1.336, .626), (1.570, .640), (1.700, .633), (1.800, .622), (1.900, .605), (1.990, .580)])      # half the hatch's width
GW = Mono([(.600, .400), (.812, .445), (.930, .490), (1.200, .545), (1.440, .575), (1.640, .570), (1.990, .560)])            # its window's


def col_t(i, y, half):
    """Share of the half width at which column i runs, y the row's end, half: that half width."""
    nose = [G_NOSE[k] / G_NOSE[-1] for k in range(NX + 1)]
    if y < -.605:
        return lerp(nose[i], _T["cowl"][i], sm((y + 1.868) / 1.0))
    a = lerp(_T["cowl"][i], _T["head"][i], sm((y + .605) / .55))
    if y < .30:
        return a
    h, g = HW(y) / half, GW(y) / half
    b = g * i / IG if i <= IG else h if i == IH else h + (1 - h) * (i - IH) / (NX - IH)
    tail = [0, .172 / 4 / .65, .172 / 2 / .65, .172 * .75 / .65, .172 / .65] + [(.650 - .478 * TAILF[6 - k]) / .65 for k in range(1, 7)]
    b = lerp(b, tail[i], sm((y - 1.64) / .35))
    return lerp(a, b, sm((y - .30) / .32))


G_NOSE = [0, .086, .172, .258, .345] + [lerp(.345, .638, k / 6) for k in range(1, 7)]
# how far the middle of a row lies ahead of its ends (+) or behind (-), by the row's end y
BOW = Mono([(-.660, .212), (-.605, .125), (-.470, .105), (0, .040), (.280, .012), (.560, .004), (.930, .013), (1.200, -.012), (1.440, -.070), (1.640, -.160), (1.860, -.105), (1.990, -.076)])
CROWN = Mono([(-.605, 2.4), (0, 2.6), (.280, 2.6), (.620, 2.9), (.930, 4.4), (1.200, 4.6), (1.440, 4.2), (1.640, 3.6), (1.860, 2.7), (1.990, 2.3)])


def top_edge_y(c):
    n, f = key_of(c)
    return TOPY[n] if f == 0 else lerp(TOPY[n], TOPY[NAMES[NAMES.index(n) + 1]], f)


def top(G):
    """TOP[j][i]: j over JS (the ring's side columns), i from the middle out."""
    last = NR - 1
    c_hr, c_wb, c_bx, c_rc = (CI[k] for k in ("HR", "WB", "BX", "RC"))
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
                t = col_t(i, E.y, E.x)
                k = (E.y + 1.868) / (1.868 - .660)
                y0 = LAMP_Y(G_NOSE[i])
                y = lerp(y0, -.872 + .212 * t ** 2.4, k)
                # the lamp's notch is gone a hand behind the lamps: from there the rows run in one easy bow
                soft = -2.082 + .214 * (G_NOSE[i] / .638) ** 2.2
                y += (soft - y0) * (1 - k) * sm(k / .30)
                p = Vector((E.x * t, y, bonnet(E.x * t, y)))
            else:
                ye = E.y if c >= c_bx or c == c_wb else top_edge_y(c)
                X = E if c >= c_bx or c == c_wb else Vector((_rx(ye), ye, _rz(ye)))
                t = col_t(i, ye, X.x)
                b = BOW(ye)
                y = ye - b * (1 - t ** 2.4)
                zc = SIL(ye - b)
                p = Vector((X.x * t, y, zc - (zc - X.z) * t ** CROWN(ye)))
            row.append(p)
        if c <= c_wb or c >= c_bx:
            row[NX] = E.copy()
        T.append(row)
    # the hatch's front corners are round: its gap turns back towards the sides
    for c, w in ((CF, .060), (CF + 1, .022)):
        for i in range(IH - 2, IH + 1):
            T[c - NX][i].y += w * ((i - IH + 3) / 3) ** 2.2
    print("FAIR hip and pillar moved up to %.1f mm" % (faired(G, T) * 1000))
    return T


def faired(G, T):
    """The wings with the bonnet, and the hip with the pillar's foot and the hatch's side, each as one surface without ripples (G is changed
    too). What has a place of its own stays: the lamps' and the arches' edges, the bumpers' seam, the ends of each zone."""
    last, lb, md = NR - 1, RI["lb"], RI["md"]
    far = 0
    cs = list(range(CI["BX"], CI["RC"]))
    for c in cs + list(range(NX + 1, CI["HR"] + 1)):
        T[c - NX][NX] = G[last][c]                               # one point for both patches
    c1 = CI["B1"]
    lo = lambda c: lb if c <= c1 else md
    across = [[T[c - NX][i] for i in range(IG, NX + 1)] + [G[r][c] for r in range(last - 1, lo(c) - 1, -1)] for c in cs]
    along = [[T[c - NX][i] for c in cs] for i in range(IG, NX + 1)] + [[G[r][c] for c in cs if r >= lo(c)] + [G[r][CI["RC"]]] for r in range(md, last)]
    stay = [q for ln in across for q in (ln[0], ln[1], ln[-1], ln[-2])] + [q for ln in along for q in (ln[0], ln[-1])]
    stay += [G[r][c] for r in range(md, lb + 2) for c in (c1, c1 + 1) if G[r][c] is not None] + [G[lb][c] for c in cs]
    far = max(far, fair(across + along, stay, .02, (0, 1, 2)))
    cs = list(range(NX + 1, CI["HR"] + 1))
    across = [[T[c - NX][i] for i in range(NX + 1)] + [G[r][c] for r in range(last - 1, lb - 1, -1)] for c in cs]
    along = [[T[0][i]] + [T[c - NX][i] for c in cs] for i in range(NX + 1)]
    along += [[G[r][c] for c in [NX - 2, NX - 1, NX] + cs + list(range(CI["HR"] + 1, CI["GS"] + 1))] for r in range(lb, last)]
    stay = list(T[0]) + list(T[CI["HR"] - NX]) + [G[r][c] for c in cs for r in (lb,)] + [G[r][c] for r in range(lb, last) for c in [NX - 2, NX - 1, NX] + list(range(CI["HR"], CI["GS"] + 1))]
    stay += [G[lb + 1][c] for c in range(CI["A0"], CI["A1"] + 1)]
    far = max(far, fair(across + along, stay, .05, (0, 1, 2)))
    for c in cs[:-1]:                                            # the bonnet's side edge back to its drawn line, along the faired surface
        ln = [T[c - NX][i] for i in range(NX + 1)] + [G[r][c] for r in range(last - 1, lb - 1, -1)]
        at_ = [0.0]
        for a, b in zip(ln, ln[1:]):
            at_.append(at_[-1] + (b - a).length)
        cv = [Spline(at_, [p[d] for p in ln]) for d in range(3)]
        lo_, hi_ = at_[NX - 3], at_[NX + 5]
        for _ in range(40):
            m = (lo_ + hi_) / 2
            lo_, hi_ = (m, hi_) if cv[0](m) < _ex(cv[1](m)) else (lo_, m)
        e, new = at_[NX], []
        for v in at_:
            w = v * lo_ / e if v <= e else lo_ + (v - e) * (at_[-1] - lo_) / (at_[-1] - e)
            new.append([f(w) for f in cv])
        for q, v in zip(ln[1:-1], new[1:-1]):
            q.x, q.y, q.z = v
    # the corner beside the tail lamp: the bumper's ledge dies out along the rows, the wing's section stays round
    c0, c2 = CI["B1"], CI["RC"] + 5
    rows = range(md, last + 1)
    along = [[G[r][c] for c in range(c0, c2 + 1)] for r in rows]
    across = [[G[r][c] for r in range(md, last + 1)] for c in range(CI["B1"], CI["RC"])]
    stay = [q for ln in along for q in (ln[0], ln[1], ln[-1], ln[-2])] + along[0]
    far = max(far, fair(along + across, stay, .01, (0, 1)))
    T[CI["RC"] - NX] = [G[last][CI["R0"] - i].copy() for i in range(NX + 1)]
    js = range(CI["B1"] + 1 - NX, CI["RC"] - NX + 1)             # and the deck follows its corner
    along, across = [[T[j][i] for j in js] for i in range(IG - 1, NX + 1)], [[T[j][i] for i in range(IG - 1, NX + 1)] for j in js]
    fair(along + across, [q for ln in along for q in (ln[0], ln[-1])] + [q for ln in across for q in (ln[0], ln[-1])], .0003, (0, 1, 2))
    for c in range(CF + 2, CI["RC"]):                            # the hatch's side edge back to its drawn line, as the bonnet's
        ln = T[c - NX]
        at_ = [0.0]
        for a, b in zip(ln, ln[1:]):
            at_.append(at_[-1] + (b - a).length)
        cv = [Spline(at_, [p[d] for p in ln]) for d in range(3)]
        lo_, hi_ = at_[IH - 3], at_[NX] - .004
        for _ in range(40):
            m = (lo_ + hi_) / 2
            lo_, hi_ = (m, hi_) if cv[0](m) < HW(cv[1](m)) else (lo_, m)
        e = at_[IH]
        new = [[f(v * lo_ / e if v <= e else lo_ + (v - e) * (at_[-1] - lo_) / (at_[-1] - e)) for f in cv] for v in at_]
        for q, v in zip(ln[1:-1], new[1:-1]):
            q.x, q.y, q.z = v
    for c in range(NX + 1, CI["RC"]):
        T[c - NX][NX] = T[c - NX][NX].copy()
    # the head lamp's outer end is round: between the bumper's seam and the bonnet's corner its edge swings out into the wing
    for j, d in enumerate((.026, .040, .047, .048, .043, .034, .022, .010), 1):
        slide(G[last - j], CI["F1"], CI["A0"], NX, d)
    # the rear bumper's front edge turns into its upper one in a curve
    sr = CI["SR"]
    for r, c, d in ((lb - 2, sr, .001), (lb - 1, sr, .006), (lb, sr, .023)):
        slide(G[r], CI["LR"], CI["RC"], c, d)
    for c, d in ((sr, .021), (sr + 1, .006)):
        ln = [G[r][c] for r in range(md, last + 1)]
        slide(ln, 0, len(ln) - 1, lb - md, -d)
        for r, p in zip(range(md, last + 1), ln):
            G[r][c] = p
    return far


def slide(ln, a, b, k, d):
    """Moves point k of a line d metres along it, its neighbours up to a and b giving way; the line itself stays where it runs."""
    pts = [ln[i].copy() for i in range(a, b + 1)]
    at_ = [0.0]
    for p, q in zip(pts, pts[1:]):
        at_.append(at_[-1] + (q - p).length)
    cv, m, e = [Spline(at_, [p[i] for p in pts]) for i in range(3)], at_[k - a], at_[-1]
    for i, v in enumerate(at_[1:-1], 1):
        w = v * (m + d) / m if v <= m else m + d + (v - m) * (e - m - d) / (e - m)
        ln[a + i] = Vector([f(w) for f in cv])


SK = 7                                                                                     # rows of the side windows' patch


def side(G, T):
    """SIDE[k][c - c_wb]: from the belt (k 0) to the roof's edge (k SK - 1) over the columns from the windscreen's foot to the pillar's."""
    c0, c1 = CI["WB"], CI["BX"]
    last = NR - 1
    S = [[None] * (c1 - c0 + 1) for _ in range(SK)]
    for c in range(c0, c1 + 1):
        A, B = G[last][c], T[c - NX][NX]
        h = (B - A).length
        lo, hi = min(.014, .12 * h), h - min(.030, .28 * h)
        ts = [0.0] + [lerp(lo, hi, j / (SK - 3)) / h if h > 1e-6 else 0.0 for j in range(SK - 2)] + [1.0]
        for k, t in enumerate(ts):
            b = 4 * t * (1 - t) * min(.012, .05 * h)
            q = A.lerp(B, t) + Vector((b * .85, 0, b * .5))
            w = sm((c - CI["B0"] + .5) / 2.5)
            if w > 0 and 0 < t < 1:                              # behind the window the pillar runs round from the wing into the roof
                up, dn = (A - G[last - 1][c]).normalized(), (B - T[c - NX][NX - 1]).normalized()
                P1, P2 = A + up * (h * .36), B + dn * (h * .36)
                q = q.lerp(A * (1 - t) ** 3 + P1 * (3 * t * (1 - t) ** 2) + P2 * (3 * t * t * (1 - t)) + B * t ** 3, w)
            S[k][c - c0] = q if 0 < t < 1 else A if t == 0 else B
    # the pillar's foot: roof, pillar and wing as one surface round the point where the patch closes
    b0, b1 = CI["B0"], CI["B1"]
    for c in range(c1, b1 + 1):
        T[c - NX][NX] = G[last][c]
    for k in range(SK):
        S[k][c1 - c0] = G[last][c1]
    cs = range(b0, b1 + 1)
    lo = last - 5
    across = [[T[c - NX][i] for i in range(IH, NX)] + ([S[k][c - c0] for k in range(SK - 1, -1, -1)] if c < c1 else [G[last][c]]) + [G[r][c] for r in range(last - 1, lo - 1, -1)] for c in cs]
    along = [[T[c - NX][i] for c in range(b0 - 2, b1 + 3)] for i in range(IH, NX)] + [[G[r][c] for c in range(b0 - 2, b1 + 3)] for r in range(lo, last)]
    along += [[S[k][c - c0] for c in range(b0 - 2, c1 + 1)] + [G[last][c] for c in range(c1 + 1, b1 + 3)] for k in range(SK)]
    stay = [q for ln in across for q in (ln[0], ln[-1], ln[-2])] + [q for ln in along for q in (*ln[:3], *ln[-3:])]
    print("FAIR pillar's foot moved up to %.1f mm" % (fair(across + along, stay, .004) * 1000))
    # the fold under the window opens out behind it and is gone well after the patch has closed: each section run through a soft filter
    for c, wide in zip(range(b0, b1 + 2), (.004, .016, .030, .040, .044, .040, .030, .016, .006)):
        ln = across[c - b0] if c - b0 < len(across) else None
        if not ln:
            continue
        at_ = [0.0]
        for p, q in zip(ln, ln[1:]):
            at_.append(at_[-1] + (q - p).length)
        cv = [Spline([v for i, v in enumerate(at_) if not i or v - at_[i - 1] > 1e-6], [p[d] for i, p in enumerate(ln) if not i or at_[i] - at_[i - 1] > 1e-6]) for d in range(3)]
        new = []
        for v in at_:
            h = min(wide, v / 2.2, (at_[-1] - v) / 2.2)          # nothing at the ends
            w = [(math.exp(-.5 * (k / 4) ** 2), v + h * k / 4) for k in range(-8, 9)]
            new.append([sum(a * f(u) for a, u in w) / sum(a for a, _u in w) for f in cv])
        for p, q in zip(ln, new):
            p.x, p.y, p.z = q
    for c in range(c0, b1 + 1):
        T[c - NX][NX] = T[c - NX][NX].copy()
    for c in range(b0, c1):
        G[last][c], T[c - NX][NX] = S[0][c - c0].copy(), S[SK - 1][c - c0].copy()
    return S
