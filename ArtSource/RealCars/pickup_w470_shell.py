"""
The outer skin of the four-door pickup of 2017 (pickup-w470) as one structured grid of quads. Measured out of five photographs by solving their
cameras together (42 points seen in two to four of them, about three pixels off in pictures 5120 wide), then set to the maker's figures:
overall 5340 x 1920 x 1819 mm, wheelbase 3150, track 1632 / 1625. Blender axes: Z up, nose -Y, the car's left +X.

Four patches that share their border points:
  ring    round the car from the nose's middle to the tail's, from the sill up to the bonnet's gap, the belt and the bed's rail
  side    the cab's side over the belt, up to the screen pillar and the roof's edge; it begins as a point at the cowl
  top     bonnet, windscreen and roof: rows run between the two sides, columns are the nose's
  back    the cab's rear wall over the belt, on the side's rows
Every key row is a plan outline of its own; the columns are placed on it by x or by y.
"""
import math
from mathutils import Vector
from cargrid import Mono, Spline, fair, lerp, sm

AXF, AXR = -1.575, 1.575
WR = 0.382                      # tyre radius: 255/60 R18
ZC = 0.382
AW, AH, AP = 0.462, 0.523, 2.8  # wheel arch: half width, height over ZC, superellipse; its middle lies a little off the axle
CAF, CAR = AXF + .018, AXR - .006
FW, FH = 0.522, 0.588           # the flare's outer line, the same way

COLS = [("F0", 7), ("GE", 1), ("HI", 1), ("HJ", 3), ("M1", 3), ("M2", 2), ("CD", 3),      # middle, grille's end, the bumper's inner seam, head lamp's inner edge, two on it, dark bumper's end and the bonnet's corner
        ("HO", 2), ("A0", 3), ("SC", 5), ("AX", 7), ("A1", 2), ("CW", 2),      # lamp's outer tip, front arch (SC: the bumper's seam meets it), the cowl's corner
        ("DF", 5), ("WT", 6), ("D2", 8), ("D3", 2), ("G0", 1), ("G1", 2),      # front door, the screen's head, the seam between the doors, rear door's edge, cab, gap, bed
        ("B0", 7), ("BX", 7), ("B1", 5), ("RB", 5), ("TI", 1), ("TG", 4), ("PL", 4), ("R0", 0)]     # rear arch, rear bumper's seam and tail lamp's front edge, its inner edge, tailgate's edge, plate's recess, middle
PIL = .046
NAMES = [c[0] for c in COLS]
CI, _i = {}, 0
for n_, k_ in COLS:
    CI[n_] = _i
    _i += k_
NC = _i + 1
NX = CI["CD"]                                                    # how many cells the top patch has from the middle to its edge

#   lo: the lower edge; db: the doors' foot, the dark bumper's; m0 m1: the lower mouth; pt dt: the rear bumper's pad, dt in front the dark bumper's upper edge, over the
#   arches the flare's; sm: the head lamp's foot; wa sh: the shoulder; tp: bonnet's gap, belt, bed rail
ROWK = ["lo", "db", "m0", "m1", "pt", "dt", "sm", "wa", "sh", "tp"]
SUB = [1, 1, 2, 1, 1, 4, 3, 3, 3]
STEP = {"sm": (.17, .55), "sh": (.42, .80)}                      # uneven steps: a narrow row under the head lamp and under the bonnet's gap
RI, _i = {}, 0
for n_, k_ in zip(ROWK, SUB + [0]):
    RI[n_] = _i
    _i += k_
NR = _i + 1

_TPN = [(0, -2.318), (.25, -2.311), (.42, -2.293), (.50, -2.262), (.56, -2.205), (.65, -2.098), (.735, -2.022), (.783, -1.965), (.798, -1.90)]
_SMN = [(0, -2.372), (.30, -2.355), (.47, -2.302), (.58, -2.243), (.70, -2.158), (.81, -2.060), (.872, -1.960), (.897, -1.90)]


def _mix(a, b, f):
    """Two nose outlines of different points, mixed by share of x."""
    def on(P, t):
        s = [0.0]
        for p, q in zip(P, P[1:]):
            s.append(s[-1] + math.dist(p, q))
        return Spline(s, P)(t * s[-1])
    return [(0.0, lerp(a[0][1], b[0][1], f))] + [tuple(lerp(u, v, f) for u, v in zip(on(a, k / 9), on(b, k / 9))) for k in range(1, 10)]


# N: the nose from the middle to y -1.90; W: half width along the flank; T: the tail from y 2.6 to the middle
PLAN = {
    "lo": dict(N=[(0, -2.395), (.30, -2.378), (.50, -2.315), (.66, -2.215), (.795, -2.128), (.855, -2.052), (.880, -1.90)],
               W=[(-1.90, .880), (-1.1, .880), (-.9, .868), (0, .864), (.9, .864), (1.1, .870), (1.6, .880), (2.1, .862), (2.60, .815)],
               T=[(.808, 2.66), (.778, 2.745), (.68, 2.812), (.40, 2.845), (0, 2.853)]),
    "db": dict(N=[(0, -2.428), (.30, -2.412), (.50, -2.348), (.663, -2.245), (.800, -2.150), (.870, -2.065), (.905, -1.90)],
               W=[(-1.90, .905), (-1.1, .900), (-.9, .882), (0, .880), (.9, .880), (1.1, .890), (1.6, .900), (2.1, .880), (2.60, .832)],
               T=[(.825, 2.67), (.795, 2.775), (.70, 2.848), (.40, 2.876), (0, 2.885)]),
    "m0": dict(N=[(0, -2.450), (.30, -2.436), (.50, -2.374), (.64, -2.280), (.795, -2.165), (.885, -2.068), (.930, -1.90)],
               W=[(-1.90, .930), (-1.1, .925), (-.9, .896), (0, .894), (.9, .894), (1.1, .915), (1.6, .925), (2.1, .900), (2.60, .838)],
               T=[(.830, 2.68), (.798, 2.785), (.70, 2.852), (.40, 2.877), (0, 2.885)]),
    "m1": dict(N=[(0, -2.455), (.30, -2.441), (.50, -2.378), (.63, -2.283), (.78, -2.165), (.872, -2.065), (.940, -1.90)],
               W=[(-1.90, .940), (-1.1, .936), (-.9, .906), (0, .905), (.9, .905), (1.1, .930), (1.6, .940), (2.1, .915), (2.60, .840)],
               T=[(.832, 2.68), (.800, 2.782), (.70, 2.846), (.40, 2.870), (0, 2.878)]),
    "pt": dict(N=[(0, -2.448), (.30, -2.433), (.48, -2.372), (.61, -2.283), (.76, -2.168), (.855, -2.070), (.930, -1.90)],
               W=[(-1.90, .930), (-1.1, .932), (-.9, .911), (0, .910), (.9, .910), (1.1, .925), (1.6, .935), (2.1, .912), (2.60, .840)],
               T=[(.830, 2.68), (.798, 2.772), (.70, 2.828), (.40, 2.852), (0, 2.860)]),
    "dt": dict(N=[(0, -2.424), (.30, -2.408), (.47, -2.352), (.59, -2.273), (.74, -2.168), (.835, -2.070), (.915, -1.90)],
               W=[(-1.90, .915), (-1.1, .920), (-.9, .914), (0, .914), (.9, .914), (1.1, .915), (1.6, .920), (2.1, .908), (2.60, .838)],
               T=[(.826, 2.665), (.796, 2.722), (.70, 2.750), (.40, 2.764), (0, 2.770)]),
    "sm": dict(N=_SMN, W=[(-1.90, .897), (-1.84, .906), (-1.6, .908), (-1.1, .912), (-.9, .913), (0, .913), (.9, .912), (1.1, .910), (1.6, .908), (2.1, .893), (2.60, .836)],
               T=[(.826, 2.665), (.796, 2.732), (.70, 2.772), (.40, 2.790), (0, 2.797)]),
    "wa": dict(N=_mix(_SMN, _TPN, .42), W=[(-1.90, .866), (-1.6, .882), (-1.1, .897), (-.9, .902), (0, .904), (.9, .902), (1.1, .900), (1.6, .898), (2.1, .882), (2.60, .828)],
               T=[(.818, 2.665), (.790, 2.732), (.70, 2.774), (.40, 2.793), (0, 2.800)]),
    "sh": dict(N=_mix(_SMN, _TPN, .76), W=[(-1.90, .836), (-1.6, .853), (-1.3, .858), (-1.1, .862), (-.9, .875), (-.5, .882), (0, .884), (.9, .878), (1.07, .872), (1.13, .858), (1.6, .856), (2.1, .842), (2.60, .796)],
               T=[(.788, 2.660), (.762, 2.722), (.69, 2.758), (.40, 2.778), (0, 2.785)]),
    "tp": dict(N=_TPN, W=[(-1.90, .798), (-1.7, .802), (-1.5, .801), (-1.33, .790), (-1.17, .762), (-1.03, .715), (-.94, .770), (-.86, .826), (-.74, .848), (-.5, .858), (0, .861), (.5, .858), (.9, .848), (1.09, .832),
                                       (1.12, .782), (1.6, .782), (2.1, .770), (2.60, .738)],
               T=[(.733, 2.640), (.718, 2.690), (.685, 2.712), (.40, 2.730), (0, 2.736)]),
}
# heights at the key columns (the rows between take them from their neighbours along the row)
ZAT = ("F0", "GE", "HI", "M1", "M2", "CD", "HO", "A0", "SC", "AX", "A1", "CW", "DF", "D2", "D3", "G0", "G1", "B0", "BX", "B1", "RB", "TG", "PL", "R0")
ZROW = {
    "lo": (.392, .396, .397, .400, .406, .412, .415, .418, .418, .418, .416, .416, .418, .436, .448, .448, .450, .455, .460, .465, .512, .528, .528, .528),
    "db": (.445, .442, .440, .436, .446, .458, .460, .460, .460, .460, .457, .456, .459, .474, .488, .488, .488, .492, .496, .500, .545, .566, .566, .566),
    "m0": (.512, .512, .512, .515, .520, .524, .525, .525, .525, .525, .525, .525, .525, .532, .540, .540, .540, .545, .548, .552, .592, .612, .612, .612),
    "m1": (.594, .596, .597, .600, .602, .602, .602, .602, .602, .602, .602, .602, .602, .605, .610, .610, .610, .612, .612, .618, .672, .694, .694, .694),
    "pt": (.660, .672, .680, .690, .690, .682, .650, .640, .640, .640, .640, .660, .665, .670, .672, .672, .672, .650, .650, .660, .715, .728, .728, .728),
    "dt": (.712, .738, .752, .764, .764, .752, .712, .700, .700, .700, .705, .735, .745, .750, .752, .752, .752, .705, .705, .715, .745, .752, .752, .752),
    "sm": (.892, .900, .902, .878, .888, .912, .951, .949, .946, 1.022, 1.010, .995, .990, .990, .990, .990, .990, 1.005, 1.035, 1.000, .910, .905, .905, .905),
    "wa": (.958, .958, .952, .946, .960, .980, 1.018, 1.036, 1.050, 1.076, 1.085, 1.095, 1.100, 1.105, 1.108, 1.108, 1.105, 1.105, 1.105, 1.095, 1.065, 1.060, 1.060, 1.060),
    "sh": (1.012, 1.006, .992, 1.006, 1.022, 1.036, 1.060, 1.074, 1.085, 1.110, 1.140, 1.182, 1.155, 1.168, 1.196, 1.206, 1.215, 1.218, 1.220, 1.222, 1.222, 1.222, 1.224, 1.226),
    "tp": (1.050, 1.036, 1.018, 1.047, 1.062, 1.073, 1.091, 1.103, 1.116, 1.140, 1.170, 1.291, 1.200, 1.226, 1.262, 1.272, 1.276, 1.277, 1.279, 1.282, 1.284, 1.284, 1.286, 1.287),
}


def arch_y(z, w=AW, h=AH):
    k = max(0.0, min(1.0, (z - ZC) / h))
    return w * (1 - k ** AP) ** (1 / AP)


_Y = lambda *p: Mono(p)
PLACE = {                                                        # a flank column's y at height z
    "HO": _Y((.40, -2.050), (.60, -2.052), (.75, -2.060), (.90, -1.955), (.951, -1.950), (1.02, -1.905), (1.09, -1.895)),
    "WT": _Y((.40, -.440), (1.24, -.441)),
    "CW": _Y((.40, -1.045), (.99, -1.055), (1.18, -1.065), (1.29, -1.030)),
    "DF": _Y((.418, -.905), (.46, -.912), (.53, -.960), (.74, -.982), (1.03, -.986), (1.16, -.950), (1.20, -.905)),
    "D2": _Y((.436, .131), (.474, .131), (.60, .112), (.76, .100), (1.08, .100), (1.245, .127)),
    "D3": _Y((.448, .835), (.488, .850), (.59, .893), (.76, .934), (.96, .971), (1.12, 1.010), (1.28, 1.025)),
    "G0": _Y((.448, .913), (.61, .987), (.86, 1.047), (1.10, 1.083), (1.28, 1.093)),
    "G1": _Y((.448, .941), (.61, 1.015), (.86, 1.075), (1.10, 1.111), (1.28, 1.121)),
    "RB": _Y((.512, 2.650), (.672, 2.712), (.745, 2.742), (.90, 2.690), (1.06, 2.672), (1.28, 2.640)),
}


def place(n, r, z):
    if n in ("F0", "R0"):
        return "x" if n == "F0" else "tx", 0.0
    if n == "GE":
        return "x", {"lo": .485, "db": .492, "m0": .497, "m1": .495, "pt": .493, "dt": .492}.get(r, .494)
    if n == "HI":
        return "x", {"lo": .560, "db": .565, "m0": .570, "m1": .566, "pt": .560, "dt": .540}.get(r, .527)
    if n == "HJ":
        return "x", {"lo": .575, "db": .580, "m0": .585, "m1": .581, "pt": .575, "dt": .553}.get(r, .536)
    if n == "M1":
        return "x", {"tp": .640, "sh": .634, "wa": .628, "sm": .620, "dt": .632}.get(r, .660)
    if n == "M2":
        return "x", {"tp": .722, "sh": .722, "wa": .722, "sm": .722, "dt": .722}.get(r, .752)
    if n == "CD":
        return "x", {"lo": .832, "db": .848, "m0": .860, "m1": .852, "pt": .833, "dt": .802, "sm": .806, "wa": .800, "sh": .790, "tp": .783}[r]
    if n == "TG":
        return "tx", .690
    if n == "TI":
        return "tx", .698
    if n == "PL":
        return "tx", .342
    if n in ("A0", "SC", "AX", "A1", "B0", "BX", "B1"):
        ax = CAF if n[0] in "AS" else CAR
        k = ROWK.index(r)
        if n in ("AX", "BX"):
            return "y", ax + (.03 if n == "AX" and r == "tp" else 0)
        s = -1 if n in ("A0", "SC", "B0") else 1
        if n == "SC":
            return "y", {"tp": -1.800, "sh": -1.815, "wa": -1.825, "sm": -1.874}.get(r, ax - .300)
        if k <= 3:
            return "y", ax + s * arch_y(z)
        if r == "pt":
            return "y", ax + s * (arch_y(.60) + .5 * (arch_y(z, FW, FH) - arch_y(.60)))
        f = {"dt": 0.0, "sm": .35, "wa": .6, "sh": .8, "tp": 1.0}[r]
        if n == "A0" and r != "dt":                              # close behind the head lamp's tip
            return "y", {"sm": -1.912, "wa": -1.872, "sh": -1.864}.get(r, -1.852)
        goal = {"A0": -1.855, "A1": -1.290, "B0": 1.290, "B1": 1.900}[n]
        lo = ax + s * arch_y(.705, FW, FH)
        return "y", lerp(lo, goal, f)
    return "y", PLACE[n](z)


class Loop:
    """One row's plan: from the nose's middle round to the tail's as a fine run of points."""

    def __init__(self, N, W, T):
        w = Mono(W)
        lead = [(w(y), y) for y in (-1.75, -1.60)]
        tail0 = [(w(y), y) for y in (2.30, 2.45, 2.60)]
        P = self._run([(-N[1][0], N[1][1])] + N + lead, 1, len(N), 14)
        self.k0 = len(P)
        y0, y1 = N[-1][1], 2.60
        P += [(w(y0 + (y1 - y0) * i / 460), y0 + (y1 - y0) * i / 460) for i in range(1, 460)]
        self.t0 = len(P)
        P += self._run(tail0 + T + [(-T[-2][0], T[-2][1])], 2, 2 + len(T), 14)
        self.P = P
        s = [0.0]
        for a, b in zip(P, P[1:]):
            s.append(s[-1] + math.dist(a, b))
        self.s = s

    @staticmethod
    def _run(Q, i0, i1, n):
        s = [0.0]
        for p, q in zip(Q, Q[1:]):
            s.append(s[-1] + math.dist(p, q))
        sp = Spline(s, Q)
        out = []
        for i in range(i0, i1):
            out += [tuple(sp(lerp(s[i], s[i + 1], k / n))) for k in range(n)]
        return out + [tuple(sp(s[i1]))]

    def at(self, s):
        import bisect
        i = min(max(bisect.bisect_right(self.s, s) - 1, 0), len(self.P) - 2)
        f = (s - self.s[i]) / max(1e-9, self.s[i + 1] - self.s[i])
        a, b = self.P[i], self.P[i + 1]
        return a[0] + (b[0] - a[0]) * f, a[1] + (b[1] - a[1]) * f

    def find(self, kind, v):
        P, s = self.P, self.s
        n = len(P)
        if kind != "y" and v == 0.0:
            return s[0] if kind == "x" else s[-1]
        rng, ax = {"x": (range(0, self.k0 + 8), 0), "y": (range(20, n - 20), 1), "tx": (range(self.t0, n - 1), 0)}[kind]
        for i in rng:
            a, b = P[i][ax], P[i + 1][ax]
            if min(a, b) - 1e-9 <= v <= max(a, b) + 1e-9 and a != b:
                return s[i] + (s[i + 1] - s[i]) * (v - a) / (b - a)
        raise ValueError((kind, v, P[rng[0]], P[rng[-1]]))


LOOPS = {r: Loop(**PLAN[r]) for r in ROWK}


def _share(n, i, k):
    """Where a run's i-th column stands; behind the seam between the doors one stands close: the black pillar's rear edge."""
    return i / k if n != "D2" or i == 0 else lerp(PIL, 1, (i - 1) / (k - 1))


def key_row(r):
    L = LOOPS[r]
    zk = dict(zip(ZAT, ZROW[r]))
    zk["WT"] = lerp(zk["DF"], zk["D2"], .45)
    zk["HJ"], zk["TI"] = lerp(zk["HI"], zk["M1"], .1), zk["TG"]
    sv = [L.find(*place(n, r, zk[n])) if not (n == "HO" and r in ROWK[:6]) else None for n in NAMES]
    k = NAMES.index("HO")
    if sv[k] is None:
        sv[k] = (sv[k - 1] + sv[k + 1]) / 2
    assert all(b > a for a, b in zip(sv, sv[1:])), (r, [(n, round(v, 3)) for n, v in zip(NAMES, sv)])
    zm = Mono(list(zip(sv, [zk[n] for n in NAMES])))
    out = []
    for (n, k), a, b in zip(COLS, sv, sv[1:]):
        out += [lerp(a, b, _share(n, i, k)) for i in range(k)]
    out.append(sv[-1])
    G = [Vector((*L.at(v), zm(v))) for v in out]
    G[0].x = G[-1].x = 0.0
    return G


# how sharp a row's corner is in section: 0 a smooth curve through it .. 1 a kink
HARD = {"lo": 1, "db": .6, "m0": .2, "m1": .15, "pt": .3, "dt": .3, "sm": 0, "wa": 0, "sh": 0, "tp": 1}
ARCH = ((CAF, CI["A0"], CI["AX"], CI["A1"]), (CAR, CI["B0"], CI["BX"], CI["B1"]))


def ring():
    """RING[r][c] (None inside the arches)."""
    K = {r: key_row(r) for r in ROWK}
    # over the arches the row dt is the flare's outer line
    for ax, c0, cm, c1 in ARCH:
        a, b = K["dt"][c0], K["dt"][c1]
        th = lambda p: math.acos(max(-1, min(1, math.copysign((abs(p.y - ax) / FW) ** (AP / 2), ax - p.y))))
        t0, t1 = th(a), th(b)
        for c in range(c0 + 1, c1):
            t = lerp(t0, t1, _arch_f(c, c0, cm, c1))
            y = ax - math.copysign(abs(math.cos(t)) ** (2 / AP), math.cos(t)) * FW
            z = ZC + FH * math.sin(t) ** (2 / AP)
            up = (z - a.z) / (ZC + FH - a.z)
            K["dt"][c] = Vector((lerp(lerp(a.x, b.x, (c - c0) / (c1 - c0)), .922, up), y, z))
    G = [[None] * NC for _ in range(NR)]
    for c in range(NC):
        P = [K[r][c] for r in ROWK]
        t = [0.0]
        for a, b in zip(P, P[1:]):
            t.append(t[-1] + max(1e-4, (b - a).length))
        sp = Spline(t, [tuple(p) for p in P])
        # the shoulder: one smooth run from the flare's line up, whatever happens under it
        j0 = ROWK.index("dt")
        up = Spline(t[j0:], [tuple(p) for p in P[j0:]])
        for j, r in enumerate(ROWK):
            G[RI[r]][c] = P[j].copy()
            if j == len(ROWK) - 1:
                break
            for q in range(1, SUB[j]):
                f = STEP[r][q - 1] if r in STEP else q / SUB[j]
                h = max(HARD[r] * (1 - f) if j < j0 else 0, HARD[ROWK[j + 1]] * f if j < j0 else 0)
                s = lerp(t[j], t[j + 1], f)
                G[RI[r] + q][c] = Vector((up if j >= j0 else sp)(s)).lerp(P[j].lerp(P[j + 1], f), h)
    for ax, c0, cm, c1 in ARCH:                                  # row m1 follows the arch's edge, the flare's face lies between it and dt
        r0, r1 = RI["m1"], RI["dt"]
        a, b = G[r0][c0], G[r0][c1]
        t0 = math.acos((arch_y(a.z) / AW) ** (AP / 2))
        t1 = math.pi - math.acos((arch_y(b.z) / AW) ** (AP / 2))
        lip = .955 if ax < 0 else .960
        for c in range(c0 + 1, c1):
            t = lerp(t0, t1, _arch_f(c, c0, cm, c1))
            y = ax - math.copysign(abs(math.cos(t)) ** (2 / AP), math.cos(t)) * AW
            z = ZC + AH * math.sin(t) ** (2 / AP)
            x = lerp(lerp(a.x, b.x, (c - c0) / (c1 - c0)), lip, sm((z - a.z) / .20))
            E, D = Vector((x, y, z)), G[r1][c]
            for r in range(r0, r1):
                f = (r - r0) / (r1 - r0)
                p = E.lerp(D, f)
                p.x = lerp(E.x, D.x, [0, .30, 1][r - r0] if r1 - r0 == 2 else f)          # full at the lip, falling off fast to the body
                G[r][c] = p
            for r in range(r0):
                G[r][c] = None
    # the black lower face: its middle stands forward as a broad wedge, the corners with the fog lamps lie back
    j = CI["HJ"]
    for r, out, end in ((RI["lo"], .008, j + 2), (RI["db"], .013, j + 2), (RI["m0"], .012, j + 2), (RI["m0"] + 1, .010, j + 2), (RI["m1"], .005, j + 2)):
        for c in range(CI["CD"]):
            G[r][c].y -= out if c <= end else -.024 * sm((CI["CD"] - c) / 3) if r > RI["db"] else 0
    for c in range(j + 3, CI["CD"]):
        G[RI["pt"]][c].y += .012 * sm((CI["CD"] - c) / 3)
    return G


def _arch_f(c, c0, cm, c1):
    if c0 == CI["A0"] and c <= cm:                               # in front the bumper's seam comes down where the grid's fourth line is
        k = CI["SC"]
        return .27 * (c - c0) / (k - c0) if c <= k else lerp(.27, .5, (c - k) / (cm - k))
    return .5 * (c - c0) / (cm - c0) if c <= cm else .5 + .5 * (c - cm) / (c1 - cm)


# ---- the cab over the belt -----------------------------------------------------------------------------------------------------
STEPS = (0, .030, .17, .34, .51, .68, .84, .965, 1)               # its rows up to the doors' upper gap
NS = 9                                                           # rows of the side patch; the last cell row is pillar and roof rail
# the screen pillar and the roof's edge: y -> x, z; the doors' upper gap under it
_EX = Mono([(-1.03, .715), (-.80, .694), (-.57, .672), (-.39, .656), (-.15, .647), (.10, .645), (.50, .643), (.90, .634), (.985, .628)])
_EZ = Mono([(-1.03, 1.291), (-.90, 1.379), (-.80, 1.444), (-.57, 1.580), (-.39, 1.662), (-.15, 1.713), (.10, 1.730), (.50, 1.734), (.80, 1.726), (.985, 1.708)])
_DROP = Mono([(-1.03, .0), (-.93, .070), (-.80, .080), (-.57, .062), (-.30, .045), (.0, .036), (.985, .036)])
# where the side's columns meet the edge
_EY = {"CW": -1.03, "CX": -1.012, "DF": -.862, "WT": -.445, "D2": .165, "DP": .165 + .74 * PIL, "D3": .905, "G0": .985}
SC_ = list(range(CI["CW"], CI["G0"] + 1))


def _swell(z0, z1, z):
    """The side windows' outward bow."""
    f = (z - z0) / max(1e-6, z1 - z0)
    return .016 * 4 * f * (1 - f)


def side(G):
    """SIDE[k][i]: k rows from the belt up, i over the columns CW .. G0."""
    bot = [G[NR - 1][c] for c in SC_]
    ey = Mono([(CI[n] if n in CI else CI["CW"] + 1 if n == "CX" else CI["D2"] + 1, y) for n, y in _EY.items()])
    out = [[p.copy() for p in bot]] + [[None] * len(SC_) for _ in range(NS)]
    for i, c in enumerate(SC_):
        y = ey(c)
        E = Vector((_EX(y), y, _EZ(y)))
        D = Vector((_EX(y) + _DROP(y) * .42, y, _EZ(y) - _DROP(y)))
        A = bot[i]
        for k in range(1, NS):
            f = STEPS[k]
            p = A.lerp(D, f)
            if c == CI["G0"]:                                    # the cab's rear corner bows back a little
                p.y += .012 * 4 * f * (1 - f)
            p.x += _swell(A.z, D.z, p.z) * sm((D.z - A.z) / .25)
            out[k][i] = p
        out[NS][i] = E
        if i == 0:
            for k in range(1, NS + 1):
                out[k][i] = A.copy()
    return out


_ZH = Spline(*zip(*[(-2.318, 1.050), (-2.296, 1.088), (-2.25, 1.120), (-2.15, 1.153), (-2.0, 1.184), (-1.8, 1.212), (-1.55, 1.238), (-1.33, 1.260), (-1.165, 1.280)]))
_ZR = Spline(*zip(*[(-.515, 1.682), (-.42, 1.718), (-.30, 1.748), (-.10, 1.778), (.20, 1.802), (.55, 1.814), (.80, 1.809), (.93, 1.795), (1.012, 1.772)]))
_HOOD = Mono([(0, 0), (.04, .20), (.10, .42), (.20, .66), (.35, .84), (.55, .95), (.75, .99), (1, 1)])       # from the edge in
_FLAT = Mono([(0, 0), (.06, .17), (.15, .38), (.30, .63), (.50, .84), (.75, .965), (1, 1)])
_ROOF = Mono([(0, 0), (.04, .20), (.10, .44), (.20, .66), (.40, .87), (.70, .98), (1, 1)])
TC_ = list(range(CI["CD"], CI["G0"] + 1))


def top(G, S):
    """TOP[j][i]: j over the ring's columns CD .. G0, i from the middle out."""
    last = NR - 1
    n = NX
    F = [G[last][i] for i in range(n + 1)]
    edge = {c: G[last][c] for c in range(CI["CD"], CI["CW"] + 1)}
    edge.update({c: S[NS][i] for i, c in enumerate(SC_)})
    ti = [F[i].x / F[n].x for i in range(n + 1)]
    even = [math.sin(math.pi / 2 * i / n) * .35 + .65 * i / n for i in range(n + 1)]
    back = Mono([(CI["CD"], F[0].y - F[n].y), (CI["A0"], -.262), (CI["AX"], -.170), (CI["CW"], -.135), (CI["WT"], -.070), (CI["D2"], 0.0), (CI["G0"], .027)])
    T = []
    for c in TC_:
        E = edge[c]
        if c == TC_[0]:
            T.append([p.copy() for p in F])
            continue
        ym = E.y + back(c)
        if c <= CI["CW"]:
            zm = _ZH(ym)
        elif c <= CI["WT"]:
            a, b = (-1.165, 1.280), (-.515, 1.682)
            f = (ym - a[0]) / (b[0] - a[0])
            zm = lerp(a[1], b[1], f) + .016 * 4 * f * (1 - f)
        else:
            zm = _ZR(ym)
        kf = 1 - sm((E.y - F[n].y) / .55)
        row = []
        for i in range(n + 1):
            t = lerp(even[i], ti[i], kf)
            if i == n:
                row.append(E.copy())
                continue
            bow = 1 - t ** 2.2
            y = lerp(E.y + (ym - E.y) * bow, E.y + (F[i].y - F[n].y) * (ym - E.y) / (F[0].y - F[n].y), kf)
            u = 1 - t
            sc = _HOOD(u) if c <= CI["CW"] else _FLAT(u) if c <= CI["WT"] else _ROOF(u)
            if CI["CW"] < c <= CI["CW"] + 1:
                sc = lerp(_HOOD(u), _FLAT(u), .5)
            z = E.z + (zm - E.z) * sc
            if c < CI["CW"]:                                     # over the lamps the front edge's own fall
                yq = y
                z = lerp(z, max(z, min(_ZH(max(-2.318, yq - .02)), F[i].z + .9 * (y - F[i].y))), kf * .0)
            row.append(Vector((E.x * t, y, z)))
        T.append(row)
    return T


def power(T):
    """The two soft lines along the bonnet: its middle stands a little proud of the flanks."""
    j1 = CI["CW"] - CI["CD"]
    for j in range(1, j1 + 1):
        a = sm(j / 5) * (1 - .25 * sm((j - j1 + 3) / 3))
        for p in T[j]:
            w = lerp(.330, .420, j / j1)
            p.z += .0095 * a * (1 - sm((abs(p.x) - w) / .075 + .5)) - .003 * a


# ---- the cab's back ------------------------------------------------------------------------------------------------------------
def back(S, T):
    """BACK[k][i]: k from the roof's rear edge down to the belt, i from the middle out."""
    n = NX
    R = T[-1]
    B = [[p.copy() for p in R]]
    cy = Mono([(1.284, 1.112), (1.38, 1.106), (1.52, 1.090), (1.66, 1.062), (1.772, 1.012)])
    ti = [R[i].x / R[n].x for i in range(n + 1)]
    for k in range(NS - 1, -1, -1):
        E = S[k][-1]
        zc = lerp(1.284, 1.772, 1 - (NS - k) / NS) if k else E.z + .004
        row = []
        for i in range(n + 1):
            if i == n:
                row.append(E.copy())
                continue
            u = 1 - ti[i]
            q = 1 - max(0.0, 1 - u / .13) ** 2.4                 # the corner, then nearly flat
            z = lerp(E.z, zc, 1 - ti[i] ** 2)
            row.append(Vector((E.x * ti[i] ** .92 if i else 0.0, E.y + (cy(z) - .010 * ti[i] ** 2 - E.y) * q, z)))
        B.append(row)
    return B


_len = {}


def col_s(c, z):
    """Arc length of dense column c along the row of lamps."""
    if not _len:
        k = key_row("wa")
        a = 0.0
        _len[0] = 0.0
        for i in range(1, NC):
            a += math.hypot(k[i].x - k[i - 1].x, k[i].y - k[i - 1].y)
            _len[i] = a
    return _len[int(c)]


def outline(s):
    x, y = LOOPS["wa"].at(s)
    return x, y, 0, 0
