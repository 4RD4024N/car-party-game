"""
The outer skin of a four-door pickup of 2020 with an open bed (pickup-an120) as one structured grid of quads. Outlines read off a dimensioned
four-view drawing (dimensions.com, side, front, rear, plan), set to the maker's sheet (Toyota GB technical specification, 2022): 5325 x 1855 x
1815 mm, wheelbase 3085, front overhang 985, rear 1255, tyres 265/60 R18. Blender axes: Z up, nose -Y, the car's left +X.

Four patches that share their border points:
  ring    from the nose's middle round the side to the tail's, from the sill up to the bonnet's edge, the doors' belt and the bed's rail
  top     bonnet, cowl, windscreen, roof
  side    the side windows, between belt and roof edge
  back    the cab's rear wall with its window, from the belt up to the roof's end
Every key row is a plan outline of its own; the columns are placed on it by x (nose, tail) or by y (flanks).
"""
import bisect, math
from mathutils import Vector
from cargrid import Mono, Spline, fair, lerp, sm

AXF, AXR = -1.6775, 1.4075
WR = ZC = .386
AY = {"F": -1.690, "R": 1.434}                                   # the arches' middles: a little off the axles
AW, AP = .447, 2.7                                               # half width; superellipse
AH = {"F": .474, "R": .552}
YCB, GAP = .878, .024                                            # the cab's rear edge at the belt; the gap before the bed

# ---- columns: name, segments to the next -------------------------------------------------------------------------------------
COLS = [("F0", 5), ("GE", 5), ("FX", 4), ("A0", 4), ("AX", 4), ("A1", 1), ("HR", 1), ("WB", 1), ("DF", 1), ("GS", 3), ("WT", 2), ("GB", 1), ("DR", 1), ("GC", 5), ("GD", 1),
        ("DE", 1), ("CB", 1), ("BF", 2), ("B0", 4), ("BX", 4), ("B1", 4), ("TL", 3), ("TC", 4), ("RC", 5), ("R0", 0)]
NAMES = [c[0] for c in COLS]
CI, _i = {}, 0
for n_, k_ in COLS:
    CI[n_] = _i
    _i += k_
NC = _i + 1
NX = CI["FX"]                                                    # the bonnet's front corner
JS = list(range(NX, CI["CB"] + 1))
# ---- key rows: sill, its fold, the doors' foot, the low crease, the arches' shoulders, the lamps' foot, the shoulder, the last ---------
ROWK = ["lo", "li", "db", "gb", "ar", "lb", "sh", "be"]
SUB = [1, 2, 2, 2, 2, 4, 3]
RI, _i = {}, 0
for n_, k_ in zip(ROWK, SUB + [0]):
    RI[n_] = _i
    _i += k_
NR = _i + 1
SK = 7

NOSE = {
    "lo": [(0, -2.500), (.25, -2.490), (.42, -2.460), (.60, -2.370), (.74, -2.270), (.815, -2.170), (.845, -2.06)],
    "li": [(0, -2.595), (.25, -2.582), (.45, -2.538), (.60, -2.460), (.735, -2.350), (.820, -2.240), (.862, -2.11), (.872, -2.02)],
    "db": [(0, -2.655), (.25, -2.644), (.44, -2.606), (.60, -2.520), (.73, -2.413), (.832, -2.295), (.878, -2.17), (.896, -2.05)],
    "gb": [(0, -2.6625), (.27, -2.652), (.45, -2.612), (.60, -2.522), (.73, -2.413), (.835, -2.295), (.884, -2.17), (.896, -2.05)],
    "ar": [(0, -2.640), (.27, -2.630), (.46, -2.588), (.60, -2.508), (.73, -2.400), (.832, -2.287), (.882, -2.17), (.897, -2.05)],
    "lb": [(0, -2.628), (.27, -2.617), (.46, -2.572), (.58, -2.500), (.72, -2.382), (.815, -2.275), (.866, -2.16), (.884, -2.05)],
    "sh": [(0, -2.622), (.27, -2.608), (.45, -2.552), (.58, -2.462), (.70, -2.353), (.785, -2.255), (.835, -2.15), (.858, -2.03)],
    "be": [(0, -2.606), (.25, -2.594), (.40, -2.550), (.50, -2.488), (.60, -2.398), (.70, -2.292), (.760, -2.200), (.788, -2.07), (.797, -1.95)],
}
#      half widths along the flank: over the front wheel, front door, rear door, cab's end, bed's front, over the rear wheel, behind it, before the tail
YF = (-1.68, -1.28, -1.02, 0, .70, .878, 1.02, 1.43, 1.85, 2.15, 2.44)
WID = {
    "lo": (.8490, .8500, .8460, .8460, .8460, .8420, .8348, .8370, .8378, .8380, .8200),
    "li": (.8710, .8660, .8580, .8580, .8580, .8540, .8488, .8590, .8589, .8560, .8360),
    "db": (.8850, .8800, .8720, .8720, .8720, .8680, .8649, .8770, .8769, .8700, .8480),
    "gb": (.8950, .8920, .8835, .8835, .8835, .8800, .8789, .8930, .8929, .8820, .8580),
    "ar": (.8990, .8980, .8955, .8955, .8950, .8910, .8899, .9000, .9009, .8890, .8640),
    "lb": (.8990, .9000, .8985, .8985, .8970, .8930, .8919, .9000, .9029, .8900, .8660),
    "sh": (.8640, .8680, .8640, .8620, .8540, .8460, .8456, .8500, .8536, .8540, .8500),
    "be": (.810, .8065, .8140, .8200, .820, .820, .822, .823, .823, .823, .823),
}
#      the tail: where the flat face stands at the middle and at its end, the corner's radius
TAIL = {"lo": (2.480, 2.470, .05), "li": (2.500, 2.490, .05), "db": (2.520, 2.510, .05), "gb": (2.532, 2.522, .045), "ar": (2.560, 2.550, .040), "lb": (2.567, 2.556, .036),
        "sh": (2.565, 2.554, .036), "be": (2.553, 2.542, .040)}
#         F0    GE     FX     A0     A1     HR     DF     DR     DE     CB     B0     B1     TL     RC     R0
ZAT = ("F0", "GE", "FX", "A0", "A1", "HR", "DF", "DR", "DE", "CB", "B0", "B1", "TL", "RC", "R0")
ZROW = {
    "lo": (.405, .392, .384, .384, .385, .392, .400, .420, .440, .446, .450, .505, .530, .545, .545),
    "li": (.455, .445, .437, .435, .428, .430, .435, .455, .474, .482, .488, .545, .570, .590, .590),
    "db": (.530, .530, .530, .530, .500, .480, .470, .490, .512, .520, .530, .590, .615, .640, .640),
    "gb": (.654, .642, .642, .648, .620, .604, .598, .615, .638, .645, .655, .670, .690, .710, .710),
    "ar": (.775, .775, .765, .745, .745, .735, .730, .735, .742, .746, .755, .755, .775, .790, .790),
    "lb": (.880, .885, .898, .938, .912, .900, .900, .905, .915, .920, .925, .930, .870, .868, .868),
    "sh": (.985, .990, 1.012, 1.052, 1.085, 1.120, 1.130, 1.150, 1.180, 1.195, 1.215, 1.235, 1.250, 1.250, 1.250),
    "be": (1.052, 1.056, 1.080, 1.112, 1.190, 1.236, 1.226, 1.259, 1.297, 1.304, 1.306, 1.312, 1.317, 1.318, 1.318),
}


def arch_y(k, z):
    t = max(0.0, min(1.0, (z - ZC) / AH[k]))
    return AW * (1 - t ** AP) ** (1 / AP)


ZSH = .748                                                       # up to here an arch's corner columns run along its edge
_low = lambda *q: Mono(list(q))
_Y = {
    "HR": _low((.40, -1.200), (.60, -1.225), (.90, -1.290), (1.236, -1.385)),
    "WB": _low((.40, -1.150), (.60, -1.185), (.90, -1.240), (1.236, -1.275)),
    "DF": _low((.40, -1.050), (.47, -1.075), (.54, -1.120), (.62, -1.145), (.75, -1.170), (.95, -1.190), (1.10, -1.188), (1.23, -1.165)),
    "GS": _low((.40, -.98), (.90, -1.03), (1.23, -1.030)),
    "WT": _low((.40, -.70), (1.23, -.780)),
    "GB": _low((.40, -.160), (.80, -.180), (1.25, -.215)),
    "DR": _low((.40, -.090), (.49, -.095), (.80, -.110), (1.04, -.122), (1.26, -.115)),
    "GC": _low((.40, -.030), (.80, -.040), (1.26, -.012)),
    "GD": _low((.40, .470), (.60, .520), (1.29, .555)),
    "DE": _low((.44, .620), (.51, .655), (.56, .690), (.62, .708), (.75, .738), (1.0, .780), (1.30, .800)),
    "CB": _low((.44, .755), (.50, .782), (.60, .815), (.75, .843), (1.0, .870), (1.30, YCB)),
    "TL": _low((.53, 2.285), (.66, 2.345), (.80, 2.352), (.868, 2.325), (.93, 2.335), (1.25, 2.485), (1.32, 2.475)),
}


def place(n, r, z):
    """Where a key column stands on a row: ("x", x) on the nose, ("y", y) on the flanks, ("k", share) of the tail's corner, ("tx", x) on the tail."""
    if n == "F0":
        return "x", 0.0
    if n == "GE":                                                # the grille's frame ends here
        return "x", Mono([(.38, .430), (.45, .470), (.53, .505), (.640, .545), (.72, .592), (.800, .612), (.885, .578), (1.056, .445)])(z)
    if n == "FX":
        return "x", Mono([(.38, .735), (.53, .775), (.90, .768), (1.08, .690)])(z)
    if n in ("A0", "A1", "B0", "B1"):
        k, s = ("F" if n[0] == "A" else "R"), (1 if n[1] == "1" else -1)
        y = AY[k] + s * arch_y(k, min(z, ZSH))
        up = {"A0": [(.748, 0), (.90, -.085), (1.05, .035), (1.112, .100)], "A1": [(.748, 0), (.90, .010), (1.085, -.070), (1.19, -.150)],
              "B0": [(.748, 0), (.93, -.020), (1.31, .020)], "B1": [(.748, 0), (.93, .020), (1.31, -.020)]}[n]
        return "y", y + Mono(up)(max(.748, z))
    if n == "AX":
        return "y", AY["F"] - .04 * sm((z - .86) / .3)
    if n == "BX":
        return "y", AY["R"]
    if n == "BF":
        return "y", _Y["CB"](z) + GAP
    if n == "TC":
        return "k", .10
    if n == "RC":
        return "tx", .655
    if n == "R0":
        return "tx", 0.0
    return "y", _Y[n](z)


class Loop:
    """One row's plan as a fine run of points: a spline round the nose, the flank, a round corner, the flat tail."""

    def __init__(self, r):
        w = Mono(list(zip(YF, WID[r])))
        N = NOSE[r]
        y1 = N[-1][1]
        pts = N + [(w(y), y) for y in (-1.86, -1.68, -1.50)]
        if r == "be":
            pts = N + [(.806, -1.80), (.810, -1.68), (.809, -1.52)]
        s = [0.0]
        for a, b in zip(pts, pts[1:]):
            s.append(s[-1] + math.dist(a, b))
        sp = Spline([-s[1]] + s, [(-pts[1][0], pts[1][1])] + pts)
        P = [tuple(sp(s[-1] * i / 160)) for i in range(161)]
        self.k0 = len(P)
        ym, ye, rad = TAIL[r]
        yb = ye - rad
        for i in range(1, 241):
            y = lerp(-1.50, yb, i / 240)
            x = w(y)
            if y < -1.28:
                x = lerp(P[160][0], x, sm((y + 1.50) / .22))
            P.append((x, y))
        self.k1 = len(P) - 1
        xb = P[-1][0]
        xt = xb - rad
        for i in range(1, 25):
            t = math.radians(90 * i / 24)
            P.append((xt + rad * math.cos(t), yb + rad * math.sin(t)))
        self.t0 = len(P) - 1
        for i in range(1, 61):
            x = xt * (1 - i / 60)
            P.append((x, ym - (ym - ye) * (x / xt) ** 2.2))
        self.P, self.s = P, [0.0]
        for a, b in zip(P, P[1:]):
            self.s.append(self.s[-1] + math.dist(a, b))

    def at(self, s):
        i = min(max(bisect.bisect_right(self.s, s) - 1, 0), len(self.P) - 2)
        f = (s - self.s[i]) / (self.s[i + 1] - self.s[i])
        a, b = self.P[i], self.P[i + 1]
        return a[0] + (b[0] - a[0]) * f, a[1] + (b[1] - a[1]) * f

    def find(self, kind, v):
        P, s = self.P, self.s
        if kind == "k":
            return lerp(s[self.k1], s[self.t0], v)
        rng, ax = {"x": (range(0, 130), 0), "y": (range(60, self.t0 - 1), 1), "tx": (range(self.t0 - 4, len(P) - 1), 0)}[kind]
        for i in rng:
            a, b = P[i][ax], P[i + 1][ax]
            if min(a, b) - 1e-9 <= v <= max(a, b) + 1e-9 and a != b:
                return s[i] + (s[i + 1] - s[i]) * (v - a) / (b - a)
        raise ValueError((kind, v, P[rng[0]], P[rng[-1]]))


LOOPS = {r: Loop(r) for r in ROWK}


def key_row(r):
    """The dense columns' points on a key row."""
    L, zk = LOOPS[r], dict(zip(ZAT, ZROW[r]))
    order = [n for n in NAMES if n in zk]
    s = {}
    for n in NAMES:
        z = zk.get(n)
        if z is None:
            i = NAMES.index(n)
            a = max((m for m in order if NAMES.index(m) < i), key=NAMES.index)
            b = min((m for m in order if NAMES.index(m) > i), key=NAMES.index)
            z = lerp(zk[a], zk[b], (CI[n] - CI[a]) / (CI[b] - CI[a]))
        s[n] = L.find(*place(n, r, z))
    sv = [s[n] for n in NAMES]
    assert all(b > a for a, b in zip(sv, sv[1:])), (r, [(n, round(v, 3)) for n, v in zip(NAMES, sv)])
    zm = Mono([(s[n], zk[n]) for n in order])
    out = []
    for (n, k), a, b in zip(COLS, sv, sv[1:]):
        out += [lerp(a, b, i / k) for i in range(k)]
    out.append(sv[-1])
    return [Vector((*L.at(v), zm(v))) for v in out]


KINK = {"li": 1.0, "lo": 1.0}
LIP, LIPW = .0275, .150                                          # the wings swell out to the arches' edge


def lip(y, z):
    o = 0.0
    for k in "FR":
        dy, dz = abs(y - AY[k]) / AW, max(0.0, z - ZC) / AH[k]
        d = ((dy ** AP + dz ** AP) ** (1 / AP) - 1) * .46
        if d < LIPW and z > .40:
            o = max(o, LIP * (1 - sm((d - .045) / (LIPW - .045))) * sm((z - .40) / .15))
    return o


def ring():
    """G[r][c] (None inside the arches)."""
    K = {r: key_row(r) for r in ROWK}
    G = [[None] * NC for _ in range(NR)]
    for c in range(NC):
        P = [K[r][c] for r in ROWK]
        q = [P[0].z] + [p.z for p in P[1:]]
        run = P[1:]                                              # from the sill's fold up: one curve
        t = [0.0]
        for a, b in zip(run, run[1:]):
            t.append(t[-1] + (b - a).length)
        mx, my, mz = (Mono([(u, p[i]) for u, p in zip(t, run)]) for i in range(3))
        sx, sy = (Spline(t, [p[i] for p in run]) for i in (0, 1))
        G[0][c] = P[0].copy()
        for j, r in enumerate(ROWK[1:]):
            G[RI[r]][c] = run[j].copy()
            if j + 1 < len(run):
                for m in range(1, SUB[j + 1]):
                    u = lerp(t[j], t[j + 1], m / SUB[j + 1])
                    G[RI[r] + m][c] = Vector((.5 * (mx(u) + sx(u)), .5 * (my(u) + sy(u)), mz(u)))
    r0, r1 = RI["ar"], RI["sh"]
    for k, c0, _cm, c1, _r in ARCH:
        a, b = G[r0][c0], G[r0][c1]
        ta, tb = (math.acos(max(-1, min(1, math.copysign((abs(p.y - AY[k]) / AW) ** (AP / 2), p.y - AY[k])))) for p in (a, b))
        cols = {c: [G[r][c].copy() if G[r][c] else None for r in range(NR)] for c in range(c0 + 1, c1)}
        for c in range(c0 + 1, c1):
            th = lerp(ta, tb, (c - c0) / (c1 - c0))
            cs, sn = math.cos(th), math.sin(th)
            y, z = AY[k] + math.copysign(abs(cs) ** (2 / AP), cs) * AW, ZC + AH[k] * abs(sn) ** (2 / AP)
            old = cols[c]
            top_ = old[r1]
            for r in range(r0, r1):
                f = (r - r0) / (r1 - r0)
                p = Vector((0, lerp(y, top_.y, f), lerp(z, top_.z, f)))
                i = next(i for i in range(1, NR) if old[i].z >= p.z)                    # its width: the wing's own at that height
                g = (p.z - old[i - 1].z) / (old[i].z - old[i - 1].z)
                p.x = lerp(old[i - 1].x, old[i].x, g)
                G[r][c] = p
            for r in range(r0):
                G[r][c] = None
    for r in range(NR - 1):
        for c in range(CI["FX"], NC):
            p = G[r][c]
            if p is not None and p.y < 2.3:
                p.x += lip(p.y, p.z)
    # the doors' low crease: the skin falls in under it; and the bed's shoulder line
    for r in range(NR - 1):
        for c in range(CI["DF"], CI["CB"] + 1):
            p = G[r][c]
            k = sm((c - CI["DF"] + .3) / 2) * (1 - sm((c - CI["GD"]) / 2.5))
            z0 = lerp(.598, .640, (p.y + 1.15) / 1.9)
            if p.z > z0 - .002:
                p.x -= .011 * k * (1 - sm((p.z - z0) / .20)) * sm((p.z - z0 + .002) / .02)
            elif p.z > z0 - .06:
                p.x += .005 * k
    print("FAIR flanks moved up to %.1f mm" % (_flank(G) * 1000))
    return G


def _flank(G):
    """The sides over the arches without ripples: only the width moves; the borders stay."""
    far = 0
    lo, hi = RI["lb"], NR - 1
    for a, b in ((CI["A0"], CI["DF"]), (CI["BF"], CI["TL"])):
        cs = list(range(a, b + 1))
        along = [[G[r][c] for c in cs] for r in range(lo, hi + 1)]
        across = [[G[r][c] for r in range(lo, hi + 1)] for c in cs]
        stay = along[0] + along[-1] + across[0] + across[-1]
        far = max(far, fair(along + across, stay, .02, (0,)))
    return far


ARCH = (("F", CI["A0"], CI["AX"], CI["A1"], "ar"), ("R", CI["B0"], CI["BX"], CI["B1"], "ar"))

# ---- bonnet, screen, roof -------------------------------------------------------------------------------------------------------
HOOD = Spline(*zip(*[(-2.606, 1.052), (-2.58, 1.078), (-2.50, 1.113), (-2.30, 1.162), (-2.00, 1.218), (-1.70, 1.257), (-1.53, 1.269), (-1.40, 1.272)]))
hood_rear = lambda t: -1.500 + .115 * t ** 2.6
foot = lambda t: (-1.348 + .073 * t ** 2.4, 1.272 - .036 * t ** 2.2)
head = lambda t: -.705 + .005 * t ** 2
ROOF = Spline(*zip(*[(-.705, 1.692), (-.60, 1.728), (-.45, 1.766), (-.25, 1.794), (0, 1.809), (.30, 1.815), (.60, 1.814), (.74, 1.807), (.815, 1.776)]))
# the roof's edge, where the side windows' patch begins: y, x, z
ROOFE = Spline([-.70, -.55, -.40, -.20, 0, .40, .65, .76, .815], [(.690, 1.650), (.679, 1.690), (.672, 1.718), (.667, 1.733), (.665, 1.741), (.664, 1.748), (.665, 1.746), (.667, 1.739), (.668, 1.722)])
TOPY = {"WT": -.70, "GB": -.165, "DR": -.085, "GC": .000, "GD": .665, "DE": .762, "CB": .815}
CREASE = 6
_BON = [0, .13, .26, .39, .52, .64, .745, .82, .89, .95, 1.0]    # the bonnet's columns at the screen
_CAB = [0, .110, .215, .305, .420, .560, .700, .830, .925, .972, 1.0]
assert len(_CAB) == NX + 1


def top_edge_y(c):
    k = max(i for i, n in enumerate(NAMES) if CI[n] <= c and n in TOPY)
    n = NAMES[k]
    if CI[n] == c:
        return TOPY[n]
    m = next(q for q in NAMES[k + 1:] if q in TOPY)
    return lerp(TOPY[n], TOPY[m], (c - CI[n]) / (CI[m] - CI[n]))


def rib(x, y):
    """The roof is pressed: its middle and its two flanks stand a little higher than the troughs between them."""
    k = sm((y + .60) / .35) * (1 - sm((y - .62) / .15))
    x = abs(x)
    return -.0075 * k * sm((x - .135) / .035) * (1 - sm((x - .285) / .06))


def top(G):
    """T[j][i]: j over JS, i from the middle out."""
    last = NR - 1
    crown = lambda zc, ze, t, p: zc + (ze - zc) * t ** p
    c_hr, c_wb, c_wt, c_cb = (CI[k] for k in ("HR", "WB", "WT", "CB"))
    F = [G[last][i] for i in range(NX + 1)]
    ts = [p.x / F[NX].x for p in F]
    T = [[p.copy() for p in F]]
    wbE, wt = G[last][c_wb], ROOFE(TOPY["WT"])
    for c in JS[1:]:
        E, row = G[last][c], []
        for i in range(NX + 1):
            if c <= c_hr:
                k = (E.y - F[NX].y) / (hood_rear(1) - F[NX].y)
                t = lerp(ts[i], _BON[i], sm(k * 1.05))
                y = lerp(F[i].y, hood_rear(t), k)
                if i == NX:
                    row.append(E.copy())
                    continue
                zc = HOOD(lerp(F[0].y, hood_rear(0), k))
                z = crown(zc, E.z, t, 2.5)
                h = .017 * sm(k * 1.7) * (1 - .55 * sm((k - .5) / .5))              # the raised flanks: a crease from each lamp's inner end to the screen
                z += h * (sm((i - CREASE + 2.2) / 2.2) if i <= CREASE else (1 - sm((i - CREASE) / 4.0)))
                row.append(Vector((E.x * t, y, z)))
            elif c <= c_wt:
                k = (c - c_wb) / (c_wt - c_wb)
                t = lerp(_BON[i], _CAB[i], sm(k))
                (y0, z0), y1 = foot(t), head(t)
                z1 = crown(ROOF(-.705), wt[1], t, 2.6)
                b = 4 * k * (1 - k)
                x = (lerp(wbE.x, wt[0], k) + .006 * b) * t
                row.append(E.copy() if c == c_wb and i == NX else Vector((x, lerp(y0, y1, k) - .012 * b, lerp(z0, z1, k) + .012 * b)))
            else:
                ye = top_edge_y(c)
                k = (ye - TOPY["WT"]) / (TOPY["CB"] - TOPY["WT"])
                t = _CAB[i]
                y = lerp(head(t), TOPY["CB"] - .010 * t ** 2, k)
                xe, ze = ROOFE(ye)
                p = lerp(2.6, 13.0, sm((ye + .72) / .55))
                z = ze + (ROOF(y) - .010 * t * t - ze) * (1 - t ** p)
                row.append(Vector((xe * t, y, z + rib(xe * t, y))))
        T.append(row)
    print("FAIR bonnet and wings moved up to %.1f mm" % (_faired(G, T) * 1000))
    return T


def _faired(G, T):
    """The bonnet without ripples: only heights move; its borders stay."""
    rows = T[:CI["HR"] - NX + 1]
    keep = rows[0] + rows[1][:] * 0 + rows[-1] + [r[NX] for r in rows]
    a = [r[:CREASE + 1] for r in rows], [r[CREASE:] for r in rows]
    far = 0
    for net in a:
        far = max(far, fair(net + [[r[i] for r in net] for i in range(len(net[0]))], keep + ([r[-1] for r in net] if net is a[0] else [r[0] for r in net]), .02, (2,)))
    return far


def side(G, T):
    """W[k][c - c_wb]: from the belt (k 0) to the roof's edge over the columns between the screen's foot and the cab's end."""
    c0, c1, last = CI["WB"], CI["CB"], NR - 1
    W = [[None] * (c1 - c0 + 1) for _ in range(SK)]
    for c in range(c0, c1 + 1):
        A, B = G[last][c], T[c - NX][NX]
        h = (B - A).length
        lo, hi = min(.018, .12 * h), h - min(.040, .30 * h)
        ts = [0.0] + [lerp(lo, hi, j / (SK - 3)) / h if h > 1e-6 else 0.0 for j in range(SK - 2)] + [1.0]
        for k, t in enumerate(ts):
            b = 4 * t * (1 - t) * min(.012, .05 * h)
            p = A.lerp(B, t) + Vector((b, 0, b * .3))
            if c >= CI["GD"]:                                    # the cab's end stands upright and bends into the roof
                w = (c - CI["GD"]) / (c1 - CI["GD"])
                p.y += .013 * w * 4 * t * (1 - t) * (1 + .5 * (t - .5))
            W[k][c - c0] = p
    return W


def back(T, W):
    """The cab's rear wall: N[k][i], k from the belt up, i from the middle out; its outer column is the side patch's last."""
    top_ = T[-1]
    N = []
    for k in range(SK):
        e, row = W[k][-1], []
        f = (e.z - W[0][-1].z) / (W[-1][-1].z - W[0][-1].z)
        for i in range(NX + 1):
            t = _CAB[i]
            if k == SK - 1:
                row.append(top_[i].copy())
                continue
            z = lerp(e.z, lerp(W[0][-1].z, top_[i].z, f), 1 if k else 0)
            q = 1 - t ** 9
            row.append(e.copy() if i == NX else Vector((e.x * t, e.y + .010 * q + .004 * (1 - t * t), z)))
        N.append(row)
    return N


_len = {}


def col_s(c, z):
    """Arc length of dense column c along the lamps' foot."""
    if not _len:
        k, a = key_row("lb"), 0.0
        _len[0] = 0.0
        for i in range(1, NC):
            a += math.hypot(k[i].x - k[i - 1].x, k[i].y - k[i - 1].y)
            _len[i] = a
    return _len[int(c)]


def outline(s):
    x, y = LOOPS["lb"].at(s)
    return x, y, 0, 0
