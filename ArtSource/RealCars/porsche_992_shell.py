"""
The outer skin of the rear-engined coupe of 2019 (porsche-992) as one structured grid of quads, measured off a scaled four-view
drawing and photographs (overall 4519 x 1852 x 1298 mm, wheelbase 2450). Blender axes: Z up, nose -Y, the car's left +X.

Three patches share their border points (as s13_shell.py):
  ring    round the car from the nose's middle to the tail's: rows from the sill up over the wings to the bonnet's edge / the belt / the
          foot of the rear pillar / the engine lid's edge
  top     bonnet, cowl, windscreen, roof, rear window, engine lid: columns from the middle out
  side    the side windows between the belt and the roof's edge; behind their tip ring and top meet directly
The nose has no grille and no lamp in it: the bonnet runs down to the bumper, so there the rows above the bumper close up to nothing.
The tail is the same the other way: the lid ends on the lamp band, whose upper edge is the ring's last row there.
Every height on the car's middle line comes from one curve, SIL (the side view's outline).
"""
import math
from mathutils import Vector
from cargrid import Mono, Outline, Spline, fair, lerp, sm

AXF, AXR = -1.2295, 1.2205
WR = 0.345                      # tyre radius (the real car's 335 / 357: the game wants four alike)
ZC, RA = 0.347, 0.377           # wheel arch: centre height, radius

# ---- plan outline at the widest line ----------------------------------------------------------------------------------
_O = [(0, -2.2440), (.130, -2.2410), (.250, -2.2290), (.375, -2.2060), (.490, -2.1650), (.605, -2.1010), (.712, -2.0240), (.803, -1.9300), (.864, -1.8200),
      (.895, -1.7000), (.915, -1.5725), (.926, -1.441), (.930, -1.30), (.930, -1.16), (.928, -1.03), (.919, -.905), (.901, -.777), (.889, -.644),
      (.885, -.45), (.882, -.15), (.880, .10), (.881, .30), (.8835, .45), (.890, .60), (.905, .72), (.921, .83), (.929, .96), (.931, 1.10), (.931, 1.30),
      (.926, 1.48), (.910, 1.626), (.874, 1.752), (.823, 1.874), (.7595, 1.990), (.672, 2.088), (.560, 2.161), (.435, 2.207), (.304, 2.236), (.150, 2.254), (0, 2.2595)]
_plan = Outline(_O, nose=.95, tail=.95, side=(.80, .80))
SMAX, outline, s_y, s_nose, s_tail = _plan.max, _plan.at, _plan.s_y, _plan.s_nose, _plan.s_tail


def curve(*pts):
    m = Mono(sorted(pts))
    return lambda z: s_y(m(z))


def lean(x0, x1, z0=.44, z1=.54):
    """A nose column that stands at x0 below and at x1 where the bonnet begins."""
    return lambda z: s_nose(lerp(x0, x1, sm((z - z0) / (z1 - z0))))


def dr(d):
    """The door's rear edge, d before it: up the B pillar and round into the sill."""
    return curve(*[(z, y - d) for z, y in ((.150, .10), (.245, .155), (.272, .215), (.300, .285), (.336, .350), (.414, .442), (.508, .500), (.608, .545), (.714, .572), (.80, .568))])


# ---- columns: name, s on the lower rows (a number or f(z)), where it meets the last row, segments to the next
#      "n": on the bonnet's front edge, "y": on the edge lines _ex / _ez at y, "t": on the lamp band's upper edge
COLS = [
    ("F0", 0.0, "n", 4),
    ("F1", lean(.235, .165), "n", 2),                           # the middle opening's end
    ("F2", lean(.350, .250), "n", 4),
    ("F3", lean(.510, .392), "n", 3),                           # the bonnet's front corner
    ("F4", s_nose(.660), -1.975, 3),
    ("F5", s_nose(.805), -1.800, 3),                            # the side intake's end
    ("F6", s_y(-1.770), -1.640, 3),
    ("A0", None, -1.470, 4),
    ("AX", None, -1.230, 4),
    ("A1", None, -.980, 3),
    ("HR", s_y(-.800), -.722, 1),                               # bonnet's rear corner
    ("WB", s_y(-.755), -.655, 1),                               # windscreen's foot
    ("DF", curve((.15, -.690), (.30, -.700), (.50, -.705), (.66, -.695), (.74, -.680)), -.600, 2),
    ("GS", s_y(-.500), -.470, 4),
    ("WT", s_y(-.140), -.110, 4),                               # windscreen's upper corner
    ("RM", curve((.15, .010), (.272, .060), (.40, .115), (.60, .150)), .190, 3),
    ("BF", dr(.055), .455, 1),
    ("DR", dr(0.0), .512, 4),
    ("B0", None, .860, 4),                                      # rear window's upper corner
    ("BX", None, 1.250, 3),                                     # the side windows' tip
    ("B1", None, 1.430, 2),
    ("LP", s_y(1.665), 1.590, 3),                               # tail lamp's tip; the rear window's foot
    ("LG", curve((.240, 1.735), (.300, 1.765), (.440, 1.838), (.500, 1.848), (.760, 1.845)), 1.885, 4),                               # the engine lid's front corner
    ("RC", s_tail(.760), "t", 3),                               # the lid's rear corner
    ("R2", s_tail(.545), "t", 2),
    ("R1", s_tail(.450), "t", 5),                               # the lamp body ends, the light strip runs on
    ("R0", SMAX, "t", 0),
]
NAMES = [c[0] for c in COLS]
CI, _i = {}, 0
for n_, _a, _b, k_ in COLS:
    CI[n_] = _i
    _i += k_
NC = _i + 1
NX = CI["F3"]
assert NX == CI["R0"] - CI["RC"], (NX, CI["R0"] - CI["RC"])

# ---- rows: heights and insets from the outline, per key column --------------------------------------------------------
KEYS = ["F0",  "F2",  "F3",  "F4",  "F5",  "F6",  "A0",  "AX",  "A1",  "DF",  "DR",  "B0",  "BX",  "B1",  "LP",  "LG",  "RC",  "R2",  "R1",  "R0"]
ROWZ = {
    "lo": [.160, .160, .160, .162, .166, .170, .172, .168, .162, .156, .158, .165, .180, .195, .200, .203, .205, .205, .205, .205],
    "li": [.196, .196, .196, .198, .201, .206, .210, .208, .205, .205, .213, .223, .230, .236, .238, .240, .240, .240, .240, .240],
    "ml": [.222, .222, .222, .225, .230, .236, .240, .244, .246, .248, .250, .252, .256, .264, .264, .264, .264, .263, .258, .242],
    "mt": [.446, .446, .446, .446, .446, .442, .436, .435, .435, .435, .440, .445, .450, .455, .456, .457, .458, .459, .459, .460],
    "bt": [.540, .540, .540, .542, .552, .576, .604, .605, .606, .610, .618, .625, .640, .668, .764, .724, .704, .706, .744, .746],
    "lt": [.540, .540, .540, .570, .588, .622, .690, .700, .700, .695, .700, .704, .708, .722, .790, .796, .799, .803, .805, .806],
}
ROWA = {
    "lo": [.070, .070, .070, .075, .080, .065, .055, .060, .070, .072, .072, .058, .050, .045, .045, .052, .090, .120, .140, .150],
    "li": [-.012, -.012, -.010, -.004, .010, .022, .026, .028, .028, .028, .032, .030, .028, .026, .028, .030, .036, .042, .045, .046],
    "ml": [.020, .020, .020, .020, .022, .022, .023, .024, .024, .024, .028, .025, .023, .021, .022, .026, .038, .044, .046, .046],
    "mt": [.003, .003, .003, .003, .003, .005, .009, .011, .012, .012, .012, .010, .009, .008, .008, .010, .020, .026, .028, .028],
    "bt": [.078, .078, .080, .080, .064, .034, .008, .004, .003, .003, .002, .002, .001, .001, .003, .010, .020, .030, .040, .043],
    "lt": [.078, .078, .080, .122, .096, .056, .003, .000, .000, .000, .000, .000, .000, .000, .010, .036, .068, .078, .092, .098],
}
ROWK = ["lo", "li", "ml", "mt", "bt", "lt"]
SUB = [1, 1, 4, 7, 3]
KINK = {"li", "bt", "lt"}
NUP = 7                                                          # segments from "lt" to the last row
RI, _i = {}, 0
for n_, k_ in zip(ROWK, SUB + [NUP]):
    RI[n_] = _i
    _i += k_
NR = _i + 1
_kc = [CI[k] for k in KEYS]


def _col_s0(c):
    """A representative s of every dense column."""
    k = max(i for i, n in enumerate(NAMES) if CI[n] <= c)

    def v(i):
        n, s, _b, _k = COLS[i]
        if s is None:
            return s_y({"A0": AXF - .17, "AX": AXF, "A1": AXF + .17, "B0": AXR - .17, "BX": AXR, "B1": AXR + .17}[n])
        return s(.5) if callable(s) else s
    if CI[NAMES[k]] == c:
        return v(k)
    return lerp(v(k), v(k + 1), (c - CI[NAMES[k]]) / COLS[k][3])


_colpos = [_col_s0(c) for c in range(NC)]
ZT = {r: Mono([(_colpos[c], z) for c, z in zip(_kc, ROWZ[r])]) for r in ROWK}
AT = {r: Mono([(_colpos[c], a) for c, a in zip(_kc, ROWA[r])]) for r in ROWK}


# the tail's face between the black panel and the lamps: a ledge over the panel, a hollow, a bulge under the lamps; gone by the wheel.
# (share of the height, how much further in)
FACE = Mono([(0, 0), (1 / 7, .000), (2 / 7, .0205), (3 / 7, .0150), (4 / 7, -.0010), (5 / 7, -.0110), (6 / 7, -.0090), (1, 0)])
_wt = Mono([(_colpos[CI[k]], v) for k, v in (("F0", 0), ("B1", 0), ("LP", .06), ("LG", .50), ("RC", .92), ("R2", 1.0), ("R0", 1.0))])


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
                    z, a = mz(tt), ma(tt)
                    if ROWK[j] == "mt":
                        a += _wt(s) * FACE(q / SUB[j])
                    out.append((z, a))
            i0 = i
    out.append((zk[-1], ak[-1]))
    return out


# ---- lines along the car --------------------------------------------------------------------------------------------------
# the side view's outline on the middle line: bonnet, (cowl), windscreen, roof, rear window, lid
_HOOD = Spline(*zip(*[(-2.166, .540), (-2.06, .592), (-1.95, .640), (-1.84, .683), (-1.74, .717), (-1.60, .758), (-1.40, .802), (-1.20, .838), (-1.028, .866)]))
_OVER = Spline(*zip(*[(-.957, .874), (-.881, .885), (-.835, .909), (-.733, .9680), (-.631, 1.0265), (-.527, 1.0820), (-.4215, 1.1350), (-.315, 1.1850), (-.207, 1.2310), (-.097, 1.2640),
                      (.019, 1.2860), (.137, 1.2960), (.255, 1.2980), (.373, 1.2945), (.490, 1.2850), (.608, 1.2705), (.7235, 1.2510), (.839, 1.2265), (.953, 1.1985),
                      (1.067, 1.1695), (1.1815, 1.1395), (1.294, 1.1090), (1.4056, 1.0770), (1.517, 1.0445), (1.627, 1.0110), (1.738, .9760), (1.848, .9385), (1.957, .8980),
                      (2.065, .8515), (2.120, .8280), (2.1615, .8060)]))


def SIL(y):
    return _HOOD(y) if y < -1.0 else _OVER(y)


# the ring's last row along the sides: the bonnet's edge, the belt, the foot of the rear pillar, the lid
_ex = Mono([(-2.100, .392), (-1.996, .420), (-1.893, .450), (-1.790, .482), (-1.686, .513), (-1.582, .542), (-1.478, .569), (-1.373, .594), (-1.268, .618), (-1.161, .639),
            (-1.053, .657), (-.944, .673), (-.835, .688), (-.722, .708), (-.655, .735), (-.540, .752), (-.300, .759), (0, .752), (.300, .739), (.600, .720), (.860, .695), (1.05, .664),
            (1.250, .630), (1.430, .634), (1.590, .650), (1.740, .676), (1.885, .714)])
_ez = Mono([(-2.100, .556), (-1.996, .600), (-1.893, .655), (-1.790, .704), (-1.686, .744), (-1.582, .777), (-1.478, .803), (-1.373, .821), (-1.268, .834), (-1.161, .844),
            (-1.053, .852), (-.944, .858), (-.835, .861), (-.722, .862), (-.655, .863), (-.540, .864), (-.300, .874), (0, .886), (.300, .896), (.600, .907), (.860, .921), (1.05, .941),
            (1.250, .988), (1.430, .955), (1.590, .922), (1.740, .886), (1.885, .836)])
# its slope where it arrives, height over the way out of the car (the wing swells outside the bonnet, the pillar falls to the hip)
_em = Mono([(-2.100, -.20), (-1.975, -.16), (-1.800, -.02), (-1.640, .13), (-1.470, .16), (-1.230, .09), (-.980, .00), (-.722, -.14), (-.655, -.25), (-.300, -.42), (.300, -.42), (.860, -.40),
            (1.05, -.46), (1.250, -.78), (1.430, -.52), (1.590, -.40), (1.885, -.36)])
# the roof's edge over the side windows: x, z
_rx = Mono([(-.655, .735), (-.508, .722), (-.400, .692), (-.292, .664), (-.183, .640), (-.074, .619), (.037, .605), (.149, .596), (.261, .590), (.373, .587), (.600, .586), (.820, .592),
            (.932, .598), (1.044, .606), (1.154, .617), (1.250, .630)])
_rz = Mono([(-.655, .863), (-.449, .968), (-.357, 1.030), (-.263, 1.091), (-.166, 1.143), (-.063, 1.177), (.047, 1.199), (.158, 1.211), (.270, 1.214), (.383, 1.212), (.495, 1.204),
            (.606, 1.190), (.716, 1.170), (.825, 1.146), (.933, 1.120), (1.039, 1.085), (1.142, 1.042), (1.250, .988)])
TOPY = {"WB": -.655, "DF": -.590, "GS": -.480, "WT": -.160, "RM": .180, "BF": .520, "DR": .582, "B0": .900, "BX": 1.250}      # the roof's edge over the belt's columns


def key_of(c):
    k = max(i for i, n in enumerate(NAMES) if CI[n] <= c)
    return NAMES[k], (c - CI[NAMES[k]]) / COLS[k][3] if COLS[k][3] else 0.0


def edge_y(c):
    n, f = key_of(c)
    k = NAMES.index(n)
    return COLS[k][2] if f == 0 else lerp(COLS[k][2], COLS[k + 1][2], f)


def arch_point(ax, c0, cm, c1, row, c):
    """The arch's crown between its two upper corners (dense columns c0..c1), on the circle."""
    z = ZT[row](_colpos[c0]), ZT[row](_colpos[c1])
    t0 = math.pi - math.asin((z[0] - ZC) / RA)
    t1 = math.asin((z[1] - ZC) / RA)
    t = lerp(t0, t1, (c - c0) / (c1 - c0))
    return ax + RA * math.cos(t), ZC + RA * math.sin(t)


ARCH = ((AXF, CI["A0"], CI["AX"], CI["A1"], "bt"), (AXR, CI["B0"], CI["BX"], CI["B1"], "bt"))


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
            zc = min(z, ZT["bt"](_colpos[CI[n]]))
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
        if z > ZC - .12 and d < 0.10:
            return 0.0045 * (1 - sm(d / 0.10))
    return 0.0


# how steeply the skin leaves the row "lt" (degrees from level), and the handles of the curve up to the last row
RISE = Mono([(_colpos[CI[k]], v) for k, v in (("F3", 36), ("F4", 36), ("F5", 39), ("F6", 49), ("A0", 76), ("AX", 90), ("DF", 90), ("B0", 90), ("BX", 88), ("B1", 86), ("LP", 78), ("LG", 66), ("RC", 45))])
HAND = {k: Mono([(_colpos[CI[c]], v) for c, v in t]) for k, t in (
    ("p", (("F3", .33), ("F6", .50), ("A0", .46), ("AX", .34), ("A1", .34), ("DF", .40), ("DR", .40), ("B0", .36), ("BX", .30), ("B1", .30), ("LP", .25), ("LG", .30), ("RC", .33))),
    ("e", (("F3", .33), ("F6", .36), ("A0", .42), ("AX", .42), ("A1", .42), ("DF", .40), ("DR", .42), ("B0", .48), ("BX", .40), ("B1", .50), ("LP", .50), ("LG", .40), ("RC", .33))))}


def fair_nose(G):
    """The bumper's face over the side openings and round the corner under the lamps, without the ridge two roundings leave where they meet.
    The openings' edge and the wheel's side stay."""
    r0, r1, rb, c1 = RI["mt"], RI["lt"], RI["bt"], CI["A0"]
    up = lambda c: rb if c <= NX else r1
    across = [[G[r][c] for r in range(r0 - 2, up(c) + 1)] for c in range(c1 + 1)]
    along = [[G[r][c] for c in range(0 if r <= rb else NX + 1, c1 + 1)] for r in range(r0, r1 + 1)]
    stay = [G[r][c] for c in range(c1 + 1) for r in (r0 - 2, r0 - 1, r0)] + [G[r][c] for r in range(r0, r1 + 1) for c in (c1 - 1, c1)]
    far = fair(across + along, stay, .010)
    for r in range(r0, rb + 1):
        G[r][0].x = 0.0
    # over the openings the face is a narrow shoulder and then nearly a plane up to the gap, not one round: drawn toward the straight way
    for c in range(CI["F6"]):
        w = .55 * (1 - sm((c - CI["F4"]) / (CI["F6"] - CI["F4"])))
        a, b = G[r0][c].copy(), G[rb][c].copy()
        way = [0.0]
        for r in range(r0, rb):
            way.append(way[-1] + (G[r + 1][c] - G[r][c]).length)
        for k in range(1, rb - r0):
            G[r0 + k][c] = G[r0 + k][c].lerp(a.lerp(b, way[k] / way[-1]), w)
    return far


def ring():
    """RING[r][c]: points of the ring (None inside the arches)."""
    G = [[None] * NC for _ in range(NR)]
    rl, rb = RI["lt"], RI["bt"]
    for c in range(NC):
        sec = section(c)
        ar = in_arch(c)
        inside = ar and ar[1] < c < ar[3]
        for r in range(rl + 1):
            z, a = sec[r]
            if inside:                                           # (the rows over an arch: below)
                if r < rl:
                    continue
                s = s_y(arch_point(*ar, c)[0])
            else:
                s = col_s(c, z)
            x, y, nx, ny = outline(s)
            o = lip(x, y, z) - a
            G[r][c] = Vector((x + nx * o, y + ny * o, z))
    soft = fair_nose(G)
    print("FAIR front bumper moved up to %.1f mm" % (soft * 1000))
    for c in range(NX + 1):                                      # the nose: the bonnet stands on the bumper
        for r in range(rb + 1, NR):
            G[r][c] = G[rb][c].copy()
    for c in range(NC):
        P = G[rl][c]
        if c <= NX:
            continue
        if c >= CI["RC"]:                                        # the tail: the lid stands on the lamp band
            for r in range(rl + 1, NR):
                G[r][c] = P.copy()
            continue
        n, f = key_of(c)
        if n == "F3":
            y = lerp(G[rb][NX].y, COLS[NAMES.index("F4")][2], f)
        elif n == "LG" and f > 0:
            y = None
        else:
            y = edge_y(c)
        if y is None:
            E = Vector((_ex(1.885), 1.885, _ez(1.885))).lerp(G[rl][CI["RC"]], f)
            E.x += .006 * 4 * f * (1 - f)
            m = _em(1.885)
        else:
            E, m = Vector((_ex(y), y, _ez(y))), _em(y)
        d = P - E
        out_ = Vector((d.x, d.y, 0))
        L = d.length
        w = out_.length
        u = out_ / w if w > 1e-6 else Vector((1, 0, 0))
        a = math.radians(RISE(_colpos[c]))
        way = -u * math.cos(a) + Vector((0, 0, math.sin(a)))
        if c < CI["A0"]:                                         # before the wheel: on the way the bumper's face comes up
            way = way.lerp((P - G[rl - 1][c]).normalized(), .6).normalized()
        P1 = P + way * (L * HAND["p"](_colpos[c]))
        E1 = E + (u + Vector((0, 0, m))) * (w * HAND["e"](_colpos[c]))
        for j in range(1, NUP + 1):
            t = j / NUP
            G[rl + j][c] = P * (1 - t) ** 3 + P1 * (3 * t * (1 - t) ** 2) + E1 * (3 * t * t * (1 - t)) + E * t ** 3
        ar = in_arch(c)
        if ar and ar[1] < c < ar[3]:                             # the wing's section, walked from the arch's edge on
            y0, z0 = arch_point(*ar, c)
            run = [Vector((P.x, P.y, z)) for z in (.55, .62)] + [P * (1 - t) ** 3 + P1 * (3 * t * (1 - t) ** 2) + E1 * (3 * t * t * (1 - t)) + E * t ** 3 for t in [k / 60 for k in range(61)]]
            k = next(i for i, q in enumerate(run) if q.z > z0)
            run = [run[k - 1].lerp(run[k], (z0 - run[k - 1].z) / (run[k].z - run[k - 1].z))] + run[k:]
            at = [0.0]
            for q, w_ in zip(run, run[1:]):
                at.append(at[-1] + (w_ - q).length)
            # the shares of the way at which the column before the arch has its rows
            ref = [G[r][ar[1]] for r in range(rb, NR)]
            sh = [0.0]
            for q, w_ in zip(ref, ref[1:]):
                sh.append(sh[-1] + (w_ - q).length)
            for r, v in zip(range(rb, NR), sh):
                d_ = v / sh[-1] * at[-1]
                i = min(max(0, next((n for n, q in enumerate(at) if q >= d_ - 1e-9), len(at) - 1) - 1), len(run) - 2)
                q = run[i].lerp(run[i + 1], (d_ - at[i]) / max(at[i + 1] - at[i], 1e-9))
                z_ = v / sh[-1]
                G[r][c] = Vector((q.x + lip(q.x, y0, q.z) * (1 if r < rl else 0), q.y, q.z))
    return G


# ---- top ----------------------------------------------------------------------------------------------------------------
JS = list(range(NX, CI["RC"] + 1))                              # the ring's columns along the side: the top's rows
CREASE = 5                                                     # the bonnet's crease runs along this column
IGF, IGR = 9, 8                                                # the windscreen / the rear window ends at this column
_T = {"nose": [0, .13, .27, .41, .55, .69, .76, .82, .88, .94, 1.0],
      "cowl": [0, .112, .224, .336, .448, .560, .650, .740, .830, .925, 1.0],
      "head": [0, .112, .224, .336, .448, .560, .650, .740, .830, .912, 1.0],
      "rear": [.784 * k / 8 for k in range(9)] + [.892, 1.0]}
WIN = Mono([(.900, .468), (1.250, .462), (1.590, .458), (1.700, .468), (1.885, .492)])      # half the width of the rear window and the engine's grille


def col_t(i, y, half=None):
    """Share of the half width at which column i runs, y the row's end; half: that half width, behind the roof."""
    if y > .90 and half:
        w = WIN(y) / half
        return w * i / IGR if i <= IGR else w + (1 - w) * (i - IGR) / (NX - IGR)
    at = [(-2.10, "nose"), (-.722, "cowl"), (-.16, "head"), (.18, "head"), (.90, "rear")]
    if y <= at[0][0]:
        return _T["nose"][i]
    for (a, p), (b, q) in zip(at, at[1:]):
        if y <= b:
            return lerp(_T[p][i], _T[q][i], sm((y - a) / (b - a)))
    return _T["rear"][i]


def top_edge_y(c):
    n, f = key_of(c)
    return TOPY[n] if f == 0 else lerp(TOPY[n], TOPY[NAMES[NAMES.index(n) + 1]], f)


# how far the middle of a row lies ahead of its ends (the cowl and the windscreen are bowed), by the row's end y
BOW = Mono([(-.655, .302), (-.48, .245), (-.16, .056), (.02, .018), (.18, 0.0), (1.59, 0.0), (1.885, .075)])
SWEEP = 5.0                                                     # how late the lid's front gap turns back along the wing
CROWN = Mono([(-.655, 2.3), (-.30, 2.5), (.02, 3.5), (.60, 4.0), (.90, 3.7), (1.25, 3.2), (1.43, 2.8), (1.60, 2.4), (1.885, 2.3)])      # how flat a row is across the middle


def bonnet(x, y, N0):
    """The bonnet's height: one field over the plan, so every place is drawn the same way however the rows are bowed. Across the car a
    curve from the side view's outline to the bonnet's edge at the same y, arriving there with the wing's slope."""
    if y < N0.y:                                                 # ahead of the front corners the edge is the bumper's
        e, m, zx = N0.x, _em(N0.y), N0.z - .010 * (N0.y - y) / .06
    else:
        e, m, zx = _ex(y), _em(y), _ez(y) + (N0.z - _ez(N0.y)) * (1 - sm((y - N0.y) / .10))
    t = min(1.0, x / e)
    zc = _HOOD(y) if y < -1.028 else _HOOD(-1.028) + (y + 1.028) * .150
    d = zx - zc
    B = (m * e - 2 * d) / 2
    return zc + (d - B) * t * t + B * t ** 4


def crease(T):
    """The bonnet's two soft creases, put on the faired surface: the middle stands a little proud between them."""
    for c in JS[1:CI["HR"] - NX + 1]:
        k = (c - NX) / (CI["HR"] - NX)
        h = .0050 * sm((k - .12) / .45)
        for i in range(NX + 1):
            T[c - NX][i].z += h * (1 - .30 * (i / CREASE) ** 2 if i <= CREASE else .70 * max(0.0, 1 - (i - CREASE) / 4) ** 2)


def faired(G, T):
    """The bonnet and the front wings as one surface without ripples (G is changed too). Ends, the wing's foot and the bumper's edge stay."""
    last, lo = NR - 1, RI["lt"]
    cs = list(range(NX + 1, CI["HR"] + 1))
    for c in cs:
        T[c - NX][NX] = G[last][c]                               # one point for both patches
    across = [[T[c - NX][i] for i in range(NX + 1)] + [G[r][c] for r in range(last - 1, lo - 1, -1)] for c in cs]
    along = [[T[0][i]] + [T[c - NX][i] for c in cs] for i in range(NX + 1)]
    along += [[G[r][c] for c in cs + list(range(CI["HR"] + 1, CI["GS"] + 1))] for r in range(lo, last)]
    stay = list(T[0]) + list(T[CI["HR"] - NX]) + [G[r][c] for c in cs for r in (lo, lo + 1)] + [G[r][c] for r in range(lo, last) for c in range(CI["HR"], CI["GS"] + 1)]
    return fair(across + along, stay, FAIR, (2,))


FAIR = .005


def top(G):
    """TOP[j][i]: j over JS (the ring's side columns), i from the middle out."""
    last = NR - 1
    c_hr, c_wb, c_bx, c_lg, c_rc = (CI[k] for k in ("HR", "WB", "BX", "LG", "RC"))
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
                N0 = G[last][NX]
                k = (E.y - N0.y) / (-.722 - N0.y)
                t = col_t(i, E.y)
                yf = G[last][0].y + (N0.y - G[last][0].y) * t ** 2.2
                y = lerp(yf, -1.028 + .306 * t ** 2.4, k)
                p = Vector((E.x * t, y, bonnet(E.x * t, y, N0)))
            elif c <= c_lg:                                                                 # windscreen, roof, rear window, engine grille
                ye = E.y if c >= c_bx or c == c_wb else top_edge_y(c)
                X = E if c >= c_bx or c == c_wb else Vector((_rx(ye), ye, _rz(ye)))
                t = col_t(i, ye, X.x)
                yc = ye - BOW(ye)
                y = ye + (yc - ye) * (1 - t ** (SWEEP if c > CI["LP"] else 2.4))
                zc = SIL(yc)
                p = Vector((X.x * t, y, zc - (zc - X.z) * t ** CROWN(ye)))
            else:                                                                           # engine lid behind the grille
                f = (c - c_lg) / (c_rc - c_lg)
                t = col_t(i, 1.885, _ex(1.885))
                y0, y1 = 1.885 - BOW(1.885) * (1 - t ** SWEEP), None
                q = t * 10
                a = min(int(q), 9)
                tail_ = G[last][CI["R0"] - a].lerp(G[last][CI["R0"] - a - 1], q - a)
                y = lerp(y0, tail_.y, f)
                c0, c1 = 1.885 - BOW(1.885), G[last][CI["R0"]].y
                zc = SIL(lerp(c0, c1, f))
                z = zc - (zc - E.z) * t ** 2.3
                z += (tail_.z - (SIL(c1) - (SIL(c1) - G[last][c_rc].z) * t ** 2.3)) * f ** 3
                p = Vector((E.x * t, y, z))
            row.append(p)
        if c <= c_wb or c >= c_bx:
            row[NX] = E.copy()
        T.append(row)
    print("FAIR bonnet and wings moved up to %.1f mm" % (faired(G, T) * 1000))
    for c in range(NX, c_hr + 1):
        T[c - NX][NX] = G[last][c].copy()
    crease(T)
    return T


SK = 7                                                                                     # rows of the side windows' patch


def side(G, T):
    """SIDE[k][c - c_wb]: from the belt (k 0) to the roof's edge (k SK - 1) over the columns from the windscreen's foot to the windows' tip."""
    c0, c1 = CI["WB"], CI["BX"]
    last = NR - 1
    S = [[None] * (c1 - c0 + 1) for _ in range(SK)]
    for c in range(c0, c1 + 1):
        A, B = G[last][c], T[c - NX][NX]
        h = (B - A).length
        lo, hi = min(.014, .12 * h), h - min(.026, .25 * h)
        ts = [0.0] + [lerp(lo, hi, j / (SK - 3)) / h if h > 1e-6 else 0.0 for j in range(SK - 2)] + [1.0]
        for k, t in enumerate(ts):
            b = 4 * t * (1 - t) * min(.005, .03 * h)
            S[k][c - c0] = A.lerp(B, t) + Vector((b * .85, 0, b * .5))
    return S
