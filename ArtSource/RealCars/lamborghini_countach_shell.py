"""
The outer skin of the mid-engined V12 wedge of the eighties (lamborghini-countach), read off a four-view drawing (213 px a metre, wheelbase
2450) and photographs of the late car with the wide arches. The car is folded out of nearly flat sheets, so the skin is a few patches between
its own lines, each a surface over a plane:
  ring    nose, flank, tail: rows from the foot to the crest line that runs round the whole car
  ftop    the front wing's top, from the bonnet's edge to the crest: the clear lamp and the pop-up lamp lie in it
  hood    the bonnet and the panel behind it
  top     windscreen, roof, rear window, the sunk lid between the two spines
  side    from the crest to the spine: side window, air intake, air box, louvres
Blender axes: Z up, nose -Y, the car's left +X.
"""
import math
from mathutils import Vector
from cargrid import Mono, lerp, sm

AXF, AXR = -1.225, 1.225
WR = .308                                                          # tyre radius
ZC = .290                                                          # the wheel openings' centre
RA = .360                                                          # their radius in the skin; the bolted arches stand inside it
R_LIP = .344                                                       # the bolted arches' own edge

ROWK = ["lo", "si", "st", "rc", "wa", "ar", "fl", "sh", "be"]      # foot, sill's lower and upper edge, crease, waist, the openings' edge, ...
SUB = [1, 2, 2, 1, 2, 2, 2, 3]
RI, _i = {}, 0
for _n, _k in zip(ROWK, SUB + [0]):
    RI[_n] = _i
    _i += _k
NR = _i + 1
NX, M, NK = 6, 7, 7                                                # segments: bonnet, windscreen's slanted foot, crest to spine
NT = NX + M

# ---- the drawing's side view -----------------------------------------------------------------------------------------------------
CREST = Mono([(-2.160, .350), (-2.047, .411), (-1.953, .456), (-1.849, .506), (-1.765, .545), (-1.671, .586), (-1.577, .622), (-1.483, .653), (-1.389, .680),
              (-1.295, .700), (-1.201, .713), (-1.060, .722), (-.850, .722), (-.600, .726), (-.300, .740), (-.070, .762), (.150, .785), (.273, .797), (.470, .815),
              (.680, .834), (.950, .848), (1.200, .845), (1.500, .813), (1.750, .766), (1.944, .714)])
WIDE = Mono([(-2.160, .722), (-2.047, .765), (-1.953, .795), (-1.849, .823), (-1.755, .846), (-1.660, .864), (-1.520, .885), (-1.285, .899), (-1.000, .905), (-.600, .911),
             (-.060, .919), (.500, .927), (1.000, .927), (1.350, .915), (1.620, .901), (1.944, .884)])
CREST_X = Mono([(-2.140, .716), (-2.010, .752), (-1.850, .795), (-1.600, .838), (-1.400, .852), (-1.030, .856), (.300, .866), (1.200, .866), (1.944, .866)])
SPINE_Z = Mono([(-.385, 1.022), (-.200, 1.038), (-.050, 1.045), (.273, 1.047), (.420, 1.040), (.500, 1.030), (.653, 1.004), (1.108, .955), (1.334, .918), (1.756, .838), (1.944, .784)])
SPINE_X = Mono([(-.385, .460), (-.050, .466), (.273, .469), (1.944, .469)])
ROOF_Z = Mono([(-.385, 1.028), (-.200, 1.043), (.000, 1.052), (.420, 1.052)])
LID_Z = Mono([(.470, .885), (.800, .872), (1.108, .845), (1.437, .803), (1.700, .764), (1.944, .722)])
DROP = Mono([(-2.160, .0), (-1.900, .008), (-1.400, .024), (-1.200, .020)])
WF, WC = (.474, -1.211), (.789, -1.060)                            # the windscreen's foot: straight, then slanting back to its corner


def bonnet(x, y):
    """The nose's upper surface: a little lower between the wings."""
    ax = abs(x)
    return CREST(y) - DROP(y) * (1 - sm((ax - .34) / .46)) + .006 * (1 - min(1, ax / .42) ** 2) * sm((y + 2.155) / .2)


def flank(y, z):
    """Half the width at a height: upright to the waist, leaning in above it."""
    lean = min(.058, max(.010, WIDE(y) - CREST_X(y) - .012))           # it never leans in further than the crest line it ends at
    return WIDE(y) - lean * (max(0.0, z - .44) / max(.32, CREST(y) - .44)) ** 2 - .10 * max(0.0, .42 - z)


def skirt(y, k):
    """How far the sill, the chin's ends stand out below the waist."""
    return k * Mono([(-2.15, .010), (-1.90, .024), (-1.57, .062), (-.88, .055), (-.50, .044), (.50, .050), (.86, .078), (1.58, .030), (1.70, .004), (1.95, .0)])(y)


def circ(ax, z, s, r=RA):
    return ax + s * (r if z <= ZC else math.sqrt(max(0, r * r - (z - ZC) ** 2)))


# ---- key columns: name, segments to the next; how each row lies on the flank: (y, z) at the rows, the crest's y ------------------------
Z_LOW = dict(lo=.158, si=.166, st=.300, rc=.342, wa=.354)
D0 = lambda z: lerp(-.718, -1.034, (z - .352) / .372)                 # the door's front edge, its rear edge
_dr = Mono([(.352, -.009), (.596, .169), (.690, .226), (.797, .273)])


def low(ys, zs=None):
    zs = zs or [Z_LOW[k] for k in ROWK[:5]]
    ys = ys if isinstance(ys, (list, tuple)) else [ys] * 5
    return list(zip(ys, zs))


def arch_low(ax, s, zs=None):
    zs = zs or [Z_LOW[k] for k in ROWK[:5]]
    return [(circ(ax, z, s), z) for z in zs]


FRONT_Z = [(.150, .158, .188, .226, .238), (.150, .158, .205, .246, .258), (.150, .158, .228, .276, .288), (.152, .160, .270, .318, .330)]
REAR_Z = (.262, .272, .305, .340, .352)
_line = lambda f: low([f(Z_LOW[k]) for k in ROWK[:5]])
FLANK = [  # name, segments, five low points, (y, z) of the middle row (None: on the opening's circle), the crest's y
    ("K", 2, low([-2.045, -2.095, -2.103, -2.050, -2.112], FRONT_Z[0]), (-2.124, .275), -2.140),
    ("LA0", 3, low(-2.000, FRONT_Z[1]), (-2.005, .325), -2.012),
    ("LA1", 3, low(-1.840, FRONT_Z[2]), (-1.845, .390), -1.850),
    ("PU1", 2, low(-1.690, (.151, .159, .250, .299, .311)), (-1.670, .430), -1.600),
    ("A0", 4, arch_low(AXF, -1, FRONT_Z[3]), (circ(AXF, .450, -1), .450), -1.470),
    ("AX", 4, None, None, -1.225),
    ("A1", 3, arch_low(AXF, 1), (circ(AXF, .450, 1), .450), -1.095),
    ("DF", 3, _line(lambda z: D0(max(z, .352)) if z > .345 else -.735), (D0(.460), .460), -1.034),
    ("P1", 3, low(-.560), (-.600, .470), -.720),
    ("WT", 3, low(-.330), (-.360, .480), -.420),
    ("MD", 3, low(-.130), (-.080, .485), -.070),
    ("DP", 1, _line(lambda z: _dr(z) - .022), (_dr(.490) - .022, .490), .250),       # a hand's breadth of paint on both sides of the door's edge
    ("DR", 1, _line(lambda z: _dr(z)), (_dr(.490), .490), .273),
    ("DQ", 1, _line(lambda z: _dr(z) + .022), (_dr(.490) + .022, .490), .293),
    ("RE", 1, low(.330), (.345, .490), .420),
    ("EN", 3, low(.480), (.500, .490), .500),
    ("B0", 4, arch_low(AXR, -1), (circ(AXR, .450, -1), .450), .800),
    ("BX", 4, None, None, 1.225),
    ("B1", 4, arch_low(AXR, 1, REAR_Z), (circ(AXR, .450, 1), .450), 1.620),
    ("TC", 0, [(1.690, .262), (1.700, .272), (1.735, .305), (1.772, .340), (1.785, .352)], (1.872, .455), 1.944),
]
NAMES = [f[0] for f in FLANK]
CI, _c = {}, NX + NK
for _n, _k, *_r in FLANK:
    CI[_n] = _c
    _c += _k
CI["R0"] = CI["TC"] + NK + NT
CI["SP"] = CI["TC"] + NK
NC = CI["R0"] + 1
KEY = {f[0]: f for f in FLANK}
ARCH = ((AXF, CI["A0"], CI["AX"], CI["A1"], "ar"), (AXR, CI["B0"], CI["BX"], CI["B1"], "ar"))
STEP = [0, .055, .115, .30, .55, .80, .915, 1.0]                      # crest to spine
assert len(STEP) == NK + 1
FOOT = [(.474 * i / NX, -1.211) for i in range(NX)] + [(lerp(WF[0], WC[0], i / M), lerp(WF[1], WC[1], i / M)) for i in range(M + 1)]
LID = [0, .12, .25, .40, .52, .62, .70, .755, .81, .865, .92, .965, .985, 1.0]
assert len(LID) == NT + 1


def in_arch(c):
    return next((a for a in ARCH if a[1] < c < a[3]), None)


def _key(rows, name):
    f = KEY[name]
    return f[2][rows] if f[2] else None


def _mono_cols(vals):
    """[(name, value)] -> f(column)."""
    m = Mono([(CI[n], v) for n, v in vals])
    return lambda c: m(c)


def key_rows(c):
    """(y, z) of the nine key rows of a flank column."""
    out = []
    a = in_arch(c)
    for r in range(5):
        if a:
            out.append(None)
            continue
        lo_, hi_ = (("K", "A0") if c <= CI["A0"] else ("A1", "B0") if c <= CI["B0"] else ("B1", "TC"))
        ns = NAMES[NAMES.index(lo_):NAMES.index(hi_) + 1]
        out.append(tuple(_mono_cols([(n, KEY[n][2][r][d]) for n in ns])(c) for d in (0, 1)))
    if a:
        ax, c0, _m, c1, _r = a
        t0 = math.pi - math.asin((.450 - ZC) / RA)
        t = lerp(t0, math.pi - t0, (c - c0) / (c1 - c0))
        out.append((ax + RA * math.cos(t), ZC + RA * math.sin(t)))
    else:
        lo_, hi_ = (("K", "A0") if c <= CI["A0"] else ("A1", "B0") if c <= CI["B0"] else ("B1", "TC"))
        ns = NAMES[NAMES.index(lo_):NAMES.index(hi_) + 1]
        out.append(tuple(_mono_cols([(n, KEY[n][3][d]) for n in ns])(c) for d in (0, 1)))
    yb = _mono_cols([(n, KEY[n][4]) for n in NAMES])(c)
    zb = CREST(yb)
    ya, za = out[-1]
    h = zb - za
    e = min(.060, .42 * h)
    zs = zb - e
    zf = lerp(za, zs, .45)
    door = D0 if c == CI["DF"] else (lambda z: _dr(z) + .022 * (c - CI["DR"])) if CI["DP"] <= c <= CI["DQ"] else None
    y_at = door or (lambda z: lerp(ya, yb, (z - za) / h))
    if CI["B1"] < c <= CI["TC"]:                                       # the tail's edge: upright above the crease
        k = (c - CI["B1"]) / (CI["TC"] - CI["B1"])
        zf = lerp(zf, .550, k)
        zs = lerp(zs, .652, k)
        out += [(lerp(lerp(ya, yb, .3), 1.948, k), zf), (lerp(lerp(ya, yb, .8), 1.948, k), zs)]
    else:
        out += [(y_at(zf), zf), (y_at(zs), zs)]
    out.append((yb, zb))
    return out


def flank_col(c):
    K = key_rows(c)
    col = [None] * NR
    y_ref = K[5][0]
    X = {}
    for r, q in enumerate(K):
        if q is None:
            continue
        y, z = q
        k = ROWK[r]
        x = flank(y, z)
        if k == "rc":
            x += skirt(y, .06) - .006
        elif k == "st":
            x += skirt(y, .92)
        elif k == "si":
            x = flank(y, .30) + skirt(y, 1.0)
        elif k == "lo":
            x = flank(y, .30) + skirt(y, .55) - .018
        elif k == "be":
            x = CREST_X(y)
        X[r] = Vector((x, y, z))
    if c == CI["K"]:                                                  # the nose's corner
        for r, x in enumerate((.690, .741, .744, .690, .700, .708, .714, .717, .716)):
            X[r].x = x
        for r, (y, z) in ((6, (-2.133, .312)), (7, (-2.138, .336))):
            X[r].y, X[r].z = y, z
    for r in range(len(ROWK) - 1):
        if r not in X or r + 1 not in X:
            continue
        a, b = X[r], X[r + 1]
        for j in range(SUB[r] + 1):
            t = j / SUB[r]
            p = a.lerp(b, t)
            if ROWK[r] in ("wa", "ar", "fl") and c > CI["K"]:
                p.x = flank(p.y, p.z)
            elif ROWK[r] == "sh" and c > CI["K"]:                     # the rounded shoulder
                xq = flank(a.y, b.z - .012)                       # its tangent at the crest is the slope's beyond it
                rise = min(.55, max(0.0, SPINE_Z(b.y) - b.z) / .40) * sm((b.y + 1.1) / .5)
                q = Vector((xq, lerp(a.y, b.y, .7), max(lerp(a.z, b.z, .25), b.z - .002 - (xq - b.x) * rise)))
                p = a * (1 - t) ** 2 + q * (2 * t * (1 - t)) + b * t * t
            col[RI[ROWK[r]] + j] = p
    if len(X) < len(ROWK):
        col[RI["ar"]] = X[5]
    return col


# the nose and the tail across the car: (y, z) per key row at given x
NOSE_EDGE = lambda x: -2.155 + .015 * (abs(x) / .716) ** 2


def nose_col(i):
    """i from the middle to the corner's column."""
    K = flank_col(CI["K"])
    k = i / NX if i <= NX else 1 + (i - NX) / NK
    out = []
    for r in range(NR):
        p = K[r]
        xi = .479 * p.x / .716
        x = xi * k if k <= 1 else lerp(xi, p.x, k - 1)
        out.append(Vector((x, p.y - .015 * (1 - (x / p.x) ** 2), p.z)))
    return out


def tail_col(i):
    """i from the flank's end to the middle: crest to spine, then the lid's edge."""
    E = flank_col(CI["TC"])
    if i <= NK:
        x = lerp(CREST_X(1.944), SPINE_X(1.944), STEP[i])
    else:
        x = SPINE_X(1.944) * LID[NT - (i - NK)]
    top = Vector((x, 1.944, lerp(CREST(1.944), SPINE_Z(1.944), STEP[i]) if i <= NK else lid(x, 1.944)))
    crease = Mono([(0, .535), (.385, .535), (.452, .478), (.52, .484), (.866, .550), (.9, .551)])(x)
    s = x / CREST_X(1.944)
    out = []
    n_fl, n_be = RI["fl"], RI["be"]
    for r in range(NR):
        p = E[r]
        if r >= n_fl:
            t = (p.z - E[n_fl].z) / (E[n_be].z - E[n_fl].z)
            out.append(Vector((p.x * (s if r < NR - 1 else 1) if r < NR - 1 else x, p.y, lerp(crease, top.z, t))))
        else:
            t = (p.z - E[0].z) / (E[n_fl].z - E[0].z)
            z = lerp(E[0].z, crease, t)
            y = lerp(E[0].y, 1.948, (z - E[0].z) / (crease - E[0].z)) if False else p.y
            out.append(Vector((p.x * s, y, z)))
    out[-1] = top
    return out


def ring():
    G = [[None] * NC for _ in range(NR)]
    for c in range(NC):
        col = nose_col(c) if c < CI["K"] else flank_col(c) if c <= CI["TC"] else tail_col(c - CI["TC"])
        for r in range(NR):
            G[r][c] = col[r]
    return G


# ---- the nose's top --------------------------------------------------------------------------------------------------------------
_edge = Mono([(-2.150, .479), (-2.012, .4576), (-1.850, .4325), (-1.600, .394), (-1.380, .360)])
INNER = [("K", (.479, -2.150)), ("LA0", (_edge(-2.016), -2.016)), ("LA1", (_edge(-1.855), -1.855)), ("PU1", (_edge(-1.600), -1.600)), ("A0", (.360, -1.380)), ("AX", WF)]


def inner(c):
    """The wing top's inner edge: the bonnet's side, then the windscreen's foot."""
    if c >= CI["AX"]:
        return FOOT[NX + c - CI["AX"]]
    for (a, p), (b, q) in zip(INNER, INNER[1:]):
        if CI[a] <= c <= CI[b]:
            t = (c - CI[a]) / (CI[b] - CI[a])
            return lerp(p[0], q[0], t), lerp(p[1], q[1], t)


assert CI["DF"] - CI["AX"] == M
WING = [0, .12, .30, .50, .70, .86, .95, 1.0]                         # from the bonnet's edge to the crest


def foot_z(x):
    """The windscreen's foot lies on the nose's surface."""
    x = abs(x)
    return bonnet(x, WF[1] if x <= WF[0] else lerp(WF[1], WC[1], (x - WF[0]) / (WC[0] - WF[0]))) + .002


def ftop(G):
    """FT[c - K][k]: k 0 at the bonnet's edge, NK at the crest."""
    out = []
    for c in range(CI["K"], CI["DF"] + 1):
        x0, y0 = inner(c)
        e = G[NR - 1][c]
        z0 = foot_z(x0) if c >= CI["AX"] else bonnet(x0, y0)
        w = sm((c - CI["A0"]) / (CI["DF"] - CI["A0"]))
        row = []
        for k in range(NK + 1):
            t = lerp(WING[k], 1 - STEP[NK - k], w)
            x, y = lerp(x0, e.x, t), lerp(y0, e.y, t)
            z = bonnet(x, y) + (z0 - bonnet(x0, y0)) * (1 - t) ** 3 + (e.z - bonnet(e.x, e.y)) * t
            row.append(Vector((x, y, z)))
        row[NK] = e.copy()
        if c == CI["K"]:
            row = [G[NR - 1][NX + k].copy() for k in range(NK + 1)]
        out.append(row)
    return out


def hood(G, FT):
    """H[c - K][i]: i from the middle to the wing's inner edge; from A0 on it is the panel before the windscreen."""
    out = []
    for c in range(CI["K"], CI["AX"] + 1):
        e = FT[c - CI["K"]][0]
        row = []
        for i in range(NX + 1):
            t = i / NX
            y = e.y - (.005 * (1 - t * t) if c < CI["LA0"] else 0)
            z = bonnet(e.x * t, y) if c < CI["AX"] else foot_z(e.x * t)
            row.append(Vector((e.x * t, y, z)))
        row[NX] = e.copy()
        if c == CI["K"]:
            row = [G[NR - 1][i].copy() for i in range(NX + 1)]
        out.append(row)
    return out


# ---- windscreen, roof, lid -----------------------------------------------------------------------------------------------------------
def lid(x, y):
    """The sunk middle between the spines, its sides rising to them."""
    xs = SPINE_X(y)
    t = max(0.0, (abs(x) / xs - .70) / .30)
    return LID_Z(y) + (SPINE_Z(y) - LID_Z(y)) * t


def spine(c):
    """The line from the windscreen's corner over the roof's edge to the tail."""
    a, b = CI["DF"], CI["WT"]
    if c <= b:
        t = (c - a) / (b - a)
        return Vector((lerp(WC[0], .460, t), lerp(WC[1], -.385, t), lerp(foot_z(WC[0]), SPINE_Z(-.385), t) + .010 * 4 * t * (1 - t)))
    y = _mono_cols([(n, -.385 if n == "WT" else KEY[n][4]) for n in NAMES if CI[n] >= b])(c)
    return Vector((SPINE_X(y), y, SPINE_Z(y)))


def top(G, FT, H):
    """T[c - DF][i], i from the middle to the spine."""
    out = []
    a, b, re = CI["DF"], CI["WT"], CI["RE"]
    foot = [H[-1][i] for i in range(NX + 1)] + [FT[CI["AX"] - CI["K"] + j][0] for j in range(1, M + 1)]
    f0 = [p.x / WC[0] for p in foot]
    for c in range(a, CI["TC"] + 1):
        e = spine(c)
        row = []
        for i in range(NT + 1):
            if c <= b:                                                 # flat glass, a trace of a crown
                t = (c - a) / (b - a)
                x1 = .460 * f0[i]
                h = Vector((x1, -.385 - .012 * (1 - f0[i] ** 2), lerp(ROOF_Z(-.385), SPINE_Z(-.385), f0[i] ** 3)))
                p = foot[i].lerp(h, t)
                p.z += 4 * t * (1 - t) * .010
            elif c <= re:
                k = (c - b) / (re - b)
                f = lerp(f0[i], LID[i], sm(k))
                p = Vector((e.x * f, e.y, lerp(ROOF_Z(e.y), e.z, f ** 3)))
            else:
                p = Vector((e.x * LID[i], e.y, lid(e.x * LID[i], e.y)))
            row.append(p)
        row[NT] = e.copy()
        if c == a:
            row = [p.copy() for p in foot]
        if c == CI["TC"]:
            row = [G[NR - 1][CI["R0"] - i].copy() for i in range(NT + 1)]
        out.append(row)
    return out


def side(G, FT, T):
    """W[k][c - DF]: k 0 at the crest, NK at the spine."""
    out = [[None] * (CI["TC"] - CI["DF"] + 1) for _ in range(NK + 1)]
    for c in range(CI["DF"], CI["TC"] + 1):
        a, b = G[NR - 1][c], T[c - CI["DF"]][NT]
        for k in range(NK + 1):
            t = STEP[k]
            p = a.lerp(b, t) + Vector((.75, 0, .66)) * (.007 * 4 * t * (1 - t) * min(1, (b - a).length / .3))
            out[k][c - CI["DF"]] = p
        if c == CI["DF"]:
            for k in range(NK + 1):
                out[k][0] = FT[-1][NK - k].copy()
        if c == CI["TC"]:
            for k in range(NK + 1):
                out[k][-1] = G[NR - 1][CI["TC"] + k].copy()
    return out
