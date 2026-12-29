"""
The outer skin of muscle-66: a long two-door hardtop of the class of 1966. Lamps one over the other in the car's front corners, a nose that parts
the grille, a thin line high along the side that rises over the rear wheel, and a rear window sunk between two sails that run out on the boot.
5.21 x 1.90 x 1.37 m, wheelbase 2.921, tyres 0.33 m. One structured grid of quads, as muscle_70_shell.py: ring, top, side.
Blender axes: Z up, nose -Y, the car's left +X.
"""
import math
from mathutils import Vector
from cargrid import Mono, Outline, Spline, fair, lerp, sm

AXF, AXR = -1.4605, 1.4605
WR = 0.330                      # tyre radius
RA = 0.405                      # wheel arch: its radius; the centre's height: the rear one is cut lower
ZCS = {AXF: 0.285, AXR: 0.262}


# ---- plan outline at the widest line (the bumpers stand a little outside it: gen_muscle_66.py) ------------------------------
_O = [(0, -2.3350), (.150, -2.3340), (.300, -2.3290), (.450, -2.3190), (.580, -2.3060), (.690, -2.2910), (.780, -2.2740), (.845, -2.2520), (.885, -2.2180),
      (.9050, -2.1650), (.9140, -2.0900), (.9200, -1.9800), (.9260, -1.8000), (.9320, -1.6000), (.9360, -1.4600), (.9385, -1.2500), (.9400, -1.0000), (.9410, -.7000),
      (.9420, -.3000), (.9440, .1000), (.9460, .5000), (.9475, .9000), (.9485, 1.2000), (.9485, 1.4600), (.9465, 1.7000), (.9430, 1.9000), (.9370, 2.1000), (.9280, 2.3000),
      (.9160, 2.5000), (.9030, 2.6500), (.8880, 2.7450), (.8620, 2.8000), (.8150, 2.8300), (.7400, 2.8450), (.6200, 2.8550), (.4500, 2.8620), (.3000, 2.8660), (.1500, 2.8675), (0, 2.8680)]
_plan = Outline(_O, nose=.96, tail=.93, side=(.88, .88))
SMAX, outline, s_y, s_nose, s_tail = _plan.max, _plan.at, _plan.s_y, _plan.s_nose, _plan.s_tail


# ---- columns of the ring: name, s on the lower rows (a number or f(z)), where it meets the last row, segments to the next ---
def curve(*pts):
    m = Mono(sorted(pts))
    return lambda z: s_y(m(z))


def dr(d):
    """The door's rear edge, d behind it: straight up."""
    return lambda z: s_y(.517 + d)


COLS = [
    ("F0", 0.0, ("n", 0.0), 1),
    ("F1", s_nose(.045), ("n", .045), 2),                       # the nose between the two grilles
    ("F2", s_nose(.250), ("n", .250), 3),
    ("FG", s_nose(.480), ("n", .480), 2),
    ("FH", s_nose(.600), ("n", .600), 2),
    ("FC", s_nose(.712), ("n", .712), 2),                       # the bonnet's side gap, the lamps' inner side
    ("FL", s_nose(.800), ("y", -2.255), 3),
    ("FE", s_y(-2.212), ("y", -2.212), 2),                      # the lamps' chrome ends here
    ("LE", s_y(-2.035), ("y", -2.035), 2),                      # the bumper's end
    ("A0", None, ("y", -1.830), 3),
    ("AX", None, ("y", -1.4605), 3),
    ("A1", None, ("y", -1.090), 3),
    ("HR", s_y(-.930), ("y", -.870), 1),                        # bonnet's rear corner
    ("DF", curve((.235, -.732), (.30, -.740), (.36, -.752), (.46, -.765), (.60, -.768), (.90, -.765)), ("y", -.765), 2),
    ("WB", s_y(-.640), ("y", -.635), 1),                        # windscreen's lower corner, behind the door's front edge
    ("GS", s_y(-.540), ("y", -.560), 4),                        # door glass begins
    ("WT", s_y(-.250), ("y", -.285), 5),                        # windscreen's upper corner
    ("BF", dr(-.028), ("y", .489), 1),
    ("DR", dr(0.0), ("y", .517), 1),
    ("QF", dr(.032), ("y", .549), 4),                           # the small side window begins right behind the door
    ("B0", None, ("y", 1.030), 4),
    ("BX", None, ("y", 1.4605), 6),                             # over it the roof's rear corner
    ("B1", None, ("y", 1.860), 3),                              # the sails' foot
    ("LR", s_y(2.120), ("y", 2.080), 5),
    ("TE", s_y(2.700), ("y", 2.620), 2),                        # the rear bumper's end
    ("SR", s_tail(.868), ("y", 2.720), 3),
    ("RC", s_tail(.690), ("t", .690), 4),                       # boot lid's side gap
    ("R2", s_tail(.420), ("t", .420), 3),
    ("R1", s_tail(.155), ("t", .155), 3),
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
    "lo": [.300, .285, .285, .300, .310, .300, .235, .232, .232, .238, .270, .310, .330, .365, .370, .372, .372],
    "li": [.325, .312, .312, .325, .335, .335, .268, .265, .265, .270, .300, .342, .362, .395, .400, .402, .402],
    "ml": [.362, .352, .352, .367, .378, .395, .345, .345, .345, .345, .352, .388, .408, .435, .436, .436, .436],
    "mb": [.388, .383, .383, .398, .413, .430, .400, .400, .400, .400, .402, .425, .446, .470, .472, .472, .472],
    "mt": [.408, .406, .406, .422, .441, .460, .450, .450, .450, .450, .452, .465, .488, .508, .510, .510, .510],
    "bt": [.492, .492, .488, .488, .492, .505, .510, .510, .510, .510, .512, .518, .540, .555, .556, .556, .556],
    "bi": [.520, .516, .508, .518, .528, .545, .555, .560, .560, .555, .558, .562, .588, .606, .608, .608, .608],
    "lb": [.548, .542, .532, .541, .556, .585, .602, .610, .610, .600, .602, .606, .630, .650, .655, .655, .655],
    "gt": [.795, .795, .800, .808, .814, .820, .822, .822, .820, .835, .850, .850, .838, .815, .828, .832, .832],
    "ch": [.812, .812, .843, .861, .872, .887, .895, .893, .889, .912, .930, .927, .910, .857, .850, .852, .852],
}
ROWA = {
    "lo": [.000, .002, .020, .034, .040, .044, .046, .046, .046, .046, .046, .044, .040, .030, .014, .002, .000],
    "li": [.000, .001, .012, .022, .027, .030, .032, .032, .032, .032, .032, .031, .028, .021, .010, .001, .000],
    "ml": [.000, .000, .007, .013, .016, .018, .019, .019, .019, .019, .019, .018, .017, .012, .006, .000, .000],
    "mb": [.000, .000, .004, .007, .009, .010, .011, .011, .011, .011, .011, .010, .010, .007, .003, .000, .000],
    "mt": [.000, .000, .002, .004, .005, .005, .005, .005, .005, .005, .005, .005, .005, .003, .001, .000, .000],
    "bt": [.000, .000, .001, .001, .002, .002, .002, .002, .002, .002, .002, .002, .002, .001, .000, .000, .000],
    "bi": [.000, .000, .000, .000, .000, .000, .000, .000, .000, .000, .000, .000, .000, .000, .000, .000, .000],
    "lb": [.000, .000, .000, .000, .000, .000, .000, .000, .000, .000, .000, .000, .000, .000, .000, .000, .000],
    "gt": [.000, .000, .002, .006, .009, .010, .011, .011, .011, .010, .009, .009, .010, .010, .004, .000, .000],
    "ch": [.002, .002, .006, .012, .017, .020, .022, .022, .021, .021, .022, .021, .020, .016, .008, .002, .002],
}
ROWK = ["lo", "li", "ml", "mb", "mt", "bt", "bi", "lb", "gt", "ch"]
# how far the nose and the tail stand back along the car at a height (their corners are too tight to be drawn in along the normal)
TUCK_F = Mono([(.285, .215), (.310, .180), (.350, .130), (.385, .078), (.405, .050), (.430, .032), (.460, .018), (.490, .004), (.515, -.006), (.535, -.004), (.550, .002), (.640, .000), (.795, .000), (.812, .006), (.832, .018)])
TUCK_R = Mono([(.365, .190), (.400, .105), (.436, .062), (.472, .038), (.510, .026), (.545, .012), (.580, -.004), (.610, -.010), (.635, -.008), (.655, .004), (.720, .018), (.780, .038), (.832, .060), (.852, .072), (.872, .092)])


def tuck(s, z):
    """How much further along the car (+ toward the tail) the skin stands than the plan outline, at arc length s and height z."""
    return TUCK_F(z) * sm((s_y(-2.02) - s) / (s_y(-2.02) - s_nose(.80))) - TUCK_R(z) * sm((s - s_y(2.55)) / (s_tail(.80) - s_y(2.55)))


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
            return s_y({"A0": AXF - .33, "AX": AXF, "A1": AXF + .33, "B0": AXR - .33, "BX": AXR, "B1": AXR + .33}[n])       # (mid-height)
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
_ex = Mono([(-2.271, .712), (-2.255, .714), (-2.185, .716), (-2.035, .717), (-1.460, .719), (-.870, .724), (-.765, .796), (-.635, .815), (-.285, .820), (.200, .822),
            (.517, .820), (.750, .812), (1.030, .790), (1.250, .757), (1.460, .716), (1.660, .666), (1.860, .628), (2.080, .636), (2.300, .650), (2.500, .666), (2.620, .676), (2.720, .685), (2.800, .690)])
_ez = Mono([(-2.271, .8320), (-2.255, .8560), (-2.185, .8860), (-2.035, .9040), (-1.830, .9200), (-1.650, .9300), (-1.460, .9390), (-1.090, .9490), (-.870, .9510), (-.765, .9512),
            (-.635, .9514), (-.285, .9516), (.000, .9520), (.300, .9550), (.517, .9600), (.750, .9720), (1.030, .9840), (1.250, .9880), (1.460, .9870), (1.660, .9810), (1.860, .9720),
            (2.080, .9550), (2.300, .9340), (2.500, .9120), (2.620, .8970), (2.720, .8820), (2.800, .8690)])
HX = .712                                                         # half the bonnet's width at its front corners
NOSE_Y = lambda x: -2.317 + .046 * (abs(x) / HX) ** 2.2
_nz = Mono([(0, .8330), (.25, .8330), (.48, .8325), (.712, .8320)])
NOSE_Z = lambda x: _nz(abs(x))
TX = .690
TAIL_Y = lambda x: 2.776 - .018 * (abs(x) / TX) ** 2.4
TAIL_Z = lambda x: .8720 - .0015 * (abs(x) / TX) ** 2.4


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
    zc = ZCS[ax]
    t0 = math.pi - math.asin((z[0] - zc) / RA)
    t1 = math.asin((z[1] - zc) / RA)
    t = lerp(t0, t1, (c - c0) / (c1 - c0))
    return ax + RA * math.cos(t), zc + RA * math.sin(t)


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
            zc = max(zc, ZCS[ax] - .06)                       # and below the axle it falls straight, clear of the tyre
            h = math.sqrt(max(0.0, RA * RA - (zc - ZCS[ax]) ** 2))
            up = max(0.0, z - zc)
            return s_y({"A0": ax - h + .06 * up, "A1": ax + h, "B0": ax - h + .10 * up, "B1": ax + h + .10 * up}[n])
        return s(z) if callable(s) else s
    if CI[NAMES[k]] == c:
        return v(k)
    return lerp(v(k), v(k + 1), (c - CI[NAMES[k]]) / COLS[k][3])


def lip(x, y, z):
    """The wheel arches' roll: the wing swells a little out to the arch's edge."""
    for ax in (AXF, AXR):
        zc = ZCS[ax]
        d = math.hypot(y - ax, z - zc) - RA
        if z > zc - .12 and d < 0.10:
            return 0.0095 * (1 - sm(d / 0.10)) * sm((z - zc + .12) / .12)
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
HOOD_Z = Spline(*zip(*[(-2.317, .8330), (-2.250, .8650), (-2.150, .8940), (-2.000, .9190), (-1.800, .9370), (-1.550, .9500), (-1.300, .9630), (-1.050, .9710), (-.930, .9740)]))
ROOF_Z = Spline(*zip(*[(-.345, 1.3080), (-.270, 1.3340), (-.150, 1.3540), (.050, 1.3640), (.300, 1.3660), (.600, 1.3610), (.850, 1.3450), (1.050, 1.3210), (1.155, 1.3030)]))
ROOF_E = Spline(*zip(*[(-.285, (.652, 1.2800)), (-.100, (.656, 1.3080)), (.150, (.656, 1.3170)), (.450, (.652, 1.3100)), (.700, (.645, 1.2960)), (.950, (.632, 1.2740)), (1.155, (.618, 1.2500))]))
SAIL_Z = Spline(*zip(*[(1.155, 1.2500), (1.250, 1.2220), (1.380, 1.1700), (1.520, 1.1100), (1.700, 1.0340), (1.860, .9720)]))      # the sails' upper edge, running out on the boot
DECK_Z = Spline(*zip(*[(1.860, .9830), (2.050, .9640), (2.300, .9390), (2.500, .9150), (2.650, .8950), (2.776, .8720)]))
TOPY = {"WT": -.285, "BF": .500, "DR": .527, "QF": .557, "B0": .900, "BX": 1.155}         # the roof's edge over the belt's columns
JS = list(range(NX, CI["RC"] + 1))                                                          # the ring's columns along the side: the top's rows
T_NOSE = [x / HX for x in (0, .045, .1475, .250, .32667, .40333, .480, .540, .600, .656, .712)]
T_HOOD = [0, .070, .210, .350, .460, .570, .680, .765, .850, .925, 1.0]
T_CAB = [0, .150, .300, .450, .560, .660, .745, .812, .868, .930, 1.0]
T_BACK = [0, .160, .320, .470, .600, .710, .790, .840, .872, .940, 1.0]                     # rows 7 and 8: the foot and the crest of the sail's inner wall
T_DECK = [x / TX for x in (0, .05167, .10333, .155, .24333, .33167, .420, .4875, .555, .6225, .690)]
SILL = 4                                                                                   # the rear window's rows behind the roof; then the shelf runs on to the sails' foot


def mixed(a, b, k):
    return [lerp(p, q, k) for p, q in zip(a, b)]


def front_y(t):                                                                            # the curves across the car, at share t of the half width
    return NOSE_Y(t * HX)


def hood_rear(t):
    return -.930 + .060 * t ** 3.0


def screen_foot(t):
    return -.800 + .165 * t ** 2.4, .9850 - .0336 * t ** 2.6


def screen_head(t):
    return -.345 + .060 * t ** 2.2


def roof_rear(t):
    return 1.155


def back_foot(t):
    return 1.860, .9830 - .0110 * t ** 2.2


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
        t = lerp(T_NOSE[i], T_HOOD[i], sm((yc + 2.10) / .60))
        z = crown_z(HOOD_Z(yc), E.z, t, 2.6)
        z += (NOSE_Z(t * HX) - crown_z(HOOD_Z(front_y(0)), NOSE_Z(HX), t, 2.6)) * (1 - k) ** 3
        return Vector((E.x * t, lerp(front_y(t), hood_rear(t), k), z))

    def screen(E, i, k):
        t = T_CAB[i]
        y0, z0 = screen_foot(t)
        y1, z1 = screen_head(t), crown_z(ROOF_Z(-.345), ROOF_E(-.285)[1], t, 3.0)
        b = 4 * k * (1 - k)
        xe = lerp(_ex(-.635), ROOF_E(-.285)[0], k) + .010 * b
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
                p = screen(E, i, (E.y + .635) / .350)
            elif c <= c_bx:                                                                 # roof
                ye = top_edge_y(c)
                k = (ye - TOPY["WT"]) / (TOPY["BX"] - TOPY["WT"])
                t = lerp(T_CAB[i], T_BACK[i], sm((k - .50) / .50))
                xe, ze = ROOF_E(ye)
                z = crown_z(ROOF_Z(lerp(-.345, 1.155, k)), ze, t, lerp(3.0, P_ROOF, sm(k / .16)))
                p = Vector((xe * t, lerp(screen_head(t), roof_rear(t), k), z))
            elif c <= c_b1:                                                                 # the rear window between the sails
                k = (c - c_bx) / (c_b1 - c_bx)
                t = T_BACK[i]
                z0 = crown_z(ROOF_Z(1.155), ROOF_E(1.155)[1], t, P_ROOF)
                xe = lerp(ROOF_E(1.155)[0], _ex(1.860), k)
                if i >= 8:                                                                  # a sail
                    ys = lerp(1.155, 1.860, k)
                    y, z = ys, SAIL_Z(ys) + (z0 - SAIL_Z(1.155)) * (1 - k) ** 1.4
                    if c == c_b1:
                        z = back_foot(t)[1]
                else:
                    n = SILL
                    yf, zf = 1.500 - .012 * t ** 2, .9960 - .0030 * t ** 2
                    if c - c_bx <= n:
                        u = (c - c_bx) / n
                        y, z = lerp(1.155, yf, u), lerp(z0, zf, u) + .020 * u * (1 - u)
                    else:
                        u = (c - c_bx - n) / (c_b1 - c_bx - n)
                        y, z = lerp(yf, 1.860, u), lerp(zf, back_foot(t)[1], u)
                p = Vector((xe * t, y, z))
            else:                                                                           # boot deck
                k = (E.y - back_foot(1)[0]) / (TAIL_Y(TX) - back_foot(1)[0])
                t = lerp(T_BACK[i], T_DECK[i], sm(k / .75))
                yc = lerp(1.860, 2.776, k)
                z = crown_z(DECK_Z(yc), E.z, t, 2.2)
                z += (TAIL_Z(t * TX) - crown_z(DECK_Z(2.776), TAIL_Z(TX), t, 2.2)) * k ** 3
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
