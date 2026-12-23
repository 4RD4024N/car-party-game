"""
The outer skin of the cab-over minibus of the eighties (mitsubishi-l300) as one structured grid of quads. Measured out of three
photographs by solving their cameras (62 points seen in two or three of them, about two pixels off), set to the maker's figures:
overall 4435 x 1690 x 1995 mm, wheelbase 2350. Blender axes: Z up, nose -Y, the car's left +X.

A van is a tube with a lid, so there are two patches only and they share their border points:
  ring    round the car from the nose's middle to the tail's, from the sill all the way up to the rain gutter; the windscreen, the
          side windows and the rear window all lie in it
  roof    the raised roof inside the gutter: rows follow the ring's side columns, columns run from the middle out
Every key row is a plan outline of its own (front, corners, flank, tail); the columns are placed on it by x or by y.
"""
import math
from mathutils import Vector
from cargrid import Mono, Spline, fair, lerp, sm

AXF, AXR = -1.175, 1.175
WR = 0.320                      # tyre radius
ZC = 0.320
AW, AH = 0.372, 0.383           # wheel arch: half width, height over ZC; squarish (superellipse)
AP = 2.7

# ---- columns: name, segments to the next. The nose's by x, the corners and the flank by y ----------------------------------
COLS = [("F0", 5), ("GE", 1), ("HI", 4), ("HO", 4), ("FE", 2), ("LE", 2),                        # middle, grille's end, head lamp's two sides, lamp frame's end, bumper's end
        ("DF", 1), ("GA", 2), ("A0", 5), ("AX", 4), ("GB", 1), ("A1", 1),                                   # front door, its glass, front arch; A1 is the door's rear edge too
        ("BP", 2), ("S0", 1), ("SA", 4), ("SM", 4), ("SB", 1), ("S1", 1), ("QA", 1),             # pillar, sliding door, its window
        ("B0", 5), ("BX", 5), ("B1", 3), ("QB", 2), ("RB", 1), ("TC", 5),                        # rear arch, rear side window's end, bumper's end, tail lamp's front edge
        ("RC", 2), ("RG", 6), ("R2", 8), ("R0", 0)]                                               # tailgate's edge, rear window's corner, plate's recess, middle
NAMES = [c[0] for c in COLS]
CI, _i = {}, 0
for n_, k_ in COLS:
    CI[n_] = _i
    _i += k_
NC = _i + 1
NX = CI["LE"]                                                    # the roof's front corner; its rear one is RC
assert NX == NC - 1 - CI["RC"], (NX, NC - 1 - CI["RC"])

# ---- key rows ---------------------------------------------------------------------------------------------------------------
#   lo li: the sill, the doors' foot; rb rc: the rear bumper's edge and the ledge behind it; tr0 tr1: the pressed line along the flank, in front the
#   bumper's upper edge and its ledge; lb lt: the lamps; wa: the waist crease; be be1: the belt, the windows' foot; wt: their top; dt: the doors' top; gu: the gutter
ROWK = ["lo", "li", "rb", "rc", "tr0", "tr1", "lb", "lt", "wa", "be", "be1", "wt", "dt", "gu"]
SUB = [1, 3, 1, 2, 1, 1, 3, 1, 4, 1, 6, 1, 1]
RI, _i = {}, 0
for n_, k_ in zip(ROWK, SUB + [0]):
    RI[n_] = _i
    _i += k_
NR = _i + 1
#        yF: the nose's middle, bF: how far its corners lie back, rF: the corner's radius; W: half width at the front corner, amidships, at the tail;
#        yT bT rT: the tail the same way
PLAN = {
    "lo":  dict(yF=-2.112, bF=.060, rF=.100, W=(.815, .772, .762), yT=2.262, bT=.030, rT=.070),
    "li":  dict(yF=-2.150, bF=.062, rF=.110, W=(.836, .796, .778), yT=2.280, bT=.032, rT=.075),
    "rb":  dict(yF=-2.157, bF=.064, rF=.112, W=(.843, .828, .812), yT=2.280, bT=.032, rT=.075),
    "rc":  dict(yF=-2.157, bF=.064, rF=.112, W=(.843, .829, .800), yT=2.246, bT=.030, rT=.062),
    "tr0": dict(yF=-2.148, bF=.064, rF=.110, W=(.843, .843, .813), yT=2.257, bT=.030, rT=.062),
    "tr1": dict(yF=-2.092, bF=.052, rF=.095, W=(.836, .8365, .806), yT=2.250, bT=.030, rT=.062),
    "lb":  dict(yF=-2.090, bF=.052, rF=.095, W=(.8365, .8365, .8055), yT=2.249, bT=.030, rT=.062),
    "lt":  dict(yF=-2.072, bF=.055, rF=.095, W=(.834, .834, .803), yT=2.241, bT=.030, rT=.062),
    "wa":  dict(yF=-2.060, bF=.056, rF=.095, W=(.832, .832, .801), yT=2.239, bT=.030, rT=.062),
    "be":  dict(yF=-1.932, bF=.060, rF=.055, W=(.797, .797, .765), yT=2.213, bT=.030, rT=.060),
    "be1": dict(yF=-1.919, bF=.060, rF=.055, W=(.791, .791, .759), yT=2.206, bT=.030, rT=.060),
    "wt":  dict(yF=-1.602, bF=.050, rF=.050, W=(.664, .664, .632), yT=2.076, bT=.034, rT=.058),
    "dt":  dict(yF=-1.588, bF=.050, rF=.050, W=(.650, .650, .618), yT=2.060, bT=.034, rT=.058),
    "gu":  dict(yF=-1.566, bF=.050, rF=.050, W=(.641, .641, .609), yT=2.046, bT=.034, rT=.058),
}
# heights: nose's middle, nose's corner, door, amidships, tail's corner, tail's middle
ZAT = ("F0", "HO", "DF", "A0", "A1", "S0", "S1", "B1", "TC", "RC", "R0")
ZROW = {
    "lo":  (.372, .372, .372, .355, .330, .330, .330, .335, .368, .368, .368),
    "li":  (.402, .402, .398, .390, .366, .364, .364, .368, .395, .395, .395),
    "rb":  (.530, .530, .550, .560, .560, .550, .550, .560, .540, .540, .540),
    "rc":  (.560, .560, .570, .580, .580, .570, .570, .578, .554, .554, .554),
    "tr0": (.652, .652, .694, .694, .694, .694, .694, .694, .694, .696, .698),
    "tr1": (.666, .666, .708, .708, .708, .708, .708, .708, .708, .710, .712),
    "lb":  (.744, .744, .748, .748, .748, .748, .748, .745, .724, .724, .730),
    "lt":  (.928, .928, .920, .915, .912, .912, .912, .920, .932, .932, .932),
    "wa":  (.952, .952, .950, .950, .950, .950, .950, .950, .951, .951, .952),
    "be":  (1.216, 1.206, 1.205, 1.205, 1.205, 1.205, 1.205, 1.205, 1.206, 1.206, 1.212),
    "be1": (1.236, 1.226, 1.226, 1.226, 1.226, 1.226, 1.226, 1.226, 1.228, 1.228, 1.234),
    "wt":  (1.738, 1.716, 1.665, 1.660, 1.660, 1.660, 1.660, 1.660, 1.678, 1.684, 1.692),
    "dt":  (1.752, 1.730, 1.692, 1.690, 1.690, 1.690, 1.690, 1.690, 1.698, 1.704, 1.712),
    "gu":  (1.772, 1.752, 1.720, 1.717, 1.717, 1.717, 1.717, 1.717, 1.720, 1.726, 1.736),
}
KLOW = {"lo", "li", "rb", "rc", "tr0", "tr1", "lb", "lt", "wa"}


def arch_y(ax, z):
    """Half the arch's width at height z."""
    k = max(0.0, min(1.0, (z - ZC) / AH))
    return AW * (1 - k ** AP) ** (1 / AP)


def by_row(low, wa, be, top):
    """A flank column's y: under the waist, at it, at the belt, at the gutter."""
    m = Mono([(.70, low), (.95, wa), (1.206, be), (1.717, top)])
    return lambda r, z: m(z)


# where the key columns stand on a row: ("x", value) on the nose and the tail, ("y", value) on the flanks, ("k", share) of a corner
def place(n, r, z):
    up = sm((z - .952) / (1.206 - .952))                         # 0 under the waist, 1 from the belt on
    t = max(0.0, (z - 1.206) / (1.717 - 1.206))
    if n == "F0":
        return "x", 0.0
    if n == "GE":
        return "x", lerp(.500, .400, t)
    if n == "HI":
        return "x", lerp(.548, lerp(.540, .445, t), up)
    if n == "HO":
        return "x", lerp(.752, lerp(.676, .545, t), min(1.0, max(0.0, (z - .932) / .274)))
    if n == "FE":
        return "k", lerp(.86, .10, up)
    if n == "LE":
        return "k", lerp(1.06, .84, up)
    if n == "RC":
        return "tk", .02
    if n == "RG":
        return "tx", lerp(.655, .545, t)
    if n == "R2":
        return "tx", .292
    if n == "R0":
        return "tx", 0.0
    if n == "AX" or n == "BX":
        ax = AXF if n == "AX" else AXR
        return "y", ax + (.015 * t if n == "BX" else -.02 * t)
    if n in ("A0", "A1", "B0", "B1"):
        ax = AXF if n[0] == "A" else AXR
        w = arch_y(ax, min(z, ZROW["rc"][ZAT.index("A1")]))
        y = ax + (w if n[1] == "1" else -w)
        k = sm((z - .58) / .13)
        goal = {"A0": Mono([(.70, -1.500), (1.206, -1.480), (1.717, -1.270)]), "A1": Mono([(.70, -.800), (.95, -.782), (1.206, -.752), (1.717, -.690)]),
                "B0": Mono([(.70, .845), (1.206, .850), (1.717, .860)]), "B1": Mono([(.70, 1.500), (1.206, 1.510), (1.717, 1.460)])}[n](z)
        return "y", lerp(y, goal, k)
    f = {"DF": by_row(-1.888, -1.874, -1.822, -1.455), "GA": by_row(-1.800, -1.795, -1.765, -1.395),
         "GB": by_row(-.870, -.850, -.800, -.735), "BP": by_row(-.690, -.690, -.690, -.640), "S0": by_row(-.572, -.566, -.560, -.545), "SA": by_row(-.512, -.508, -.500, -.505), "SM": by_row(.000, .000, .040, -.030),
         "SB": by_row(.510, .510, .510, .500), "S1": by_row(.572, .566, .566, .560), "QA": by_row(.625, .625, .625, .620),
         "QB": by_row(1.950, 1.950, 1.946, 1.830), "RB": by_row(2.110, 2.095, 2.060, 1.920), "TC": by_row(2.158, 2.150, 2.125, 1.975)}[n]
    return "y", f(r, z)


class Loop:
    """One row's plan: from the nose's middle round to the tail's as a fine run of points."""

    def __init__(self, yF, bF, rF, W, yT, bT, rT):
        self.y0, self.y1 = yF + bF, yT - bT                       # where the corners would meet the flanks
        w = Mono([(-2.2, W[0] - .004), (-1.70, W[0]), (-1.0, W[0] * .3 + W[1] * .7), (.6, W[1]), (1.5, lerp(W[1], W[2], .38)), (2.3, W[2])])
        P = []
        xa = w(self.y0) - rF
        for i in range(60):                                      # the nose: a flat bow
            x = xa * i / 60
            P.append((x, yF + bF * .62 * (x / xa) ** 2.6))
        ya = yF + bF * .62
        ye = ya + rF * 1.15
        xe = w(ye)
        sl = (bF * .62 * 2.6) / xa                                # its slope where the corner takes over
        cx = xa + (xe - xa) * .93
        cy = ya + sl * (cx - xa)
        for i in range(40):                                      # the corner: a conic, a little squarer than a circle
            t = i / 40
            a, b, c = (1 - t) ** 2, 2 * t * (1 - t) * .95, t * t
            P.append(((a * xa + b * xe + c * xe) / (a + b + c), (a * ya + b * (ya + sl * (xe - xa)) + c * ye) / (a + b + c)))
        self.k0 = 60
        self.k1 = len(P)
        yb = yT - bT * .62 - rT * 1.15
        for i in range(301):
            y = ye + (yb - ye) * i / 301
            P.append((w(y), y))
        self.t0 = len(P)
        xb, xt = w(yb), w(yb) - rT * 1.15
        yt = yT - bT * .62
        st = (bT * .62 * 2.6) / xt
        for i in range(40):
            t = i / 40
            a, b, c = (1 - t) ** 2, 2 * t * (1 - t) * .95, t * t
            P.append(((a * xb + b * xb + c * xt) / (a + b + c), (a * yb + b * (yt - st * (xb - xt)) + c * yt) / (a + b + c)))
        self.t1 = len(P)
        for i in range(61):
            x = xt * (1 - i / 60)
            P.append((x, yT - bT * .62 * (x / xt) ** 2.6))
        self.P = P
        s = [0.0]
        for a, b in zip(P, P[1:]):
            s.append(s[-1] + math.dist(a, b))
        self.s = s

    def at(self, s):
        import bisect
        i = min(max(bisect.bisect_right(self.s, s) - 1, 0), len(self.P) - 2)
        f = (s - self.s[i]) / (self.s[i + 1] - self.s[i])
        a, b = self.P[i], self.P[i + 1]
        return a[0] + (b[0] - a[0]) * f, a[1] + (b[1] - a[1]) * f

    def find(self, kind, v):
        P, s = self.P, self.s
        if kind == "k":
            return s[self.k0] + (s[self.k1] - s[self.k0]) * v
        if kind == "tk":                                         # share of the tail's corner, from its inner end out
            return s[self.t1] - (s[self.t1] - s[self.t0]) * v
        n = len(P)
        if kind == "x":
            rng, ax = range(0, self.k1), 0
        elif kind == "y":
            rng, ax = range(self.k0 + 5, self.t1 - 3), 1
        else:
            rng, ax = range(self.t0 + 3, n - 1), 0
        for i in rng:
            a, b = P[i][ax], P[i + 1][ax]
            if min(a, b) - 1e-9 <= v <= max(a, b) + 1e-9 and a != b:
                return s[i] + (s[i + 1] - s[i]) * (v - a) / (b - a)
        raise ValueError((kind, v, P[rng[0]], P[rng[-1]]))


LOOPS = {r: Loop(**PLAN[r]) for r in ROWK}


def key_row(r):
    """The dense columns' points on a key row."""
    L = LOOPS[r]
    zk = dict(zip(ZAT, ZROW[r]))
    zc = [CI[n] for n in ZAT]
    # heights along the row by place, not by column number: first with a mean height, then again
    s = {}
    for n in NAMES:
        z = zk.get(n)
        if z is None:
            i = CI[n]
            a = max(k for k in zc if k <= i)
            b = min(k for k in zc if k >= i)
            z = lerp(ZROW[r][zc.index(a)], ZROW[r][zc.index(b)], (i - a) / max(1, b - a))
        s[n] = L.find(*place(n, r, z))
    sv = [s[n] for n in NAMES]
    assert all(b > a for a, b in zip(sv, sv[1:])), (r, [(n, round(v, 3)) for n, v in zip(NAMES, sv)])
    zm = Mono([(s[n], z) for n, z in zip(ZAT, ZROW[r])])
    # across the nose and the tail a height is a flat arch, level on the middle line
    xh, xr = L.at(s["HO"])[0], L.at(s["RC"])[0]
    zz = lambda v: (zk["F0"] + (zk["HO"] - zk["F0"]) * (L.at(v)[0] / xh) ** 2 if v < s["HO"] else zk["R0"] + (zk["RC"] - zk["R0"]) * (L.at(v)[0] / xr) ** 2 if v > s["RC"] else zm(v))
    out = []
    for (n, k), a, b in zip(COLS, sv, sv[1:]):
        out += [lerp(a, b, i / k) for i in range(k)]
    out.append(sv[-1])
    return [Vector((*L.at(v), zz(v))) for v in out]


# how sharp a row's corner is, 0 a smooth curve through it .. 1 a kink
def hard(r, c):
    nose, tail = c <= CI["LE"], c >= CI["RB"]
    return {"li": 1.0, "rb": 1.0 if tail else 0.0, "rc": 1.0 if tail else 0.0, "tr0": 1.0, "tr1": 1.0, "lb": .3, "lt": .3 if not nose else .8, "wa": .85 if not nose else .4,
            "be": 1.0, "be1": 1.0, "wt": 1.0, "dt": 1.0}.get(r, 1.0)


BOW = .0075                                                      # the windows' and the screen's outward bow between belt and head


def ring():
    """RING[r][c] (None inside the arches)."""
    K = {r: key_row(r) for r in ROWK}
    # the pressed line steps up over the front arch
    for r in ("tr0", "tr1", "lb"):
        for c in range(NC):
            p = K[r][c]
            if -1.75 < p.y < -.70 and c > CI["LE"]:
                h = sm((p.y + 1.545) / .085) * (1 - sm((p.y + .905) / .070))
                p.z += (.052 if r != "lb" else .028) * h
    G = [[None] * NC for _ in range(NR)]
    for c in range(NC):
        P = [K[r][c] for r in ROWK]
        t = [0.0]
        for a, b in zip(P, P[1:]):
            t.append(t[-1] + (b - a).length)
        sp = Spline(t, [tuple(p) for p in P])
        for j, r in enumerate(ROWK):
            G[RI[r]][c] = P[j].copy()
            if j == len(ROWK) - 1:
                break
            for q in range(1, SUB[j]):
                f = q / SUB[j]
                h = max(hard(r, c) * (1 - f), hard(ROWK[j + 1], c) * f)
                p = P[j].lerp(P[j + 1], f)
                if r == "li" and SUB[j] > 1:                     # the sill's roll and the bumper's face: round out from the foot
                    n = Vector((P[j].x - (P[j - 1].x if j else P[j].x), 0, 0))
                    d = P[j + 1] - P[j]
                    p = Vector((P[j].x + d.x * (1 - (1 - f) ** 2.0), P[j].y + d.y * (1 - (1 - f) ** 2.0), p.z))
                elif r in ("wa", "be1"):
                    o = Vector((P[j + 1].x - 0, 0, 0))
                    a, b = P[j], P[j + 1]
                    cl, cr = K[r][max(0, c - 1)], K[r][min(NC - 1, c + 1)]
                    al = (cr - cl).normalized() if c else Vector((1, 0, 0))
                    al = Vector((1, 0, 0)) if c == 0 else Vector((-1, 0, 0)) if c == NC - 1 else al
                    n = al.cross(b - a).normalized()
                    k = (BOW if r == "be1" else .0045) * 4 * f * (1 - f)
                    if r == "be1" and c <= CI["FE"]:
                        k *= 1.9                                 # the screen is rounder
                    p = p + n * k
                G[RI[r] + q][c] = p
    # the arches: columns A0 .. A1, B0 .. B1: the row "rc" follows the arch's edge, the rows over it share what is left up to the pressed line
    r0, r1 = RI["rc"], RI["tr0"]
    for ax, c0, cm, c1, _r in ARCH:
        a, b = G[r0][c0], G[r0][c1]
        t0 = math.acos(max(-1, min(1, (abs(a.y - ax) / AW) ** (AP / 2))))
        n = c1 - c0
        for c in range(c0 + 1, c1):
            f = (c - c0) / n
            th = lerp(t0, math.pi - t0, f)
            cs, sn = math.cos(th), math.sin(th)
            y = ax - math.copysign(abs(cs) ** (2 / AP), cs) * AW
            z = ZC + AH * abs(sn) ** (2 / AP)
            x = lerp(a.x, b.x, f) + (G[r1][c].x - .004 - lerp(a.x, b.x, f)) * sm((z - a.z) / (.700 - a.z))
            E = Vector((x, y, z))
            top_ = G[r1][c]
            for r in range(r0, r1):
                G[r][c] = E.lerp(top_, (r - r0) / (r1 - r0))
            for r in range(r0):
                G[r][c] = None
    return G


ARCH = ((AXF, CI["A0"], CI["AX"], CI["A1"], "rc"), (AXR, CI["B0"], CI["BX"], CI["B1"], "rc"))


# ---- the raised roof ----------------------------------------------------------------------------------------------------------
# on the middle line, from the solved cameras: y, z
_ROOF = Spline(*zip(*[(-1.566, 1.772), (-1.45, 1.820), (-1.28, 1.876), (-1.08, 1.925), (-.85, 1.962), (-.55, 1.984), (-.20, 1.9925), (.40, 1.995), (1.00, 1.994), (1.50, 1.988), (1.72, 1.978)]))
_END = Spline(*zip(*[(1.72, 1.978), (1.795, 1.955), (1.86, 1.915), (1.95, 1.834), (2.046, 1.736)]))
JS = list(range(NX, CI["RC"] + 1))
_TI = [0, .10, .20, .31, .42, .53, .62, .69, .745, .780, .805, .830, .858, .890, .925, .960, .985, 1.0]


def spacing(n):
    """Shares of the half width at which the roof's columns run amidships: close where it turns."""
    m = Mono([(i / (len(_TI) - 1), v) for i, v in enumerate(_TI)])
    return [m(i / n) for i in range(n + 1)]


_SIDE = Mono([(0, 0), (.015, .095), (.060, .350), (.120, .640), (.170, .815), (.205, .880), (.260, .925), (.350, .957), (.55, .985), (1.0, 1.0)])      # from the gutter in: the raised roof's cheek
_DOME = Mono([(0, 0), (.03, .150), (.08, .350), (.15, .550), (.25, .730), (.45, .890), (.70, .970), (1.0, 1.0)])                                     # over the screen: a dome


def zmid(y):
    return _ROOF(y) if y <= 1.72 else _END(y)


def roof(G):
    """ROOF[j][i]: j over JS, i from the middle out."""
    last = NR - 1
    n = NX
    ti = spacing(n)
    F = [G[last][i] for i in range(n + 1)]
    R = [G[last][NC - 1 - i] for i in range(n + 1)]
    T = []
    for c in JS:
        E = G[last][c]
        if c == JS[0]:
            T.append([p.copy() for p in F])
            continue
        if c == JS[-1]:
            T.append([p.copy() for p in R])
            continue
        kf = 1 - sm((E.y - F[n].y) / .55)
        kr = 1 - sm((R[n].y - E.y) / .30)
        row = []
        for i in range(n + 1):
            t = lerp(lerp(ti[i], F[i].x / F[n].x, kf), R[i].x / R[n].x, kr)
            y = E.y + (F[i].y - F[n].y) * kf + (R[i].y - R[n].y) * kr
            if i == n:
                row.append(E.copy())
                continue
            # the ends: rows bend with the edge; heights from the middle line and the section
            yc = y + (0.0)
            zc = zmid(max(F[0].y, min(R[0].y, E.y + (F[0].y - F[n].y) * kf + (R[0].y - R[n].y) * kr)))
            u = 1 - t
            k = sm((E.y + 1.42) / .75)
            s = lerp(_DOME(u), _SIDE(u), k)
            row.append(Vector((E.x * t, yc, E.z + (zc - E.z) * s)))
        T.append(row)
    lines = T + [[T[j][i] for j in range(len(T))] for i in range(n + 1)]
    stay = [r[n] for r in T] + T[0] + T[-1]
    print("FAIR roof moved up to %.1f mm" % (fair(lines, stay, .006, (2,)) * 1000))
    return T


def outline(s):
    x, y = LOOPS["lb"].at(s)
    return x, y, 0, 0


_len = {}


def col_s(c, z):
    """Arc length of dense column c along the row of lamps."""
    if not _len:
        k = key_row("lb")
        a = 0.0
        _len[0] = 0.0
        for i in range(1, NC):
            a += math.hypot(k[i].x - k[i - 1].x, k[i].y - k[i - 1].y)
            _len[i] = a
    return _len[int(c)]


SMAX = col_s(NC - 1, 0)
