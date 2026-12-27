"""
The outer skin of a full-size American pickup of 1970, single cab, flat-sided short bed (pickup-c10), as one structured grid of quads. Outlines
read off a dimensioned CAD drawing (long bed, 127 in; front, side, rear) with the wheelbase and the bed of the short one (115 in): 4790 x 1970 x
1740 mm, wheelbase 2921, tyres .348. Blender axes: Z up, nose -Y, the car's left +X.

Four patches that share their border points:
  ring    from the nose's middle round the side to the tail's, from the sill up to the bonnet's seam, the door's belt and the bed's rail
  top     bonnet, cowl, windscreen, roof
  side    the side windows, between belt and roof edge
  back    the cab's rear wall with its window, from the belt up to the roof's end
Every key row is a plan outline of its own; the columns are placed on it by x (nose, tail) or by y (flanks).
"""
import bisect, math
from mathutils import Vector
from cargrid import Mono, Spline, lerp, sm

AXF, AXR = -1.4605, 1.4605
WR = ZC = .348
AY = {"F": -1.4305, "R": 1.4605}                                 # the arches' middles
AW = {"F": .475, "R": .462}                                      # half widths; heights over the axle
AH = {"F": .486, "R": .455}
BROW = .053                                                      # the raised edge round an arch
YCB, GAP = .378, .022                                            # the cab's rear edge at the belt; the gap before the bed

# ---- columns: name, segments to the next -------------------------------------------------------------------------------------
COLS = [("F0", 10), ("FX", 2), ("FG", 3), ("E0", 2), ("A0", 6), ("AX", 6), ("A1", 2), ("E1", 1), ("HR", 1), ("WB", 1), ("DF", 1), ("GS", 3), ("WT", 5), ("GB", 1), ("DR", 1), ("CB", 1),
        ("BF", 5), ("E2", 2), ("B0", 6), ("BX", 6), ("B1", 2), ("E3", 4), ("TL", 2), ("TC", 3), ("RC", 6), ("R0", 0)]
NAMES = [c[0] for c in COLS]
CI, _i = {}, 0
for n_, k_ in COLS:
    CI[n_] = _i
    _i += k_
NC = _i + 1
NX = CI["FX"]                                                    # the bonnet's front corner
JS = list(range(NX, CI["CB"] + 1))
# ---- key rows: sill, its fold, the door's foot, the low crease (the grille frame's foot), the arches' shoulders, the lamps' head, the upper
#      crease (the frame's head), the last ---------------------------------------------------------------------------------------------------
ROWK = ["lo", "li", "db", "gb", "ar", "lb", "sh", "be"]
SUB = [1, 1, 2, 3, 3, 3, 2]
RI, _i = {}, 0
for n_, k_ in zip(ROWK, SUB + [0]):
    RI[n_] = _i
    _i += k_
NR = _i + 1
SK = 7


def _nose(y0, w, r=.10, v=.078):
    """A row's plan at the nose: a flat V, drawn back v at x .80, a round corner into the flank at width w."""
    f = lambda x: y0 + v * (x / .80) ** 1.35
    x1 = w - r
    P = [(x, f(x)) for x in (0, .2, .4, .6, x1 - .04, x1)]
    y1 = P[-1][1]
    return P + [(x1 + r * .52, y1 + r * .20), (x1 + r * .86, y1 + r * .60), (x1 + r * .985, y1 + r * 1.15), (w, y1 + r * 1.75)]


NOSE = {
    "lo": _nose(-2.085, .900), "li": _nose(-2.105, .918), "db": _nose(-2.130, .930), "gb": _nose(-2.162, .962, .052), "ar": _nose(-2.195, .970, .052), "lb": _nose(-2.232, .964, .052),
    "sh": _nose(-2.250, .940, .050),
    "be": [(0, -2.250), (.2, -2.2375), (.4, -2.219), (.6, -2.197), (.72, -2.180), (.775, -2.165), (.806, -2.135), (.822, -2.085), (.829, -2.02)],
}
#      half widths along the flank: over the front wheel, the wing's end, door, cab's end, bed's front, over the rear wheel, behind it, before the tail
YF = (-1.80, -1.46, -1.02, -.77, 0, .378, .42, 1.00, 1.46, 1.95, 2.25, 2.42)
WID = {
    "lo": (.900, .905, .910, .912, .912, .912, .912, .912, .912, .908, .900, .892),
    "li": (.920, .926, .930, .932, .932, .932, .932, .932, .932, .928, .920, .912),
    "db": (.932, .940, .945, .947, .948, .947, .947, .948, .948, .944, .936, .928),
    "gb": (.962, .966, .969, .970, .970, .970, .970, .970, .970, .966, .958, .950),
    "ar": (.974, .980, .984, .985, .985, .985, .985, .985, .985, .980, .971, .963),
    "lb": (.964, .966, .967, .968, .968, .968, .968, .968, .968, .964, .957, .950),
    "sh": (.904, .892, .882, .880, .880, .880, .880, .880, .880, .880, .880, .880),
    "be": (.832, .834, .836, .876, .885, .885, .885, .885, .885, .885, .885, .885),
}
#      the tail: where the flat face stands at the middle and at its end, the corner's radius
TAIL = {"lo": (2.355, 2.350, .040), "li": (2.372, 2.367, .040), "db": (2.395, 2.390, .040), "gb": (2.422, 2.417, .036), "ar": (2.434, 2.429, .034), "lb": (2.440, 2.435, .034),
        "sh": (2.424, 2.419, .030), "be": (2.404, 2.399, .030)}
ZAT = ("F0", "FX", "FG", "A0", "A1", "HR", "WB", "DF", "DR", "CB", "BF", "B0", "B1", "TL", "RC", "R0")
ZROW = {
    "lo": (.440, .440, .440, .430, .340, .340, .340, .340, .340, .340, .340, .340, .385, .430, .445, .445),
    "li": (.460, .460, .460, .450, .358, .358, .358, .358, .358, .358, .358, .358, .403, .448, .465, .465),
    "db": (.520, .520, .520, .510, .425, .417, .417, .417, .417, .417, .417, .425, .465, .505, .520, .520),
    "gb": (.592, .592, .596, .610, .614, .614, .614, .614, .614, .614, .614, .614, .612, .606, .600, .600),
    "ar": (.715, .715, .718, .720, .722, .725, .725, .725, .725, .725, .725, .715, .715, .720, .720, .720),
    "lb": (.880, .880, .885, .915, .930, .935, .935, .935, .935, .935, .935, .935, .932, .930, .930, .930),
    "sh": (.978, .978, .972, 1.048, 1.076, 1.078, 1.078, 1.078, 1.078, 1.078, 1.078, 1.075, 1.066, 1.052, 1.046, 1.046),
    "be": (.992, .994, 1.012, 1.072, 1.104, 1.112, 1.160, 1.182, 1.184, 1.184, 1.141, 1.141, 1.141, 1.141, 1.141, 1.141),
}


def arch_y(k, z, out=0.0):
    """Half the opening's width at height z ('out' farther out: its raised edge)."""
    t = max(0.0, min(1.0, (z - ZC) / (AH[k] + out)))
    return (AW[k] + out) * math.sqrt(1 - t * t)


ZSH = .730                                                       # up to here an arch's corner columns run along its edge
_low = lambda *q: Mono(list(q))
_Y = {
    "HR": _low((.34, -.835), (.50, -.880), (.614, -.915), (.75, -.948), (.95, -.972), (1.112, -1.0165)),
    "WB": _low((.34, -.802), (.614, -.830), (.80, -.862), (1.16, -.872)),
    "DF": _low((.34, -.7655), (1.18, -.7655)),
    "GS": _low((.34, -.690), (1.18, -.690)),
    "WT": _low((.34, -.440), (1.18, -.440)),
    "GB": _low((.34, .180), (1.18, .180)),
    "DR": _low((.34, .2395), (1.18, .2395)),
    "CB": _low((.34, YCB), (1.18, YCB)),
    "TL": _low((.43, 2.245), (.60, 2.300), (1.14, 2.300)),
}
UP = {"A0": [(.730, 0), (.93, -.105), (1.05, -.135), (1.10, -.140)], "A1": [(.730, 0), (.93, .004), (1.078, -.010), (1.11, -.020)],
      "B0": [(.730, 0), (.93, -.070), (1.141, -.090)], "B1": [(.730, 0), (.93, .070), (1.141, .090)]}
LEG = {"A0": [(.34, .035), (.45, .012), (.60, 0)], "A1": [(.34, .055), (.425, .026), (.52, .014), (.60, 0)], "B0": [(.34, 0), (.60, 0)], "B1": [(.34, 0), (.60, 0)]}


def place(n, r, z):
    """Where a key column stands on a row: ("x", x) on the nose, ("y", y) on the flanks, ("k", share) of the tail's corner, ("tx", x) on the tail."""
    if n == "F0":
        return "x", 0.0
    if n == "FX":
        return "x", .782 if r == "be" else .772 if r == "sh" else .800
    if n == "FG":
        return ("y", -2.088) if r == "be" else ("x", Mono([(.44, .868), (.52, .898), (.592, .924), (.88, .930), (.978, .906)])(z))
    if n in ("A0", "A1", "B0", "B1", "E0", "E1", "E2", "E3"):
        e = n[0] == "E"
        a = {"E0": "A0", "E1": "A1", "E2": "B0", "E3": "B1"}.get(n, n)
        k, s = ("F" if a[0] == "A" else "R"), (1 if a[1] == "1" else -1)
        y = AY[k] + s * arch_y(k, min(z, ZSH), BROW if e else 0) + Mono(UP[a])(max(.730, z)) + Mono(LEG[a])(min(z, .60))
        return "y", y + (s * .012 * sm((z - .7) / .3) if e and a != "A1" else 0)
    if n == "AX":
        return "y", AY["F"] - .035 * sm((z - .80) / .3)
    if n == "BX":
        return "y", AY["R"]
    if n == "BF":
        return "y", YCB + GAP
    if n == "TC":
        return "k", .45
    if n == "RC":
        return "tx", .846
    if n == "R0":
        return "tx", 0.0
    return "y", _Y[n](z)


class Loop:
    """One row's plan as a fine run of points: a spline round the nose, the flank, a round corner, the flat tail."""

    def __init__(self, r):
        w = Mono(list(zip(YF, WID[r])))
        N = NOSE[r]
        y1 = N[-1][1]
        pts = N + [(w(y), y) for y in (-1.80, -1.65, -1.50)]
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
            if y < -1.30:
                x = lerp(P[160][0], x, sm((y + 1.50) / .20))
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



LIP = .024                                                       # the raised edge stands out this far
_RAD = (0, .13, .23, .35, .54, .76, 1.0)                        # the rows over an arch: two close together where that edge ends
assert len(_RAD) == RI["sh"] - RI["ar"] + 1


def out_of(k, y, z):
    """How far out from an arch's opening."""
    return math.hypot((y - AY[k]) * AH[k] / AW[k], max(0.0, z - ZC)) - AH[k]


def lip(y, z):
    o = 0.0
    for k in "FR":
        d = out_of(k, y, z)
        o = max(o, LIP * (1 - sm((d - .030) / .022)) * sm((z - .40) / .15))
    return o


def ring():
    """G[r][c] (None inside the arches)."""
    K = {r: key_row(r) for r in ROWK}
    G, wide = [[None] * NC for _ in range(NR)], []
    for c in range(NC):
        P = [K[r][c] for r in ROWK]
        run = P[1:RI_SH + 1]                                     # from the sill's fold up to the upper crease: one curve
        t = [0.0]
        for a, b in zip(run, run[1:]):
            t.append(t[-1] + (b - a).length)
        mx, my, mz = (Mono([(u, p[i]) for u, p in zip(t, run)]) for i in range(3))
        G[0][c] = P[0].copy()
        for j, r in enumerate(ROWK[1:]):
            G[RI[r]][c] = P[j + 1].copy()
            if j + 1 < len(run):
                for m in range(1, SUB[j + 1]):
                    u = lerp(t[j], t[j + 1], m / SUB[j + 1])
                    G[RI[r] + m][c] = Vector((mx(u), my(u), mz(u)))
        wide.append(Mono([(p.z, p.x) for p in run]))
        if CI["FG"] < c < CI["TL"]:
            for m in range(1, RI["sh"]):
                G[m][c].x = wide[c](G[m][c].z)
        a, b = P[-2], P[-1]
        for m in range(1, SUB[-1]):
            G[RI["sh"] + m][c] = a.lerp(b, m / SUB[-1]) + Vector((.004 if CI["FG"] <= c <= CI["TL"] else 0, 0, 0))
    for ea, eb in (("E0", "A0"), ("A1", "E1"), ("E2", "B0"), ("B1", "E3")):      # between the key rows too the opening's edge keeps to its curve
        ca, cb = CI[ea], CI[eb]
        for r in [i for i in range(RI["db"] + 1, RI["ar"]) if i != RI["gb"]]:
            for c in range(ca, cb + 1):
                p = G[r][c]
                p.y = lerp(place(ea, None, p.z)[1], place(eb, None, p.z)[1], (c - ca) / (cb - ca))
    r0, r1 = RI["ar"], RI["sh"]
    for k, c0, _cm, c1, _r in ARCH:
        a, b = G[r0][c0], G[r0][c1]
        ta, tb = (math.acos(max(-1, min(1, (p.y - AY[k]) / AW[k]))) for p in (a, b))
        cols = {c: [G[r][c].copy() if G[r][c] else None for r in range(NR)] for c in range(c0, c1 + 1)}
        for c in range(c0, c1 + 1):
            u_ = (c - c0) / (c1 - c0)
            th = lerp(ta, tb, u_)
            y, z = AY[k] + math.cos(th) * AW[k], ZC + AH[k] * math.sin(th)
            old = cols[c]
            top_ = old[r1]
            far = (Vector((0, top_.y, top_.z)) - Vector((0, y, z))).length
            rad = (0, .030 / far, BROW / far) + tuple(lerp(BROW / far, 1, (q - _RAD[2]) / (1 - _RAD[2])) for q in _RAD[3:])
            for r in range(r0, r1):
                f = rad[r - r0]
                if u_ in (0, 1) and r > r0:                      # the corner columns climb slantwise: their rows too stand where the raised edge ends
                    at_ = lambda d: next(i / 200 for i in range(201) if out_of(k, lerp(old[r0].y, top_.y, i / 200), lerp(old[r0].z, top_.z, i / 200)) >= d)
                    f1, f2 = at_(.030), at_(BROW)
                    f = (0, f1, f2)[r - r0] if r - r0 < 3 else lerp(f2, 1, (_RAD[r - r0] - _RAD[2]) / (1 - _RAD[2]))
                if 0 < u_ < 1:
                    # out along the opening's normal at first, then over to the crease
                    n = Vector((0, math.cos(th) / AW[k], math.sin(th) / AH[k])).normalized()
                    q0 = Vector((0, y, z)) + n * (f * (Vector((0, top_.y, top_.z)) - Vector((0, y, z))).length)
                    q1 = Vector((0, lerp(y, top_.y, f), lerp(z, top_.z, f)))
                    p = q0.lerp(q1, sm(f / .7))
                else:
                    p = Vector((0, lerp(old[r0].y, top_.y, f), lerp(old[r0].z, top_.z, f)))
                p.x = wide[c](p.z)                               # the wing's own at that height
                G[r][c] = p
            if 0 < u_ < 1:
                for r in range(r0):
                    G[r][c] = None
    for r in range(RI["sh"]):
        for c in range(CI["FG"], NC):
            p = G[r][c]
            if p is not None and p.y < 2.2:
                p.x += lip(p.y, p.z)
    return G


RI_SH = ROWK.index("sh")


ARCH = (("F", CI["A0"], CI["AX"], CI["A1"], "ar"), ("R", CI["B0"], CI["BX"], CI["B1"], "ar"))

# ---- bonnet, screen, roof -------------------------------------------------------------------------------------------------------
HOOD = Spline(*zip(*[(-2.26, 1.098), (-2.12, 1.110), (-1.90, 1.137), (-1.46, 1.182), (-1.20, 1.206), (-1.00, 1.222)]))
hood_rear = lambda t: -1.034 + .0175 * t ** 2.2
foot = lambda t: (-.915 + .043 * t ** 2.4, 1.246 - .086 * t ** 2.2)
head = lambda t: -.590 + .0375 * t ** 2.2
ROOF = Spline(*zip(*[(-.60, 1.672), (-.545, 1.697), (-.45, 1.718), (-.28, 1.733), (-.08, 1.738), (.08, 1.735), (.20, 1.727), (.27, 1.716), (.312, 1.697)]))
# the roof's edge, where the side windows' patch begins: y, x, z
ROOFE = Spline([-.5525, -.40, -.20, 0, .15, .25, .312], [(.752, 1.655), (.757, 1.668), (.760, 1.673), (.760, 1.674), (.758, 1.672), (.754, 1.667), (.748, 1.657)])
TOPY = {"WT": -.5525, "GB": .165, "DR": .215, "CB": .312}
CREASE = 8                                                       # the bonnet's upper edge runs along this column
_BON = [0, .045, .16, .29, .42, .55, .68, .79, .878, .94, 1.0]
_CAB = [0, .110, .215, .305, .420, .560, .700, .830, .925, .972, 1.0]
assert len(_CAB) == len(_BON) == NX + 1


def smin(a, b, k):
    h = max(k - abs(a - b), 0) / k
    return min(a, b) - h * h * k * .25


bon_top = lambda x, y: HOOD(y) - .036 * (x / .74) ** 2.2 + .007 * (1 - sm(x / .055))
bon_brow = lambda x, d: .992 + .010 * (x / .8) + d * (.92 + .25 * d)
bon_flank = lambda x, sx, sz: sz + (sx - x) * .80
FOLD = .013                                                      # half the width of the bend where two of the bonnet's faces meet


def bonnet(x, y, front, seam):
    """The bonnet's height: a slab with a slightly crowned top, a blunt slope down to the grille and one down each side to the seam."""
    x = abs(x)
    return smin(smin(bon_top(x, y), bon_flank(x, *seam(y)), .013), bon_brow(x, y - front(x)), .015)


def folds(x, y, front, seam):
    """How far behind the nose (at x), and at which share of the half width (at y), the bonnet's top meets its slopes."""
    d = next((i / 1000 for i in range(20, 240) if bon_brow(x, i / 1000) >= bon_top(x, front(x) + i / 1000)), .12)
    sx, sz = seam(y)
    t = next((1 - i / 500 for i in range(5, 200) if bon_flank(sx * (1 - i / 500), sx, sz) >= bon_top(sx * (1 - i / 500), y)), .88)
    return d, t


def drawn_to(vals, i, at, half, j):
    """vals with the entries i-1, i, i+1 drawn to at - half, at, at + half and the rest stretched after them: entry j."""
    a = [vals[0], vals[i - 1], vals[i], vals[i + 1], vals[-1]]
    b = [vals[0], at - half, at, at + half, vals[-1]]
    k = 0 if j <= i - 1 else 1 if j <= i else 2 if j <= i + 1 else 3
    return lerp(b[k], b[k + 1], (vals[j] - a[k]) / (a[k + 1] - a[k]))


def top_edge_y(c):
    k = max(i for i, n in enumerate(NAMES) if CI[n] <= c and n in TOPY)
    n = NAMES[k]
    if CI[n] == c:
        return TOPY[n]
    m = next(q for q in NAMES[k + 1:] if q in TOPY)
    return lerp(TOPY[n], TOPY[m], (c - CI[n]) / (CI[m] - CI[n]))


def top(G):
    """T[j][i]: j over JS, i from the middle out."""
    last = NR - 1
    crown = lambda zc, ze, t, p: zc + (ze - zc) * t ** p
    c_hr, c_wb, c_wt, c_cb = (CI[k] for k in ("HR", "WB", "WT", "CB"))
    F = [G[last][i] for i in range(NX + 1)]
    ts = [p.x / F[NX].x for p in F]
    front = Mono([(p.x, p.y) for p in F])
    sm_ = [G[last][c] for c in range(NX, c_hr + 1)]
    sx, sz = Mono([(p.y, p.x) for p in sm_]), Mono([(p.y, p.z) for p in sm_])
    T = [[p.copy() for p in F]]
    wbE, wt = G[last][c_wb], ROOFE(TOPY["WT"])
    for c in JS[1:]:
        E, row = G[last][c], []
        for i in range(NX + 1):
            if c <= c_hr:
                k = (E.y - F[NX].y) / (hood_rear(1) - F[NX].y)
                seam = lambda v: (sx(v), sz(v))
                tb = folds(0, E.y, front, seam)[1]
                t = lerp(ts[i], drawn_to(_BON, CREASE, tb, FOLD / E.x, i), sm(k * 9))
                y = lerp(F[i].y, hood_rear(t), k)
                x = E.x * t
                if c - NX <= 3 and i < NX:                       # the three rows behind the nose stand where the front slope ends
                    d = folds(x, E.y, front, seam)[0] + FOLD * (c - NX - 2)
                    y = lerp(y, front(x) + d, sm((1 - t) / .10))
                row.append(E.copy() if i == NX else Vector((x, y, bonnet(x, y, front, lambda v: (sx(v), sz(v))))))
            elif c <= c_wt:
                k = (c - c_wb) / (c_wt - c_wb)
                t = lerp(_BON[i], _CAB[i], sm(k + .5))
                (y0, z0), y1 = foot(t), head(t)
                z1 = crown(ROOF(-.60), wt[1], t, 2.6)
                b = 4 * k * (1 - k)
                x = (lerp(wbE.x, wt[0], k) + .006 * b) * t
                row.append(E.copy() if c == c_wb and i == NX else Vector((x, lerp(y0, y1, k) - .010 * b, lerp(z0, z1, k) + .010 * b)))
            else:
                ye = top_edge_y(c)
                k = (ye - TOPY["WT"]) / (TOPY["CB"] - TOPY["WT"])
                t = _CAB[i]
                y = lerp(head(t), TOPY["CB"] - .008 * t ** 2, k)
                xe, ze = ROOFE(ye)
                p = lerp(2.6, 5.0, sm((ye + .55) / .35))
                row.append(Vector((xe * t, y, ze + (ROOF(y) - ze) * (1 - t ** p))))
        T.append(row)
    return T


def side(G, T):
    """W[k][c - c_wb]: from the belt (k 0) to the roof's edge over the columns between the screen's foot and the cab's end."""
    c0, c1, last = CI["WB"], CI["CB"], NR - 1
    W = [[None] * (c1 - c0 + 1) for _ in range(SK)]
    for c in range(c0, c1 + 1):
        A, B = G[last][c], T[c - NX][NX]
        h = (B - A).length
        lo, hi = min(.018, .12 * h), h - min(.044, .30 * h)
        ts = [0.0] + [lerp(lo, hi, j / (SK - 3)) / h if h > 1e-6 else 0.0 for j in range(SK - 2)] + [1.0]
        for k, t in enumerate(ts):
            b = 4 * t * (1 - t) * min(.008, .04 * h)
            W[k][c - c0] = A.lerp(B, t) + Vector((b, 0, b * .25))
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
            q = 1 - t ** 5
            row.append(e.copy() if i == NX else Vector((e.x * t, e.y + .024 * q * (1 - f ** 4), z)))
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
