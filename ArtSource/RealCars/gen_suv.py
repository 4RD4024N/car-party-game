"""
The full-size SUV ("SUV"): boxy five-door, upright tailgate, running boards, 20-inch wheels, pipe under the rear bumper on
the left. No lettering, emblems or plates. Built for Unity (ARABA_MODELI_TEKNIK.md) from carskin.py surfaces plus
carparts.py / carwheels.py. Takes the Kenney model's slot (same name), so the game drives it with that car's tuning.

  blender -b --python gen_suv.py -- <out .blend>

Blender: Z up, front -Y, car's left +X, metres, ground Z=0.

Body: the top-view outline (the Guide) is the base body. Bumpers are outward (negative) offsets fading along the
flanks. The canopy runs flat to the tail; the tailgate and its glass sit on the side patch, not the top.
"""
import bpy, bmesh, math, sys, os
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import carparts as cp
import carwheels as cw
import carskin as sk
import carheadlamps as hl
import cartaillamps as tl
from carparts import Geo, lerp, lin, clamp, smooth01
from carskin import Pchip, Region, Line
from mathutils import Vector

NAME = "suv"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None

cp.reset()
cp.materials(CarPaint=((0.150, 0.250, 0.400), 0.35, 0.30),
             Seat=((0.200, 0.135, 0.085), 0.0, 0.72),
             TrimGrey=((0.045, 0.047, 0.050), 0.0, 0.65),
             Cladding=((0.036, 0.038, 0.042), 0.0, 0.78),
             Satin=((0.44, 0.45, 0.47), 0.7, 0.40))

AXF, AXR = -1.475, 1.475  # wheelbase 2.95
TRACK = 0.835
WR = 0.405  # tyre 275/55 R20
ARX, ARZ, ARP = 0.485, 0.475, 3.6  # half length, height over wheel centre, squareness
YF, YR = -2.405, 2.645  # bounding box ends, 5.05 m
XB = 0.965
X_MIRROR = 1.090  # bounding box width
Z_TOP = 1.885  # bounding box height
X_PIPE = 0.44 * X_MIRROR  # CarFx.ExhaustLocations: .28 across the mirrors' width, .15 of height up
Z_PIPE = 0.15 * Z_TOP
Y_PIPE = YR - 0.012
RN, RT = 0.050, 0.045
YN, YT = YF + RN, YR - RT
RGN, RGT = 0.200, 0.240
BOW_N, BOW_T = 0.040, 0.022
FLARE = 0.022
LIP = -0.020
Z_SH = 1.075
GL_S, GL_T = 0.190, 0.210

WG = Pchip([YN, -1.90, AXF, -0.80, 0.50, AXR, 2.20, YT], [0.935, 0.952, 0.962, XB, XB, XB, 0.957, 0.945])


def outline(x, y):
    k = x / XB
    y2 = y + BOW_N * k * k * smooth01((YN + 0.32 - y) / 0.32) - BOW_T * k * k * smooth01((y - YT + 0.26) / 0.26)
    return x * WG(clamp(y, YN, YT)) / XB, y2


G = sk.Guide([outline(p.x, p.y) for p in sk.arc_path([(0, YN), (XB, YN), (XB, YT), (0, YT)], [RGN, RGT], 0.004)])
G.T[0], G.T[-1] = (1.0, 0.0), (-1.0, 0.0)
assert np.all(np.diff(G.P[:, 1]) > -1e-9), "outline folds back"
U = G.U
uy = G.u_of_y
UN = G.u_front((XB - RGN) * WG(YN) / XB - 0.004)
UT = U - G.u_rear((XB - RGT) * WG(YT) / XB - 0.004)

ZE = Pchip([-2.50, YN, -1.90, AXF, -1.10, -0.85, -0.40, 0.40, 2.80],
           [1.098, 1.108, 1.128, 1.150, 1.164, 1.169, 1.150, 0.900, 0.880])
CRN = Pchip([-2.50, YN, -1.90, AXF, -1.00, -0.80, 2.80], [0.014, 0.016, 0.022, 0.024, 0.020, 0.012, 0.0])
ZB = Pchip([-2.50, -2.10, -1.90, -0.90, 0.90, 1.95, 2.20, 2.80], [0.360, 0.360, 0.330, 0.300, 0.300, 0.330, 0.370, 0.370])
ZS = Pchip([-2.50, -1.40, 1.40, 2.80], [0.640, 0.640, 0.680, 0.680])
BELT = Pchip([-1.20, 0.50, 2.80], [1.195, 1.195, 1.195])
X_HUMP = (0.360, 0.470)


def t_low(x, y):
    ax = abs(x)
    hump = 0.022 * clamp((X_HUMP[1] - ax) / (X_HUMP[1] - X_HUMP[0]), 0.0, 1.0) * smooth01((y - YN - 0.06) / 0.30)
    return ZE(y) + max(0.0, CRN(y)) * (1.0 - min(ax / 0.85, 1.2) ** 2.2) + hump


def section(y, cabin, e=0.0):
    """(z, inward offset) rows, bottom to top; negative offsets stand OUT of the base body. e: how far the bumper's
    end stands out here. Rows 0-3 the lower body, 4-5 the bumper's upper edge, 6 the shoulder crease, 7 its facet,
    then the wing on past the bonnet's edge, or the shoulder rolling in to the belt (8) and the glass."""
    zb, zs = ZB(y), ZS(y)
    rows = [(zb, 0.050 - e), (zb + 0.030, 0.022 - e), (zb + 0.110, 0.005 - e), (0.540, -e), (zs, 0.001 - e), (zs + 0.014, 0.000)]
    if cabin:
        zg, ag = BELT(y), 0.034
        return rows + [(Z_SH, 0.000), (Z_SH + 0.040, 0.008), (zg, ag)] + [(z, ag + GL_S * (z - zg)) for z in (1.50, 1.80, 2.00, 2.20)]
    ze = ZE(y)
    return rows + [(min(Z_SH, ze - 0.085), 0.000), (ze - 0.035, 0.006), (ze + 0.020, 0.022), (ze + 0.10, 0.07), (ze + 0.25, 0.22),
                   (ze + 0.45, 0.47), (ze + 0.70, 0.82)]


# nose and tail rows at the sides' row heights: 3 bumper face, 4-5 shelf, then upright face; tailgate glass leans in from belt (8) to roof
ZN = ZE(YN)
NOSE = [(0.360, 0.050 - RN), (0.390, 0.022 - RN), (0.470, 0.005 - RN), (0.540, -RN), (0.640, 0.001 - RN), (0.654, 0.000), (ZN - 0.082, 0.010),
        (ZN - 0.032, 0.016), (ZN + 0.023, 0.040), (ZN + 0.10, 0.10), (ZN + 0.25, 0.30), (ZN + 0.45, 0.65), (ZN + 0.70, 1.05)]
TAIL = [(0.370, 0.050 - RT), (0.400, 0.022 - RT), (0.480, 0.005 - RT), (0.560, -RT), (0.680, 0.001 - RT), (0.694, 0.000), (Z_SH, 0.000),
        (Z_SH + 0.040, 0.003), (1.195, 0.010)] + [(z, 0.010 + GL_T * (z - 1.195)) for z in (1.50, 1.80, 2.00, 2.20)]
Y_S0, Y_S1 = -2.130, 2.340
Y_W, Y_C = -1.020, -0.930
SECT = [(Y_S0, False, 0.030), (-2.030, False, 0.010), (AXF, False, 0.0), (-1.20, False, 0.0), (Y_W, False, 0.0), (Y_C, True, 0.0),
        (-0.50, True, 0.0), (0.10, True, 0.0), (0.60, True, 0.0), (1.00, True, 0.0), (AXR, True, 0.0), (2.050, True, 0.008), (Y_S1, True, 0.030)]
uS0, uS1, uW, uC = uy(Y_S0), uy(Y_S1), uy(Y_W), uy(Y_C)
uAF, uAR = uy(AXF), uy(AXR)
ENDS = [(0.0, 1.0), (uS0, 1.0), (uAF, 0.0), (uAR, 0.0), (uS1, 1.0), (U, 1.0)]
side = sk.Side(G, [(0.0, NOSE), (UN, NOSE)] + [(uy(y), section(y, c, e)) for y, c, e in SECT] + [(U - UT, TAIL), (U, TAIL)],
               kinks={4: ENDS, 5: ENDS,
                      6: [(0.0, 0.0), (UN, 0.0), (uS0, 0.6), (uAF, 1.0), (uS1, 1.0), (U - UT, 0.3), (U, 0.3)],
                      8: [(0.0, 0.0), (uW, 0.0), (uC, 1.0), (U, 1.0)]})

# roof runs on past the tail; the tail's own section ends it
SCR = 1.19
Y_RF, Z_RF = -0.445, 1.815
ZP = sk.profile([(Y_RF - 1.25, Z_RF - 1.25 * SCR), (Y_RF, Z_RF), (0.75, 1.842), (YT + 0.40, 1.800)], [0.16, 18.0])
CROWN = 0.045


def t_can(x, y):
    k = (abs(x) / 0.80) ** 2
    wf = 1.0 - smooth01((y - Y_RF + 0.05) / 0.45)
    return ZP(y - 0.075 * k * wf) - CROWN * x * x


SETBACK = Pchip([0.0, UN, uS0, uy(-1.30), uW, uC, uy(-0.30), uy(2.20), U - UT, U],
                [0.030, 0.030, 0.034, 0.036, 0.030, 0.026, 0.034, 0.034, 0.030, 0.030])
ZROWS = [0.345, 0.405, 0.475, 0.545, 0.715, 0.785, 0.855, 0.925, 0.995, 1.155, 1.270, 1.370, 1.470, 1.570, 1.670]
AT = (UN, U - UT, uW, uy(0.5 * (Y_W + Y_C)), uC, uS0, uS1)
sh = sk.Shell(side, t_low, t_can, sk.stations(G, 0.090, 0.038, at=AT), SETBACK, k=3, zrows=ZROWS, top_step=0.100, top_w=1.0,
              crease_x=(X_HUMP, ()))
Y_COWL = sh.feet[0]


def zt(y):
    return sh.z_top(uy(y))


def SV(pts):
    """Side view (y, z) -> the side patch's (u, z)."""
    return [(uy(p[0]), p[1]) for p in pts]


def tp(pts):
    """Points given on the tail (distance from its centre line, z) -> the side patch's (u, z)."""
    return [(U - a, z) for a, z in pts]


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


def pane(y0, y1, lo, m, r=0.03, step=0.04):
    """A side window: from 'lo' over the belt to 'm' under the roof rail / pillar edge."""
    ys = list(np.arange(y0, y1 - 1e-6, step)) + [y1]
    n = len(ys)
    pts = [(y, BELT(y) + lo) for y in ys] + [(y, zt(y) - m) for y in reversed(ys)]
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


for y in lin(-2.3, 2.5, 25):
    print("LINE y %6.2f  edge z %.3f  half width at .60 %.3f at 1.15 %.3f" % (y, zt(y), side.P(uy(y), 0.60).x, side.P(uy(y), 1.15).x))
V = sh.z_top(0.0)
ZTT = sh.z_top(U)
print("NOSE top z %.3f  TAIL top z %.3f  cowl y %.3f  UN %.3f UT %.3f U %.3f" % (V, ZTT, Y_COWL, UN, UT, U))
print("EDGE nose  " + "  ".join("%.2f:%.3f" % (u, sh.z_top(u)) for u in lin(0.0, 1.3, 14)))
print("EDGE tail  " + "  ".join("%.2f:%.3f" % (a, sh.z_top(U - a)) for a in lin(0.0, 1.3, 14)))

Y_FD, Y_BP, Y_RD = -0.800, 0.100, 1.020
Y_DL1 = 2.125
Z_DOOR = 0.470
Y_DLO = scan(lambda y: zt(y) - 0.020 - BELT(y) > 0.012, -1.00, 0.0)
Y_GA = scan(lambda y: zt(y) - 0.046 - BELT(y) - 0.022 > 0.060, -1.00, 0.0)
Y_MIR = Y_GA + 0.045
GZ0, GZ1, GU = 0.675, V - 0.030, 0.520
LZ1, LU0, LU1 = V - 0.044, 0.548, 1.030
LZ0 = LZ1 - 0.234
ZTG = ZTT - 0.030
A_TG = 0.725
print("WINDOWS band from y %.3f, glass from y %.3f; grille to z %.3f, lamps to z %.3f; tailgate to z %.3f" % (Y_DLO, Y_GA, GZ1, LZ1, ZTG))

HL = hl.Unit(side, sk.rrect(LU0, LZ0, LU1, LZ1, 0.022), depth=lambda u, z: lerp(0.078, 0.036, smooth01((u - 0.84) / 0.19)),
             frame=("Satin", 0.010, 0.004), wall="LampSilver", name=NAME, panel="body_panel_headlamp_{s}")
ZA0, ZA1, UB = LZ0 + 0.017, LZ1 - 0.017, LU0 + 0.027
HL.guide([(0.860, ZA1), (UB, ZA1), (UB, ZA0), (0.860, ZA0)], width=0.016)
for zc in (LZ0 + 0.071, LZ1 - 0.071):
    HL.pad(sk.rrect(0.598, zc - 0.041, 0.680, zc + 0.041, 0.014), depth=0.030, mat="LampSilver", base="LampSilver", thick=0, tag=None)
    HL.projector(0.639, zc, r=0.027, ring=0.009)
HL.reflector(0.772, 0.5 * (LZ0 + LZ1), w=0.088, h=0.150, depth=0.045)
HL.pad(sk.rrect(0.888, ZA0 - 0.008, 1.010, ZA1 + 0.008, 0.012), depth=0.018, crown=0.003)
TA0, TA1, TZ0, TZ1 = 0.774, 0.986, 0.856, 1.494
TL = tl.Unit(side, tr(TA0, TZ0, TA1, TZ1, 0.018), depth=lambda u, z: lerp(0.050, 0.038, smooth01((U - u - 0.80) / 0.18)), name=NAME)
TL.bar(tp([(0.940, TZ1 - 0.016), (TA0 + 0.024, TZ1 - 0.016), (TA0 + 0.016, TZ1 - 0.024), (TA0 + 0.016, TZ0 + 0.024),
           (TA0 + 0.024, TZ0 + 0.016), (0.940, TZ0 + 0.016)]), width=0.012, step=0.025)
TL.block(tr(0.806, 1.288, 0.966, 1.462, 0.006))
TL.block(tr(0.806, 1.152, 0.966, 1.272, 0.006), mat="LensAmber", tag="TurnRear")
TL.block(tr(0.806, 1.044, 0.966, 1.136, 0.006), mat="LensWhite", tag="Reverse")
TL.block(tr(0.806, 0.888, 0.966, 1.028, 0.006))
TAIL_UNITS = [TL]
CLAD = Pchip([0.0, UN, uS0, uy(AXF + 0.60), uy(AXR - 0.60), uS1, U - UT, U], [0.445, 0.445, 0.440, 0.455, 0.455, 0.480, 0.500, 0.500])


def bumper_front_path():
    """The front bumper's shut line: over its shelf across the nose and round the corner (the old corner groove), then
    down in front of the flare."""
    z5, uE = side.zf[5], uy(AXF - ARX - 0.095)
    pts = [(-0.10, z5(0.0) + 0.006)] + [(u, z5(u) + 0.006) for u in np.linspace(0.0, uE, 26)] + [(uE, 0.0)]
    rr = [0.0] * len(pts)
    rr[-2] = 0.020
    return [(p.x, p.y) for p in sk.round_poly(pts, rr, 3, closed=False)]


Z_TGB = 0.716                   # the tailgate's lower edge


def bumper_rear_path():
    """The rear bumper's shut line from where it leaves the tailgate's lower edge: round the tail's corner over its shelf
    (the old corner groove), then down behind the flare. The bumper's outline runs on under the tailgate."""
    z5, uE = side.zf[5], uy(AXR + ARX + 0.095)
    pts = [(U - A_TG + 0.030, Z_TGB), (U - A_TG - 0.010, Z_TGB - 0.004)] + [(u, z5(u) + 0.006) for u in np.linspace(U - A_TG - 0.050, uE, 26)]
    pts += [(uE, 0.0)]
    rr = [0.0] * len(pts)
    rr[1], rr[-2] = 0.010, 0.020
    return [(p.x, p.y) for p in sk.round_poly(pts, rr, 3, closed=False)]


def tailgate_path():
    return sk.round_poly([(U + 0.2, Z_TGB), (U - A_TG, Z_TGB), (U - A_TG, ZTG), (U + 0.2, ZTG)], [0, 0.03, 0.06, 0], 3, closed=False)


def door_outline():
    """The doors' common shut line (front and rear door, the rear one round the arch) in the side view (y, z)."""
    arc = [(G.at(u)[1], z) for u, z in arch(uAR, 0.105, 60, 177.0, 0.0) if Z_DOOR + 0.012 < z < 0.800 and u < uy(Y_RD) - 0.004]
    top = [(y, belt_run(y)) for y in np.linspace(Y_RD, Y_FD, 22)]
    return sk.round_poly([(Y_FD, Z_DOOR), (arc[0][0] - 0.004, Z_DOOR)] + arc + [(Y_RD, arc[-1][1] + 0.050)] + top,
                         [0.04, 0.02] + [0] * len(arc) + [0.05, 0.03] + [0] * 20 + [0.03], 3)


def side_regions(left):
    R, L = [], []
    us, zf = sh.us, side.zf
    for k in (4, 5):
        L.append(Line([(u, zf[k](u)) for u in us if u <= uy(AXF - ARX - 0.10)], sharp=True, step=0.3))
        L.append(Line([(u, zf[k](u)) for u in us if u >= uy(AXR + ARX + 0.10)], sharp=True, step=0.3))
    L.append(Line([(u, zf[6](u)) for u in us if uS0 <= u <= uS1], sharp=True, step=0.3))
    belt = [u for u in us if u >= uC and sh.z_top(u) > zf[8](u) + 0.03]
    for part in ([u for u in belt if u < U - TA1 - 0.030], [u for u in belt if u > U - TA0 + 0.030]):
        L.append(Line([(u, zf[8](u)) for u in part], sharp=True, step=0.3))
    R.append(Region([(-0.1, 0.05), (U + 0.1, 0.05), (U + 0.1, CLAD(U))] + [(u, CLAD(u)) for u in reversed(us)] + [(-0.1, CLAD(0.0))],
                    level=None, mat="Cladding", step=0.2, name="cladding"))
    ys = list(np.linspace(AXF + ARX + 0.115, AXR - ARX - 0.115, 12))
    R.append(Region(SV([(y, ZB(y) - 0.02) for y in ys] + [(y, 0.455) for y in reversed(ys)]), level=0.010, ramp=0.010, mat="Cladding",
                    ramp_mat="Cladding", step=0.2, name="sill"))
    R.append(Region(SV(sk.rrect(AXF + ARX + 0.130, 0.612, AXR - ARX - 0.135, 0.656, 0.012)), level=0.008, ramp=0.006, mat="Cladding", ramp_mat="Cladding",
                    name="rub"))
    for uc in (uAF, uAR):
        R.append(Region(arch(uc, 0.085), inner=arch(uc, 0.040), level=FLARE, mat="Cladding", ramp_mat="Cladding", sharp=(True, True), step=0.2,
                        name="flare"))
        R.append(Region(arch(uc, 0.014), inner=arch(uc, 0.0), level=LIP, hole=True, ramp_mat="Cladding", step=0.2, name="arch"))
    R.append(Region(sk.rrect(-0.3, GZ0, GU, GZ1, 0.030), level=0.005, ramp=0.005, mat="Satin", ramp_mat="Satin", name="surround"))
    R.append(Region(sk.rrect(-0.3, GZ0 + 0.026, GU - 0.026, GZ1 - 0.026, 0.018), level=-0.032, ramp=0.012, mat="GrilleDark", ramp_mat="Trim",
                    name="grille"))
    R += HL.regions()
    R.append(Region(sk.rrect(-0.3, 0.468, 0.470, 0.590, 0.022), level=-0.030, ramp=0.012, mat="GrilleDark", ramp_mat="Trim", name="intake"))
    R.append(Region(sk.rrect(0.565, 0.478, 0.790, 0.582, 0.014), level=-0.014, ramp=0.008, mat="Trim", ramp_mat="Trim", name="fog_unit"))
    R.append(Region(sk.rrect(0.585, 0.496, 0.770, 0.564, 0.008), level=-0.010, ramp=0.003, mat="LensWhite", ramp_mat="ChromeDark", name="fog"))
    R.append(Region(sk.round_poly([(-0.3, 0.30), (0.420, 0.30), (0.360, 0.432), (-0.3, 0.432)], 0.02, 3), level=0.006, ramp=0.006, mat="Satin",
                    ramp_mat="Satin", name="skid"))
    for un in TAIL_UNITS:
        R += un.regions()
    g = tr(-0.2, BELT(YT) + 0.035, 0.665, ZTT - 0.070, 0.05)
    R.append(Region(sk.offset_poly(g, 0.018), mat="Rubber", name="glass_rear_seal"))
    R.append(Region(g, level=-0.004, ramp=0.003, mat="Glass", ramp_mat="Rubber", name="glass_rear"))
    R.append(Region(tr(-0.2, 1.118, 0.690, 1.166, 0.012), level=0.006, ramp=0.005, mat="Satin", ramp_mat="Satin", name="bar"))
    R.append(Region(tr(-0.2, 1.050, 0.140, 1.096, 0.010), level=-0.014, ramp=0.008, mat="Trim", ramp_mat="Trim", name="grip"))
    R.append(Region(tp([(-0.2, 0.674), (0.620, 0.674), (0.620, 0.700), (-0.2, 0.700)]), level=None, mat="Trim", step=0.2, name="step"))
    R.append(Region(tr(0.520, 0.575, 0.700, 0.612, 0.006), level=0.002, ramp=0.002, mat="LensRedDeep", ramp_mat="Trim", name="reflector"))
    R.append(Region(tp(sk.round_poly([(-0.3, 0.30), (0.400, 0.30), (0.340, 0.470), (-0.3, 0.470)], 0.02, 3)), level=0.006, ramp=0.006, mat="Satin",
                    ramp_mat="Satin", name="skid_rear"))
    R.append(Region(SV(pane(Y_DLO, Y_DL1, 0.0, 0.020, r=0.0)), level=-0.003, ramp=0.003, mat="Trim", ramp_mat="Trim", name="dlo"))
    for nm, a, b in (("glass_a", Y_GA, Y_BP - 0.055), ("glass_b", Y_BP + 0.055, Y_RD - 0.055), ("glass_c", Y_RD + 0.055, Y_DL1 - 0.028)):
        R.append(Region(SV(pane(a, b, 0.022, 0.046)), level=-0.006, ramp=0.003, mat="Glass", ramp_mat="Rubber", name=nm))
    GR, GL = [], []
    paths = [(SV(door_outline()), True), (SV([(Y_BP, Z_DOOR), (Y_BP, belt_run(Y_BP))]), False), (bumper_front_path(), False),
             (bumper_rear_path(), False), (tailgate_path(), False)]
    if not left:
        paths.append((SV(sk.rrect(2.085, 0.865, 2.215, 0.985, 0.02)), True))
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


Y_HEAD = Y_RF - 0.070
Y_RL0, Y_RL1 = Y_RF + 0.230, YT - 0.420


def hood_outline():
    B, iA = sh.B, sh.us.index(sh.kinks[0])
    hood = [tuple(p) for p in sk.offset_line(B[:iA + 1], -0.045) if p[1] < sh.ycr(0, p[0]) - 0.13]
    k = len(hood)
    hood += [(x, sh.ycr(0, x) - 0.095) for x in np.linspace(hood[-1][0], 0.0, 8)]
    return sym([(p.x, p.y) for p in sk.round_poly(hood, [0.0] * k + [0.05] + [0.0] * 7, 4, closed=False)])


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
            L.append(Line([(s * x, y) for y in np.arange(YN + 0.14, sh.ycr(0, x) - 0.125, 0.08)], step=0.2))
    for y in lin(-1.560, -1.395, 4):
        R.append(Region(sk.rrect(0.105, y - 0.011, 0.305, y + 0.011, 0.008), level=-0.010, ramp=0.005, mat="GrilleDark", ramp_mat="Trim", name="outlet"))
    xc = B[iA][0] - 0.06
    R.append(Region(sym([(x, sh.ycr(0, x) - 0.080) for x in np.linspace(0, xc, 8)] + [(x, sh.ycr(0, x) - 0.008) for x in np.linspace(xc, 0, 8)]),
                    level=-0.003, ramp=0.003, mat="Trim", ramp_mat="Trim", name="scuttle"))
    g = screen(lambda x: sh.ycr(0, x) + 0.030, lambda x: Y_HEAD + 0.075 * (x / 0.8) ** 2, lambda y: sh.xB(y) - 0.045)
    R.append(Region(sk.offset_poly(g, 0.016), mat="Rubber", name="glass_front_seal"))
    R.append(Region(g, level=-0.004, ramp=0.003, mat="Glass", ramp_mat="Rubber", name="glass_front"))
    R.append(Region(sk.strip([(sh.xB(y) - 0.060, y) for y in np.linspace(Y_RL0 - 0.06, Y_RL1 + 0.06, 18)], 0.050), level=-0.003, ramp=0.003, mat="Trim",
                    ramp_mat="Trim", name="channel"))
    sun = sk.rrect(-0.40, Y_RF + 0.36, 0.40, Y_RF + 0.98, 0.07, 4)
    rg, ln = sk.gap(sun, [sun], width=0.007, depth=0.005, island_mat="Glass", name="glass_sun")
    R += rg
    L += ln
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


Y_BAY0, Y_BAY1, Z_BAY, X_BAY = -2.20, -1.12, 0.52, 0.50      # the engine bay's floor (between the wheel wells)
PANELS = [
    sk.Panel("grille", tags=("surround", "grille"), cavity=0.05),
    sk.Panel("bumper_front", side=closed_below(bumper_front_path())),
    sk.Panel("bumper_rear", side=closed_below([(U + 0.2, Z_TGB)] + bumper_rear_path())),
    sk.Panel("door", side=sk.clip_poly(SV(door_outline()), 0, uy(Y_BP)), per_side=True, cavity=0.03),
    sk.Panel("rdoor", side=sk.clip_poly(SV(door_outline()), 0, uy(Y_BP), keep_below=False), per_side=True, cavity=0.03),
    sk.Panel("bonnet", top=hood_outline(), cavity=sk.Tub(Z_BAY, X_BAY, Y_BAY0, Y_BAY1, wall="EngineBay")),
    sk.Panel("boot", side=[(p.x, p.y) for p in tailgate_path()], cavity=sk.Box(None, wall="BootLiner", rim=0.30)),    # opens into the cabin: a frame only
]
root = cp.empty(NAME)
skin, T = sh.build(side_regions, top_regions, PANELS)
HL.cavity(skin)
rig = cp.lamp_rig(root, {})
HL.build(rig)
TL_OBJS = tl.build(TAIL_UNITS, rig)
it = Geo()
sh.lining(it, BELT, Y_COWL - 0.1, YR + 0.1)
body, panes = sh.finish(root, [("glass_front", "LR", "body_glass_front"), ("glass_rear", "LR", "body_panel_boot_glass"),
                               ("glass_sun", "LR", "body_glass_roof"), ("glass_a", "L", "body_panel_door_L_glass"),
                               ("glass_b", "L", "body_panel_rdoor_L_glass"), ("glass_c", "L", "body_glass_L3"), ("glass_a", "R", "body_panel_door_R_glass"),
                               ("glass_b", "R", "body_panel_rdoor_R_glass"), ("glass_c", "R", "body_glass_R3")])
HL.attach(body)
tl.attach(TL_OBJS, body)
SG = cp.Surf(body, *panes, *sh.panel_objs.values())
PO = sh.panel_objs


def mx(p, sx):
    return Vector((sx * p.x, p.y, p.z))


def across(pts):
    """A path across the car from its mirror image to itself (pts: the left half, from the centre line outward)."""
    return [Vector((-p.x, p.y, p.z)) for p in reversed(pts[1:])] + list(pts)


d = Geo()
gg, bf, br = Geo(), Geo(), Geo()    # what goes with the grille, the front bumper and the rear bumper
ZG0, ZG1 = GZ0 + 0.040, GZ1 - 0.040
HEAVY = [(-0.009, -0.013), (0.010, -0.013), (0.010, 0.013), (-0.009, 0.013)]
SLAT = [(-0.006, -0.006), (0.006, -0.006), (0.006, 0.006), (-0.006, 0.006)]
for z in lin(ZG0 + 0.045, ZG1 - 0.045, 3):
    gg.sweep(across([side.P(u, z, -0.016) for u in (0.0, 0.16, 0.32, GU - 0.040)]), HEAVY, "Satin", up=(0, 0, 1))
for x in np.linspace(-(GU - 0.062), GU - 0.062, 15):
    s = 1 if x >= 0 else -1
    gg.bar(mx(side.P(abs(x), ZG0, -0.025), s), mx(side.P(abs(x), ZG1, -0.025), s), 0.006, 0.008, "TrimGrey", (0, -1, 0))
for z in (0.502, 0.530, 0.558):
    bf.sweep(across([side.P(u, z, -0.022) for u in (0.0, 0.15, 0.30, 0.445)]), SLAT, "TrimGrey", up=(0, 0, 1))
for sx in (1, -1):
    bf.rbox((sx * 0.300 - 0.017, YF + 0.012, 0.300), (sx * 0.300 + 0.017, YF + 0.110, 0.362), "Chassis", 0.012, 2)
br.rbox((-0.046, YR - 0.140, 0.300), (0.046, YR - 0.014, 0.378), "Chassis", 0.008, 1)
br.rbox((-0.030, YR - 0.0145, 0.314), (0.030, YR - 0.0125, 0.364), "GrilleDark", 0.002, 1)
for g_, nm in ((gg, "body_panel_grille"), (bf, "body_panel_bumper_front"), (br, "body_panel_bumper_rear")):
    cp.merge_into(PO[nm], g_)
    g_.bm.free()
Y_SP, X_SP = 2.300, 0.660
zr = SG.z(0.0, Y_SP)
lip = [(Y_SP, -0.004), (Y_SP + 0.090, 0.007), (Y_SP + 0.200, 0.005), (Y_SP + 0.246, -0.004), (Y_SP + 0.246, -0.021), (Y_SP + 0.175, -0.036),
       (Y_SP + 0.140, -0.062)]
print("VISOR roof z %.3f, the tail under its tip at y %.3f (z %.3f)" % (zr, SG.yr(0.0, zr - 0.036), zr - 0.036))
d.sweep([Vector((x, 0.0, SG.z(x, Y_SP))) for x in lin(-X_SP, X_SP, 11)], [(-y, v) for y, v in lip], "CarPaint", up=(0, 0, 1))
d.rbox((-0.170, Y_SP + 0.2440, zr - 0.0190), (0.170, Y_SP + 0.2485, zr - 0.0065), "LensRedDeep", 0.002, 1)
fin = [(1.900, -0.004), (2.110, -0.010), (2.105, 0.020), (2.070, 0.032), (2.000, 0.024)]
zf_ = SG.z(0.0, 2.00)
d.prism([(y, zf_ + v) for y, v in fin], "Trim", (-0.018, 0.0, 0.0), (0, 1, 0), (0, 0, 1), 0.036, bevel=0.008, seg=2)
cp.exhaust_tip(d, (X_PIPE, Y_PIPE, Z_PIPE), r=0.040, length=0.24)
d.cyl((X_PIPE, Y_PIPE - 0.150, Z_PIPE + 0.030), (X_PIPE, Y_PIPE - 0.150, 0.385), 0.007, "Chassis", 6)
Lg = Geo()


def xr(y):
    return sh.xB(y) - 0.060


ys_r = list(np.linspace(Y_RL0, Y_RL1, 23))
roof_r = [SG.z(xr(y), y) for y in ys_r]
RAIL_H = Z_TOP - 0.014 - max(roof_r)
rail = [Vector((xr(y), y, zr_ + lerp(0.006, RAIL_H, smooth01(min(y - Y_RL0, Y_RL1 - y) / 0.150)))) for y, zr_ in zip(ys_r, roof_r)]
Lg.sweep(rail, cp.rounded_rect(0.036, 0.028, 0.010, 2), "Satin", up=(0, 0, 1))
print("RAIL x %.3f, %.3f over the roof, top z %.3f" % (xr(0.9), RAIL_H, max(p.z for p in rail) + 0.014))
for y in (Y_RL0 + 0.085, 0.5 * (Y_RL0 + Y_RL1), Y_RL1 - 0.085):
    x, z = xr(y), SG.z(xr(y), y)
    Lg.rbox((x - 0.020, y - 0.070, z - 0.010), (x + 0.020, y + 0.070, z + RAIL_H - 0.004), "Trim", 0.010, 1)
Mg = Geo()
mg = Geo()
zb_ = BELT(Y_MIR)
x0, x1, y0, y1, z0, z1 = X_MIRROR - 0.145, X_MIRROR, Y_MIR - 0.062, Y_MIR + 0.055, zb_ + 0.024, zb_ + 0.204
mg.rbox((x0, y0, z0), (x1, y1, z1), "CarPaint", 0.032, 3)
cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
for v in mg.bm.verts:
    t = clamp((v.co.y - y0) / (y1 - y0), 0.0, 1.0)
    sc = lerp(0.74, 1.0, t ** 0.5)
    v.co.x = cx + (v.co.x - cx) * sc
    v.co.z = cz + (v.co.z - cz) * sc - (1 - sc) * 0.010
dx = X_MIRROR - max(v.co.x for v in mg.bm.verts)
for v in mg.bm.verts:
    v.co.x += dx
mg.shade(50)
Mg.stamp(mg)
mg.bm.free()
Mg.poly([(x0 + dx + 0.026, y1 + 0.003, z0 + 0.026), (x1 - 0.026, y1 + 0.003, z0 + 0.026), (x1 - 0.026, y1 + 0.003, z1 - 0.026), (x0 + dx + 0.026, y1 + 0.003, z1 - 0.026)],
        "Mirror", (0, 1, 0))
xs_ = side.P(uy(Y_MIR), zb_ + 0.090).x - 0.008
Mg.rbox((xs_, Y_MIR - 0.050, zb_ + 0.004), (X_MIRROR - 0.080, Y_MIR + 0.040, zb_ + 0.090), "Trim", 0.016, 2)
cp.side_pair(Mg, "body_panel_mirror", body)
print("MIRROR y %.3f, body x %.3f at the belt, foot from x %.3f, head x %.3f..%.3f z %.3f..%.3f" % (Y_MIR, side.P(uy(Y_MIR), zb_).x, xs_, x0 + dx, x1, z0, z1))
for y, door in ((Y_BP - 0.150, "body_panel_door"), (Y_RD - 0.150, "body_panel_rdoor")):     # each handle goes with its door
    hg = Geo()
    cp.door_handle(hg, SG, y, 1.010, 1, 0.180, "grip", mat_name="CarPaint")
    cp.merge_into(PO[door + "_L"], hg)
    cp.merge_into(PO[door + "_R"], hg, mirror=True)
    hg.bm.free()
YB0, YB1 = AXF + ARX + 0.130, AXR - ARX - 0.130
Lg.rbox((0.880, YB0, 0.262), (1.006, YB1, 0.306), "Cladding", 0.014, 1)
Lg.rbox((0.905, YB0 + 0.060, 0.305), (0.992, YB1 - 0.060, 0.312), "Satin", 0.003, 1)
for y in (YB0 + 0.22, 0.5 * (YB0 + YB1), YB1 - 0.22):
    Lg.rbox((0.700, y - 0.030, 0.268), (0.900, y + 0.030, 0.296), "Chassis", 0.008, 1)
for yc in (AXF, AXR):
    Lg.rbox((0.690, yc + ARX - 0.004, 0.190), (0.972, yc + ARX + 0.014, 0.410), "Rubber", 0.006, 1)
d.both(Lg)
Lg.bm.free()
for y in (0.300, 1.650):
    x, z = xr(y), SG.z(xr(y), y) + RAIL_H
    d.sweep([Vector((sx_ * x, y, z - 0.003)) for sx_ in (-1.0, -0.5, 0.0, 0.5, 1.0)], cp.rounded_rect(0.056, 0.018, 0.006, 2), "Trim", up=(0, 0, 1))
cp.wiper(d, SG, (0.55, sh.ycr(0, 0.55) + 0.020), (0.18, sh.ycr(0, 0.18) + 0.085), blade=0.52)
cp.wiper(d, SG, (-0.12, sh.ycr(0, 0.12) + 0.020), (-0.50, sh.ycr(0, 0.50) + 0.085), blade=0.48)
zg0 = BELT(YT) + 0.035
p0, p1 = side.P(U, zg0 - 0.020, 0.012), side.P(U - 0.300, zg0 + 0.075, 0.020)
nt = side.nrm(U - 0.150, zg0 + 0.030)
wp = Geo()                          # the rear wiper goes with the tailgate
wp.cyl(side.P(U, zg0 - 0.020, -0.004), side.P(U, zg0 - 0.020, 0.020), 0.016, "Trim", 8)
wp.bar(p0, p1, 0.014, 0.007, "Trim", nt, 0.002)
arm = (p1 - p0).normalized()
wp.bar(p1 - arm * 0.17 - nt * 0.008, p1 + arm * 0.17 - nt * 0.008, 0.016, 0.010, "Rubber", nt, 0.002)
wp.to_object("body_panel_boot_wiper", body)
d.to_object("body_details", body)

ys = list(np.arange(-0.80, 2.40, 0.2)) + [2.42]
wall = [(side.P(uy(y), BELT(y)).x - 0.035, y, BELT(y) + 0.004) for y in ys]
ZFL = 0.50
for sx in (1, -1):
    it.grid([[(sx * w[0], w[1], ZFL) for w in wall], [(sx * w[0], w[1], w[2]) for w in wall]], "Interior", (-sx, 0, 0))
YH0, YH1, XH = AXR - 0.545, AXR + 0.545, 0.500
it.grid([[(-XH, w[1], ZFL) for w in wall], [(XH, w[1], ZFL) for w in wall]], "Interior", (0, 0, 1))
for sx in (1, -1):
    for seg in ([w for w in wall if w[1] < YH0 - 0.02] + [(wall[0][0], YH0)], [(wall[-1][0], YH1)] + [w for w in wall if w[1] > YH1 + 0.02]):
        it.grid([[(sx * XH, w[1], ZFL) for w in seg], [(sx * (side.P(uy(w[1]), BELT(w[1])).x - 0.035), w[1], ZFL) for w in seg]], "Interior", (0, 0, 1))
w0, w1 = wall[0], wall[-1]
it.poly([(-w0[0], w0[1], ZFL), (w0[0], w0[1], ZFL), (w0[0], w0[1], w0[2]), (-w0[0], w0[1], w0[2])], "Interior", (0, 1, 0))
it.poly([(-w1[0], w1[1], ZFL), (w1[0], w1[1], ZFL), (w1[0], w1[1], w1[2]), (-w1[0], w1[1], w1[2])], "Interior", (0, -1, 0))
for sx in (1, -1):
    xi, xo, ya, yb, zh = sx * XH, sx * 0.900, YH0, YH1, 0.930
    it.poly([(xi, ya, ZFL), (xi, yb, ZFL), (xi, yb, zh), (xi, ya, zh)], "Interior", (-sx, 0, 0))
    it.poly([(xi, ya, zh), (xi, yb, zh), (xo, yb, zh), (xo, ya, zh)], "Interior", (0, 0, 1))
    it.poly([(xi, ya, ZFL), (xo, ya, ZFL), (xo, ya, zh), (xi, ya, zh)], "Interior", (0, -1, 0))
    it.poly([(xi, yb, ZFL), (xo, yb, ZFL), (xo, yb, zh), (xi, yb, zh)], "Interior", (0, 1, 0))
it.rbox((-0.52, 2.02, ZFL - 0.01), (0.52, 2.42, 0.640), "Interior", 0.02)
cp.dashboard(it, Y_COWL + 0.08, Y_COWL + 0.44, BELT(Y_C) - 0.020, 0.86, 0.72, cluster_x=0.42)
cp.steering_wheel(it, (0.42, Y_COWL + 0.62, BELT(Y_C) - 0.050), tilt=22.0, r=0.190, spokes=3, column=0.22)
for sx in (1, -1):
    cp.seat(it, sx * 0.42, -0.42, 0.800, w=0.54, cushion=0.48, back_h=0.64, recline=14.0, bolster=0.0)
cp.seat(it, 0.0, 0.50, 0.820, w=1.42, cushion=0.46, back_h=0.60, recline=16.0, bench=True)
cp.seat(it, 0.0, 1.48, 0.840, w=0.96, cushion=0.40, back_h=0.56, recline=14.0, bench=True, headrest=False)
it.rbox((-0.13, Y_COWL + 0.42, ZFL - 0.01), (0.13, 0.10, 0.860), "Dash", 0.03)
cp.gear_lever(it, 0.0, -0.32, 0.860, h=0.12)
cp.rearview_mirror(it, (0.0, Y_HEAD + 0.060, SG.z(0.0, Y_HEAD + 0.030) - 0.085))
it.to_object("body_interior", body)

ul = Geo()
wells = []
for uc, yc in ((uAF, AXF), (uAR, AXR)):
    rim = [side.P(u, z, LIP) for u, z in arch(uc, 0.0, 44, -14.0, 194.0) if z > side.zbot(u) + 0.003]
    wells.append((rim, (yc, WR)))
sh.underside(ul, wells, 0.52, 0.33)
u_ = Geo()
u_.both(ul)
ul.bm.free()
for m in (False, True):
    u_.rbox((0.360, -2.180, 0.228), (0.430, 2.420, 0.300), "Chassis", 0.012, 1, mirror=m)
for y in (-2.10, -0.70, 0.36, 1.16, 2.34):
    u_.rbox((-0.365, y - 0.035, 0.236), (0.365, y + 0.035, 0.292), "Chassis", 0.010, 1)
u_.rbox((-0.300, AXF - 0.340, 0.214), (0.300, AXF + 0.300, 0.300), "Satin", 0.020, 1)
u_.ball((0.100, AXF, 0.262), 0.090, "Chassis", 12, 6)
u_.rbox((-0.140, -0.960, 0.220), (0.140, -0.100, 0.305), "Chassis", 0.030, 2)
u_.rbox((-0.110, -0.100, 0.216), (0.200, 0.300, 0.305), "Chassis", 0.030, 2)
u_.cyl((0.110, -0.100, 0.258), (0.100, AXF + 0.080, 0.262), 0.024, "Chassis", 8)
u_.cyl((0.0, 0.300, 0.262), (0.0, AXR - 0.130, 0.330), 0.032, "Chassis", 10)
u_.ball((0.0, AXR, WR - 0.010), 0.150, "Chassis", 14, 7)
u_.cyl((-0.690, AXR, WR), (0.690, AXR, WR), 0.046, "Chassis", 10)
for sx in (1, -1):
    u_.cyl((sx * 0.170, AXF, 0.265), (sx * 0.690, AXF, WR), 0.022, "Chassis", 8)
    u_.cyl((sx * 0.400, AXF + 0.180, 0.262), (sx * 0.680, AXF, WR - 0.120), 0.028, "Chassis", 8)
    u_.cyl((sx * 0.400, AXF - 0.180, 0.262), (sx * 0.680, AXF, WR - 0.120), 0.028, "Chassis", 8)
    u_.cyl((sx * 0.395, AXR - 0.620, 0.262), (sx * 0.560, AXR, WR - 0.050), 0.026, "Chassis", 8)
    u_.cyl((sx * 0.560, AXR + 0.090, WR - 0.060), (sx * 0.500, AXR + 0.160, 0.760), 0.028, "Chassis", 8)
u_.tube([(0.200, -0.900, 0.250), (0.250, -0.200, 0.246), (0.250, 0.450, 0.246)], 0.030, "Exhaust", 8)
u_.rbox((0.140, 0.450, 0.200), (0.345, 1.060, 0.296), "Exhaust", 0.035, 2)
u_.tube([(0.250, 1.060, 0.250), (0.300, AXR, 0.248), (0.330, AXR + 0.330, 0.255), (X_PIPE, 2.200, Z_PIPE), (X_PIPE, Y_PIPE - 0.170, Z_PIPE)],
        0.030, "Exhaust", 8)
u_.rbox((-0.345, 0.450, 0.214), (0.090, 1.110, 0.296), "Chassis", 0.040, 2)
u_.cyl((0.0, 2.050, 0.226), (0.0, 2.050, 0.312), 0.335, "Tire", 24)
u_.cyl((0.0, 2.050, 0.220), (0.0, 2.050, 0.240), 0.190, "RimDark", 16)
u_.to_object("body_under", body)

# under the bonnet: a longitudinal V8, its radiator in front
eg = Geo()
xe, ye0, ye1 = 0.38, -2.06, -1.22
ztop = min(t_low(x, y) for x in np.linspace(-xe, xe, 7) for y in np.linspace(ye0, ye1, 9)) - 0.012 - 0.040
cp.engine(eg, (-xe, ye0, Z_BAY), (xe, ye1, ztop), layout="v", n=8, along_y=True, bank=90.0, front=-1, cover="blue", radiator=(0.20, -2.08, ztop - 0.10))
zr_ = min(t_low(x, -2.22) for x in np.linspace(-0.46, 0.46, 5)) - 0.060
eg.rbox((-0.46, -2.25, Z_BAY + 0.02), (0.46, -2.20, zr_), "EngineMetal", 0.01, 1)
eg.tube([(0.32, -2.20, zr_ - 0.06), (0.30, -2.16, ztop - 0.10), (0.20, -2.08, ztop - 0.10)], 0.026, "Hose", 6)
eg.to_object("body_engine", body)
# the exhaust and engine boxes stay above the body's lower edge (seen from the side they read as a loose block)
cp.tuck_under(body, (AXF, AXR), ARX, keep=[(X_PIPE, Y_PIPE - 0.19, Z_PIPE)])

W = 0.275
RIM = 0.250
af = cw.flange_a(W)
wheel = dict(R=WR, W=W, rim_R=RIM, N=40, rim_mat="Rim", barrel_mat="RimShade",
             tyre=dict(grooves=3, groove_w=0.014, groove_d=0.009, blocks=0.006, bulge=0.014),
             disc=dict(r=0.172, a=af - 0.088, th=0.028), caliper=dict(mat="RimShade"),
             face=[dict(kind="spokes", n=6, r0=0.058, r1=RIM - 0.005, a0=af - 0.056, a1=af - 0.012, w0=0.026, w1=0.036, th=0.034, mat="Rim",
                        side_mat="RimDark", curve=0.75, twin=0.054),
                   dict(kind="ring", prof=[(af - 0.086, 0.0), (af - 0.086, 0.080), (af - 0.042, 0.080), (af - 0.042, 0.0)], mat="RimShade", N=24),
                   dict(kind="cap", r=0.040, a=af - 0.042, h=0.010, mat="RimDark", shape="flat"),
                   dict(kind="lugs", n=6, r=0.060, a=af - 0.044, mat="Rim", size=0.008, h=0.011, phase=60.0)])
cw.add_wheels(root, wheel, wheel, TRACK, TRACK, AXF, AXR)

cp.finish(root, rig, NAME, OUT, panels=cp.PANELS4)
