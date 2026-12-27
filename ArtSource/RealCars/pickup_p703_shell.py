"""
The outer skin of the wide-track off-road pickup (pickup-p703) as one structured grid of quads. Measured out of five photographs by solving
their cameras together (22 points, 5-15 pixels off at 1920 wide), set to the maker's figures: overall 5357 (tow gear aside) x 2028 x 1926 mm,
wheelbase 3270, track 1710, overhangs 861 / 1224. Blender axes: Z up, nose -Y, the car's left +X.

Four patches that share their border points:
  ring    round the truck from the nose's middle to the tailgate's, from the sill up to the belt, the bonnet's lip and the bed's rail
  hood    the bonnet and the wings' shoulders, inside the ring's front part and in front of the cab
  cab     round the cab from the cowl's middle to the back wall's, belt to roof edge: screen, side windows and rear window lie in it
  roof    inside the cab's top row
"""
import bisect, math
from mathutils import Vector
from cargrid import Mono, Spline, fair, lerp, sm

AXF, AXR = -1.635, 1.635
WR = ZC = 0.410                  # tyre radius (285/70 R17, loaded)
AP = 2.25                        # the arches' superellipse
AW = 0.480                       # half width of the opening in the skin; the black flare covers its edge
AHF, AHR = 0.592, 0.668          # height over ZC, front and rear

# ---- columns: name, segments to the next -------------------------------------------------------------------------------------
COLS = [("F0", 5), ("GL", 4), ("HS", 2), ("HC", 2), ("HO", 1),                                    # middle, grille's end, bonnet's seam, bonnet patch's corner, lamp's outer end
        ("A0", 6), ("AX", 6), ("A1", 1), ("AP", 1), ("DF", 1), ("GA", 4), ("GB", 1),              # front arch, screen pillar's foot, front door, its glass
        ("DB", 1), ("GC", 4), ("GD", 1), ("DR", 1), ("CB", 1),                                    # rear door, its glass, its rear edge; the cab's end
        ("B0", 6), ("BX", 6), ("B1", 3), ("TC", 3), ("TG", 4), ("R2", 2), ("R0", 0)]              # rear arch, tail lamp's front edge, tailgate's edge, middle
NAMES = [c[0] for c in COLS]
CI, _i = {}, 0
for n_, k_ in COLS:
    CI[n_] = _i
    _i += k_
NC = _i + 1
NX = CI["HC"]                                                    # columns across the bonnet, the screen, the roof
JS = list(range(CI["AP"], CI["CB"] + 1))                         # the cab's flank columns

# ---- the ring's key rows -------------------------------------------------------------------------------------------------------
#   on the flank:  lo sill, li the doors' foot, r1 r2 r3 the hollow in the doors, lb the crease over it, lt the shoulder, be the belt / the bed's rail
#   on the nose:   lo skid plate's edge, li r1 the silver bar, r1 r2 the mouth, r3 the black bumper's top, lb the lamps' foot, lt their top, be the bonnet's lip
#   on the tail:   lo li hidden by the bumper, li r3 black cladding, r3 the tailgate's foot, lb lt the lamps, be the rail
ROWK = ["lo", "li", "r1", "r2", "r3", "lb", "lt", "be"]
SUB = [1, 1, 1, 1, 2, 5, 3]
RI, _i = {}, 0
for n_, k_ in zip(ROWK, SUB + [0]):
    RI[n_] = _i
    _i += k_
NR = _i + 1
#   yF the nose's middle, bF how far its corners lie back, rF the corner's radius; W half width at the front corner, at the doors, at the bed;
#   yT bT rT the tail the same way
PLAN = {
    "lo": dict(yF=-2.300, bF=.100, rF=.095, W=(.930, .880, .880), yT=2.715, bT=.030, rT=.100),
    "li": dict(yF=-2.440, bF=.170, rF=.178, W=(.952, .914, .898), yT=2.735, bT=.030, rT=.100),
    "r1": dict(yF=-2.478, bF=.175, rF=.205, W=(.968, .917, .910), yT=2.745, bT=.030, rT=.105),
    "r2": dict(yF=-2.486, bF=.180, rF=.210, W=(.974, .918, .916), yT=2.752, bT=.030, rT=.105),
    "r3": dict(yF=-2.470, bF=.185, rF=.198, W=(.968, .921, .918), yT=2.758, bT=.030, rT=.105),
    "lb": dict(yF=-2.452, bF=.190, rF=.190, W=(.932, .934, .928), yT=2.768, bT=.030, rT=.105),
    "lt": dict(yF=-2.432, bF=.195, rF=.198, W=(.915, .925, .915), yT=2.738, bT=.032, rT=.105),
    "be": dict(yF=-2.400, bF=.190, rF=.180, W=(.858, .876, .860), yT=2.712, bT=.034, rT=.095),
}
ZAT = ("F0", "HC", "HO", "A0", "A1", "DF", "GC", "CB", "B0", "B1", "TC", "TG", "R0")
ZROW = {
    "lo": (.372, .470, .545, .560, .505, .500, .500, .500, .510, .590, .620, .620, .620),
    "li": (.458, .510, .565, .585, .566, .562, .562, .565, .570, .640, .660, .660, .660),
    "r1": (.552, .572, .610, .625, .690, .690, .690, .690, .690, .700, .725, .725, .725),
    "r2": (.664, .662, .672, .680, .765, .765, .765, .770, .770, .780, .800, .800, .800),
    "r3": (.742, .748, .752, .755, .840, .840, .845, .850, .852, .858, .872, .876, .878),
    "lb": (.836, .852, .868, .885, .935, .930, .940, .945, .950, .965, .996, .996, .996),
    "lt": (1.146, 1.150, 1.150, 1.152, 1.155, 1.150, 1.160, 1.185, 1.215, 1.300, 1.370, 1.372, 1.372),
    "be": (1.183, 1.176, 1.178, 1.200, 1.350, 1.374, 1.384, 1.428, 1.434, 1.450, 1.462, 1.466, 1.470),
}
KLOW = ("lo", "li", "r1", "r2", "r3")


def arch_y(ax, z):
    """Half the arch's width at height z."""
    k = max(0.0, min(1.0, (z - ZC) / (AHF if ax < 0 else AHR)))
    return AW * (1 - k ** AP) ** (1 / AP)


def place(n, r, z):
    """Where a key column stands on a row: ("x", value) on the nose, ("k", share) in its corner, ("y", value) on the flank, ("tx", value) on the tail."""
    top = sm((z - 1.15) / .05) if r == "be" else 0.0
    if n == "F0":
        return "x", 0.0
    if n == "GL":
        return "x", Mono([(.37, .56), (.46, .585), (.55, .600), (.665, .535), (.75, .560), (.835, .585), (.90, .640), (1.03, .640), (1.10, .560), (1.146, .505), (1.20, .505)])(z)
    if n == "HS":
        return "x", Mono([(.37, .66), (.75, .720), (.90, .745), (1.15, .765), (1.19, .765)])(z)
    if n == "HC":
        return "k", {"be": .62, "lt": .56, "lb": .40}.get(r, .42)
    if n == "HO":
        return "k", {"be": .98, "lt": .90, "lb": .74}.get(r, .80)
    if n in ("AX", "BX"):
        return "y", AXF if n == "AX" else AXR
    if n in ("A0", "A1", "B0", "B1"):
        ax = AXF if n[0] == "A" else AXR
        zt = ZROW["r3"][ZAT.index(n)]
        s = 1 if n[1] == "1" else -1
        y = ax + s * arch_y(ax, min(z, zt))
        goal = {"A0": Mono([(.85, -2.085), (1.15, -2.068), (1.35, -2.055)]), "A1": Mono([(.85, -1.190), (1.15, -1.150), (1.38, -1.130)]),
                "B0": Mono([(.85, 1.195), (1.43, 1.190)]), "B1": Mono([(.85, 2.085), (1.45, 2.100)])}[n](z)
        return "y", lerp(y, goal, sm((z - zt) / .16))
    if n == "TG":
        return "tx", Mono([(.62, .762), (1.10, .760), (1.47, .748)])(z)
    if n == "R2":
        return "tx", .225
    if n == "R0":
        return "tx", 0.0
    f = {"AP": [(.5, -1.075), (1.15, -1.075), (1.38, -1.060)], "DF": [(.5, -.930), (1.05, -.948), (1.38, -.985)], "GA": [(.5, -.70), (1.38, -.800)], "GB": [(.5, .010), (1.38, -.050)],
         "DB": [(.5, .100), (1.38, .050)], "GC": [(.5, .20), (1.38, .165)], "GD": [(.5, .770), (1.38, .830)], "DR": [(.5, .905), (.80, .935), (1.10, .955), (1.40, .950)],
         "CB": [(.5, 1.065), (1.43, 1.065)], "TC": [(.5, 2.590), (1.47, 2.585)]}[n]
    return "y", Mono(f)(z)


class Loop:
    """One row's plan: from the nose's middle round to the tail's as a fine run of points."""

    def __init__(self, yF, bF, rF, W, yT, bT, rT):
        ye = yF + bF * .62 + rF * 1.15
        yb = yT - bT * .62 - rT * 1.15
        w = Mono([(ye - .1, W[0]), (AXF - .30, W[0]), (AXF + .35, lerp(W[0], W[1], .8)), (-.8, W[1]), (.9, W[1]), (AXR, lerp(W[1], W[2], .5)), (2.2, W[2]), (yb + .1, W[2] - .004)])
        P = []
        xa = W[0] - rF
        for i in range(60):                                      # the nose: a flat bow
            x = xa * i / 60
            P.append((x, yF + bF * .62 * (x / xa) ** 2.6))
        ya = yF + bF * .62
        xe = w(ye)
        sl = (bF * .62 * 2.6) / xa                                # its slope where the corner takes over
        for i in range(40):                                      # the corner: a conic
            t = i / 40
            a, b, c = (1 - t) ** 2, 2 * t * (1 - t) * .95, t * t
            P.append(((a * xa + b * xe + c * xe) / (a + b + c), (a * ya + b * (ya + sl * (xe - xa)) + c * ye) / (a + b + c)))
        self.k0, self.k1 = 60, len(P)
        for i in range(401):
            y = ye + (yb - ye) * i / 401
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
        i = min(max(bisect.bisect_right(self.s, s) - 1, 0), len(self.P) - 2)
        f = (s - self.s[i]) / (self.s[i + 1] - self.s[i])
        a, b = self.P[i], self.P[i + 1]
        return a[0] + (b[0] - a[0]) * f, a[1] + (b[1] - a[1]) * f

    def find(self, kind, v):
        P, s = self.P, self.s
        if kind == "k":
            return s[self.k0] + (s[self.k1] - s[self.k0]) * v
        rng, ax = {"x": (range(0, self.k1), 0), "y": (range(self.k0 + 5, self.t1 - 3), 1), "tx": (range(self.t0 + 3, len(P) - 1), 0)}[kind]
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
    s = {}
    for n in NAMES:
        z = zk.get(n)
        if z is None:
            i = CI[n]
            a, b = max(k for k in zc if k <= i), min(k for k in zc if k >= i)
            z = lerp(ZROW[r][zc.index(a)], ZROW[r][zc.index(b)], (i - a) / max(1, b - a))
        s[n] = L.find(*place(n, r, z))
    sv = [s[n] for n in NAMES]
    assert all(b > a for a, b in zip(sv, sv[1:])), (r, [(n, round(v, 3)) for n, v in zip(NAMES, sv)])
    zm = Mono([(s[n], z) for n, z in zip(ZAT, ZROW[r])])
    xh, xr = L.at(s["HC"])[0], L.at(s["TG"])[0]                   # across the nose and the tail a height is a flat arch, level in the middle
    zz = lambda v: (zk["F0"] + (zk["HC"] - zk["F0"]) * (L.at(v)[0] / xh) ** 2 if v < s["HC"] else zk["R0"] + (zk["TG"] - zk["R0"]) * (L.at(v)[0] / xr) ** 2 if v > s["TG"] else zm(v))
    out = []
    for (n, k), a, b in zip(COLS, sv, sv[1:]):
        out += [lerp(a, b, i / k) for i in range(k)]
    out.append(sv[-1])
    return [Vector((*L.at(v), zz(v))) for v in out]


def hard(r, c):
    """How sharp a row's corner is: 0 a smooth curve through it .. 1 a kink."""
    nose, tail = c <= CI["A0"], c >= CI["TG"]
    if nose:
        return {"lt": .25, "lb": .9}.get(r, 1.0)
    return {"li": 1.0, "r1": .15, "r2": .0, "r3": 1.0 if c >= CI["B1"] else .15, "lb": .55 if not tail else .2, "lt": .0 if not tail else .3}.get(r, 1.0)


ARCH = ((AXF, CI["A0"], CI["AX"], CI["A1"], AHF), (AXR, CI["B0"], CI["BX"], CI["B1"], AHR))


def ring():
    """RING[r][c] (None inside the arches)."""
    K = {r: key_row(r) for r in ROWK}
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
                sm_ = Vector(sp(lerp(t[j], t[j + 1], f)))
                p = p.lerp(sm_, (1 - h) if r != "lt" else .85)
                G[RI[r] + q][c] = p
    # the tailgate's pressing: its lower half steps in under a line that bends down at both ends
    for r in range(RI["r3"] + 1, RI["be"]):
        for c in range(CI["TG"] + 1, NC):
            p = G[r][c]
            edge = lerp(1.115, .93, sm((abs(p.x) - .52) / .16))
            p.y -= .014 * sm((edge - p.z) / .03 + .5) * (1 - sm((abs(p.x) - .60) / .10)) * sm((p.z - .885) / .03)
    # the arches: row r3 follows the arch's edge, the rows over it share what is left up to the shoulder
    r0, r1 = RI["r3"], RI["lt"]
    for ax, c0, cm, c1, ah in ARCH:
        a, b = G[r0][c0], G[r0][c1]
        ang = lambda p: math.acos(max(-1, min(1, (abs(p.y - ax) / AW) ** (AP / 2))))
        t0, t1 = ang(a), math.pi - ang(b)
        n = c1 - c0
        for c in range(c0 + 1, c1):
            f = (c - c0) / n
            th = lerp(t0, t1, f)
            cs, sn = math.cos(th), math.sin(th)
            y = ax - math.copysign(abs(cs) ** (2 / AP), cs) * AW
            z = ZC + ah * abs(sn) ** (2 / AP)
            top_ = G[r1][c]
            x = lerp(a.x, b.x, f) + (top_.x - lerp(a.x, b.x, f)) * sm((z - min(a.z, b.z)) / .24)
            E = Vector((x, y, z))
            for r in range(r0, r1):
                G[r][c] = E.lerp(top_, (r - r0) / (r1 - r0))
            for r in range(r0):
                G[r][c] = None
    return G


# ---- the cab: belt to roof edge ---------------------------------------------------------------------------------------------------
KC = ["be", "be1", "wt", "dt", "gu"]
SUBC = [1, 5, 1, 1]
RC, _i = {}, 0
for n_, k_ in zip(KC, SUBC + [0]):
    RC[n_] = _i
    _i += k_
NRC = _i + 1
XS = [0, .100, .200, .300, .375, .445, .530, .610, .690, .770]    # the cowl's columns at the screen's foot: 4 to 5 is the power bulge's flank
#   the screen: (middle y z), (corner x y z)
FRONT = {"be": ((-1.330, 1.372), (.774, -1.140, 1.366)), "be1": ((-1.308, 1.392), (.760, -1.116, 1.384)), "wt": ((-.565, 1.846), (.598, -.448, 1.800)),
         "dt": ((-.535, 1.857), (.592, -.420, 1.811)), "gu": ((-.495, 1.868), (.578, -.384, 1.824))}
#   the back wall: (middle y z), (window's edge x)
BACKW = {"be": ((1.112, 1.440), .715), "be1": ((1.100, 1.500), .700), "wt": ((1.050, 1.808), .604), "dt": ((1.042, 1.830), .594), "gu": ((1.022, 1.853), .574)}
#   the flank: x at the screen pillar, amidships, at the back; z the same
SIDEX = {"be1": (.846, .864, .842), "wt": (.664, .704, .672), "dt": (.652, .690, .660), "gu": (.628, .664, .636)}
SIDEZ = {"be1": (1.392, 1.402, 1.452), "wt": (1.772, 1.798, 1.792), "dt": (1.792, 1.832, 1.822), "gu": (1.808, 1.854, 1.843)}
#   where the flank's columns stand on the four rows over the belt
SIDEY = {"AP": (-1.045, -.415, -.385, -.345), "DF": (-.962, -.372, -.336, -.300), "GA": (-.790, -.300, -.270, -.245), "GB": (-.045, -.022, -.020, -.018), "DB": (.052, .070, .072, .074),
         "GC": (.165, .172, .172, .172), "GD": (.835, .792, .788, .782), "DR": (.950, .905, .895, .880), "CB": (1.060, 1.008, 1.000, .982)}


def cab(G):
    """CAB[r][c]: c from the cowl's middle over the flank to the back wall's: NX + len(JS) - 1 + NX + 1 columns."""
    nf = len(JS)
    keys = []
    for k, r in enumerate(KC):
        row = []
        (ym, zm), (xc, yc, zc) = FRONT[r]
        for i in range(10):
            u = XS[i] / XS[-1]
            row.append(Vector((xc * u, lerp(ym, yc, u ** 2.1), lerp(zm, zc, u ** 2))))
        if r == "be":
            flank = [G[NR - 1][c].copy() for c in JS]
        else:
            q = k - 1
            ys = {n: v[q] for n, v in SIDEY.items()}
            flank = []
            nm = ["AP", "DF", "GA", "GB", "DB", "GC", "GD", "DR", "CB"]
            for a, b in zip(nm, nm[1:]):
                m = CI[b] - CI[a]
                flank += [lerp(ys[a], ys[b], i / m) for i in range(m)]
            flank.append(ys["CB"])
            y0, y1 = flank[0], flank[-1]
            X = Mono([(y0, SIDEX[r][0]), (lerp(y0, y1, .32), lerp(SIDEX[r][0], SIDEX[r][1], .82)), (lerp(y0, y1, .6), SIDEX[r][1]), (y1, SIDEX[r][2])])
            Z = Mono([(y0, SIDEZ[r][0]), (lerp(y0, y1, .30), lerp(SIDEZ[r][0], SIDEZ[r][1], .80)), (lerp(y0, y1, .65), SIDEZ[r][1]), (y1, SIDEZ[r][2])])
            flank = [Vector((X(y), y, Z(y))) for y in flank]
        a, b = row[-1], flank[0]
        d = Vector((b.x - a.x, 0, 0))
        row.append(a.lerp(b, .55) + Vector((.014, -.010, .004)))      # the pillar is round
        (ym, zm), xw = BACKW[r]
        e = flank[-1]
        back = [Vector((e.x - {"be": .060, "be1": .055, "wt": .036, "dt": .034, "gu": .030}[r], lerp(e.y, ym, .80), lerp(e.z, zm, .55)))]
        for i in range(9, -1, -1):
            u = i / 9
            back.append(Vector((xw * u, ym - .016 * u * u, zm - (.008 if r == "wt" else .012) * u * u)))
        keys.append(row + flank + back)
    n = len(keys[0])
    assert n == NX + nf + NX, (n, NX, nf)
    C = []
    for j in range(len(KC)):
        C.append(keys[j])
        if j == len(KC) - 1:
            break
        for q in range(1, SUBC[j]):
            f = q / SUBC[j]
            line = []
            for c in range(n):
                a, b = keys[j][c], keys[j + 1][c]
                cl, cr = keys[j][max(0, c - 1)], keys[j][min(n - 1, c + 1)]
                al = Vector((1, 0, 0)) if c == 0 else Vector((-1, 0, 0)) if c == n - 1 else (cr - cl).normalized()
                nn = al.cross(b - a).normalized()
                bow = .016 if c <= NX - 2 else .010 if c <= NX + nf else .006
                line.append(a.lerp(b, f) + nn * bow * 4 * f * (1 - f))
            C.append(line)
    return C


def hood(G, C):
    """HOOD[i][j]: i along the wing from the ring's corner column to the screen pillar's foot, j from the middle out."""
    side = [G[NR - 1][c] for c in range(CI["HC"], CI["AP"] + 1)]
    F = [G[NR - 1][c] for c in range(NX + 1)]
    R = [C[0][c] for c in range(NX + 1)]
    mid = Mono([(-2.400, 1.183), (-2.372, 1.203), (-2.320, 1.222), (-2.15, 1.252), (-1.90, 1.291), (-1.60, 1.336), (-1.330, 1.372)])
    crown = Mono([(0, 0), (.045, .42), (.10, .74), (.17, .92), (.26, .985), (.40, 1.0), (1.0, 1.0)])      # from the wing's edge in
    n = len(side) - 1
    y0, y1 = side[0].y, side[-1].y
    H = []
    for i, E in enumerate(side):
        if i == 0:
            H.append([p.copy() for p in F])
            continue
        if i == n:
            H.append([p.copy() for p in R])
            continue
        v = (E.y - y0) / (y1 - y0)
        row = []
        for j in range(NX + 1):
            if j == NX:
                row.append(E.copy())
                continue
            u = lerp(F[j].x, R[j].x, v) / E.x                      # straight on, however fast the corner widens: the shut line has no kink
            ye = lerp(F[j].y, R[j].y, v)
            # the rows bend with the lip in front and with the cowl behind
            y = lerp(ye, E.y + (F[j].y - y0) * (1 - v) + (R[j].y - y1) * v, .5)
            z0 = mid(lerp(F[0].y, R[0].y, v)) + .020 * math.sin(math.pi * min(1, v * 1.15)) * sm((u - .55) / .3)     # the wings stand a little over the middle
            row.append(Vector((E.x * u, y, E.z + (z0 - E.z) * crown(1 - u))))
        H.append(row)
    lines = H + [[H[i][j] for i in range(n + 1)] for j in range(NX + 1)]
    stay = [r[NX] for r in H] + H[0] + H[-1]
    print("FAIR bonnet moved up to %.1f mm" % (fair(lines, stay, .02, (2,)) * 1000))
    for i in range(1, n):                                         # the power bulge between two creases
        v = (side[i].y - y0) / (y1 - y0)
        for j in range(NX + 1):
            H[i][j].z += (.019 if j <= 4 else 0) * sm(v / .22)
    return H


def roof(C):
    """ROOF[i][j]: i over JS, j from the middle out."""
    top = C[-1]
    nf = len(JS)
    F, S, R = top[:NX + 1], top[NX:NX + nf], [top[len(top) - 1 - j] for j in range(NX + 1)]
    y0, y1 = S[0].y, S[-1].y
    T = []
    for i, E in enumerate(S):
        if i == 0:
            T.append([p.copy() for p in F])
            continue
        if i == nf - 1:
            T.append([p.copy() for p in R])
            continue
        v = (E.y - y0) / (y1 - y0)
        row = []
        for j in range(NX + 1):
            if j == NX:
                row.append(E.copy())
                continue
            u = lerp(F[j].x / F[NX].x, R[j].x / R[NX].x, v)
            y = E.y + (F[j].y - y0) * (1 - v) + (R[j].y - y1) * v
            z = E.z + lerp(F[j].z - F[NX].z, R[j].z - R[NX].z, v) + .018 * (4 * v * (1 - v)) ** .8 * (1 - u ** 2.6)
            row.append(Vector((E.x * u, y, z)))
        T.append(row)
    lines = T + [[T[i][j] for i in range(nf)] for j in range(NX + 1)]
    stay = [r[NX] for r in T] + T[0] + T[-1]
    print("FAIR roof moved up to %.1f mm, crest %.3f" % (fair(lines, stay, .01, (2,)) * 1000, max(p.z for r in T for p in r)))
    return T


def outline(s):
    x, y = LOOPS["lb"].at(s)
    return x, y, 0, 0


_len = {}


def col_s(c, z):
    """Arc length of dense column c along the row of lamps."""
    if not _len:
        k = key_row("lb")
        a = _len[0] = 0.0
        for i in range(1, NC):
            a += math.hypot(k[i].x - k[i - 1].x, k[i].y - k[i - 1].y)
            _len[i] = a
    return _len[int(c)]


SMAX = col_s(NC - 1, 0)
