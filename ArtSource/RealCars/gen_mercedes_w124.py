"""
The German saloon ("Baron", W124): calm upright three-box body, twin tailpipes on the left. No lettering, emblems or plates.
Built for Unity (ARABA_MODELI_TEKNIK.md) from carskin.py surfaces plus carparts.py / carwheels.py. Same wheelbase, track,
tyre size and bounding box as the model before it.

  blender -b --python gen_mercedes_w124.py -- <out .blend>

Blender: Z up, front -Y, car's left +X, metres, ground Z=0.

Body: the top-view outline (the Guide) is the widest line (bumper faces, planks); the rest is drawn in from it.
The grille has its own nose section between the lamps (36 mm proud, 40 mm taller), with a step between two stations.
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


NAME = "mercedes-w124"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None

cp.reset()
cp.materials(CarPaint=((0.30, 0.37, 0.45), 0.40, 0.28),
             Cladding=((0.150, 0.155, 0.165), 0.0, 0.60),
             Seat=((0.36, 0.31, 0.24), 0.0, 0.70))

AX = 1.40  # wheelbase 2.80
TRACK = 0.754
WR = 0.316  # tyre 195/65 R15
RA = 0.366
STRIP = 0.006  # the bumpers' bright line stands this far out of their faces
YF, YR = -2.268 + STRIP, 2.500 - STRIP  # bounding box ends are the bright lines
HW = 0.872
X_MIRROR = 0.948  # bounding box width
Z_AERIAL = 1.483  # bounding box height (the aerial's tip; the roof is 1.443)
X_PIPES = (0.470, 0.538)  # twin tailpipes, the car's left
Y_PIPE, Z_PIPE = 2.494, 0.262  # their mouths (CarFx.ExhaustLocations)
RN, RT = 0.150, 0.140  # corner radii of the outline
UG0, UG1 = 0.262, 0.300  # the step from the grille's section to the lamps'
QTAN = 2.4  # the quarter light's hind edge
YB = 0.170  # middle pillar
Y_DF, Y_DR = -0.945, 1.175  # the doors' ends
Y_Q = 0.905  # the bar before the quarter light
Z_DOOR = 0.250

WID = Pchip([-2.27, -2.00, -1.40, -0.60, 0.80, 1.40, 1.95, 2.30, 2.50], [0.806, 0.852, 0.868, 0.872, 0.872, 0.866, 0.846, 0.818, 0.790])


def outline(x, y):
    k = x / HW
    y2 = y + 0.050 * k * k * smooth01((-1.95 - y) / 0.28) - 0.040 * k * k * smooth01((y - 2.18) / 0.28)
    return x * WID(clamp(y, YF, YR)) / HW, y2


G = sk.Guide([outline(p.x, p.y) for p in sk.arc_path([(0, YF), (HW, YF), (HW, YR), (0, YR)], [RN, RT], 0.004)])
G.T[0], G.T[-1] = (1.0, 0.0), (-1.0, 0.0)
assert np.all(np.diff(G.P[:, 1]) > -1e-9), "outline folds back"
U = G.U
uy = G.u_of_y
UN = G.u_front((HW - RN) * WID(YF) / HW - 0.004)
UT = U - G.u_rear((HW - RT) * WID(YR) / HW - 0.004)

ZB = Pchip([-2.30, -1.90, -1.00, 0.90, 1.90, 2.30], [0.205, 0.200, 0.190, 0.190, 0.235, 0.262])
# the planks' upper edge along the doors, the bumpers' round the ends; how far the body above stands in from it
ZK = Pchip([-2.30, -1.90, -1.40, -1.02, 1.02, 1.40, 1.86, 2.30], [0.540, 0.538, 0.498, 0.455, 0.455, 0.502, 0.546, 0.548])
EK = Pchip([-2.30, -1.90, -1.40, -1.02, 1.02, 1.40, 1.86, 2.30], [0.030, 0.024, 0.012, 0.007, 0.007, 0.012, 0.022, 0.028])
SHL = Pchip([-2.30, -1.40, 0.00, 1.40, 2.45], [0.772, 0.798, 0.830, 0.864, 0.884])
BELT = Pchip([-1.20, -0.80, 0.20, 1.30, 1.70, 2.40], [0.920, 0.927, 0.946, 0.967, 0.978, 0.990])
ZE = Pchip([-2.40, -2.19, -1.90, -1.40, -1.05, -0.80, -0.30, 1.30, 1.70, 2.10, 2.36, 2.46, 2.60],
           [0.808, 0.822, 0.848, 0.890, 0.920, 0.934, 0.944, 0.968, 0.994, 1.010, 1.008, 1.000, 0.984])
CRN = Pchip([-2.40, -2.19, -1.90, -1.40, -1.05, -0.80, 1.50, 1.75, 2.10, 2.46, 2.60],
            [0.004, 0.006, 0.014, 0.022, 0.024, 0.022, 0.012, 0.016, 0.018, 0.012, 0.010])
DOME = Pchip([-2.35, -2.22, -2.05, -1.80, -1.30, -0.80], [0.042, 0.040, 0.027, 0.018, 0.014, 0.013])
WE = 0.80
X_G0, X_G1 = G.at(UG0)[0], G.at(UG1)[0]


def dome_x(y):
    """The bonnet's raised middle: (where it ends, where its flank has come down to the bonnet) at y. It leaves the
    nose as wide as the grille and widens toward the screen."""
    t = clamp((y - YF - 0.14) / 1.20, 0.0, 1.0)
    x0 = lerp(X_G0, 0.430, t)
    return x0, x0 + lerp(X_G1 - X_G0, 0.050, smooth01(t / 0.25))


X_DOME = dome_x(-1.02)


def t_low(x, y):
    ax = abs(x)
    x0, x1 = dome_x(y)
    dome = max(0.0, DOME(y)) * clamp((x1 - ax) / (x1 - x0), 0.0, 1.0) * (1.0 - smooth01((y - 0.20) / 0.30))
    return ZE(y) + max(0.0, CRN(y)) * (1.0 - min(ax / WE, 1.2) ** 2.2) + dome


def section(y, kind):
    """(z, inward offset) rows, bottom to top: 0-2 the sill's roll, 3-4 the plank's face (the bumper's lower edge at
    the ends), 5-6 the plank's / bumper's upper edge and the step in to the body, 7 the shoulder crease, then -
    'wing': the front wing on past the bonnet's edge; 'cabin': the shoulder leaning in to the belt (8) and the
    glass; 'deck': the rear wing rolling over into the boot lid's edge."""
    zb, zk, e = ZB(y), ZK(y), EK(y)
    rows = [(zb, 0.052), (zb + 0.030, 0.027), (zb + 0.100, 0.007), (0.360, 0.001), (0.400, 0.000), (zk, 0.000), (zk + 0.012, e)]
    if kind == "cabin":
        z8, a8 = BELT(y), e + 0.027
        return rows + [(SHL(y), e - 0.003), (z8, a8), (z8 + 0.20, a8 + 0.084), (z8 + 0.42, a8 + 0.192), (z8 + 0.64, a8 + 0.318)]
    ze = ZE(y)
    if kind == "wing":
        return rows + [(min(SHL(y), ze - 0.070), e - 0.002), (ze - 0.022, e + 0.018), (ze + 0.030, e + 0.052), (ze + 0.14, 0.17), (ze + 0.36, 0.44)]
    return rows + [(SHL(y), e - 0.002), (ze - 0.030, e + 0.034), (ze + 0.030, e + 0.074), (ze + 0.14, 0.20), (ze + 0.36, 0.47)]


def nose(zn, a0, a1):
    """The nose's rows at the sides' row heights: apron (0-3), bumper (4-5), the face from a0 over the bumper to a1
    under the bonnet's edge zn."""
    return [(0.205, 0.112), (0.240, 0.082), (0.318, 0.050), (0.366, 0.042), (0.392, 0.000), (0.540, 0.000), (0.554, a0),
            (0.700, 0.5 * (a0 + a1)), (zn - 0.016, a1), (zn + 0.030, a1 + 0.050), (zn + 0.14, a1 + 0.30), (zn + 0.36, a1 + 0.85)]


ZN_L, ZN_G, ZT_ = 0.822, 0.862, 1.003
NOSE_G = nose(ZN_G, 0.024, 0.036)
NOSE_L = nose(ZN_L, 0.060, 0.072)
TAIL = [(0.262, 0.085), (0.292, 0.058), (0.345, 0.036), (0.380, 0.030), (0.404, 0.000), (0.548, 0.000), (0.562, 0.044), (0.860, 0.054),
        (ZT_ - 0.030, 0.060), (ZT_ + 0.030, 0.094), (ZT_ + 0.14, 0.25), (ZT_ + 0.36, 0.62)]
Y_S0, Y_S1 = -1.92, 2.14
Y_W, Y_C = -1.05, -0.92
Y_P, Y_D = 1.42, 1.84
SECT = [(Y_S0, "wing"), (-AX, "wing"), (-1.18, "wing"), (Y_W, "wing"), (Y_C, "cabin"), (-0.40, "cabin"), (0.20, "cabin"), (0.80, "cabin"),
        (1.15, "cabin"), (Y_P, "cabin"), (Y_D, "deck"), (Y_S1, "deck")]
uS0, uS1 = uy(Y_S0), uy(Y_S1)
ENDS = [(0.0, 1.0), (UN, 1.0), (uS0, 0.0), (uS1, 0.0), (U - UT, 1.0), (U, 1.0)]
side = sk.Side(G, [(0.0, NOSE_G), (UG0, NOSE_G), (UG1, NOSE_L), (UN, NOSE_L)] + [(uy(y), section(y, k)) for y, k in SECT] + [(U - UT, TAIL), (U, TAIL)],
               kinks={3: ENDS, 4: ENDS, 5: [(0.0, 1.0), (U, 1.0)], 6: [(0.0, 1.0), (U, 1.0)],
                      7: [(0.0, 0.0), (UN, 0.0), (uS0, 0.4), (uy(-AX), 0.8), (uy(1.60), 0.8), (uS1, 0.3), (U - UT, 0.0), (U, 0.0)],
                      8: [(0.0, 0.0), (uy(Y_W), 0.0), (uy(Y_C), 1.0), (uy(1.30), 1.0), (uy(Y_P + 0.10), 0.0), (U, 0.0)]})

# windscreen 57 degrees off upright, rear window 52
ZP = sk.profile([(-1.70, 0.562), (-0.38, 1.404), (0.36, 1.451), (1.10, 1.420), (2.20, 0.562)], [0.26, 3.2, 0.32])


def t_can(x, y):
    k = (abs(x) / 0.80) ** 2
    wf = 1.0 - smooth01((y + 0.30) / 0.55)
    wr = smooth01((y - 0.66) / 0.45)
    return ZP(y - 0.115 * k * wf + 0.075 * k * wr) - 0.070 * x * x


UR_LID = UT + 0.075
SETBACK = Pchip([0.0, UN, uS0, uy(-AX), uy(-1.12), uy(-0.90), uy(-0.50), uy(0.30), uy(1.05), uy(1.45), uy(1.80), uS1, U - UT, U],
                [0.016, 0.018, 0.028, 0.032, 0.030, 0.026, 0.030, 0.034, 0.034, 0.034, 0.036, 0.034, 0.024, 0.022])
ZROWS = [0.225, 0.265, 0.31, 0.36, 0.43, 0.52, 0.58, 0.64, 0.70, 0.76, 0.82, 0.88, 0.94, 1.00, 1.06, 1.12, 1.18, 1.24, 1.30, 1.36]
sh = sk.Shell(side, t_low, t_can, sk.stations(G, 0.072, 0.034, at=(UG0, UG1, UN, U - UT)), SETBACK, k=3, cuts=[(U - UR_LID, 0.008)], zrows=ZROWS,
              top_w=0.95, crease_x=(X_DOME, ()))
Y_COWL, Y_BACK = sh.feet
uAF, uAR = uy(-AX), uy(AX)
iG0, iG1 = sh.us.index(UG0), sh.us.index(UG1)


def zt(y):
    return sh.z_top(uy(y))


def SV(pts):
    """Side view (y, z) -> the side patch's (u, z)."""
    return [(uy(p[0]), p[1]) for p in pts]


def tr(a0, z0, a1, z1, r=0.012):
    """A rounded rectangle on the tail, by distance from the tail's centre line."""
    return sk.rrect(U - a1, z0, U - a0, z1, r)


def pane(y0, y1, lo, m, rake=None, r=0.03, step=0.04):
    """A side window: from 'lo' over the belt to 'm' under the roof rail / pillar edge; rake: y where a hind edge
    raked forward (QTAN) meets the belt."""
    ys = list(np.arange(y0, y1 - 1e-6, step)) + [y1]
    n = len(ys)

    def top(y):
        z = zt(y) - m
        return min(z, BELT(y) + lo + (rake - y) * QTAN) if rake is not None else z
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
    return min(BELT(y) - 0.020, zt(y) - 0.016)


for y in lin(-2.2, 2.4, 24):
    print("LINE y %6.2f  edge z %.3f  half width %.3f  belt %.3f" % (y, zt(y), side.P(uy(y), 0.45).x, BELT(y)))
print("NOSE top z %.3f (lamps %.3f)  TAIL top z %.3f  cowl y %.3f  rear window's foot y %.3f  UN %.3f UT %.3f U %.3f" % (
    sh.z_top(0.0), sh.z_top(0.5), sh.z_top(U), Y_COWL, Y_BACK, UN, UT, U))
print("EDGE nose  " + "  ".join("%.2f:%.3f" % (u, sh.z_top(u)) for u in lin(0.0, 1.2, 13)))
print("EDGE tail  " + "  ".join("%.2f:%.3f" % (a, sh.z_top(U - a)) for a in lin(0.0, 1.2, 13)))
Y_DLO = scan(lambda y: zt(y) - 0.018 - BELT(y) > 0.016, -1.15, 0.0)
Y_GA = scan(lambda y: zt(y) - 0.046 - BELT(y) - 0.022 > 0.050, -1.15, 0.0)
Y_QE = Y_DR - 0.050
Y_QR = Y_QE + 0.020
Y_MIR = Y_GA + 0.005
A_PIPE = U - G.u_rear(0.5 * (X_PIPES[0] + X_PIPES[1]))
print("WINDOWS band from y %.3f, glass from y %.3f, quarter light to y %.3f; pipes at a %.3f" % (Y_DLO, Y_GA, Y_QE, A_PIPE))

# lamps: one wide fluted pane (main beam outboard, fog lamp inboard), the amber turn lamp round the corner beside it
BED = -0.003
Z_L0, Z_L1 = 0.618, 0.788
ZLC = 0.5 * (Z_L0 + Z_L1)
HL = cl.Unit(side, sk.rrect(0.318, Z_L0, 0.672, Z_L1, 0.012), depth=0.080, base=BED, seat=0.004, crown=0.0015, margin=0.010,
             flutes=dict(dir="v", pitch=0.017, amp=0.0022), gap=0.004, gasket=0.006, wall="LampSilver", name=NAME + " head",
             panel="body_panel_headlamp_{s}")
HL.reflector(0.552, ZLC, w=0.178, h=0.132, depth=0.054, bulb=0.012)
HL.reflector(0.388, ZLC, w=0.096, depth=0.038, flange=0.005, bulb=0.009)
TURN = cl.Unit(side, sk.rrect(0.684, Z_L0, 0.892, Z_L1, 0.012), depth=0.026, base=BED, seat=0.004, crown=0.0015, margin=0.008,
               flutes=dict(dir="h", pitch=0.017, amp=0.0026), gap=0.004, lens="LensAmber", lens_tag="TurnFront", step=0.020, edge=0.016,
               name=NAME + " turn", panel="body_panel_headlamp_{s}")

# tail lamps: three ribbed bands, the inner edge leaning out toward the top (the lid is narrower at its foot)
TAIL_LVL = -0.002
Z_T0, Z_T1 = 0.598, 0.796
A_T0, A_T1, A_TE = 0.405, 0.462, 0.878


def a_in(z):
    return lerp(A_T0, A_T1, (z - Z_T0) / (Z_T1 - Z_T0))


def tq(z0, z1, a_out=A_TE, a_inner=None, d=0.0, r=0.005):
    """A cell on the tail between z0 and z1: from the lamp's leaning inner edge (or a_inner) out to a_out, by
    distance from the tail's centre line; d draws the outline out all round."""
    i0, i1 = (a_in(z0), a_in(z1)) if a_inner is None else (a_inner, a_inner)
    return sk.round_poly([(U - a_out - d, z0 - d), (U - i0 + d, z0 - d), (U - i1 + d, z1 + d), (U - a_out - d, z1 + d)], r, 3)


TAILS = tc.cluster(side, [(tq(0.735, Z_T1), "LensAmber", "TurnRear"),
                          (tq(0.667, 0.728), "LensRed", "Brake"),
                          (tq(Z_T0, 0.660, a_inner=0.570), "LensRed", "Brake"),
                          (tq(Z_T0, 0.660, a_out=0.563), "LensWhite", "Reverse")],
                   gap=0.0035, gap_mat="Trim", base=TAIL_LVL, seat=0.003, crown=0.001, margin=0.005, name=NAME + "_tail")
HANDLES = ((YB - 0.285, YB - 0.075), (Y_DR - 0.275, Y_DR - 0.065))


def handle_z(y):
    return SHL(y) - 0.048


Z_GT = sh.z_top(0.0) - 0.006  # the grille shell's upper edge
RG = RA + 0.032             # the bumpers' cut round the wheel arches, between the arch's lip and the rubbing strips' ends


def arch_meet(uc, z_of, a, rear):
    """Where the bumper's top line z_of(u) meets the cut round the arch at uc: the angle (degrees)."""
    for _ in range(12):
        s_ = math.degrees(math.asin(clamp((z_of(uc + RG * math.cos(math.radians(a))) - WR) / RG, -1.0, 1.0)))
        a = s_ if rear else 180.0 - s_
    return a


def bumper_front_path():
    """The front bumper's cut: along the step over the plank line (row 6) from the nose to the arch, round it down."""
    z6 = side.zf[6]
    a0 = arch_meet(uAF, z6, 150.0, False)
    u0 = uAF + RG * math.cos(math.radians(a0))
    edge = [(-0.10, z6(0.0))] + [(u, z6(u)) for u in sh.us if u < u0 - 0.004]
    return edge + [(uAF + RG * math.cos(math.radians(a)), WR + RG * math.sin(math.radians(a))) for a in np.linspace(a0, 215.0, 16)]


def bumper_rear_path():
    z6 = side.zf[6]
    a0 = arch_meet(uAR, z6, 30.0, True)
    u0 = uAR + RG * math.cos(math.radians(a0))
    edge = [(U + 0.10, z6(U))] + [(u, z6(u)) for u in reversed(sh.us) if u > u0 + 0.004]
    return edge + [(uAR + RG * math.cos(math.radians(a)), WR + RG * math.sin(math.radians(a))) for a in np.linspace(a0, -35.0, 16)]


def arch_groove(path):
    """The part of a bumper's cut that runs round the arch (the top runs along the plank's step, already a crease)."""
    k = next(i for i, p in enumerate(path) if abs(math.hypot(p[0] - (uAF if p[0] < U / 2 else uAR), p[1] - WR) - RG) < 1e-6)
    return path[k:]


def door_outline():
    """The doors' common shut line (front and rear door, the rear one round the arch) in the side view (y, z)."""
    RD = RA + 0.045
    arc = [(AX + RD * math.cos(math.radians(a)), WR + RD * math.sin(math.radians(a))) for a in np.arange(177.0, 124.0, -3.0)]
    top = [(y, belt_run(y)) for y in np.linspace(Y_DR, Y_DF, 25)]
    return sk.round_poly([(Y_DF, Z_DOOR), (AX - RD, Z_DOOR)] + arc + [(Y_DR, arc[-1][1] + 0.060)] + top,
                         [0.04, 0.03] + [0] * len(arc) + [0.05, 0.03] + [0] * (len(top) - 2) + [0.03], 3)


def boot_side_path():
    (a0, a1), _ = sh.cut_ends(0)
    um = 0.5 * (a0[0] + a1[0])
    lid = sk.round_poly([(um, 0.5 * (a0[1] + a1[1])), (um, 0.830), (U - A_T1 + 0.028, 0.830), (U - A_T0 + 0.032, 0.584), (U + 0.2, 0.584)],
                        [0, 0.03, 0.025, 0.03, 0], 3, closed=False)
    return [(p.x, p.y) for p in lid], (a0, a1), um


def side_regions(left):
    R, L = [], []
    us, zf = sh.us, side.zf
    for k in (5, 6):
        L.append(Line([(u, zf[k](u)) for u in us], sharp=True, step=0.3))
    for k in (3, 4):
        L.append(Line([(u, zf[k](u)) for u in us if u <= UN + 0.25], sharp=True, step=0.3))
        L.append(Line([(u, zf[k](u)) for u in us if u >= U - UT - 0.25], sharp=True, step=0.3))
    L.append(Line([(u, zf[7](u)) for u in us if uy(-AX - 0.32) <= u <= uy(1.95) and sh.z_top(u) > zf[7](u) + 0.03], sharp=True, step=0.3))
    L.append(Line([(u, zf[8](u)) for u in us if uy(Y_C) <= u <= uy(1.36)], sharp=True, step=0.3))
    top = [(u, zf[5](u) + 0.006) for u in us]
    R.append(Region([(-0.3, 0.05), (U + 0.3, 0.05), (U + 0.3, top[-1][1])] + top[::-1] + [(-0.3, top[0][1])], level=None, mat="Cladding",
                    step=0.15, name="cladding"))
    # rubbing strips with a bright line: round the bumpers to the wheel arches, and along the planks' upper edge
    uf, ur = uy(-AX - RA - 0.030), uy(AX + RA + 0.030)
    R.append(Region(sk.round_poly([(-0.3, 0.450), (uf, 0.450), (uf, 0.498), (-0.3, 0.498)], [0, 0.012, 0.012, 0], 3), level=0.004, ramp=0.004,
                    mat="Trim", ramp_mat="Trim", step=0.15, name="rub_f"))
    R.append(Region(sk.round_poly([(-0.3, 0.470), (uf - 0.012, 0.470), (uf - 0.012, 0.478), (-0.3, 0.478)], [0, 0.003, 0.003, 0], 2), level=STRIP,
                    ramp=0.002, mat="Chrome", ramp_mat="Chrome", step=0.15, name="line_f"))
    R.append(Region(sk.round_poly([(U + 0.3, 0.458), (U + 0.3, 0.506), (ur, 0.506), (ur, 0.458)], [0, 0, 0.012, 0.012], 3), level=0.004, ramp=0.004,
                    mat="Trim", ramp_mat="Trim", step=0.15, name="rub_r"))
    R.append(Region(sk.round_poly([(U + 0.3, 0.478), (U + 0.3, 0.486), (ur + 0.012, 0.486), (ur + 0.012, 0.478)], [0, 0, 0.003, 0.003], 2), level=STRIP,
                    ramp=0.002, mat="Chrome", ramp_mat="Chrome", step=0.15, name="line_r"))
    R.append(Region(SV(sk.rrect(-AX + RA + 0.040, 0.455, AX - RA - 0.040, 0.465, 0.004)), level=0.003, ramp=0.002, mat="Chrome", ramp_mat="Chrome",
                    step=0.2, name="line_s"))
    for uc in (uAF, uAR):
        R.append(Region(sk.ring((uc, WR), RA + 0.014, 44, -40, 220), inner=sk.ring((uc, WR), RA, 44, -40, 220), level=-0.030, hole=True, step=0.2,
                        name="arch"))
    # the nose: lamps in a dark bed, the grille's bright shell (its sides are the step in the section) and dark core
    R.append(Region(sk.rrect(0.311, Z_L0 - 0.007, 0.899, Z_L1 + 0.007, 0.014), level=BED, ramp=0.003, mat="Trim", ramp_mat="Trim", name="bed"))
    R += HL.regions() + TURN.regions()
    R.append(Region([(-0.3, 0.562), (UG1 + 0.005, 0.562)] + [(u, sh.z_top(u) - 0.006) for u in np.linspace(UG1 + 0.005, 0.0, 14)] + [(-0.3, Z_GT)],
                    level=None, mat="Chrome", step=0.15, name="shell"))
    R.append(Region(sk.round_poly([(-0.3, 0.580), (UG0 - 0.015, 0.580), (UG0 - 0.015, Z_GT - 0.017), (-0.3, Z_GT - 0.017)], [0, 0.010, 0.016, 0], 3),
                    level=-0.024, ramp=0.010, mat="GrilleDark", ramp_mat="Chrome", name="grille"))
    R.append(Region(sk.rrect(-0.3, 0.236, 0.470, 0.300, 0.014), level=-0.022, ramp=0.008, mat="GrilleDark", ramp_mat="Cladding", name="intake"))
    # the tail
    R.append(Region(tq(Z_T0, Z_T1, d=0.008, r=0.010), level=TAIL_LVL, ramp=0.003, mat="Trim", ramp_mat="Trim", name="cluster"))
    for un in TAILS:
        R += un.regions()
    R.append(Region(tr(-0.3, 0.700, 0.200, 0.716, 0.005), level=0.005, ramp=0.004, mat="Chrome", ramp_mat="Chrome", name="grip"))
    if left:
        R.append(Region(tr(A_PIPE - 0.080, 0.04, A_PIPE + 0.080, 0.326, 0.03), level=-0.022, ramp=0.008, hole=True, ramp_mat="Cladding", name="pipe"))
    # the windows: a dark band, the bright belt moulding, three panes
    R.append(Region(SV(pane(Y_DLO, Y_QE + 0.036, -0.006, 0.018, Y_QR + 0.044, r=0.0)), level=-0.003, ramp=0.003, mat="Trim", ramp_mat="Trim", name="dlo"))
    R.append(Region(sk.strip([(uy(y), BELT(y) + 0.005) for y in np.linspace(Y_GA - 0.030, Y_QE + 0.025, 32)], 0.014), level=0.0015, ramp=0.0015,
                    mat="Chrome", ramp_mat="Chrome", step=0.2, name="belt"))
    for nm, a, b, rake in (("glass_a", Y_GA, YB - 0.040, None), ("glass_b", YB + 0.040, Y_Q - 0.020, None), ("glass_c", Y_Q + 0.020, Y_QE, Y_QR)):
        R.append(Region(SV(pane(a, b, 0.022, 0.046, rake)), level=-0.006, ramp=0.003, mat="Glass", ramp_mat="Rubber", name=nm))
    for a, b in HANDLES:
        zh = handle_z(0.5 * (a + b))
        R.append(Region(SV(sk.rrect(a, zh - 0.028, b, zh + 0.028, 0.012)), level=-0.011, ramp=0.008, mat="Trim", ramp_mat="Trim", name="recess"))
    GR, GL = [], []
    paths = [(SV(door_outline()), True), (SV([(YB, Z_DOOR), (YB, belt_run(YB))]), False), (arch_groove(bumper_front_path()), False),
             (arch_groove(bumper_rear_path()), False)]
    if not left:
        paths.append((SV(sk.rrect(1.745, 0.690, 1.875, 0.815, 0.02)), True))
    for path, closed in paths:
        rg, ln = sk.groove(path, closed=closed)
        GR += rg
        GL += ln
    lid, ends, _ = boot_side_path()
    rg, ln = sk.groove(lid, start=ends)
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


Y_HEAD = -0.470
Y_REAR = 1.180


def hood_path():
    """The bonnet's shut line: from the border at the nose's corner along the wings, across before the screen (the
    nose's face and its rounded edge stay with the body). Returns (left half's path, its border pair)."""
    B, iA = sh.B, sh.us.index(sh.kinks[0])
    edge = [tuple(p) for p in sk.offset_line(B[:iA + 1], -0.034) if p[1] > B[0][1] + 0.115 and p[1] < sh.ycr(0, p[0]) - 0.13]
    i = min(range(iA), key=lambda i: abs(0.5 * (B[i][1] + B[i + 1][1]) - (edge[0][1] - 0.040)) + (0 if B[i][0] > edge[0][0] - 0.05 else 9))
    b0, b1 = B[i], B[i + 1]
    k = len(edge)
    rear = [(x, sh.ycr(0, x) - 0.095) for x in np.linspace(edge[-1][0], 0.0, 8)]
    path = sk.round_poly([(0.5 * (b0[0] + b1[0]), 0.5 * (b0[1] + b1[1]))] + edge + rear + [(-rear[-2][0], rear[-2][1])],
                         [0.0, 0.02] + [0.0] * (k - 1) + [0.05] + [0.0] * 8, 4, closed=False)
    return [(p.x, p.y) for p in path], (b0, b1)


def hood_outline():
    path, (b0, b1) = hood_path()
    half = [(0.0, YF - 1.0), (b0[0] + 0.5, YF - 1.0), (b0[0] + 0.5, path[0][1])] + [p for p in path if p[0] >= 0.0]
    return sym(half)


def boot_top_path():
    _, (b0, b1) = sh.cut_ends(0)
    bm = (0.5 * (b0[0] + b1[0]), 0.5 * (b0[1] + b1[1]))
    xf = 0.6
    for _ in range(8):
        xf = sh.xB(sh.ycr(1, xf) + 0.075) - 0.064
    front = [(x, sh.ycr(1, x) + 0.075) for x in np.linspace(xf, 0.0, 8)]
    wing = [(sh.xB(y) - 0.064, y) for y in np.linspace(bm[1] - 0.10, front[0][1] + 0.10, 5)]   # along the wing's edge, not straight to the corner
    path = sk.round_poly([bm] + wing + front + [(-front[-2][0], front[-2][1])], [0] * (1 + len(wing)) + [0.06] + [0] * len(front), 4, closed=False)
    print("LID from x %.3f y %.3f, forward along x %.3f..%.3f to y %.3f" % (bm[0], bm[1], wing[0][0], wing[-1][0], front[0][1]))
    return [(p.x, p.y) for p in path], (b0, b1)


def top_regions():
    R, L = [], []
    B, iA = sh.B, sh.us.index(sh.kinks[0])
    for c in sh.creases:
        L.append(Line(c, sharp=True, step=0.2))
    # the raised middle's two lines start on the border, at the stations of the grille's step
    for j, i in ((0, iG0), (1, iG1)):
        ys = [y for y in np.arange(B[i][1] + 0.05, sh.ycr(0, X_DOME[j]) - 0.125, 0.07)]
        for s in (1, -1):
            L.append(Line([(s * B[i][0], B[i][1])] + [(s * dome_x(y)[j], y) for y in ys], step=0.2))
    # bonnet: its shut lines run along the wings and across before the screen (the nose's face is the bonnet's own)
    hood, ends = hood_path()
    rg, ln = sk.groove(hood, start=ends)
    R += rg
    L += ln
    xc = B[iA][0] - 0.06
    R.append(Region(sym([(x, sh.ycr(0, x) - 0.080) for x in np.linspace(0, xc, 8)] + [(x, sh.ycr(0, x) - 0.008) for x in np.linspace(xc, 0, 8)]),
                    level=-0.003, ramp=0.003, mat="Trim", ramp_mat="Trim", name="scuttle"))
    for nm, g in (("glass_front", screen(lambda x: sh.ycr(0, x) + 0.030, lambda x: Y_HEAD + 0.115 * (x / 0.8) ** 2, lambda y: sh.xB(y) - 0.046)),
                  ("glass_rear", screen(lambda x: sh.ycr(1, x) - 0.032, lambda x: Y_REAR - 0.075 * (x / 0.8) ** 2, lambda y: sh.xB(y) - 0.056))):
        R.append(Region(sk.offset_poly(g, 0.014), mat="Rubber", name=nm + "_seal"))
        R.append(Region(g, level=-0.004, ramp=0.003, mat="Glass", ramp_mat="Rubber", name=nm))
    R.append(Region(sk.strip([(sh.xB(y) - 0.048, y) for y in np.linspace(-0.33, 0.98, 14)], 0.012), level=-0.002, ramp=0.002, mat="Trim", ramp_mat="Trim",
                    name="moulding"))
    sun = sk.rrect(-0.39, -0.20, 0.39, 0.30, 0.07, 4)
    rg, ln = sk.gap(sun, [sun], width=0.007, depth=0.005)
    R += rg
    L += ln
    path, ends = boot_top_path()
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


Y_BAY0, Y_BAY1 = -1.98, Y_COWL - 0.10      # the engine bay's floor along the car (behind the lamps .. the bulkhead)
Z_BAY = 0.40
_bp, _be, UM_LID = boot_side_path()
_tp, _te = boot_top_path()
_door = SV(door_outline())
PANELS = [
    sk.Panel("grille", tags=("shell", "grille"), cavity=0.05),
    sk.Panel("door", side=sk.clip_poly(_door, 0, uy(YB)), per_side=True, cavity=0.03, limit=40.0),
    sk.Panel("rdoor", side=sk.clip_poly(_door, 0, uy(YB), keep_below=False), per_side=True, cavity=0.03, limit=40.0),
    sk.Panel("bumper_front", side=closed_below(bumper_front_path())),
    sk.Panel("bumper_rear", side=closed_below(bumper_rear_path())),
    sk.Panel("bonnet", top=hood_outline(), cavity=sk.Tub(Z_BAY, 0.50, Y_BAY0, Y_BAY1, wall="EngineBay", ledge="y")),
    sk.Panel("boot", side=_bp + [(U + 0.2, 3.0), (UM_LID, 3.0)], top=_tp + [(-0.3, 4.0), (_tp[0][0], 4.0)],
             seam=(UM_LID, U + 1.0), cavity=sk.Tub(0.42, 0.60, 1.86, 2.40, wall="BootLiner")),
]
root = cp.empty(NAME)
skin, T = sh.build(side_regions, top_regions, PANELS)
HL.cavity(skin)
TURN.cavity(skin)
rig = cp.lamp_rig(root, {})
LAMPS = cl.build([HL, TURN], rig)
TAIL_OBJS = tc.build(TAILS, rig)
it = Geo()
sh.lining(it, lambda y: BELT(y) - 0.030, Y_COWL - 0.12, Y_BACK + 0.10)
PANES = [("glass_front", "LR", "body_glass_front"), ("glass_rear", "LR", "body_glass_rear")] + [
    (tag, s_, "body_panel_%s_%s_glass%s" % (door, s_, n)) for s_ in "LR" for tag, door, n in (("glass_a", "door", ""), ("glass_b", "rdoor", ""),
                                                                                           ("glass_c", "rdoor", "2"))]


def reveals(thickness=0.022):
    """The openings' edges: a band from the skin in to the lining round every pane, so that nothing shows between the
    two at the edge of the glass."""
    skin.bm.normal_update()
    glass = {f for tag, sides, name in PANES for s_ in sides for f in sh.tagged(s_, tag)}
    for f in glass:
        c = f.calc_center_median()
        for e in f.edges:
            if len(e.link_faces) != 2 or all(g in glass for g in e.link_faces):
                continue
            a, b = e.verts
            m = 0.5 * (a.co + b.co)
            it.poly([a.co.copy(), b.co.copy(), b.co - b.normal * thickness, a.co - a.normal * thickness], "Interior", c - m)


reveals()
body, panes = sh.finish(root, PANES)
cl.attach(LAMPS, body)
tc.attach(TAIL_OBJS, body)
SG = cp.Surf(body, *panes, *sh.panel_objs.values())
PO = sh.panel_objs


def across(pts):
    """A path across the car from its mirror image to itself (pts: the left half, from the centre line outward)."""
    return [Vector((-p.x, p.y, p.z)) for p in reversed(pts[1:])] + list(pts)


gb = Geo()
# grille: fine level slats and an upright bar in the dark core
SLAT = [(-0.005, -0.003), (0.005, -0.003), (0.005, 0.003), (-0.005, 0.003)]
Z_G0, Z_G1 = 0.592, Z_GT - 0.029
for z in np.linspace(Z_G0 + 0.016, Z_G1 - 0.016, 8):
    gb.sweep(across([side.P(u, z, -0.013) for u in (0.0, 0.085, 0.170, UG0 - 0.027)]), SLAT, "ChromeDark", up=(0, 0, 1))
gb.bar(side.P(0.0, Z_G0, -0.008), side.P(0.0, Z_G1, -0.008), 0.016, 0.016, "Chrome", (0, -1, 0), 0.003)
cp.merge_into(PO["body_panel_grille"], gb)
gb.bm.free()
gb = Geo()
for z in (0.258, 0.279):
    gb.sweep(across([side.P(u, z, -0.012) for u in (0.0, 0.23, 0.455)]), SLAT, "Cladding", up=(0, 0, 1))
cp.merge_into(PO["body_panel_bumper_front"], gb)
gb.bm.free()
d = Geo()
for x in X_PIPES:
    cp.exhaust_tip(d, (x, Y_PIPE, Z_PIPE), r=0.027, length=0.20)
GRIP = [(p.x, p.y) for p in sk.round_poly([(-0.006, -0.012), (0.006, -0.012), (0.006, 0.012), (-0.006, 0.012)], 0.004, 2)]
for (a, b), door in zip(HANDLES, ("door", "rdoor")):      # each door's handle goes with it
    hg = Geo()
    zh = handle_z(0.5 * (a + b))
    ys = [a + 0.010, a + 0.030] + list(np.linspace(a + 0.045, b - 0.045, 4)) + [b - 0.030, b - 0.010]
    lf = [-0.008, 0.008] + [0.012] * 4 + [0.008, -0.008]
    fs = hg.sweep([side.P(uy(y), zh, l) for y, l in zip(ys, lf)], GRIP, "Chrome", up=(0, 0, 1))
    hg.shade(50, fs)
    cp.merge_into(PO["body_panel_%s_L" % door], hg)
    cp.merge_into(PO["body_panel_%s_R" % door], hg, mirror=True)
    hg.bm.free()
Mg = Geo()
mg = Geo()
zb_ = BELT(Y_MIR)
x0, x1, y0, y1, z0, z1 = X_MIRROR - 0.125, X_MIRROR, Y_MIR - 0.052, Y_MIR + 0.046, zb_ + 0.034, zb_ + 0.140
mg.rbox((x0, y0, z0), (x1, y1, z1), "CarPaint", 0.030, 3)
cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
for v in mg.bm.verts:
    t = clamp((v.co.y - y0) / (y1 - y0), 0.0, 1.0)
    sc = lerp(0.72, 1.0, t ** 0.5)
    v.co.x = cx + (v.co.x - cx) * sc
    v.co.z = cz + (v.co.z - cz) * sc - (1 - sc) * 0.008
dx = X_MIRROR - max(v.co.x for v in mg.bm.verts)
for v in mg.bm.verts:
    v.co.x += dx
mg.shade(50)
Mg.stamp(mg)
mg.bm.free()
Mg.poly([(x0 + dx + 0.020, y1 + 0.003, z0 + 0.018), (x1 - 0.018, y1 + 0.003, z0 + 0.018), (x1 - 0.018, y1 + 0.003, z1 - 0.018), (x0 + dx + 0.020, y1 + 0.003, z1 - 0.018)],
        "Mirror", (0, 1, 0))
xs_ = side.P(uy(Y_MIR), zb_ + 0.078).x - 0.006
Mg.rbox((xs_, Y_MIR - 0.044, zb_ + 0.004), (X_MIRROR - 0.075, Y_MIR + 0.036, zb_ + 0.080), "Trim", 0.014, 2)
cp.side_pair(Mg, "body_panel_mirror", body)
print("MIRROR y %.3f, body x %.3f at the belt, foot from x %.3f, head x %.3f..%.3f z %.3f..%.3f" % (Y_MIR, side.P(uy(Y_MIR), zb_).x, xs_, x0 + dx, x1, z0, z1))
cp.wiper(d, SG, (0.02, Y_COWL + 0.045), (-0.33, Y_COWL + 0.100), blade=0.62)
ax_, ay_ = 0.770, 2.020
az_ = SG.z(ax_, ay_)
LEAN = (0.0, 0.30)
cp.antenna(d, (ax_, ay_, az_), h=(Z_AERIAL - 0.001 - az_) * math.sqrt(1.0 + LEAN[0] ** 2 + LEAN[1] ** 2), lean=LEAN)
d.to_object("body_details", body)

# under the bonnet: a longitudinal inline six leaning to the right, its radiator before it
eg = Geo()
xe, ye0, ye1 = 0.33, Y_BAY0 + 0.10, Y_BAY1 - 0.06
ztop = min(t_low(x, y) for x in np.linspace(-xe, xe, 7) for y in np.linspace(ye0, ye1, 7)) - 0.012 - 0.040
cp.engine(eg, (-xe, ye0, Z_BAY), (xe, ye1, ztop), layout="inline", n=6, along_y=True, slant=-20.0, front=-1, intake="box", cover="silver", radiator=(0.20, ye0 + 0.05, ztop - 0.10))
zr = min(t_low(x, Y_BAY0 - 0.02) for x in np.linspace(-0.44, 0.44, 5)) - 0.060
eg.rbox((-0.44, Y_BAY0 - 0.05, Z_BAY + 0.02), (0.44, Y_BAY0, zr), "EngineMetal", 0.01, 1)
eg.tube([(0.30, Y_BAY0, zr - 0.06), (0.30, Y_BAY0 + 0.06, zr - 0.08), (0.20, ye0 + 0.05, ztop - 0.10)], 0.022, "Hose", 6)
eg.to_object("body_engine", body)

X_WELL = 0.590
XN = X_WELL - 0.012
Y_T0, Y_STEP, Y_WALL = Y_COWL + 0.090, AX - RA - 0.030, AX + 0.010
ZFL, Z_STEP = 0.30, WR + RA + 0.040


def wall_at(y, x=None):
    """The tub's wall at y: (x, the height of its upper edge - under the belt, and under the skin where that is lower)."""
    xw = side.P(uy(min(y, 1.60)), BELT(y)).x - 0.035 if x is None else x
    return xw, min(BELT(y) + 0.004, sh.top.z(xw, y) - 0.025)


def cap_at(y, xw, zw):
    """Where the wall's capping meets the skin's inside under the glass (the wall's own edge where there is no room)."""
    zc = min(BELT(y) + 0.012, zt(y) - 0.014)
    return (side.P(uy(y), zc).x - 0.005, zc) if zc > zw + 0.002 else (xw, zw)


def walls(pts, z0):
    """Walls from z0 (one height, or one per point) up to their capped upper edges through pts [(x, y, z)], both sides."""
    zs = list(z0) if hasattr(z0, '__len__') else [z0] * len(pts)
    caps = [cap_at(y, x, z) for x, y, z in pts]
    for sx in (1, -1):
        for i in range(len(pts) - 1):
            (xa, ya, za), (xb, yb, zb2) = pts[i], pts[i + 1]
            if za > zs[i] + 1e-4 or zb2 > zs[i + 1] + 1e-4:
                it.grid([[(sx * xa, ya, zs[i]), (sx * xb, yb, zs[i + 1])], [(sx * xa, ya, za), (sx * xb, yb, zb2)]], "Interior", (-sx, 0, 0))
            ca, cb = caps[i], caps[i + 1]
            if ca[1] > za + 1e-4 or cb[1] > zb2 + 1e-4:
                it.grid([[(sx * xa, ya, za), (sx * xb, yb, zb2)], [(sx * ca[0], ya, ca[1]), (sx * cb[0], yb, cb[1])]], "Interior", (0, 0, 1))


ys = list(np.arange(Y_T0, Y_STEP - 0.05, 0.16)) + [Y_STEP]
w_a = [(wall_at(y)[0], y, wall_at(y)[1]) for y in ys]
walls(w_a, ZFL)
it.grid([[(-x, y, ZFL) for x, y, z in w_a], [(x, y, ZFL) for x, y, z in w_a]], "Interior", (0, 0, 1))
x0_, y0_, z0_ = w_a[0]
it.poly([(-x0_, y0_, ZFL), (x0_, y0_, ZFL), (x0_, y0_, z0_), (-x0_, y0_, z0_)], "Interior", (0, 1, 0))
ys = list(np.arange(Y_STEP, Y_WALL - 0.05, 0.16)) + [Y_WALL]
w_b = [(wall_at(y)[0], y, wall_at(y)[1]) for y in ys]
walls(w_b, Z_STEP)
for sx in (1, -1):
    it.grid([[(sx * XN, y, ZFL) for x, y, z in w_b], [(sx * XN, y, Z_STEP) for x, y, z in w_b]], "Interior", (-sx, 0, 0))
    it.grid([[(sx * XN, y, Z_STEP) for x, y, z in w_b], [(sx * x, y, Z_STEP) for x, y, z in w_b]], "Interior", (0, 0, 1))
    xs_ = w_b[0][0]
    it.poly([(sx * XN, Y_STEP, ZFL), (sx * xs_, Y_STEP, ZFL), (sx * xs_, Y_STEP, Z_STEP), (sx * XN, Y_STEP, Z_STEP)], "Interior", (0, -1, 0))
it.poly([(-XN, Y_STEP, ZFL), (XN, Y_STEP, ZFL), (XN, Y_WALL, ZFL), (-XN, Y_WALL, ZFL)], "Interior", (0, 0, 1))
XS = w_b[-1][0]
ZSH = w_b[-1][2] - 0.030
it.poly([(-XN, Y_WALL, ZFL), (XN, Y_WALL, ZFL), (XN, Y_WALL, Z_STEP), (-XN, Y_WALL, Z_STEP)], "Interior", (0, -1, 0))
it.poly([(-XS, Y_WALL, Z_STEP), (XS, Y_WALL, Z_STEP), (XS, Y_WALL, ZSH), (-XS, Y_WALL, ZSH)], "Interior", (0, -1, 0))


def shelf_pt(x, t):
    ye = sh.ycr(1, x) + 0.022
    y = lerp(Y_WALL, ye, t)
    return (x, y, lerp(ZSH, sh.top.z(x, ye) - 0.007, t * t))


TS = lin(0.0, 1.0, 6)
it.grid([[shelf_pt(c * XS, t) for c in lin(-1.0, 1.0, 9)] for t in TS], "Interior", (0, 0, 1))
edge_ = [shelf_pt(XS, t) for t in TS]
walls([(x, y, max(z, wall_at(y, XS)[1])) for x, y, z in edge_], [z for x, y, z in edge_])
ZD = BELT(Y_C) - 0.035
cp.dashboard(it, Y_COWL + 0.10, Y_COWL + 0.42, ZD, 0.735, ZD - 0.20, cluster_x=0.36)
xs = lin(-w_a[0][0], w_a[0][0], 13)
it.grid([[(x, sh.ycr(0, x) - 0.060, t_low(x, sh.ycr(0, x) - 0.060) - 0.008) for x in xs], [(x, sh.ycr(0, x) - 0.020, t_low(x, sh.ycr(0, x) - 0.020) - 0.030) for x in xs],
         [(x, Y_COWL + 0.115, ZD - 0.012) for x in xs]], "Dash", (0, 0, 1))
cp.steering_wheel(it, (0.36, Y_COWL + 0.63, ZD - 0.020), tilt=22.0, r=0.195, spokes=4, column=0.24)
Y_SEAT = Y_COWL + 0.84
for sx in (1, -1):
    cp.seat(it, sx * 0.36, Y_SEAT, 0.52, w=0.50, cushion=0.48, back_h=0.60, recline=15.0)
cp.seat(it, 0.0, 0.69, 0.52, w=1.16, cushion=0.46, back_h=0.51, recline=20.0, bench=True)
it.rbox((-0.09, Y_COWL + 0.40, 0.29), (0.09, Y_SEAT + 0.54, 0.48), "Dash", 0.03)
cp.gear_lever(it, 0.0, Y_SEAT + 0.04, 0.48, h=0.12)
cp.rearview_mirror(it, (0.0, Y_HEAD - 0.05, SG.z(0.0, Y_HEAD - 0.05) - 0.085))
it.to_object("body_interior", body)

ul = Geo()
X_IN, Z_IN = 0.48, 0.20
LIP = -0.030
rims = [[side.P(uy(yc) + RA * math.cos(math.radians(a)), WR + RA * math.sin(math.radians(a)), LIP) for a in lin(-20.0, 200.0, 41)] for yc in (-AX, AX)]
for i, u in enumerate(sh.us):
    if sh.floor_pts[i] is None and u > uAR + 0.6:
        sh.floor_pts[i] = side.P(u, side.zbot(u)) + Vector((0.0, -0.075, -0.030))
sh.underside(ul, [(rims[0], (-AX, WR))], X_IN, Z_IN)
back = [(X_WELL, p[1], p[2]) for p in rims[1]]
ul.grid([rims[1], back], "Underbody", lambda c: Vector((0.0, AX - c.y, WR - c.z)))
ul.poly(back, "Underbody", (1, 0, 0), smooth=False)
ul.poly([(X_IN, AX - 0.37, Z_IN), (X_WELL, AX - 0.37, Z_IN), (X_WELL, AX + 0.37, Z_IN), (X_IN, AX + 0.37, Z_IN)], "Underbody", (0, 0, -1))
u_ = Geo()
u_.both(ul)
ul.bm.free()
# engine and gearbox, the shaft to the rear axle, its drive and half shafts; exhaust down the left to twin pipes
XP = 0.5 * (X_PIPES[0] + X_PIPES[1])
u_.rbox((-0.52, -AX - 0.06, 0.135), (0.52, -AX + 0.06, 0.205), "Chassis", 0.02)
u_.rbox((-0.16, -AX + 0.10, 0.120), (0.16, -0.90, 0.205), "Chassis", 0.03)
u_.rbox((-0.12, -0.90, 0.135), (0.12, -0.45, 0.205), "Chassis", 0.04)
u_.cyl((0.0, -0.50, 0.170), (0.0, AX - 0.08, 0.185), 0.032, "Chassis", 10)
u_.ball((0.0, AX, 0.215), 0.095, "Chassis", 12, 6)
u_.rbox((-0.50, AX - 0.30, 0.170), (0.50, AX - 0.22, 0.230), "Chassis", 0.02)
for sx in (1, -1):
    u_.cyl((sx * 0.08, AX, 0.22), (sx * 0.68, AX, WR), 0.022, "Chassis", 8)
    u_.cyl((sx * 0.46, AX - 0.24, 0.21), (sx * 0.66, AX, WR - 0.08), 0.025, "Chassis", 8)
    u_.cyl((sx * 0.46, -AX, 0.30), (sx * 0.66, -AX, WR), 0.020, "Chassis", 8)
    u_.cyl((sx * 0.46, -AX + 0.12, 0.21), (sx * 0.66, -AX, WR - 0.09), 0.024, "Chassis", 8)
u_.tube([(0.22, -1.05, 0.165), (0.25, -0.20, 0.160), (0.25, 0.55, 0.160)], 0.028, "Exhaust", 8)
u_.rbox((0.15, 0.55, 0.105), (0.37, 0.98, 0.190), "Exhaust", 0.04)
u_.tube([(0.26, 0.98, 0.160), (0.28, 1.50, 0.185), (0.40, 1.86, 0.230)], 0.026, "Exhaust", 8)
u_.rbox((0.20, 1.84, 0.180), (0.66, 2.20, 0.285), "Exhaust", 0.05)
for x in X_PIPES:
    u_.tube([(x, 2.16, 0.240), (x, 2.26, Z_PIPE), (x, Y_PIPE - 0.13, Z_PIPE)], 0.022, "Exhaust", 8)
u_.rbox((XP - 0.125, 2.268, 0.200), (XP + 0.125, 2.384, 0.365), "Underbody", 0.01)
u_.rbox((-0.40, 1.74, 0.195), (0.12, 2.22, 0.255), "Chassis", 0.05)
u_.to_object("body_under", body)
# the exhaust and engine boxes stay above the body's lower edge (seen from the side they read as a loose block)
cp.tuck_under(body, (-AX, AX), RA, keep=[(x, Y_PIPE - 0.15, Z_PIPE) for x in X_PIPES])

# the flat fifteen-hole alloy: a shallow dish with a ring of radial slots, a plain cap
W = 0.196
RIM = 0.190
af = cw.flange_a(W)
wheel = dict(R=WR, W=W, rim_R=RIM, N=40, tyre=dict(grooves=4, groove_w=0.008, bulge=0.010), disc=dict(r=0.128, a=af - 0.066),
             face=[dict(kind="disc", prof=[(af - 0.022, 0.0), (af - 0.022, 0.050), (af - 0.011, 0.092), (af - 0.007, 0.150), (af - 0.004, RIM - 0.012)],
                        th=0.014, mat="Rim", wall="RimShade", holes=dict(n=15, shape="slot", r=0.144, len=0.042, wid=0.021)),
                   dict(kind="cap", r=0.040, a=af - 0.022, h=0.006, mat="Rim", shape="flat"),
                   dict(kind="lugs", n=5, r=0.062, a=af - 0.024, mat="RimShade", size=0.008, h=0.008, phase=54.0)])
cw.add_wheels(root, wheel, wheel, TRACK, TRACK, -AX, AX)

cp.finish(root, rig, NAME, OUT, panels=cp.PANELS4)
