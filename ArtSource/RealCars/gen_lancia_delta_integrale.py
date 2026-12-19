"""
The rally hatch ("Delta Integrale", the wide-bodied one): compact, upright, sharp-edged five-door with boxy wheel blisters.
No lettering, emblems or plates. Built for Unity (ARABA_MODELI_TEKNIK.md) from carskin.py surfaces plus carparts.py / carwheels.py.

  blender -b --python gen_lancia_delta_integrale.py -- <out .blend>

Blender: Z up, front -Y, car's left +X, metres, ground Z=0.

Body: the top-view outline (the Guide) is the base body. Blisters and bumpers are outward (negative) section
offsets that ramp in and out.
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


NAME = "lancia-delta-integrale"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None

cp.reset()
cp.materials(CarPaint=((0.50, 0.030, 0.028), 0.30, 0.32),
             Seat=((0.130, 0.135, 0.140), 0.0, 0.80),
             TrimGrey=((0.045, 0.047, 0.050), 0.0, 0.65))

AXF, AXR = -1.170, 1.310  # wheelbase 2.48
TRACK = 0.750
WR = 0.305
ARX, ARZ, ARP = 0.372, 0.358, 2.6  # half length, height over wheel centre, squareness
YF, YR = -1.960, 1.940  # YF is bounding box front end
Y_PIPE = 1.962  # bounding box rear end
X_PIPE, Z_PIPE = -0.597, 0.241  # CarFx.ExhaustLocations: .83 across, .17 of height
X_MIRROR = 0.905  # bounding box width
HW = 0.885
XB = 0.822
RN, RT = 0.075, 0.060
YN, YT = YF + RN, YR - RT
RGN, RGT = 0.085, 0.080
Z_FL, SH = 0.745, 0.045
LIP = -0.028
TAN = 1.250

WG = Pchip([YN, -1.50, AXF, -0.70, 0.40, AXR, 1.70, YT], [0.800, 0.810, 0.818, XB, XB, 0.820, 0.812, 0.802])


def outline(x, y):
    k = x / XB
    y2 = y + 0.022 * k * k * smooth01((YN + 0.22 - y) / 0.22) - 0.014 * k * k * smooth01((y - YT + 0.20) / 0.20)
    return x * WG(clamp(y, YN, YT)) / XB, y2


G = sk.Guide([outline(p.x, p.y) for p in sk.arc_path([(0, YN), (XB, YN), (XB, YT), (0, YT)], [RGN, RGT], 0.004)])
G.T[0], G.T[-1] = (1.0, 0.0), (-1.0, 0.0)
assert np.all(np.diff(G.P[:, 1]) > -1e-9), "outline folds back"
U = G.U
uy = G.u_of_y
UN = G.u_front((XB - RGN) * WG(YN) / XB - 0.004)
UT = U - G.u_rear((XB - RGT) * WG(YT) / XB - 0.004)

ZE = Pchip([-2.05, YN, -1.60, AXF, -0.90, -0.72, -0.50, 0.30, 0.80, 2.20],
           [0.700, 0.722, 0.762, 0.826, 0.872, 0.897, 0.902, 0.880, 0.700, 0.680])
CRN = Pchip([-2.05, YN, -1.60, AXF, -0.90, -0.72, -0.55, 2.20], [0.002, 0.004, 0.012, 0.016, 0.016, 0.010, 0.0, 0.0])
ZB = Pchip([-2.00, -1.50, -0.80, 0.90, 1.60, 2.00], [0.190, 0.185, 0.175, 0.175, 0.210, 0.235])
ZS = Pchip([-2.00, -1.40, 1.40, 2.00], [0.505, 0.505, 0.545, 0.545])
BELT = Pchip([-0.90, 0.30, 1.90], [0.905, 0.905, 0.905])
X_HUMP = (0.300, 0.385)  # bonnet hump, flat to first, gone by second


def t_low(x, y):
    ax = abs(x)
    hump = 0.020 * clamp((X_HUMP[1] - ax) / (X_HUMP[1] - X_HUMP[0]), 0.0, 1.0) * smooth01((y - YN - 0.10) / 0.28)
    return ZE(y) + max(0.0, CRN(y)) * (1.0 - min(ax / 0.76, 1.2) ** 2.2) + hump


def section(y, cabin, f=0.0, e=0.0):
    """(z, inward offset) rows, bottom to top; negative offsets stand OUT of the base body. f: how much of the
    blister there is here (0..1), e: how far the bumper's end stands out beyond that. Rows 0-3 the lower body, 4-5
    the bumper's upper edge, 6 the blister's upper edge, 7 the facet's inner edge (along the doors: the body's own
    crease), then the wing on past the bonnet's edge, or the shoulder rolling in to the belt (9) and the glass."""
    d = f * (HW - WG(y))
    t = 1.0 - f
    zb, zs = ZB(y), ZS(y)
    zh = Z_FL if cabin else min(Z_FL, ZE(y) - 0.095)
    rows = [(zb, 0.050 - d - e), (zb + 0.030, 0.024 - d - e), (zb + 0.115, 0.004 + 0.008 * t - d - e), (0.440, 0.006 * t - d - e),
            (zs, 0.004 * t - d - e), (zs + 0.012, 0.004 * t - d), (zh, 0.001 * t - d), (zh + SH, 0.0)]
    if cabin:
        zg, ag, sl = BELT(y), 0.034, 0.447
        return rows + [(0.875, 0.012), (zg, ag), (0.5 * (zg + 1.36), ag + sl * 0.5 * (1.36 - zg)), (1.36, ag + sl * (1.36 - zg)),
                       (1.60, ag + sl * (1.60 - zg)), (1.80, ag + sl * (1.80 - zg))]
    ze = ZE(y)
    return rows + [(ze - 0.03, 0.004), (ze + 0.03, 0.012), (ze + 0.10, 0.05), (ze + 0.25, 0.20), (ze + 0.45, 0.45), (ze + 0.70, 0.80)]


# nose and tail rows at the sides' row heights; tail section stays upright so the gate cuts cleanly round corners
ZN = ZE(YN)
NOSE = [(0.190, 0.050 - RN), (0.220, 0.022 - RN), (0.300, 0.004 - RN), (0.420, -RN), (0.505, 0.002 - RN), (0.517, 0.000), (ZN - 0.095, 0.002),
        (ZN - 0.050, 0.004), (ZN - 0.030, 0.006), (ZN + 0.030, 0.016), (ZN + 0.100, 0.060), (ZN + 0.250, 0.260), (ZN + 0.450, 0.610), (ZN + 0.700, 1.010)]
TAIL = [(0.235, 0.050 - RT), (0.265, 0.022 - RT), (0.350, 0.005 - RT), (0.440, 0.002 - RT), (0.545, -RT), (0.557, 0.000), (Z_FL, 0.001),
        (Z_FL + SH, 0.002), (0.875, 0.004), (0.965, 0.008), (1.150, 0.060), (1.360, 0.125), (1.600, 0.200), (1.800, 0.260)]
Y_S0, Y_S1 = -1.770, 1.780
Y_W, Y_C = -0.800, -0.715
Y_R0, Y_R1, Y_R2 = 0.600, 0.950, 1.690
SECT = [(Y_S0, False, 1.0, 0.0), (-1.50, False, 1.0, 0.0), (AXF, False, 1.0, 0.0), (-0.95, False, 1.0, 0.0), (Y_W, False, 1.0, 0.0),
        (Y_C, True, 0.0, 0.0), (-0.30, True, 0.0, 0.0), (0.25, True, 0.0, 0.0), (Y_R0, True, 0.0, 0.0), (Y_R1, True, 1.0, 0.0),
        (AXR, True, 1.0, 0.0), (Y_R2, True, 1.0, 0.0), (Y_S1, True, 0.0, RT - 0.002)]
uS0, uS1, uW, uC = uy(Y_S0), uy(Y_S1), uy(Y_W), uy(Y_C)
ENDS = [(0.0, 1.0), (UN, 1.0), (uS0, 0.0), (uy(1.62), 0.0), (uy(Y_R2), 0.3), (uS1, 1.0), (U, 1.0)]
side = sk.Side(G, [(0.0, NOSE), (UN, NOSE)] + [(uy(y), section(y, c, f, e)) for y, c, f, e in SECT] + [(U - UT, TAIL), (U, TAIL)],
               kinks={4: ENDS, 5: ENDS,
                      6: [(0.0, 0.0), (UN, 0.0), (uS0, 1.0), (uW, 1.0), (uC, 0.0), (uy(Y_R0), 0.0), (uy(Y_R1), 1.0), (uy(Y_R2), 1.0), (uS1, 0.0), (U, 0.0)],
                      7: [(0.0, 0.0), (UN, 0.0), (uS0, 1.0), (uy(Y_R2), 1.0), (uS1, 0.5), (U - UT, 0.0), (U, 0.0)],
                      9: [(0.0, 0.0), (uW, 0.0), (uC, 1.0), (uy(1.70), 1.0), (U - UT, 0.0), (U, 0.0)]})

Z_TAIL = 0.930
Y_ROOF = YT - (1.345 - Z_TAIL) / TAN
ZP = sk.profile([(-1.20, 0.544), (-0.135, 1.345), (0.55, 1.365), (Y_ROOF, 1.345), (YT + 0.22, Z_TAIL - TAN * 0.22)], [0.12, 4.0, 0.09])
CROWN = 0.035


def t_can(x, y):
    k = (abs(x) / 0.80) ** 2
    return ZP(y - 0.050 * k * (1.0 - smooth01((y + 0.25) / 0.40))) - CROWN * x * x


UR_GATE = 0.505
SETBACK = Pchip([0.0, UN, uS0, uy(-0.95), uy(-0.70), uy(-0.25), uy(1.30), uy(1.70), U - UT, U],
                [0.012, 0.012, 0.016, 0.020, 0.018, 0.022, 0.022, 0.018, 0.012, 0.012])
ZROWS = [0.225, 0.275, 0.330, 0.385, 0.475, 0.600, 0.655, 0.700, 0.835, 0.955, 1.010, 1.065, 1.120, 1.175, 1.230, 1.285]
AT = (UN, U - UT, uW, uy(0.5 * (Y_W + Y_C)), uC, uy(Y_R2), uy(0.5 * (Y_R2 + Y_S1)), uS1)
sh = sk.Shell(side, t_low, t_can, sk.stations(G, 0.065, 0.022, at=AT), SETBACK, k=3, cuts=[(U - UR_GATE, 0.008)], zrows=ZROWS, top_w=0.9,
              crease_x=(X_HUMP, ()))
Y_COWL = sh.feet[0]
uAF, uAR = uy(AXF), uy(AXR)


def zt(y):
    return sh.z_top(uy(y))


def SV(pts):
    """Side view (y, z) -> the side patch's (u, z)."""
    return [(uy(p[0]), p[1]) for p in pts]


def tr(a0, z0, a1, z1, r=0.012):
    """A rounded rectangle on the tail, by distance from the tail's centre line."""
    return sk.rrect(U - a1, z0, U - a0, z1, r)


def arch(uc, grow=0.0, n=44, a0=-40.0, a1=220.0):
    """A wheel opening about (uc, WR) in the side patch: a round flattened toward a box, 'grow' bigger all round."""
    pts = []
    for i in range(n + 1):
        t = math.radians(lerp(a0, a1, i / n))
        c, s = math.cos(t), math.sin(t)
        q = (abs(c) ** ARP + abs(s) ** ARP) ** (-1.0 / ARP)
        pts.append((uc + (ARX + grow) * q * c, WR + (ARZ + grow) * q * s))
    return pts


def pane(y0, y1, lo, m, rake=None, r=0.03, step=0.04):
    """A side window: from 'lo' over the belt to 'm' under the roof rail / pillar edge; rake: y where a hind edge
    raked like the tailgate meets the belt."""
    ys = list(np.arange(y0, y1 - 1e-6, step)) + [y1]
    n = len(ys)

    def top(y):
        z = zt(y) - m
        return min(z, BELT(y) + lo + (rake - y) * TAN) if rake is not None else z
    pts = [(y, BELT(y) + lo) for y in ys] + [(y, top(y)) for y in reversed(ys)]
    rr = [0.0] * (2 * n)
    for k in (0, n - 1, n, 2 * n - 1):
        rr[k] = r
    return [(p.x, p.y) for p in sk.round_poly(pts, rr, 3)] if r > 0 else pts


def scan(f, a, b, step=0.004):
    y = a
    while y < b and not f(y):
        y += step
    return y


def belt_run(y):
    """The doors' upper edge: under the belt, and under the wing's edge where the bonnet's corner comes down to it."""
    return min(BELT(y) - 0.012, zt(y) - 0.016)


for y in lin(-1.9, 1.9, 20):
    print("LINE y %6.2f  edge z %.3f  half width at .50 %.3f at .85 %.3f" % (y, zt(y), side.P(uy(y), 0.50).x, side.P(uy(y), 0.85).x))
print("NOSE top z %.3f  TAIL top z %.3f  cowl y %.3f  UN %.3f UT %.3f U %.3f" % (sh.z_top(0.0), sh.z_top(U), Y_COWL, UN, UT, U))

BAND_LVL, ZL = -0.004, 0.614
HEAD = []
for nm_, uc_, r_, dome_, deep_ in (("outer", 0.616, 0.062, 0.007, 0.076), ("inner", 0.480, 0.050, 0.006, 0.066)):
    un = cl.Unit(side, sk.ring((uc_, ZL), r_, 28), depth=deep_, base=BAND_LVL, seat=0.003, crown=0.002, dome=dome_, margin=0.009,
                 flutes=dict(dir="v", pitch=0.013, amp=0.0020), gap=0.004, gasket=0.005, wall="LampSilver", edge=0.018, name="%s %s" % (NAME, nm_),
                 panel="body_panel_headlamp_{s}")
    un.bezel(0.010 if nm_ == "outer" else 0.009, 0.0065)
    un.reflector(uc_, ZL, w=2.0 * (r_ - 0.0085), depth=0.70 * r_, flange=0.004, bulb=0.18 * r_)
    HEAD.append(un)
# the turn lamps sit in the bumper and go with it (their solid lens hides the housing; kept shallow, clear of the bumper's cavity)
TURN = cl.Unit(side, sk.rrect(0.455, 0.446, 0.690, 0.486, 0.008), seat=0.002, crown=0.0025, margin=0.006, flutes=dict(dir="v", pitch=0.012, amp=0.0015),
               gap=0.003, lens="LensAmber", lens_tag="TurnFront", name=NAME + " turn", depth=0.026, panel="body_panel_bumper_front_lamps")

TAIL_LVL = -0.002
TAILS = tc.cluster(side, [(tr(0.526, 0.695, 0.784, 0.776, 0.005), "LensRed", "Brake"),
                          (tr(0.526, 0.782, 0.598, 0.867, 0.005), "LensWhite", "Reverse"),
                          (tr(0.604, 0.782, 0.676, 0.867, 0.005), "LensRed", "Brake"),
                          (tr(0.682, 0.782, 0.784, 0.867, 0.005), "LensAmber", "TurnRear")],
                   gap=0.003, gap_mat="Trim", base=TAIL_LVL, seat=0.003, crown=0.001, margin=0.005, depth=0.036, name=NAME + "_tail")

Y_FD, Y_BP, Y_RD = -0.690, 0.270, 1.030
RAKE = 1.650


def bumper_groove(front):
    """The bumper's shut line along the side, in the middle of its upper edge's face."""
    zf = side.zf
    us = np.linspace(uS0, uy(AXF - 0.30), 7) if front else np.linspace(uy(AXR + 0.29), uy(Y_R2), 4)
    return [(u, zf[4](u) + 0.006) for u in us]


def ring_at(uc, a, grow=0.022):
    t = math.radians(a)
    c, s_ = math.cos(t), math.sin(t)
    q = (abs(c) ** ARP + abs(s_) ** ARP) ** (-1.0 / ARP)
    return (uc + (ARX + grow) * q * c, WR + (ARZ + grow) * q * s_)


def bumper_path(front):
    """The bumper's cut: along the inner edge of its upper face over the nose / tail (row 5), its shut line along the
    side, then down the inner edge of the arch's lip (the lip's lower front / rear part goes with the bumper)."""
    zf = side.zf
    g = bumper_groove(front)
    uc = uAF if front else uAR
    if front:
        ends = [(-0.10, zf[5](0.0))] + [(u, zf[5](u)) for u in sh.us if u < uS0 - 0.004]
    else:
        g = g[::-1]
        ends = [(U + 0.10, zf[5](U))] + [(u, zf[5](u)) for u in reversed(sh.us) if u > uy(Y_R2) + 0.004]
    zg = lambda u: float(np.interp(u, sorted(p[0] for p in g), [p[1] for p in sorted(g)]))
    lo, hi = (95.0, 179.0) if front else (1.0, 85.0)
    for _ in range(50):         # where the shut line meets the lip's inner edge
        m = 0.5 * (lo + hi)
        u, z = ring_at(uc, m)
        if (z > zg(u)) == front:
            lo = m
        else:
            hi = m
    ac = 0.5 * (lo + hi)
    uc_, zc_ = ring_at(uc, ac)
    g = [p for p in g if (p[0] < uc_ - 0.002 if front else p[0] > uc_ + 0.002)]
    angs = [-40.0 + 260.0 * i / 44 for i in range(45)]
    ring = [ring_at(uc, a) for a in angs if a > ac + 0.5] if front else [ring_at(uc, a) for a in reversed(angs) if a < ac - 0.5]
    return ends + g + [(uc_, zc_)] + ring


def door_outline():
    """The doors' common shut line (front and rear door, the rear one round the arch) in the side view (y, z)."""
    arc = [(G.at(u)[1], z) for u, z in arch(uAR, 0.062, 60, 177.0, 0.0) if z < 0.665 and u < uy(Y_RD) - 0.004]
    top = [(y, belt_run(y)) for y in np.linspace(Y_RD, Y_FD, 22)]
    C = sk.round_poly([(Y_FD, 0.300), (arc[0][0] - 0.004, 0.300)] + arc + [(Y_RD, arc[-1][1] + 0.045)] + top,
                      [0.04, 0.03] + [0] * len(arc) + [0.05, 0.03] + [0] * 20 + [0.03], 3)
    return [(p.x, p.y) for p in C]


def gate_side_path():
    (a0, a1), _ = sh.cut_ends(0)
    um = 0.5 * (a0[0] + a1[0])
    path = sk.round_poly([(um, 0.5 * (a0[1] + a1[1])), (um, 0.574), (U + 0.2, 0.574)], [0, 0.03, 0], 3, closed=False)
    return [(p.x, p.y) for p in path], (a0, a1), um


def side_regions(left):
    R, L = [], []
    us, zf = sh.us, side.zf
    for k in (4, 5):
        L.append(Line([(u, zf[k](u)) for u in us if u <= uS0], sharp=True, step=0.3))
        L.append(Line([(u, zf[k](u)) for u in us if u >= uy(Y_R2)], sharp=True, step=0.3))
    L.append(Line([(u, zf[6](u)) for u in us if UN <= u <= uC], sharp=True, step=0.3))
    L.append(Line([(u, zf[6](u)) for u in us if uy(Y_R0) <= u <= uS1], sharp=True, step=0.3))
    L.append(Line([(u, zf[7](u)) for u in us if UN <= u <= uS1], sharp=True, step=0.3))
    L.append(Line([(u, zf[9](u)) for u in us if uC <= u <= uy(1.76) and sh.z_top(u) > zf[9](u) + 0.03], sharp=True, step=0.3))
    for uc in (uAF, uAR):
        R.append(Region(arch(uc, 0.045), inner=arch(uc, 0.022), level=0.006, sharp=(False, False), step=0.2, name="lip"))
        R.append(Region(arch(uc, 0.012), inner=arch(uc, 0.0), level=LIP, hole=True, step=0.2, name="arch"))
    ys = list(np.linspace(AXF + ARX + 0.075, AXR - ARX - 0.075, 12))
    R.append(Region(SV([(y, ZB(y) - 0.02) for y in ys] + [(y, 0.285) for y in reversed(ys)]), level=0.012, ramp=0.012, step=0.2, name="skirt"))
    R.append(Region(SV(sk.rrect(-1.705, 0.585, -1.645, 0.607, 0.006)), level=0.002, ramp=0.003, mat="LensAmber", ramp_mat="Trim", name="repeater"))
    R.append(Region(sk.rrect(-0.3, 0.532, 0.704, 0.698, 0.014), level=BAND_LVL, ramp=0.004, mat="Trim", ramp_mat="Trim", name="band"))
    for un in HEAD:
        R += un.regions()
    R.append(Region(sk.rrect(-0.3, 0.541, 0.398, 0.689, 0.010), level=0.002, ramp=0.003, mat="Chrome", ramp_mat="Chrome", name="frame"))
    R.append(Region(sk.rrect(-0.3, 0.548, 0.391, 0.682, 0.008), level=-0.016, ramp=0.006, mat="GrilleDark", ramp_mat="Trim", name="grille"))
    R.append(Region(sk.rrect(-0.3, 0.232, 0.345, 0.418, 0.018), level=-0.034, ramp=0.012, mat="GrilleDark", ramp_mat="Trim", name="intake"))
    R.append(Region(sk.rrect(0.395, 0.300, 0.662, 0.418, 0.016), level=-0.026, ramp=0.010, mat="GrilleDark", ramp_mat="Trim", name="duct"))
    R.append(Region(sk.rrect(0.470, 0.320, 0.645, 0.400, 0.010), level=-0.017, ramp=0.004, mat="LensWhite", ramp_mat="ChromeDark", name="fog"))
    R += TURN.regions()
    R.append(Region(tr(-0.3, 0.700, 0.487, 0.862, 0.010), level=-0.004, ramp=0.004, mat="Trim", ramp_mat="Trim", name="panel"))
    R.append(Region(tr(0.519, 0.688, 0.791, 0.874, 0.012), level=TAIL_LVL, ramp=0.003, mat="Trim", ramp_mat="Trim", name="cluster"))
    for un in TAILS:
        R += un.regions()
    if not left:
        R.append(Region(tr(-X_PIPE - 0.085, 0.04, -X_PIPE + 0.085, Z_PIPE + 0.058, 0.03), level=-0.020, ramp=0.006, hole=True, ramp_mat="TrimGrey", name="pipe"))
    yA = scan(lambda y: zt(y) - 0.020 - BELT(y) > 0.012, -0.80, 0.0)
    R.append(Region(SV(pane(yA, RAKE + 0.010, 0.0, 0.020, RAKE + 0.035, r=0.0)), level=-0.003, ramp=0.003, mat="Trim", ramp_mat="Trim", name="dlo"))
    y0 = scan(lambda y: zt(y) - 0.046 - BELT(y) - 0.022 > 0.07, -0.80, 0.0)
    for nm, a, b, rake in (("glass_a", y0, Y_BP - 0.055, None), ("glass_b", Y_BP + 0.055, Y_RD - 0.065, None), ("glass_c", Y_RD + 0.045, RAKE - 0.050, RAKE)):
        R.append(Region(SV(pane(a, b, 0.022, 0.046, rake)), level=-0.006, ramp=0.003, mat="Glass", ramp_mat="Rubber", name=nm))
    vent = [(RAKE + 0.080 - (z - 0.04) / TAN, BELT(RAKE) + z) for z in (0.07, 0.27)]
    R.append(Region(SV([vent[0], (vent[0][0] + 0.055, vent[0][1]), (vent[1][0] + 0.055, vent[1][1]), vent[1]]), level=-0.004, ramp=0.004, mat="Trim",
                    ramp_mat="Trim", name="vent"))
    for a, b in ((0.085, 0.200), (0.850, 0.965)):
        R.append(Region(SV(sk.rrect(a, 0.822, b, 0.858, 0.008)), level=-0.014, ramp=0.006, mat="Trim", ramp_mat="Trim"))
        R.append(Region(SV(sk.rrect(a + 0.012, 0.834, b - 0.012, 0.853, 0.004)), level=-0.004, ramp=0.006, mat="CarPaint", ramp_mat="Trim"))
    GR, GL = [], []
    paths = [(SV(door_outline()), True), (SV([(Y_BP, 0.300), (Y_BP, belt_run(Y_BP))]), False), (bumper_groove(True), False), (bumper_groove(False), False)]
    if not left:
        paths.append((SV(sk.rrect(1.435, 0.806, 1.545, 0.888, 0.02)), True))
    for path, closed in paths:
        rg, ln = sk.groove(path, closed=closed)
        GR += rg
        GL += ln
    path, ends, _ = gate_side_path()
    rg, ln = sk.groove(path, start=ends)
    return R + GR + rg, L + GL + ln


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


Y_HEAD = -0.185
Y_GATE = Y_ROOF - 0.028
GLASS_R = (Y_ROOF + 0.058, 0.440, YT - 0.042, 0.458)  # upper y, half width, lower y, half width


def hood_outline():
    B, iA = sh.B, sh.us.index(sh.kinks[0])
    hood = [tuple(p) for p in sk.offset_line(B[:iA + 1], -0.032) if p[1] < sh.ycr(0, p[0]) - 0.13]
    k = len(hood)
    hood += [(x, sh.ycr(0, x) - 0.095) for x in np.linspace(hood[-1][0], 0.0, 8)]
    return sym([(p.x, p.y) for p in sk.round_poly(hood, [0.0] * k + [0.05] + [0.0] * 7, 4, closed=False)])


def gate_top_path():
    _, (b0, b1) = sh.cut_ends(0)
    bm_ = (0.5 * (b0[0] + b1[0]), 0.5 * (b0[1] + b1[1]))
    path = sk.round_poly([bm_, (bm_[0] + 0.002, Y_ROOF + 0.15), (bm_[0] - 0.004, Y_GATE), (0.0, Y_GATE), (-0.3, Y_GATE)], [0, 0, 0.04, 0, 0], 4, closed=False)
    return [(p.x, p.y) for p in path], (b0, b1)


def top_regions():
    R, L = [], []
    B, iA = sh.B, sh.us.index(sh.kinks[0])
    for c in sh.creases:
        L.append(Line(c, sharp=True, step=0.2))
    hood = hood_outline()
    rg, ln = sk.gap(hood, [hood])
    R += rg
    L += ln
    for x in X_HUMP:
        for s in (1, -1):
            L.append(Line([(s * x, y) for y in np.arange(YN + 0.13, sh.ycr(0, x) - 0.125, 0.07)], step=0.2))
    for y in lin(-1.180, -0.945, 6):
        R.append(Region(sk.rrect(0.045, y - 0.008, 0.255, y + 0.008, 0.006), level=-0.009, ramp=0.004, mat="GrilleDark", ramp_mat="Trim"))
    for y in lin(-1.530, -1.410, 4):
        R.append(Region(sk.rrect(0.455, y - 0.007, 0.660, y + 0.007, 0.005), level=-0.008, ramp=0.004, mat="GrilleDark", ramp_mat="Trim"))
    xc = B[iA][0] - 0.06
    R.append(Region(sym([(x, sh.ycr(0, x) - 0.080) for x in np.linspace(0, xc, 8)] + [(x, sh.ycr(0, x) - 0.008) for x in np.linspace(xc, 0, 8)]),
                    level=-0.003, ramp=0.003, mat="Trim", ramp_mat="Trim", name="scuttle"))
    y0, x0, y1, x1 = GLASS_R
    for nm, g in (("glass_front", screen(lambda x: sh.ycr(0, x) + 0.030, lambda x: Y_HEAD + 0.050 * (x / 0.8) ** 2, lambda y: sh.xB(y) - 0.040)),
                  ("glass_rear", sym([(p.x, p.y) for p in sk.round_poly([(0.0, y0), (x0, y0), (x1, y1), (0.0, y1)], [0, 0.045, 0.045, 0], 4, closed=False)]))):
        R.append(Region(sk.offset_poly(g, 0.016), mat="Rubber", name=nm + "_seal"))
        R.append(Region(g, level=-0.004, ramp=0.003, mat="Glass", ramp_mat="Rubber", name=nm))
    R.append(Region(sk.strip([(sh.xB(y) - 0.026, y) for y in np.linspace(-0.06, Y_ROOF - 0.09, 16)], 0.014), level=0.005, ramp=0.004, mat="Trim", ramp_mat="Trim",
                    name="rail"))
    path, ends = gate_top_path()
    rg, ln = sk.groove(path, start=ends)
    bnd = sk.as_poly(sh.bnd_top)
    for r in R + rg:  # must stay in the top patch, border shared
        P = np.array([p for p in r.out if p[0] > 1e-4])
        if len(P) and not sk.pip(P, bnd).all() and r.level is not None:
            bad = P[~sk.pip(P, bnd)][0]
            print("WARN top region %s leaves the patch at x %.3f y %.3f" % (r.name, bad[0], bad[1]))
    return R + rg, L + ln


def closed_below(path, z=-1.0):
    """A cut path that runs off the patch's lower edge, closed under it: the outline of what lies below / inside."""
    return list(path) + [(path[-1][0], z), (path[0][0], z)]


Y_BAY0, Y_BAY1 = -1.74, Y_COWL - 0.10      # the engine bay's floor along the car (behind the lamps .. the bulkhead)
Z_BAY = 0.36
_gp, _ge, UM_GATE = gate_side_path()
_tp, _te = gate_top_path()
_door = SV(door_outline())
PANELS = [
    sk.Panel("grille", tags=("frame", "grille"), cavity=0.05),
    sk.Panel("door", side=sk.clip_poly(_door, 0, uy(Y_BP)), per_side=True, cavity=0.03, limit=40.0),
    sk.Panel("rdoor", side=sk.clip_poly(_door, 0, uy(Y_BP), keep_below=False), per_side=True, cavity=0.03, limit=40.0),
    sk.Panel("bumper_front", side=closed_below(bumper_path(True))),
    sk.Panel("bumper_rear", side=closed_below(bumper_path(False))),
    sk.Panel("bonnet", top=hood_outline(), cavity=sk.Tub(Z_BAY, 0.50, Y_BAY0, Y_BAY1, wall="EngineBay", ledge="y")),
    sk.Panel("boot", side=_gp + [(U + 0.2, 3.0), (UM_GATE, 3.0)], top=_tp + [(-0.3, 4.0), (_tp[0][0], 4.0)],
             seam=(UM_GATE, U + 1.0), cavity=sk.Tub(0.45, 0.46, Y_GATE + 0.02, 1.90, wall="BootLiner")),
]
root = cp.empty(NAME)
skin, T = sh.build(side_regions, top_regions, PANELS)
for un in HEAD:
    un.cavity(skin)
rig = cp.lamp_rig(root, {})
LAMPS = cl.build(HEAD + [TURN], rig)
TAIL_OBJS = tc.build(TAILS, rig)
it = Geo()
sh.lining(it, BELT, Y_COWL - 0.1, YR + 0.1)
body, panes = sh.finish(root, [("glass_front", "LR", "body_glass_front"), ("glass_rear", "LR", "body_panel_boot_glass")] + [
    (tag, s_, name % s_) for s_ in "LR" for tag, name in (("glass_a", "body_panel_door_%s_glass"), ("glass_b", "body_panel_rdoor_%s_glass"),
                                                          ("glass_c", "body_glass_%s3"))])
cl.attach(LAMPS, body)
tc.attach(TAIL_OBJS, body)
SG = cp.Surf(body, *panes, *sh.panel_objs.values())
PO = sh.panel_objs


def mx(p, sx):
    return Vector((sx * p.x, p.y, p.z))


def across(pts):
    """A path across the car from its mirror image to itself (pts: the left half, from the centre line outward)."""
    return [Vector((-p.x, p.y, p.z)) for p in reversed(pts[1:])] + list(pts)


gb = Geo()
FINE = [(-0.004, -0.0025), (0.004, -0.0025), (0.004, 0.0025), (-0.004, 0.0025)]
SLAT = [(-0.006, -0.005), (0.006, -0.005), (0.006, 0.005), (-0.006, 0.005)]
for z in np.linspace(0.567, 0.663, 5):
    gb.sweep(across([side.P(u, z, -0.009) for u in (0.0, 0.19, 0.378)]), FINE, "TrimGrey", up=(0, 0, 1))
for x in np.linspace(-0.345, 0.345, 11):
    gb.bar(mx(side.P(abs(x), 0.552, -0.009), 1 if x >= 0 else -1), mx(side.P(abs(x), 0.678, -0.009), 1 if x >= 0 else -1), 0.004, 0.006, "TrimGrey", (0, -1, 0))
cp.merge_into(PO["body_panel_grille"], gb)
gb.bm.free()
gb = Geo()
for z in (0.280, 0.325, 0.370):
    gb.sweep(across([side.P(u, z, -0.022) for u in (0.0, 0.16, 0.325)]), SLAT, "TrimGrey", up=(0, 0, 1))
cp.merge_into(PO["body_panel_bumper_front"], gb)
gb.bm.free()
d = Geo()
Y_SP, X_SP = Y_ROOF - 0.110, 0.560
zr = SG.z(0.0, Y_SP)
blade = [(Y_SP, 0.002), (Y_SP + 0.065, 0.022), (Y_SP + 0.180, 0.056), (Y_SP + 0.235, 0.070), (Y_SP + 0.238, 0.058), (Y_SP + 0.180, 0.038),
         (Y_SP + 0.090, 0.010), (Y_SP + 0.040, -0.004)]
d.sweep([Vector((x, 0.0, SG.z(x, Y_SP))) for x in lin(-X_SP, X_SP, 11)], [(-y, v) for y, v in blade], "CarPaint", up=(0, 0, 1))
ze_ = SG.z(X_SP, Y_SP)
plate = [(Y_SP + dy, SG.z(X_SP + 0.007, Y_SP + dy) - 0.004) for dy in (-0.008, 0.090, 0.168)]
plate += [(Y_SP + 0.246, ze_ + 0.052), (Y_SP + 0.246, ze_ + 0.078), (Y_SP + 0.180, ze_ + 0.064), (Y_SP - 0.008, ze_ + 0.010)]
print("WING roof z %.3f, its tail at z %.3f over the glass at %.3f; plate %s" % (zr, zr + 0.070, SG.z(0.0, Y_SP + 0.235), [(round(a, 3), round(b, 3)) for a, b in plate]))
for m in (False, True):
    d.prism(plate, "Trim", (X_SP, 0.0, 0.0), (0, 1, 0), (0, 0, 1), 0.014, bevel=0.003, mirror=m)
cp.exhaust_tip(d, (X_PIPE, Y_PIPE, Z_PIPE), r=0.038, length=0.22)
Mg = Geo()
mg = Geo()
x0, x1, y0, y1, z0, z1 = X_MIRROR - 0.150, X_MIRROR, -0.625, -0.530, 0.930, 1.030
mg.rbox((x0, y0, z0), (x1, y1, z1), "Trim", 0.026, 3)
cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
for v in mg.bm.verts:
    t = clamp((v.co.y - y0) / (y1 - y0), 0.0, 1.0)
    sc = lerp(0.72, 1.0, t ** 0.5)
    v.co.x = cx + (v.co.x - cx) * sc
    v.co.z = cz + (v.co.z - cz) * sc - (1 - sc) * 0.010
dx = X_MIRROR - max(v.co.x for v in mg.bm.verts)
for v in mg.bm.verts:
    v.co.x += dx
mg.shade(50)
Mg.stamp(mg)
mg.bm.free()
Mg.poly([(x0 + dx + 0.020, y1 + 0.0012, z0 + 0.018), (x1 - 0.018, y1 + 0.0012, z0 + 0.018), (x1 - 0.018, y1 + 0.0012, z1 - 0.018), (x0 + dx + 0.020, y1 + 0.0012, z1 - 0.018)],
        "Mirror", (0, 1, 0))
foot = side.P(uy(-0.580), BELT(-0.580) + 0.028)
Mg.bar(foot + Vector((-0.015, 0, 0)), Vector((x0 + dx + 0.04, -0.580, z0 + 0.03)), 0.065, 0.040, "Trim", (0, 0, 1), 0.012)
cp.side_pair(Mg, "body_panel_mirror", body)
cp.wiper(d, SG, (0.50, sh.ycr(0, 0.50) + 0.020), (0.16, sh.ycr(0, 0.16) + 0.075), blade=0.46)
cp.wiper(d, SG, (-0.12, sh.ycr(0, 0.12) + 0.020), (-0.46, sh.ycr(0, 0.46) + 0.075), blade=0.42)
gw = Geo()
cp.wiper(gw, SG, (0.0, GLASS_R[2] + 0.022), (-0.22, GLASS_R[2] - 0.020), blade=0.30)
cp.merge_into(PO["body_panel_boot"], gw)
gw.bm.free()
d.to_object("body_details", body)

# under the bonnet: a transverse turbo four, its radiator before it
eg = Geo()
xe, ye0, ye1 = 0.36, Y_BAY0 + 0.08, Y_BAY1 - 0.08
ztop = min(t_low(x, y) for x in np.linspace(-xe, xe, 7) for y in np.linspace(ye0, ye1, 7)) - 0.012 - 0.040
cp.engine(eg, (-xe, ye0, Z_BAY), (xe, ye1, ztop), layout="inline", n=4, slant=-10.0, front=1, turbo=True, intake="box", cover="red", radiator=(0.24, ye0 + 0.06, ztop - 0.10))
zr = min(t_low(x, Y_BAY0 - 0.02) for x in np.linspace(-0.44, 0.44, 5)) - 0.060
eg.rbox((-0.44, Y_BAY0 - 0.05, Z_BAY + 0.02), (0.44, Y_BAY0, zr), "EngineMetal", 0.01, 1)
eg.tube([(0.30, Y_BAY0, zr - 0.06), (0.30, Y_BAY0 + 0.06, zr - 0.08), (0.24, ye0 + 0.06, ztop - 0.10)], 0.022, "Hose", 6)
eg.to_object("body_engine", body)

ys = list(np.arange(-0.60, 1.74, 0.2)) + [1.74]
wall = [(side.P(uy(y), BELT(y)).x - 0.035, y, BELT(y) + 0.004) for y in ys]
ZFL = 0.30
for sx in (1, -1):
    it.grid([[(sx * w[0], w[1], ZFL) for w in wall], [(sx * w[0], w[1], w[2]) for w in wall]], "Interior", (-sx, 0, 0))
it.grid([[(-w[0], w[1], ZFL) for w in wall], [(w[0], w[1], ZFL) for w in wall]], "Interior", (0, 0, 1))
w0, w1 = wall[0], wall[-1]
it.poly([(-w0[0], w0[1], ZFL), (w0[0], w0[1], ZFL), (w0[0], w0[1], w0[2]), (-w0[0], w0[1], w0[2])], "Interior", (0, 1, 0))
it.poly([(-w1[0], w1[1], ZFL), (w1[0], w1[1], ZFL), (w1[0], w1[1], w1[2]), (-w1[0], w1[1], w1[2])], "Interior", (0, -1, 0))
it.rbox((-0.46, 1.36, ZFL), (0.46, 1.74, 0.70), "Interior", 0.02)
it.rbox((-0.68, 1.34, 0.69), (0.68, 1.74, 0.75), "Interior", 0.02)
cp.dashboard(it, Y_COWL + 0.07, Y_COWL + 0.38, 0.890, 0.69, 0.52, cluster_x=0.36)
cp.steering_wheel(it, (0.36, Y_COWL + 0.58, 0.875), tilt=20.0, r=0.175, spokes=3, column=0.22)
for sx in (1, -1):
    cp.seat(it, sx * 0.36, -0.02, 0.50, w=0.50, cushion=0.46, back_h=0.62, recline=14.0, bolster=0.05)
cp.seat(it, 0.0, 0.74, 0.52, w=0.92, cushion=0.42, back_h=0.50, recline=18.0, bench=True)
it.rbox((-0.08, Y_COWL + 0.36, 0.29), (0.08, 0.46, 0.46), "Dash", 0.03)
cp.gear_lever(it, 0.0, -0.06, 0.46, h=0.14)
cp.rearview_mirror(it, (0.0, Y_HEAD - 0.030, 1.190))
it.to_object("body_interior", body)

ul = Geo()
wells = []
for uc, yc in ((uAF, AXF), (uAR, AXR)):
    rim = [side.P(u, z, LIP) for u, z in arch(uc, 0.0, 40, -20.0, 200.0)]
    wells.append((rim, (yc, WR)))
sh.underside(ul, wells, 0.48, 0.19)
u_ = Geo()
u_.both(ul)
ul.bm.free()
u_.rbox((-0.36, AXF - 0.22, 0.105), (0.30, AXF + 0.18, 0.175), "Chassis", 0.03)
u_.cyl((0.0, AXF + 0.18, 0.14), (0.0, AXR - 0.12, 0.145), 0.028, "Chassis", 10)
u_.ball((0.0, AXR, 0.175), 0.075, "Chassis", 12, 6)
for sx in (1, -1):
    u_.cyl((sx * 0.08, AXR, 0.18), (sx * 0.66, AXR, WR), 0.020, "Chassis", 8)
    u_.cyl((sx * 0.47, AXR - 0.15, 0.19), (sx * 0.65, AXR, WR - 0.09), 0.024, "Chassis", 8)
    u_.cyl((sx * 0.25, AXF, 0.17), (sx * 0.66, AXF, WR), 0.020, "Chassis", 8)
    u_.cyl((sx * 0.47, AXF + 0.14, 0.19), (sx * 0.65, AXF, WR - 0.09), 0.024, "Chassis", 8)
u_.tube([(-0.20, AXF + 0.18, 0.135), (-0.26, -0.30, 0.130), (-0.26, 0.50, 0.130)], 0.026, "Exhaust", 8)
u_.rbox((-0.40, 0.50, 0.100), (-0.18, 0.96, 0.165), "Exhaust", 0.03)
u_.tube([(-0.30, 0.96, 0.130), (-0.40, 1.30, 0.170), (-0.42, 1.70, 0.215), (X_PIPE, 1.80, Z_PIPE), (X_PIPE, Y_PIPE - 0.14, Z_PIPE)], 0.028, "Exhaust", 8)
u_.rbox((0.04, 1.42, 0.110), (0.46, 1.78, 0.175), "Chassis", 0.04)
u_.to_object("body_under", body)
# the exhaust and engine boxes stay above the body's lower edge (seen from the side they read as a loose block)
cp.tuck_under(body, (AXF, AXR), ARX, keep=[(X_PIPE, Y_PIPE - 0.16, Z_PIPE)])

W = 0.205
RIM = 0.210
af = cw.flange_a(W)
wheel = dict(R=WR, W=W, rim_R=RIM, N=40, rim_mat="Rim", barrel_mat="RimShade", tyre=dict(grooves=3, bulge=0.008),
             disc=dict(r=0.136, a=af - 0.072, th=0.022), caliper=dict(mat="RimShade"),
             face=[dict(kind="spokes", n=15, r0=0.044, r1=RIM - 0.004, a0=af - 0.042, a1=af - 0.007, w0=0.016, w1=0.022, th=0.024, mat="Rim",
                        side_mat="RimShade", curve=0.8),
                   dict(kind="ring", prof=[(af - 0.062, 0.0), (af - 0.062, 0.064), (af - 0.028, 0.058), (af - 0.028, 0.0)], mat="Rim", N=20),
                   dict(kind="cap", r=0.026, a=af - 0.028, h=0.006, mat="RimShade", shape="flat"),
                   dict(kind="lugs", n=5, r=0.042, a=af - 0.030, mat="RimShade", size=0.007, h=0.010, phase=54.0)])
cw.add_wheels(root, wheel, wheel, TRACK, TRACK, AXF, AXR)

cp.finish(root, rig, NAME, OUT, panels=cp.PANELS4)
