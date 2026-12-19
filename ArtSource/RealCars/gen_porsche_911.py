"""
The rear-engined coupe ("911", the air-cooled Carrera of about 1990): round lamps on tall front wings with the bonnet
low between them, one roof line from the screen to the tail, wide rear wings, a red band across the tail.
No lettering, emblems or plates. Built for Unity (ARABA_MODELI_TEKNIK.md) from carskin.py surfaces plus carparts.py /
carwheels.py.

  blender -b --python gen_porsche_911.py -- <out .blend>

Blender: Z up, front -Y, car's left +X, metres, ground Z=0.

Body: the top-view outline (the Guide) is the body at its widest line (the bumpers' upper edge). Above it the skin is
ONE height field seen from two sides: the side patch's upper rows are samples of it along the outline's normal, the
top patch is the field itself, so wings, shoulders, nose and tail roll over without an edge. Only the cabin (glass
to the roof rail) and the lamps' flat seat are drawn as sections of their own.
"""
import bpy, bmesh, math, sys, os
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import carparts as cp
import carwheels as cw
import carskin as sk
import carheadlamps_classic as cl
import cartaillamps_classic as tc
from carparts import Geo, lerp, lin, clamp, smooth01
from carskin import Pchip, Region, Line
from mathutils import Vector


NAME = "porsche-911"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None

cp.reset()
cp.materials(CarPaint=((0.60, 0.030, 0.026), 0.30, 0.30),
             Seat=((0.050, 0.050, 0.055), 0.0, 0.70),
             TrimGrey=((0.045, 0.047, 0.050), 0.0, 0.65))

AXF, AXR = -1.165, 1.107  # wheelbase 2.272
TF, TR = 0.690, 0.687
WR = 0.316
W_F, W_R = 0.205, 0.245
RA_F, RA_R = WR + 0.036, WR + 0.040
YN, YT = -2.045, 2.205  # bounding box ends
Y_PIPE = 2.180
X_PIPE, Z_PIPE = -0.455, 0.272  # CarFx.ExhaustLocations
X_MIRROR = 0.905  # bounding box width
HW = 0.826
RGN, RGT = 0.230, 0.300
LIP = -0.022
X_IN = 0.49

WID = Pchip([YN, -1.815, AXF, -0.60, 0.00, 0.42, 0.70, AXR, 1.505, 1.935, YT],
            [0.775, 0.785, 0.800, 0.778, 0.773, 0.778, 0.795, HW, 0.815, 0.782, 0.745])


def outline(x, y):
    k = x / HW
    y2 = y + 0.050 * k * k * smooth01((YN + 0.28 - y) / 0.28) - 0.055 * k * k * smooth01((y - YT + 0.34) / 0.34)
    return x * WID(clamp(y, YN, YT)) / HW, y2


G = sk.Guide([outline(p.x, p.y) for p in sk.arc_path([(0, YN), (HW, YN), (HW, YT), (0, YT)], [RGN, RGT], 0.004)])
G.T[0], G.T[-1] = (1.0, 0.0), (-1.0, 0.0)
assert np.all(np.diff(G.P[:, 1]) > -1e-9), "outline folds back"
U = G.U
uy, ux = G.u_of_y, G.u_front
UN = ux((HW - RGN) * WID(YN) / HW - 0.004)
UT = U - G.u_rear((HW - RGT) * WID(YT) / HW - 0.004)

ZB = Pchip([-2.22, -1.89, -1.59, -1.00, 0.90, 1.505, 1.90, 2.12, 2.38], [0.205, 0.205, 0.188, 0.185, 0.185, 0.200, 0.260, 0.300, 0.300])
ZW = Pchip([-2.22, YN, -1.76, AXF, -0.50, 0.40, AXR, 1.865, YT, 2.38], [0.505, 0.505, 0.530, 0.560, 0.575, 0.585, 0.620, 0.600, 0.575, 0.575])
Z7, A7D, TUM = 0.872, 0.060, 0.487  # the belt, the shoulder's width along the doors, the side glass's lean
Y_K0, Y_K1 = -0.72, -0.62  # front wing -> cabin
Y_Q0, Y_Q1 = 1.00, 1.10  # cabin -> rear wing

# front: wing crest ZE, bonnet centre ZC (its crown CRB), the wing's inner flank from XV up to XC
ZE = Pchip([-2.22, YN, -1.885, -1.59, AXF, -0.90, Y_K0, Y_K1, -0.56, 0.20], [0.725, 0.745, 0.785, 0.808, 0.838, 0.854, 0.865, 0.870, Z7, Z7])
ZC = Pchip([-2.22, YN, -1.83, -1.61, AXF, -0.90, -0.72, -0.50, 0.20], [0.555, 0.590, 0.645, 0.705, 0.778, 0.815, 0.838, 0.858, 0.870])
CRB = Pchip([-2.12, -1.85, AXF, -0.75, -0.55, 0.20], [0.004, 0.008, 0.014, 0.014, 0.010, 0.010])
XC = Pchip([-2.12, -1.90, -1.76, AXF, -0.90, -0.70, -0.56, 0.20], [0.545, 0.545, 0.575, 0.600, 0.645, 0.690, 0.712, 0.712])
XV = Pchip([-2.12, -1.90, -1.76, AXF, -0.90, -0.70, -0.56, 0.20], [0.370, 0.370, 0.385, 0.440, 0.500, 0.550, 0.600, 0.600])
# rear: shoulder top ZSH, the roof rail falling to it Z9, the glass's foot A7 inboard of the outline
ZSH = Pchip([-0.80, 1.12, 1.30, 1.505, 1.73, 1.955, YT, 2.48], [Z7, Z7, 0.866, 0.852, 0.832, 0.808, 0.785, 0.750])
Z9 = Pchip([-0.80, 0.30, 0.42, 0.55, 0.70, 0.85, 0.95, 1.02, 1.12, 1.30, 1.505, 1.73, 1.955, YT, 2.48],
           [1.268, 1.268, 1.262, 1.235, 1.172, 1.075, 0.975, 0.890, Z7, 0.866, 0.852, 0.832, 0.808, 0.785, 0.750])
A7 = Pchip([-0.80, 0.30, 0.42, 0.55, 0.70, 0.85, 0.95, 1.02], [A7D, A7D, 0.062, 0.066, 0.078, 0.106, 0.136, 0.151])


def a9(y):
    return A7(y) + TUM * (Z9(y) - ZSH(y))


_ys = [-0.80, 0.30, 0.42, 0.55, 0.70, 0.85, 0.95, 1.02]
XA = Pchip(_ys + [1.12, 1.30, 1.505, 1.73, 1.955, YT, 2.48], [WID(y) - a9(y) for y in _ys] + [0.662, 0.650, 0.625, 0.590, 0.555, 0.520, 0.500])
S_CHEEK = 1.5
ZP = Pchip([-1.60, -0.80, -0.35, -0.20, -0.08, 0.04, 0.16, 0.30, 0.45, 0.60, 0.80, 1.00, 1.20, 1.40, 1.62, 1.84, 2.065, 2.18, 2.48],
           [0.228, 0.788, 1.103, 1.196, 1.254, 1.292, 1.310, 1.311, 1.300, 1.281, 1.243, 1.188, 1.120, 1.045, 0.968, 0.893, 0.824, 0.792, 0.690])


def keys(tbl):
    """[(u, v)] from rows keyed by y ('y', v), by x along the nose ('x', v) or by u itself."""
    return zip(*[((uy(k[1]) if k[0] == 'y' else ux(k[1]) if k[0] == 'x' else k[1]), v) for k, v in tbl])


XL, ZL, RL, RB = 0.550, 0.660, 0.084, 0.012  # head lamp: centre, lens radius, ring's width
# the roll's width inboard of the outline, and how far up it the side patch goes (the edge between the patches)
ROLL = Pchip(*keys([(('u', 0.0), 0.140), (('x', 0.40), 0.150), (('x', XL), 0.155), (('y', -1.76), 0.210), (('y', AXF), 0.200), (('y', -0.90), 0.144),
                    (('y', Y_K0), 0.086), (('y', Y_K1), 0.062), (('y', -0.56), A7D), (('y', 0.30), A7D), (('y', 0.42), 0.062), (('y', 0.55), 0.066),
                    (('y', 0.70), 0.078), (('y', 0.85), 0.106), (('y', 0.95), 0.136), (('y', 1.02), 0.151), (('y', 1.12), 0.164), (('y', 1.30), 0.175),
                    (('y', 1.505), 0.190), (('y', 1.73), 0.190), (('y', 1.865), 0.160), (('u', U - UT), 0.150), (('u', U), 0.150)]))
EDGE = Pchip(*keys([(('u', 0.0), 0.100), (('u', UN), 0.090), (('y', -1.875), 0.075), (('y', -1.76), 0.075), (('y', Y_K0), 0.068), (('y', Y_K1), 0.058),
                    (('y', -0.56), A7D - 0.004), (('y', 0.30), A7D - 0.004), (('y', 0.42), 0.058), (('y', 0.55), 0.062), (('y', 0.70), 0.074),
                    (('y', 0.85), 0.102), (('y', 0.95), 0.132), (('y', Y_Q0), 0.143), (('y', Y_Q1), 0.125), (('y', 1.25), 0.090), (('y', 1.865), 0.070),
                    (('u', U - UT), 0.105), (('u', U), 0.105)]))
# the roll's fullness: .5 a quarter ellipse (upright at the outline), 1 a parabola (leaning back from it: nose and tail)
FULL = Pchip([0.0, ux(0.30), ux(0.50), uy(1.56), uy(1.93), U], [1.0, 1.0, 0.5, 0.5, 0.75, 0.75])
GP, GT = G.P, G.T
G_ZW = np.array([ZW(y) for y in GP[:, 1]])
G_ROLL = np.array([ROLL(s) for s in G.s])
G_EDGE = np.array([EDGE(s) for s in G.s])
G_FULL = np.array([clamp(FULL(s), 0.5, 1.0) for s in G.s])
K_EDGE = 0.6
_memo = [None, None]


def edge(ax, y):
    """(distance inboard of the outline, the nearest outline point's index)."""
    if _memo[0] == (ax, y):
        return _memo[1]
    dx, dy = ax - GP[:, 0], y - GP[:, 1]
    i = int(np.argmin(dx * dx + dy * dy))
    r = (dy[i] * GT[i, 0] - dx[i] * GT[i, 1], i)
    _memo[0], _memo[1] = (ax, y), r
    return r


def rise(q, e=0.5):
    return 0.0 if q <= 0.0 else 1.0 if q >= 1.0 else (1.0 - (1.0 - q) ** 2) ** e


def smin(a, b, r):
    h = clamp(0.5 + 0.5 * (b - a) / r, 0.0, 1.0)
    return lerp(b, a, h) - r * h * (1.0 - h)


def smax(a, b, r):
    return -smin(-a, -b, r)


def front(x, y):
    """Bonnet and front wings: the field ahead of the screen."""
    ax = abs(x)
    d, i = edge(ax, y)
    yy = min(y, 0.20)
    xv = XV(yy)
    zc = ZC(yy) - CRB(yy) * min(ax / xv, 1.0) ** 2
    t = clamp((ax - xv) / (XC(yy) - xv), 0.0, 1.0)  # the flank: steep at the bonnet's edge beside the lamp, an S further back
    dc = zc + (ZE(yy) - zc) * lerp(1.0 - (1.0 - t) ** 2.2, smooth01(t), smooth01((yy + 1.89) / 0.36))
    return G_ZW[i] + (dc - G_ZW[i]) * rise(d / G_ROLL[i], G_FULL[i])


def roof(ax, y):
    bow = 0.06 * (ax / 0.62) ** 2 * (1.0 - smooth01((y + 0.10) / 0.40))
    r = smooth01((y - 0.85) / 0.45)
    c4 = lerp(lerp(0.18, 0.34, smooth01((y + 0.45) / 0.45)), 0.10, r)
    return ZP(y - bow) - lerp(0.056, 0.050, r) * ax * ax - c4 * ax ** 4


def rear(x, y):
    """Cabin, tail and rear wings: the roof, cut off at the sides by the cheek (the pillars' and sail panels' lean),
    standing on the shoulders, the whole rolled down to the outline."""
    ax = abs(x)
    d, i = edge(ax, y)
    t = smooth01((y - 0.90) / 0.40)
    h = smin(roof(ax, y), Z9(y) + lerp(1.5, 1.3, t) * (XA(y) - ax), lerp(0.04, 0.08, t))
    h = smax(h, ZSH(y) - 3.0 * max(0.0, 0.50 - y), lerp(0.03, 0.08, t))
    return G_ZW[i] + (h - G_ZW[i]) * rise(d / G_ROLL[i], G_FULL[i])


def guard(x, y):
    """Lifts the top patch's field outboard of the patches' common edge, so the section meets it there and nowhere else."""
    d, i = edge(abs(x), y)
    return max(0.0, K_EDGE * (G_EDGE[i] - d), 0.02 - d)


def t_low(x, y):
    return front(x, y) + guard(x, y) - 2.5 * max(0.0, y)


def t_can(x, y):
    return rear(x, y) + guard(x, y)


SIDE = Pchip([0.0, UN, uy(-1.76), uy(1.865), U - UT, U], [0.0, 0.0, 1.0, 1.0, 0.0, 0.0])


def lower(u):
    """Rows 0-4, sill to the widest line: the sides roll in under the sill, the bumpers stand upright over a chin."""
    y = G.at(u)[1]
    zb, zw, s = ZB(y), ZW(y), clamp(SIDE(u), 0.0, 1.0)
    t = [lerp(b, a, s) for a, b in ((0.090, 0.045), (0.055, 0.015), (0.026, 0.0), (0.007, 0.0))]
    return [(zb, t[0]), (zb + 0.030, t[1]), (zb + 0.110, t[2]), (0.5 * (zb + 0.110 + zw), t[3]), (zw, 0.0)]


FR = (0.10, 0.30, 0.55, 0.80, 1.00)


def rolled(u, f):
    """Rows 5-9 on the field f along the outline's normal as far as EDGE, then on up steeper than it."""
    x, y, tx, ty = G.at(u)
    e = EDGE(u)
    rows = lower(u) + [(f(x - ty * k * e, y + tx * k * e), k * e) for k in FR]
    z9 = rows[-1][0]
    return rows + [(z9 + 0.12, e + 0.03), (z9 + 0.45, e + 0.12)]


TILT = math.radians(29.0)
Y_LAMP = G.at(ux(XL))[1] + 0.085


def seat(u):
    """The wing's roll round the lamp, cut off by the lamp's seat: one plane facing straight ahead and leaning back,
    wherever that lies inside the roll."""
    x, y, tx, ty = G.at(u)
    rows = rolled(u, front)
    return rows[:5] + [(z, max(a, (Y_LAMP + (z - ZL) * math.tan(TILT) - y) / tx)) for z, a in rows[5:]]


def cabin(u):
    """5-6 the shoulder, 7 the foot of the glass, 9 the roof rail, the flat glass between and on past it."""
    y = G.at(u)[1]
    zw, z7, a7, z9 = ZW(y), ZSH(y), A7(y), Z9(y)
    rows = lower(u) + [(zw + (z7 - zw) * rise(q), q * a7) for q in (0.30, 0.65)]
    return rows + [(z7, a7), (0.5 * (z7 + z9), a7 + 0.5 * TUM * (z9 - z7)), (z9, a7 + TUM * (z9 - z7)), (z9 + 0.15, a7 + TUM * (z9 - z7 + 0.15)),
                   (z9 + 0.40, a7 + TUM * (z9 - z7 + 0.40))]


X_S0, X_F0 = 0.440, 0.395
uS0, uS1, uF0, uK0, uK1, uQ0, uQ1 = ux(X_S0), uy(-1.76), ux(X_F0), uy(Y_K0), uy(Y_K1), uy(Y_Q0), uy(Y_Q1)
GAPS = ((uF0, uS0), (uK0, uK1), (uQ0, uQ1))  # where one kind of section turns into the next
US = [u for u in sk.stations(G, 0.062, 0.025, at=(uF0, uS0, uS1, uK0, uK1, uQ0, uQ1, U - UT)) if not any(a + 1e-6 < u < b - 1e-6 for a, b in GAPS)]


def kind(u):
    return 'f' if u <= uF0 + 1e-6 else 's' if u <= uS1 + 1e-6 else 'f' if u <= uK0 + 1e-6 else 'c' if u <= uQ0 + 1e-6 else 'r'


# a section at every station of the edge, so the edge stands on the field itself
SECT = [(u, kind(u)) for u in US]
side = sk.Side(G, [(u, rolled(u, front) if k == 'f' else rolled(u, rear) if k == 'r' else seat(u) if k == 's' else cabin(u)) for u, k in SECT],
               kinks={7: [(0.0, 0.0), (uK0, 0.0), (uK1, 1.0), (uQ0, 1.0), (uQ1, 0.0), (U, 0.0)], 9: [(0.0, 1.0), (U, 1.0)]})

SETBACK = Pchip([0.0, uF0, uS0, ux(0.70), uy(-1.875), uK0, uK1, uy(-0.30), uy(0.00), uy(0.42), uy(0.70), uQ0, uQ1, U],
                [0.012, 0.012, 0.022, 0.022, 0.012, 0.012, 0.014, 0.018, 0.018, 0.018, 0.016, 0.014, 0.012, 0.012])
ZROWS = [0.230, 0.270, 0.310, 0.350, 0.390, 0.430, 0.470, 0.510, 0.545, 0.580, 0.615, 0.650, 0.685, 0.720, 0.755, 0.790, 0.825, 0.860, 0.900,
         0.960, 1.020, 1.080, 1.140, 1.200]
sh = sk.Shell(side, t_low, t_can, US, SETBACK, k=3, zrows=ZROWS, top_step=0.062, top_w=0.9)
Y_COWL = sh.feet[0]
Y_PIL = G.at(sh.kinks[0])[1]  # the screen pillar's foot
uAF, uAR = uy(AXF), uy(AXR)


def zt(y):
    return sh.z_top(uy(y))


def zg(y):
    """The foot of the side glass."""
    return side.zf[7](uy(y))


def SV(pts):
    """Side view (y, z) -> the side patch's (u, z)."""
    return [(uy(p[0]), p[1]) for p in pts]


def tr(a0, z0, a1, z1, r=0.012):
    """A rounded rectangle on the tail, by distance from the tail's centre line."""
    return sk.rrect(U - a1, z0, U - a0, z1, r)


def arch(uc, r, n=44, a0=-42.0, a1=222.0):
    return sk.ring((uc, WR), r, n, a0, a1)


def band(y0, y1, lo, m, r=0.0, step=0.04):
    """A side window's outline: from 'lo' over the glass's foot to 'm' under the roof rail / the screen pillar."""
    ys = list(np.arange(y0, y1 - 1e-6, step)) + [y1]
    n = len(ys)
    pts = [(y, zg(y) + lo) for y in ys] + [(y, zt(y) - m) for y in reversed(ys)]
    if r > 0:
        rr = [0.0] * (2 * n)
        for k in (0, n - 1, n, 2 * n - 1):
            rr[k] = r
        pts = [(p.x, p.y) for p in sk.round_poly(pts, rr, 3)]
    return pts


def scan(f, a, b, step=0.004):
    y = a
    while (y < b if step > 0 else y > b) and not f(y):
        y += step
    return y


def u_at(x, z, lo=ux(0.30), hi=uy(-1.82)):
    """u where the side patch at height z stands at x (round the nose)."""
    for _ in range(40):
        mid = 0.5 * (lo + hi)
        if side.P(mid, z).x < x:
            lo = mid
        else:
            hi = mid
    return 0.5 * (lo + hi)


def lamp_ring(r, n=36):
    """A true circle on the lamp's seat."""
    return [(u_at(XL + r * math.cos(t), ZL + r * math.sin(t) * math.cos(TILT)), ZL + r * math.sin(t) * math.cos(TILT))
            for t in [2 * math.pi * k / n for k in range(n)]]


for y in lin(-2.0, 2.0, 21):
    print("LINE y %6.2f  edge z %.3f  half width at .30 %.3f at the widest %.3f at the edge %.3f  top at x 0 %.3f .3 %.3f .5 %.3f .65 %.3f" % (
        y, zt(y), side.P(uy(y), 0.30).x, side.P(uy(y), ZW(y)).x, side.P(uy(y), zt(y)).x, sh.top.z(0.0, y), sh.top.z(0.3, y), sh.top.z(0.5, y),
        sh.top.z(0.65, y)))
print("NOSE top z %.3f  TAIL top z %.3f  cowl y %.3f  pillar foot y %.3f  UN %.3f UT %.3f U %.3f" % (sh.z_top(0.0), sh.z_top(U), Y_COWL, Y_PIL, UN, UT, U))
for nm, uc, yc, ra in (("front", uAF, AXF, RA_F), ("rear", uAR, AXR, RA_R)):
    worst = min(min(sh.top.z(x, yc + dy) for x in (X_IN, 0.56, 0.64, 0.72)) for dy in lin(-ra, ra, 9)) - (WR + ra)
    print("ARCH %s: its top at z %.3f, the edge there %.3f, the upper surface at least %.3f over the wheel house" % (nm, WR + ra, sh.z_top(uc), worst))
RING = lamp_ring(RL + RB)
_p = [side.P(u, z) for u, z in RING]
print("HEADLAMP centre x %.3f y %.3f z %.3f, ring off its plane by %.1f mm at most, under the wing's edge by %.3f at least" % (
    XL, Y_LAMP, ZL, 1000 * max(abs(p.y - (Y_LAMP + (p.z - ZL) * math.tan(TILT))) for p in _p), min(sh.z_top(u) - z for u, z in RING)))
uL = u_at(XL, ZL)
HEAD = cl.Unit(side, lamp_ring(RL), depth=0.085, seat=0.003, crown=0.002, dome=0.018, margin=0.010, flutes=dict(dir="v", pitch=0.014, amp=0.0020),
               gap=0.004, gasket=0.005, wall="LampSilver", edge=0.018, name=NAME + " head", panel="body_panel_headlamp_{s}")
HEAD.bezel(RB, 0.007, mat="CarPaint")
HEAD.reflector(uL, ZL, w=2.0 * (RL - 0.0085), depth=0.70 * RL, flange=0.004, bulb=0.18 * RL)
TURN = cl.Unit(side, sk.rrect(0.520, 0.378, 0.745, 0.440, 0.008), seat=0.002, crown=0.0025, margin=0.006, flutes=dict(dir="v", pitch=0.012, amp=0.0015),
               gap=0.003, lens="LensAmber", lens_tag="TurnFront", name=NAME + " turn", depth=0.026,
               panel="body_panel_bumper_front_lamps")     # in the bumper, goes with it (solid lens: the shallow housing does not show)

Z_T0, Z_T1 = 0.630, 0.742
TAIL_LVL = -0.003
TAILS = tc.cluster(side, [(tr(0.598, Z_T0, 0.735, Z_T1, 0.006), "LensAmber", "TurnRear"), (tr(0.448, Z_T0, 0.592, Z_T1, 0.006), "LensRed", "Brake"),
                          (tr(0.384, Z_T0, 0.442, Z_T1, 0.006), "LensWhite", "Reverse")],
                   gap=0.003, gap_mat="Trim", base=TAIL_LVL, seat=0.003, crown=0.0015, margin=0.006, depth=0.034, name=NAME + "_tail")

Y_D0, Y_D1, Y_BP = -0.745, 0.405, 0.415
Y_DLO = scan(lambda y: zt(y) - 0.012 - zg(y) - 0.004 > 0.012, Y_K1, 0.2)
Y_GA = scan(lambda y: zt(y) - 0.024 - zg(y) - 0.018 > 0.045, Y_K1, 0.2)
Y_GQ = scan(lambda y: zt(y) - 0.024 - zg(y) - 0.018 > 0.028, Y_Q0, 0.5, -0.004)
Y_DLQ = scan(lambda y: zt(y) - 0.012 - zg(y) - 0.004 > 0.010, Y_Q0, 0.5, -0.004)
print("WINDOWS band y %.3f .. %.3f, glass y %.3f .. %.3f; rail z %.3f at the door" % (Y_DLO, Y_DLQ, Y_GA, Y_GQ, zt(0.2)))


def door_outline():
    top = [(y, belt_run(y)) for y in np.linspace(Y_D1, Y_D0, 22)]
    door = sk.round_poly([(Y_D0, 0.300), (Y_D1, 0.300)] + top, [0.04, 0.04, 0.03] + [0] * 20 + [0.03], 3)
    return [(p.x, p.y) for p in door]


def bumper_groove(front):
    """The bumper's shut line along its upper edge (the widest line), from the centre line into the arch's lip."""
    us = np.linspace(-0.20, uy(AXF - 0.280), 16) if front else np.linspace(uy(AXR + 0.215), U + 0.20, 16)
    return [(u, side.zf[4](u) + 0.006) for u in us]


def bumper_path(front):
    """The bumper's cut: its shut line, then down the inner edge of the arch's lip (the lip's lower part goes with it)."""
    g = bumper_groove(front)
    uc, ra = (uAF, RA_F) if front else (uAR, RA_R)
    r = ra + 0.026
    if not front:
        g = g[::-1]
    zg_ = lambda u: float(np.interp(u, [p[0] for p in sorted(g)], [p[1] for p in sorted(g)]))
    lo, hi = (95.0, 179.0) if front else (1.0, 85.0)
    for _ in range(50):         # where the shut line meets the lip's inner edge
        m = 0.5 * (lo + hi)
        u, z = uc + r * math.cos(math.radians(m)), WR + r * math.sin(math.radians(m))
        if (z > zg_(u)) == front:
            lo = m
        else:
            hi = m
    ac = 0.5 * (lo + hi)
    pc = (uc + r * math.cos(math.radians(ac)), WR + r * math.sin(math.radians(ac)))
    g = [p for p in g if (p[0] < pc[0] - 0.002 if front else p[0] > pc[0] + 0.002)]
    angs = [-42.0 + 264.0 * i / 44 for i in range(45)]
    ring = [(uc + r * math.cos(math.radians(a)), WR + r * math.sin(math.radians(a))) for a in (angs if front else reversed(angs))
            if (a > ac + 0.5 if front else a < ac - 0.5)]
    return g + [pc] + ring


def belt_run(y):
    """The door's upper edge: under the belt, under the wing's edge ahead of the screen."""
    return min(ZSH(y), zt(y)) - 0.016


def side_regions(left):
    R, L = [], []
    us, zf = sh.us, side.zf
    L.append(Line([(u, zf[7](u)) for u in us if uK1 <= u <= uQ0 and sh.z_top(u) > zf[7](u) + 0.03], sharp=True, step=0.3))
    for uc, ra, lv in ((uAF, RA_F, 0.006), (uAR, RA_R, 0.010)):
        R.append(Region(arch(uc, ra + 0.050), inner=arch(uc, ra + 0.026), level=lv, sharp=(False, False), step=0.2, name="lip"))
        R.append(Region(arch(uc, ra + 0.012), inner=arch(uc, ra), level=LIP, hole=True, step=0.2, name="arch"))
    ys = list(np.linspace(AXF + RA_F + 0.075, AXR - RA_R - 0.075, 12))
    R.append(Region(SV([(y, ZB(y) + 0.020) for y in ys] + [(y, 0.275) for y in reversed(ys)]), level=0.010, ramp=0.012, step=0.2, name="skirt"))
    R.append(Region(SV(sk.rrect(-0.815, 0.598, -0.770, 0.618, 0.006)), level=0.002, ramp=0.003, mat="LensAmber", ramp_mat="Trim", name="repeater"))
    R += HEAD.regions()
    R.append(Region(sk.rrect(-0.30, 0.228, 0.300, 0.292, 0.012), level=-0.030, ramp=0.008, mat="GrilleDark", ramp_mat="Trim", name="intake"))
    R.append(Region(sk.rrect(0.345, 0.232, 0.560, 0.288, 0.012), level=-0.024, ramp=0.008, mat="GrilleDark", ramp_mat="Trim", name="duct"))
    R.append(Region(sk.rrect(0.300, 0.372, 0.512, 0.446, 0.010), level=-0.012, ramp=0.006, mat="Trim", ramp_mat="Trim", name="fog_seat"))
    R.append(Region(sk.rrect(0.316, 0.384, 0.498, 0.434, 0.008), level=-0.008, ramp=0.003, mat="LensWhite", ramp_mat="ChromeDark", name="fog"))
    R += TURN.regions()
    R.append(Region(SV(band(Y_DLO, Y_DLQ, 0.004, 0.012)), level=-0.002, ramp=0.002, mat="Trim", ramp_mat="Trim", name="dlo"))
    R.append(Region(SV(band(Y_GA, Y_BP - 0.022, 0.018, 0.024, r=0.02)), level=-0.005, ramp=0.003, mat="Glass", ramp_mat="Rubber", name="glass_door"))
    R.append(Region(SV(band(Y_BP + 0.022, Y_GQ, 0.018, 0.024, r=0.02)), level=-0.005, ramp=0.003, mat="Glass", ramp_mat="Rubber", name="glass_quarter"))
    R.append(Region(tr(-0.30, Z_T0 - 0.010, 0.748, Z_T1 + 0.010, 0.012), level=TAIL_LVL, ramp=0.003, mat="Trim", ramp_mat="Trim", name="panel"))
    for un in TAILS:
        R += un.regions()
    R.append(Region(tr(-0.30, Z_T0, 0.378, Z_T1, 0.006), level=TAIL_LVL + 0.0015, ramp=0.002, mat="LensRed", ramp_mat="Trim", name="Brake"))
    R.append(Region(tr(-0.30, 0.392, 0.270, 0.530, 0.014), level=-0.008, ramp=0.008, sharp=(False, True), name="recess"))
    if not left:
        R.append(Region(tr(-X_PIPE - 0.075, 0.10, -X_PIPE + 0.075, Z_PIPE + 0.058, 0.03), level=-0.020, ramp=0.006, hole=True, ramp_mat="TrimGrey", name="pipe"))
    GR, GL = [], []
    paths = [(SV(door_outline()), True), (bumper_groove(True), False), (bumper_groove(False), False)]
    if left:
        paths.append((SV(sk.rrect(-0.975, 0.690, -0.855, 0.762, 0.022)), True))
    for path, closed in paths:
        rg, ln = sk.groove(path, closed=closed)
        GR += rg
        GL += ln
    return R + GR, L + GL


def sym(half):
    half = [(max(0.0, float(p[0])), float(p[1])) for p in half]
    half[0], half[-1] = (0.0, half[0][1]), (0.0, half[-1][1])
    return half + [(-x, y) for x, y in reversed(half) if x > 1e-6]


def screen(e1, e2, xs_of, r=0.05):
    """A screen's outline between two edges y = e(x) and its sides x = xs_of(y)."""
    x1 = x2 = 0.5
    for _ in range(12):
        x1 = xs_of(e1(x1))
        x2 = xs_of(e2(x2))
    pts = [(x, e1(x)) for x in np.linspace(0.0, x1, 7)]
    pts += [(xs_of(y), y) for y in np.linspace(e1(x1), e2(x2), 7)[1:-1]]
    pts += [(x, e2(x)) for x in np.linspace(x2, 0.0, 6)]
    rr = [0.0] * len(pts)
    rr[6] = rr[12] = r
    return sym([(p.x, p.y) for p in sk.round_poly(pts, rr, 4, closed=False)])


def panel(pts, radii):
    """A panel's outline across the centre line from its left half (centre line, out, back, centre line)."""
    return sym([(p.x, p.y) for p in sk.round_poly(pts, radii, 3, closed=False)])


def y_nose(x):
    return G.at(ux(x))[1]


Y_HEAD = -0.130
Y_BON = (0.160, 0.085)  # the bonnet's front edge behind the outline, its hind edge ahead of the screen's foot
RW = (0.700, 0.420, 1.360, 0.470)  # rear window: upper y, half width, lower y, half width
LID = (1.450, 0.490, 2.020, 0.455)
GRILLE = (0.320, 1.520, 1.800)


def hood_outline():
    ys = list(np.arange(-1.85, Y_COWL - 0.10, 0.10))
    half = [(x, y_nose(x) + Y_BON[0]) for x in (0.0, 0.12, 0.24)] + [(XV(ys[0]) + 0.012, y_nose(0.34) + Y_BON[0])] + [(XV(y) + 0.012, y) for y in ys]
    xr = half[-1][0] + 0.03
    half += [(x, sh.ycr(0, x) - Y_BON[1]) for x in np.linspace(xr, 0.0, 6)]
    rr = [0.0] * len(half)
    rr[3], rr[4 + len(ys)] = 0.06, 0.05
    return sym([(p.x, p.y) for p in sk.round_poly(half, rr, 4, closed=False)])


def lid_outline():
    y0, x0, y1, x1 = LID
    return panel([(0.0, y0), (x0, y0), (x1, y1), (0.0, y1)], [0, 0.05, 0.04, 0])


def top_regions():
    R, L = [], []
    for c in sh.creases:
        L.append(Line(c, sharp=True, step=0.2))
    hood = hood_outline()
    rg, ln = sk.gap(hood, [hood], width=0.007, depth=0.005)
    R += rg
    L += ln
    for s in (1, -1):
        L.append(Line([(s * XC(y), y) for y in np.arange(-1.79, Y_K0, 0.09)], step=0.2))
    R.append(Region(sym([(x, sh.ycr(0, x) - 0.052) for x in np.linspace(0, 0.50, 7)] + [(x, sh.ycr(0, x) - 0.012) for x in np.linspace(0.50, 0, 7)]),
                    level=-0.003, ramp=0.003, mat="Trim", ramp_mat="Trim", name="scuttle"))
    y0, x0, y1, x1 = RW
    for nm, g in (("glass_front", screen(lambda x: sh.ycr(0, x) + 0.034, lambda x: Y_HEAD + 0.045 * (x / 0.5) ** 2, lambda y: sh.xB(y) - 0.052)),
                  ("glass_rear", panel([(0.0, y0), (x0, y0), (x1, y1), (0.0, y1)], [0, 0.07, 0.08, 0]))):
        R.append(Region(sk.offset_poly(g, 0.014), mat="Rubber", name=nm + "_seal"))
        R.append(Region(g, level=-0.004, ramp=0.003, mat="Glass", ramp_mat="Rubber", name=nm))
    lid = lid_outline()
    rg, ln = sk.gap(lid, [lid], width=0.007, depth=0.005)
    R += rg
    L += ln
    R.append(Region(sk.rrect(-GRILLE[0], GRILLE[1], GRILLE[0], GRILLE[2], 0.02), level=-0.012, ramp=0.006, mat="GrilleDark", ramp_mat="Trim", name="grille"))
    bnd = sk.as_poly(sh.bnd_top)
    for r in R:  # must stay in the top patch, border shared
        P = np.array([p for p in r.out if p[0] > 1e-4])
        if len(P) and not sk.pip(P, bnd).all() and r.level is not None:
            bad = P[~sk.pip(P, bnd)][0]
            print("WARN top region %s leaves the patch at x %.3f y %.3f" % (r.name, bad[0], bad[1]))
    return R, L


def closed_below(path, z=-1.0):
    """A cut path that runs off the patch's lower edge, closed under it: the outline of what lies below / inside."""
    return list(path) + [(path[-1][0], z), (path[0][0], z)]


Y_TRUNK0, Y_TRUNK1, Z_TRUNK = -1.84, Y_COWL - 0.10, 0.40     # the luggage tub under the front lid
Y_BAY0, Y_BAY1, Z_BAY = LID[0] + 0.03, LID[2] + 0.03, 0.37    # the engine bay under the rear lid
PANELS = [
    sk.Panel("door", side=SV(door_outline()), per_side=True, cavity=0.03, limit=40.0),
    sk.Panel("bumper_front", side=closed_below(bumper_path(True))),
    sk.Panel("bumper_rear", side=closed_below(bumper_path(False))),
    sk.Panel("bonnet", top=hood_outline(), cavity=sk.Tub(Z_TRUNK, 0.36, Y_TRUNK0, Y_TRUNK1, wall="BootLiner")),
    sk.Panel("boot", top=lid_outline(), cavity=sk.Tub(Z_BAY, 0.44, Y_BAY0, Y_BAY1, wall="EngineBay")),
]
root = cp.empty(NAME)
skin, T = sh.build(side_regions, top_regions, PANELS)
HEAD.cavity(skin)
rig = cp.lamp_rig(root, {})
LAMPS = cl.build([HEAD, TURN], rig)
TAIL_OBJS = tc.build(TAILS, rig, extra={"Brake": {s: sh.tagged(s, "Brake") for s in "LR"}})
it = Geo()
sh.lining(it, lambda y: zg(y) if y < Y_Q0 else ZSH(y) + 0.03, Y_COWL - 0.1, RW[2] + 0.06)
body, panes = sh.finish(root, [("glass_front", "LR", "body_glass_front"), ("glass_rear", "LR", "body_glass_rear"),
                               ("glass_door", "L", "body_panel_door_L_glass"), ("glass_quarter", "L", "body_glass_L2"),
                               ("glass_door", "R", "body_panel_door_R_glass"), ("glass_quarter", "R", "body_glass_R2")])
cl.attach(LAMPS, body)
tc.attach(TAIL_OBJS, body)
SG = cp.Surf(body, *panes, *sh.panel_objs.values())
PO = sh.panel_objs


def across(pts):
    """A path across the car from its mirror image to itself (pts: the left half, from the centre line outward)."""
    return [Vector((-p.x, p.y, p.z)) for p in reversed(pts[1:])] + list(pts)


gb = Geo()
SLAT = [(-0.005, -0.004), (0.005, -0.004), (0.005, 0.004), (-0.005, 0.004)]
gb.sweep(across([side.P(u, 0.260, -0.022) for u in (0.0, 0.14, 0.285)]), SLAT, "TrimGrey", up=(0, 0, 1))
cp.merge_into(PO["body_panel_bumper_front"], gb)
gb.bm.free()
gb = Geo()
n = 10
pitch = (GRILLE[2] - GRILLE[1] - 0.040) / (n - 1)
for i in range(n):
    y = GRILLE[1] + 0.020 + i * pitch
    sl = math.atan2(SG.z(0.0, y + 0.02) - SG.z(0.0, y - 0.02), 0.04)
    gb.sweep([Vector((x, y, SG.z(x, y) + 0.001)) for x in lin(-GRILLE[0] + 0.012, GRILLE[0] - 0.012, 7)],
            [(-0.009 * math.cos(sl + 0.5), -0.009 * math.sin(sl + 0.5) - 0.002), (0.009 * math.cos(sl + 0.5), 0.009 * math.sin(sl + 0.5) - 0.002),
             (0.009 * math.cos(sl + 0.5), 0.009 * math.sin(sl + 0.5) + 0.002), (-0.009 * math.cos(sl + 0.5), -0.009 * math.sin(sl + 0.5) + 0.002)],
            "TrimGrey", up=(0, 0, 1))
cp.merge_into(PO["body_panel_boot"], gb)      # the engine lid's grille
gb.bm.free()
d = Geo()
cp.exhaust_tip(d, (X_PIPE, Y_PIPE, Z_PIPE), r=0.040, length=0.20)
Lg = Geo()
mg = Geo()
Y_M = Y_PIL + 0.075
x0, x1, y0, y1, z0, z1 = X_MIRROR - 0.150, X_MIRROR, Y_M - 0.050, Y_M + 0.040, 0.930, 1.022
mg.rbox((x0, y0, z0), (x1, y1, z1), "CarPaint", 0.030, 3)
cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
for v in mg.bm.verts:
    t = clamp((v.co.y - y0) / (y1 - y0), 0.0, 1.0)
    sc = lerp(0.62, 1.0, t ** 0.5)
    v.co.x = cx + (v.co.x - cx) * sc
    v.co.z = cz + (v.co.z - cz) * sc - (1 - sc) * 0.008
dx = X_MIRROR - max(v.co.x for v in mg.bm.verts)
for v in mg.bm.verts:
    v.co.x += dx
mg.shade(50)
Lg.stamp(mg)
mg.bm.free()
Lg.poly([(x0 + dx + 0.020, y1 + 0.0012, z0 + 0.018), (x1 - 0.018, y1 + 0.0012, z0 + 0.018), (x1 - 0.018, y1 + 0.0012, z1 - 0.018), (x0 + dx + 0.020, y1 + 0.0012, z1 - 0.018)],
        "Mirror", (0, 1, 0))
foot = side.P(uy(Y_M), zg(Y_M) + 0.030)
Lg.bar(foot + Vector((-0.015, 0, 0)), Vector((x0 + dx + 0.045, Y_M, z0 + 0.030)), 0.060, 0.034, "CarPaint", (0, 0, 1), 0.012)
cp.side_pair(Lg, "body_panel_mirror", body)
hg = Geo()
cp.door_handle(hg, SG, 0.262, 0.800, 1, 0.135, "flap", mat_name="TrimGrey")
cp.merge_into(PO["body_panel_door_L"], hg)
cp.merge_into(PO["body_panel_door_R"], hg, mirror=True)
hg.bm.free()
cp.wiper(d, SG, (0.30, sh.ycr(0, 0.30) + 0.012), (-0.02, sh.ycr(0, 0.02) + 0.090), blade=0.44)
cp.wiper(d, SG, (-0.12, sh.ycr(0, 0.12) + 0.012), (-0.42, sh.ycr(0, 0.42) + 0.100), blade=0.42)
d.to_object("body_details", body)

# under the rear lid: the air-cooled flat six, its big upright fan; under the front lid: the spare wheel in the luggage tub
eg = Geo()
xe, ye0, ye1 = 0.40, Y_BAY0 + 0.02, Y_BAY1 - 0.06
ztop = min(sh.top.z(x, y) for x in np.linspace(-xe, xe, 7) for y in np.linspace(ye0, ye1, 7)) - 0.012 - 0.040
cp.engine(eg, (-xe, ye0, Z_BAY), (xe, ye1, ztop), layout="flat", n=6, along_y=True, aircooled=True, front=1, cover="black")
yw = 0.5 * (Y_TRUNK0 + Y_TRUNK1)
eg.cyl((0.0, yw, Z_TRUNK), (0.0, yw, Z_TRUNK + 0.13), 0.27, "Hose", 20)
eg.cyl((0.0, yw, Z_TRUNK + 0.13), (0.0, yw, Z_TRUNK + 0.135), 0.17, "EngineMetal", 16)
eg.to_object("body_engine", body)

ZFL = 0.26


def wall_at(y):
    """The tub's wall inside the door: (x, y, z of its top, x of the glass's foot)."""
    xg = side.P(uy(y), zg(y)).x
    return (xg - 0.050, y, min(zg(y) - 0.010, sh.top.z(xg - 0.050, y) - 0.020), xg + 0.004)


Y_TUB, Y_SHELF = AXF + RA_F + 0.060, 0.560
wall = [wall_at(y) for y in list(np.arange(Y_TUB, 0.94, 0.15)) + [0.95]]
for sx in (1, -1):
    it.grid([[(sx * w[0], w[1], ZFL) for w in wall], [(sx * w[0], w[1], w[2]) for w in wall]], "Interior", (-sx, 0, 0))
    it.grid([[(sx * w[0], w[1], w[2]) for w in wall], [(sx * w[3], w[1], w[2]) for w in wall]], "Interior", (0, 0, 1))
it.grid([[(-w[0], w[1], ZFL) for w in wall], [(w[0], w[1], ZFL) for w in wall]], "Interior", (0, 0, 1))
w0, w1 = wall[0], wall[-1]
it.poly([(-w0[0], w0[1], ZFL), (w0[0], w0[1], ZFL), (w0[0], w0[1], w0[2]), (-w0[0], w0[1], w0[2])], "Interior", (0, 1, 0))
it.poly([(-w1[0], w1[1], ZFL), (w1[0], w1[1], ZFL), (w1[0], w1[1], w1[2]), (-w1[0], w1[1], w1[2])], "Interior", (0, -1, 0))
ysh = lin(Y_SHELF, RW[2] + 0.05, 8)
it.grid([[(-0.50, y, min(0.840, sh.top.z(0.50, y) - 0.060)) for y in ysh], [(0.50, y, min(0.840, sh.top.z(0.50, y) - 0.060)) for y in ysh]], "Interior", (0, 0, 1))
it.poly([(-0.50, Y_SHELF, ZFL), (0.50, Y_SHELF, ZFL), (0.50, Y_SHELF, 0.840), (-0.50, Y_SHELF, 0.840)], "Interior", (0, -1, 0))
ysc = Y_COWL + 0.110
cp.dashboard(it, ysc, Y_COWL + 0.430, 0.860, 0.640, 0.560, cluster_x=0.36, console=False)
cp.steering_wheel(it, (0.36, Y_COWL + 0.640, 0.835), tilt=20.0, r=0.180, spokes=4, column=0.22)
for sx in (1, -1):
    cp.seat(it, sx * 0.34, -0.04, 0.400, w=0.48, cushion=0.46, back_h=0.58, recline=18.0, bolster=0.05)
cp.seat(it, 0.0, 0.42, 0.430, w=0.94, cushion=0.20, back_h=0.36, recline=10.0, headrest=False, bench=True)
it.rbox((-0.07, Y_TUB + 0.02, 0.24), (0.07, 0.45, 0.33), "Dash", 0.03)
cp.gear_lever(it, 0.0, -0.10, 0.33, h=0.20)
cp.rearview_mirror(it, (0.0, Y_HEAD + 0.060, 1.205), w=0.18, h=0.045)
it.to_object("body_interior", body)

ul = Geo()
wells = []
for uc, yc, ra in ((uAF, AXF, RA_F), (uAR, AXR, RA_R)):
    rim = [side.P(uc + ra * math.cos(math.radians(a)), WR + ra * math.sin(math.radians(a)), LIP) for a in lin(-14.0, 194.0, 39)]
    wells.append(([p for p in rim if p.z > ZB(p.y) + 0.004], (yc, WR)))
sh.underside(ul, wells, X_IN, 0.19)
u_ = Geo()
u_.both(ul)
ul.bm.free()
u_.rbox((-0.34, AXR - 0.06, 0.150), (0.34, 1.830, 0.300), "Chassis", 0.05)
u_.rbox((-0.20, 0.72, 0.135), (0.20, AXR - 0.04, 0.240), "Chassis", 0.04)
u_.rbox((-0.50, 1.870, 0.235), (0.44, 2.090, 0.360), "Exhaust", 0.06)
u_.tube([(-0.36, 1.970, 0.290), (X_PIPE, 2.030, Z_PIPE), (X_PIPE, Y_PIPE - 0.14, Z_PIPE)], 0.030, "Exhaust", 8)
for sx in (1, -1):
    u_.cyl((sx * 0.20, AXR, 0.20), (sx * 0.62, AXR, WR), 0.024, "Chassis", 8)
    u_.cyl((sx * 0.46, AXR - 0.34, 0.20), (sx * 0.60, AXR, WR - 0.09), 0.026, "Chassis", 8)
    u_.cyl((sx * 0.44, AXF, 0.30), (sx * 0.62, AXF, WR), 0.018, "Chassis", 8)
    u_.cyl((sx * 0.44, AXF + 0.16, 0.20), (sx * 0.61, AXF, WR - 0.10), 0.022, "Chassis", 8)
u_.rbox((-0.44, AXF - 0.05, 0.170), (0.44, AXF + 0.05, 0.215), "Chassis", 0.02)
u_.to_object("body_under", body)
cp.tuck_under(body, (AXF, AXR), RA_R, keep=[(X_PIPE, Y_PIPE - 0.16, Z_PIPE)])

RIM = 0.203


def cup(Wd, dish):
    """The five-spoke alloy: broad spokes waisted between the hub and the rim."""
    af = cw.flange_a(Wd)
    a0 = af - dish
    return dict(R=WR, W=Wd, rim_R=RIM, N=40, rim_mat="Rim", barrel_mat="RimShade", tyre=dict(grooves=3 if Wd < 0.22 else 4, bulge=0.009, groove_w=0.011),
                disc=dict(r=0.150, a=a0 - 0.062, th=0.024), caliper=dict(mat="RimDark"),
                face=[dict(kind="spokes", n=5, r0=0.040, r1=RIM - 0.003, a0=a0 - 0.010, a1=af - 0.008, w0=0.078, w1=0.060, th=0.030, th1=0.022, mat="Rim",
                           side_mat="RimShade", curve=1.6, K=6),
                      dict(kind="ring", prof=[(a0 - 0.050, 0.0), (a0 - 0.050, 0.082), (a0 - 0.006, 0.074), (a0 - 0.002, 0.060), (a0 - 0.002, 0.0)], mat="Rim", N=20),
                      dict(kind="cap", r=0.034, a=a0 - 0.002, h=0.008, mat="RimShade", shape="flat"),
                      dict(kind="lugs", n=5, r=0.056, a=a0 - 0.004, mat="RimShade", size=0.008, h=0.010, phase=54.0)])


cw.add_wheels(root, cup(W_F, 0.016), cup(W_R, 0.040), TF, TR, AXF, AXR)

cp.finish(root, rig, NAME, OUT, panels=("bumper_front", "bumper_rear", "bonnet", "boot", "door_L", "door_R", "mirror_L", "mirror_R", "headlamp_L", "headlamp_R"))
