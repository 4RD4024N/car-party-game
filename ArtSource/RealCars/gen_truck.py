"""
Pickup ("Kamyonet"): original mid-size diesel work truck with extended cab and open load bed. Takes the Kenney
model's slot (same name), so the game drives it with that car's tuning.

  blender -b --python gen_truck.py -- <out .blend>

Blender: Z up, front -Y, car's left +X, metres, ground Z=0.

bed: behind the cab the top patch's lower deck is the rail; the load space is a hole in it, tub built from its outline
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

NAME = "truck"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None

cp.reset()
cp.materials(CarPaint=((0.560, 0.105, 0.045), 0.35, 0.30),
             Seat=((0.085, 0.082, 0.078), 0.0, 0.78),
             TrimGrey=((0.045, 0.047, 0.050), 0.0, 0.65),
             BumperSteel=((0.440, 0.450, 0.465), 0.6, 0.45),
             SteelBlack=((0.030, 0.031, 0.034), 0.2, 0.55),
             BedMat=((0.040, 0.040, 0.043), 0.0, 0.85))

AXF, AXR = -1.690, 1.410        # axles (wheelbase 3.10)
TRACK = 0.780
WR = 0.385                      # tyre radius (265/65 R17)
ARX, ARZ, ARP = 0.485, 0.475, 2.4
YF, YR = -2.625, 2.655
YN, YT = -2.555, 2.570
HW = 0.925
X_MIRROR = 1.030                # the mirror tips (the bounding box's width)
RGN, RGT = 0.200, 0.075
Z_ROOF = 1.780                  # the roof's highest point (the bounding box's height)
Z_RAIL, Z_BED = 1.270, 0.800
X_BED = 0.775
Y_BED0, Y_BED1 = 0.800, 2.495
X_PIPE, Y_PIPE, Z_PIPE = 0.515, 2.640, 0.285    # tailpipe mouth, car's left under the bumper (CarFx.ExhaustLocations)
LIP = -0.028

WID = Pchip([YN, -2.25, AXF, -1.00, 2.20, YT], [0.880, 0.905, 0.921, HW, HW, 0.915])


def outline(x, y):
    k = x / HW
    y2 = y + 0.060 * k * k * smooth01((YN + 0.30 - y) / 0.30) - 0.012 * k * k * smooth01((y - YT + 0.20) / 0.20)
    return x * WID(clamp(y, YN, YT)) / HW, y2


G = sk.Guide([outline(p.x, p.y) for p in sk.arc_path([(0, YN), (HW, YN), (HW, YT), (0, YT)], [RGN, RGT], 0.004)])
G.T[0], G.T[-1] = (1.0, 0.0), (-1.0, 0.0)
assert np.all(np.diff(G.P[:, 1]) > -1e-9), "outline folds back"
U = G.U
uy = G.u_of_y
UN = G.u_front((HW - RGN) * WID(YN) / HW - 0.004)
UT = U - G.u_rear((HW - RGT) * WID(YT) / HW - 0.004)

ZB = Pchip([-2.70, -2.30, -1.20, 0.60, 1.90, 2.30, 2.47, 2.70], [0.420, 0.420, 0.400, 0.400, 0.440, 0.500, 0.530, 0.560])
ZE = Pchip([-2.70, YN, -2.20, AXF, -1.30, -1.05, -0.60, 0.20, 0.64, 2.80],
           [1.075, 1.085, 1.105, 1.130, 1.152, 1.162, 1.165, 1.165, Z_RAIL, Z_RAIL])
CRN = Pchip([-2.70, YN, -2.20, AXF, -1.20, -0.90, 0.20, 2.80], [0.010, 0.012, 0.018, 0.022, 0.020, 0.012, 0.0, 0.0])
ZS = 1.080
Z_BELT = 1.235
X_HUMP = (0.400, 0.500)


def BELT(y):
    return Z_BELT


def t_low(x, y):
    ax = abs(x)
    hump = (0.016 * clamp((X_HUMP[1] - ax) / (X_HUMP[1] - X_HUMP[0]), 0.0, 1.0) * smooth01((y - YN - 0.05) / 0.30)
            * (1.0 - smooth01((y + 0.20) / 0.40)))
    return ZE(y) + max(0.0, CRN(y)) * (1.0 - min(ax / 0.80, 1.2) ** 2.2) + hump


def section(y, kind):
    """rows bottom to top: 0-2 lower body roll, 3 low crease, 4 widest line, 5 shoulder, 6 belt; then glass, bed wall or wing"""
    zb = ZB(y)
    rows = [(zb, 0.055), (zb + 0.035, 0.028), (zb + 0.110, 0.012), (0.700, 0.002), (0.900, 0.000)]
    if kind == "wing":
        ze = ZE(y)
        return rows + [(min(ZS, ze - 0.070), 0.005), (ze - 0.020, 0.026), (ze + 0.030, 0.056), (ze + 0.14, 0.16), (ze + 0.36, 0.42), (ze + 0.60, 0.75)]
    dz = (0.17, 0.34, 0.51, 0.72)
    if kind == "cab":
        up = [(Z_BELT + t, 0.030 + 0.20 * t + 0.10 * t * t) for t in dz]
    else:
        up = [(Z_BELT + t, 0.030 + 0.012 * t) for t in dz]
    return rows + [(ZS, 0.005), (Z_BELT, 0.030)] + up


ZN = ZE(YN)
NOSE = [(0.420, 0.050), (0.455, 0.022), (0.530, 0.006), (0.700, 0.000), (0.900, 0.000), (ZN - 0.070, 0.004), (ZN - 0.020, 0.020), (ZN + 0.030, 0.056),
        (ZN + 0.14, 0.20), (ZN + 0.36, 0.60), (ZN + 0.60, 1.00)]
TAIL = [(0.560, 0.030), (0.585, 0.014), (0.630, 0.004), (0.700, 0.000), (0.900, 0.000), (ZS, 0.003), (Z_BELT, 0.008), (Z_BELT + 0.17, 0.010),
        (Z_BELT + 0.34, 0.012), (Z_BELT + 0.51, 0.014), (Z_BELT + 0.72, 0.016)]
Y_S0, Y_S1 = -2.300, 2.470
Y_W, Y_C = -1.150, -1.010
Y_K0, Y_K1 = 0.725, 0.790
SECT = [(Y_S0, "wing"), (-2.00, "wing"), (AXF, "wing"), (-1.40, "wing"), (Y_W, "wing"), (Y_C, "cab"), (-0.60, "cab"), (0.00, "cab"), (0.45, "cab"),
        (Y_K0, "cab"), (Y_K1, "bed"), (1.00, "bed"), (AXR, "bed"), (2.00, "bed"), (Y_S1, "bed")]
uS0, uS1, uW, uC = uy(Y_S0), uy(Y_S1), uy(Y_W), uy(Y_C)
side = sk.Side(G, [(0.0, NOSE), (UN, NOSE)] + [(uy(y), section(y, k)) for y, k in SECT] + [(U - UT, TAIL), (U, TAIL)],
               kinks={3: [(0.0, 0.0), (UN, 0.0), (uS0, 0.3), (uC, 0.8), (uS1, 0.8), (U - UT, 0.0), (U, 0.0)],
                      5: [(0.0, 0.0), (UN, 0.0), (uS0, 0.6), (uy(AXF), 1.0), (uS1, 1.0), (U - UT, 0.3), (U, 0.3)],
                      6: [(0.0, 0.0), (uW, 0.0), (uC, 1.0), (U, 1.0)]})

Y_WALL0, Y_WALL1 = 0.640, 0.715
Z_RIB = 0.007
ZP = sk.profile([(-1.830, 0.500), (-0.493, 1.763), (0.100, Z_ROOF - Z_RIB), (Y_WALL0, 1.758), (Y_WALL1, 1.193), (0.800, 0.553)], [0.30, 4.0, 0.045, 0.0])
CROWN = 0.035


def t_can(x, y):
    k = (abs(x) / 0.80) ** 2
    wf = 1.0 - smooth01((y + 0.55) / 0.45)
    return ZP(y - 0.075 * k * wf) - CROWN * x * x


UR_GATE = 0.740
Y_GAP = 0.742
W_GAP = 0.016
WALL_YS = (0.598, 0.612, 0.624, 0.634, 0.641, 0.647)       # extra stations for the roof's rounded hind edge
SETBACK = Pchip([0.0, UN, uS0, uy(AXF), uy(-1.10), uy(-0.80), uy(-0.30), uy(0.45), uy(0.66), uy(0.76), uS1, U - UT, U],
                [0.034, 0.034, 0.034, 0.034, 0.030, 0.034, 0.045, 0.045, 0.032, 0.022, 0.022, 0.020, 0.020])
ZROWS = [0.44, 0.49, 0.54, 0.60, 0.66, 0.74, 0.80, 0.86, 0.94, 1.00, 1.14, 1.19, 1.29, 1.35, 1.41, 1.47, 1.53, 1.59, 1.65, 1.71]
AT = (UN, U - UT, uW, uy(0.5 * (Y_W + Y_C)), uC) + tuple(uy(y) for y in WALL_YS) + (uy(0.675), uy(Y_K1))
sh = sk.Shell(side, t_low, t_can, sk.stations(G, 0.075, 0.030, at=AT), SETBACK, k=3, cuts=[(U - UR_GATE, 0.008), (uy(Y_GAP), W_GAP)], zrows=ZROWS,
              top_w=0.95, crease_x=(X_HUMP, ()))
Y_COWL, Y_FOOT = sh.feet[0], sh.feet[1]
uAF, uAR = uy(AXF), uy(AXR)


def zt(y):
    return sh.z_top(uy(y))


def SV(pts):
    return [(uy(p[0]), p[1]) for p in pts]


def tr(a0, z0, a1, z1, r=0.012):
    return sk.rrect(U - a1, z0, U - a0, z1, r)


def arch(uc, grow=0.0, n=44, a0=-40.0, a1=220.0):
    pts = []
    for i in range(n + 1):
        t = math.radians(lerp(a0, a1, i / n))
        c, s = math.cos(t), math.sin(t)
        q = (abs(c) ** ARP + abs(s) ** ARP) ** (-1.0 / ARP)
        pts.append((uc + (ARX + grow) * q * c, WR + (ARZ + grow) * q * s))
    return pts


def pane(y0, y1, lo, m, r=0.03, step=0.04):
    ys = list(np.arange(y0, y1 - 1e-6, step)) + [y1]
    n = len(ys)
    pts = [(y, Z_BELT + lo) for y in ys] + [(y, zt(y) - m) for y in reversed(ys)]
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
    return min(Z_BELT - 0.012, zt(y) - 0.016)


def y_wall(x, z):
    lo, hi = 0.560, 0.790
    for _ in range(44):
        mid = 0.5 * (lo + hi)
        if t_can(x, mid) > z:
            lo = mid
        else:
            hi = mid
    return 0.5 * (lo + hi)


def WALL(pts):
    return [(float(p[0]), y_wall(abs(float(p[0])), float(p[1]))) for p in pts]


for y in lin(-2.5, 2.5, 26):
    print("LINE y %6.2f  edge z %.3f  half width at .90 %.3f  lower edge %.3f" % (y, zt(y), side.P(uy(y), 0.90).x, ZB(y)))
print("NOSE top z %.3f  TAIL top z %.3f  cowl y %.3f  wall foot y %.3f  UN %.3f UT %.3f U %.3f" % (sh.z_top(0.0), sh.z_top(U), Y_COWL, Y_FOOT, UN, UT, U))
print("EDGE nose  " + "  ".join("%.2f:%.3f" % (u, sh.z_top(u)) for u in lin(0.0, 1.4, 15)))
print("EDGE tail  " + "  ".join("%.2f:%.3f" % (a, sh.z_top(U - a)) for a in lin(0.0, 1.3, 14)))
print("EDGE wall  " + "  ".join("%.3f:%.3f" % (y, zt(y)) for y in lin(0.56, 0.80, 13)))

Y_FD, Y_BP, Y_AP = -1.060, 0.000, 0.520
Y_GA = scan(lambda y: zt(y) - 0.050 - Z_BELT - 0.022 > 0.050, -1.10, 0.0)
Y_MIR = Y_GA + 0.020
print("WINDOWS door glass from y %.3f; roof edge z %.3f at the pillar" % (Y_GA, zt(Y_BP)))
GU0, GU1 = 0.425, 0.480
GRILLE = sk.round_poly([(-0.30, 0.815), (GU0, 0.815), (GU1, 1.015), (-0.30, 1.015)], 0.020, 3)

LU0, LU1, LZ0, LZ1 = 0.532, 0.992, 0.828, 1.038
HL = hl.Unit(side, sk.rrect(LU0, LZ0, LU1, LZ1, 0.018), depth=lambda u, z: lerp(0.072, 0.036, smooth01((u - 0.80) / 0.19)), gap=0.009,
             wall="LampSilver", name=NAME, panel="body_panel_headlamp_{s}")
HL.reflector(0.630, 0.950, w=0.150, h=0.136, depth=0.050)
HL.reflector(0.775, 0.958, w=0.100, depth=0.040)
HL.guide([(LU0 + 0.026, LZ0 + 0.026), (0.840, LZ0 + 0.026)], width=0.020)
HL.pad(sk.rrect(0.866, LZ0 + 0.016, LU1 - 0.016, LZ1 - 0.016, 0.012), depth=0.018, crown=0.003)


TA0, TA1, TZ0, TZ1 = 0.772, 0.998, 0.858, 1.202
TL = tl.Unit(side, tr(TA0, TZ0, TA1, TZ1, 0.014), depth=lambda u, z: lerp(0.044, 0.034, smooth01((U - u - 0.82) / 0.12)), name=NAME)
TL.ring(tr(0.788, 1.086, 0.982, 1.186, 0.010), width=0.010)
TL.block(tr(0.804, 1.102, 0.966, 1.170, 0.005))
TL.block(tr(0.788, 0.978, 0.982, 1.070, 0.006), mat="LensAmber", tag="TurnRear")
TL.block(tr(0.788, 0.874, 0.982, 0.962, 0.006), mat="LensWhite", tag="Reverse")
TAIL_UNITS = [TL]

Z_SC = 0.475


def door_path(z_end):
    """The doors' common shut line (side view y, z): down the front door's leading edge, along the sill, up the rear
    door's hind edge to z_end (the roof for the groove, the belt crease for the panels' outline)."""
    return sk.round_poly([(Y_FD, belt_run(Y_FD)), (Y_FD, Z_SC), (Y_AP, Z_SC), (Y_AP, z_end)], [0, 0.04, 0.04, 0], 3, closed=False)


def doors_outline():
    """Both doors below the belt crease (the window frames stay on the cab): split at Y_BP."""
    return SV([(p.x, p.y) for p in door_path(Z_BELT)] + [(Y_C, Z_BELT)])


def gate_side_path():
    (a0, a1), _ = sh.cut_ends(0)
    um = 0.5 * (a0[0] + a1[0])
    return sk.round_poly([(um, 0.5 * (a0[1] + a1[1])), (um, 0.800), (U + 0.2, 0.800)], [0, 0.03, 0], 3, closed=False), (a0, a1), um


def side_regions(left):
    R, L = [], []
    us, zf = sh.us, side.zf
    L.append(Line([(u, zf[3](u)) for u in us if uy(-1.00) <= u <= uy(0.86)], sharp=True, step=0.3))
    L.append(Line([(u, zf[3](u)) for u in us if uy(1.96) <= u <= uy(2.40)], sharp=True, step=0.3))
    L.append(Line([(u, zf[5](u)) for u in us if uS0 <= u <= uy(2.40) and sh.z_top(u) > zf[5](u) + 0.03], sharp=True, step=0.3))
    L.append(Line([(u, zf[6](u)) for u in us if uC <= u <= uy(0.66) and sh.z_top(u) > zf[6](u) + 0.03], sharp=True, step=0.3))
    R.append(Region([(-0.2, 0.30), (uy(AXF - ARX - 0.04), 0.30), (uy(AXF - ARX - 0.04), 0.525), (-0.2, 0.525)], level=None, mat="Trim", step=0.2,
                    name="valance"))
    for uc in (uAF, uAR):
        R.append(Region(arch(uc, 0.085), inner=arch(uc, 0.034), level=0.014, mat="CarPaint", ramp_mat="CarPaint", sharp=(False, False), step=0.2,
                        name="flare"))
        R.append(Region(arch(uc, 0.012), inner=arch(uc, 0.0), level=LIP, hole=True, step=0.2, name="arch"))
    R.append(Region(SV(sk.rrect(-1.150, 0.990, -1.090, 1.012, 0.005)), level=0.002, ramp=0.003, mat="LensAmber", ramp_mat="Trim", name="repeater"))
    R.append(Region(sk.offset_poly(GRILLE, 0.028), level=0.004, ramp=0.004, mat="Chrome", ramp_mat="Chrome", name="frame"))
    R.append(Region(GRILLE, level=-0.030, ramp=0.010, mat="GrilleDark", ramp_mat="Trim", name="grille"))
    R += HL.regions()
    R.append(Region(tr(-0.20, 0.865, 0.620, 1.075, 0.030), level=-0.008, ramp=0.016, sharp=(False, False), name="stamp"))
    R.append(Region(tr(-0.20, 1.125, 0.095, 1.180, 0.010), level=-0.014, ramp=0.006, mat="Trim", ramp_mat="Trim", name="handle"))
    R.append(Region(tr(-0.20, 1.138, 0.078, 1.168, 0.005), level=-0.006, ramp=0.004, mat="TrimGrey", ramp_mat="Trim", name="pull"))
    for un in TAIL_UNITS:
        R += un.regions()
    for nm, a, b in (("glass_a", Y_GA, Y_BP - 0.055), ("glass_b", Y_BP + 0.055, 0.455)):
        g = pane(a, b, 0.022, 0.050)
        R.append(Region(SV(sk.offset_poly(g, 0.018)), mat="Rubber", name=nm + "_seal"))
        R.append(Region(SV(g), level=-0.005, ramp=0.003, mat="Glass", ramp_mat="Rubber", name=nm))
    GR, GL = [], []
    paths = [(SV(door_path(zt(Y_AP) - 0.034)), False), (SV([(Y_BP, Z_SC), (Y_BP, zt(Y_BP) - 0.034)]), False)]
    if left:
        paths.append((SV(sk.rrect(0.855, 0.945, 0.975, 1.055, 0.02)), True))
    for path, closed in paths:
        rg, ln = sk.groove(path, closed=closed)
        GR += rg
        GL += ln
    (a0, a1), _ = sh.cut_ends(1)
    um = 0.5 * (a0[0] + a1[0])
    rg, ln = sk.groove([(um, 0.5 * (a0[1] + a1[1])), (um, ZB(Y_GAP) + 0.015)], width=W_GAP, depth=0.014, start=(a0, a1))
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


Y_HEAD = -0.645
GLASS_R = (1.335, 0.690, 1.655, 0.630)
HOLE = sym([(p.x, p.y) for p in sk.round_poly([(0.0, Y_BED0), (X_BED, Y_BED0), (X_BED, Y_BED1), (0.0, Y_BED1)], [0, 0.035, 0.035, 0], 4, closed=False)])
BED_LIP = 0.030
X_CAP = 0.832


def hood_outline():
    B, iA = sh.B, sh.us.index(sh.kinks[0])
    hood = [tuple(p) for p in sk.offset_line(B[:iA + 1], -0.035) if p[1] < sh.ycr(0, p[0]) - 0.13]
    k = len(hood)
    hood += [(x, sh.ycr(0, x) - 0.095) for x in np.linspace(hood[-1][0], 0.0, 8)]
    return sym([(p.x, p.y) for p in sk.round_poly(hood, [0.0] * k + [0.05] + [0.0] * 7, 4, closed=False)])


def gate_top_path():
    _, (b0, b1) = sh.cut_ends(0)
    bm_ = (0.5 * (b0[0] + b1[0]), 0.5 * (b0[1] + b1[1]))
    return [bm_, (bm_[0], Y_BED1 - 0.030)], (b0, b1)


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
            L.append(Line([(s * x, y) for y in np.arange(YN + 0.12, sh.ycr(0, x) - 0.125, 0.07)], step=0.2))
    xc = B[iA][0] - 0.06
    R.append(Region(sym([(x, sh.ycr(0, x) - 0.080) for x in np.linspace(0, xc, 8)] + [(x, sh.ycr(0, x) - 0.008) for x in np.linspace(xc, 0, 8)]),
                    level=-0.003, ramp=0.003, mat="Trim", ramp_mat="Trim", name="scuttle"))
    g = screen(lambda x: sh.ycr(0, x) + 0.030, lambda x: Y_HEAD + 0.075 * (x / 0.8) ** 2, lambda y: sh.xB(y) - 0.045)
    R.append(Region(sk.offset_poly(g, 0.016), mat="Rubber", name="glass_front_seal"))
    R.append(Region(g, level=-0.004, ramp=0.003, mat="Glass", ramp_mat="Rubber", name="glass_front"))
    for x in (0.0, 0.32):
        R.append(Region(sk.rrect(x - 0.060, -0.36, x + 0.060, 0.50, 0.04), level=Z_RIB, ramp=0.018, sharp=(False, False), name="rib"))
    for yv in WALL_YS:
        L.append(Line([(x, yv) for x in np.linspace(0.0, sh.xB(yv) - 0.012, 10)], step=0.2))
    z0, x0, z1, x1 = GLASS_R
    g = sym([(p.x, p.y) for p in sk.round_poly([(0.0, z1), (x1, z1), (x0, z0), (0.0, z0)], [0, 0.045, 0.045, 0], 4, closed=False)])
    R.append(Region(WALL(sk.offset_poly(g, 0.016)), mat="Rubber", name="glass_rear_seal"))
    R.append(Region(WALL(g), inner=WALL(sk.offset_poly(g, -0.003)), level=-0.004, mat="Glass", ramp_mat="Rubber", name="glass_rear"))
    R.append(Region(sk.offset_poly(HOLE, 0.012), inner=HOLE, level=-BED_LIP, hole=True, step=0.15, name="bed"))
    R.append(Region(sk.strip([(X_CAP, y) for y in np.linspace(Y_BED0 + 0.010, Y_BED1 - 0.010, 12)], 0.054), level=0.006, ramp=0.005, mat="Trim",
                    ramp_mat="Trim", name="cap"))
    _, (b0, b1) = sh.cut_ends(1)
    bm_ = (0.5 * (b0[0] + b1[0]), 0.5 * (b0[1] + b1[1]))
    rg1, ln1 = sk.groove([bm_, (-0.3, bm_[1])], width=W_GAP, depth=0.014, start=(b0, b1))
    path, ends = gate_top_path()
    rg2, ln2 = sk.groove(path, start=ends)
    bnd = sk.as_poly(sh.bnd_top)
    for r in R + rg1 + rg2:         # keep inside the top patch (border shared with the rounded edge)
        P = np.array([p for p in r.out if p[0] > 1e-4])
        if len(P) and not sk.pip(P, bnd).all() and r.level is not None:
            bad = P[~sk.pip(P, bnd)][0]
            print("WARN top region %s leaves the patch at x %.3f y %.3f" % (r.name, bad[0], bad[1]))
    return R + rg1 + rg2, L + ln1 + ln2


Y_BAY0, Y_BAY1, Z_BAY = -2.30, -1.18, 0.62     # the engine bay's floor: radiator .. cowl, over the frame rails
_gp, _ge, UM_GATE = gate_side_path()
_gt, _ = gate_top_path()
PANELS = [
    sk.Panel("grille", tags=("frame", "grille"), cavity=0.05),
    sk.Panel("door", side=sk.clip_poly(doors_outline(), 0, uy(Y_BP)), per_side=True, cavity=0.03),
    sk.Panel("rdoor", side=sk.clip_poly(doors_outline(), 0, uy(Y_BP), keep_below=False), per_side=True, cavity=0.03),
    sk.Panel("bonnet", top=hood_outline(), cavity=sk.Tub(Z_BAY, 0.44, Y_BAY0, Y_BAY1, wall="EngineBay")),
    sk.Panel("boot", side=[(p.x, p.y) for p in _gp] + [(U + 0.2, 3.0), (UM_GATE, 3.0)], top=_gt + [(-0.3, _gt[1][1]), (-0.3, 4.0), (_gt[0][0], 4.0)],
             seam=(UM_GATE, U + 1.0), cavity=None),
]
root = cp.empty(NAME)
skin, T = sh.build(side_regions, top_regions, PANELS)
HL.cavity(skin)
rig = cp.lamp_rig(root, {})
HL.build(rig)
TL_OBJS = tl.build(TAIL_UNITS, rig)
it = Geo()
sh.lining(it, lambda y: Z_BELT if y > -0.90 else 1.10, Y_COWL - 0.1, Y_FOOT + 0.03)
body, panes = sh.finish(root, [("glass_front", "LR", "body_glass_front"), ("glass_rear", "LR", "body_glass_rear"), ("glass_a", "L", "body_panel_door_L_glass"),
                               ("glass_b", "L", "body_panel_rdoor_L_glass"), ("glass_a", "R", "body_panel_door_R_glass"), ("glass_b", "R", "body_panel_rdoor_R_glass")])
HL.attach(body)
tl.attach(TL_OBJS, body)
PO = sh.panel_objs
SG = cp.Surf(body, *panes, *PO.values())


def across(pts):
    return [Vector((-p.x, p.y, p.z)) for p in reversed(pts[1:])] + list(pts)


def rim_path(us, off, z):
    """points 'off' outside the outline at stations us, height z (off: number or f(how far outline runs across the car))"""
    out = []
    for u in us:
        x, y, tx, ty = G.at(float(u))
        o = off(abs(tx)) if callable(off) else off
        out.append(Vector((x + ty * o, y - tx * o, z)))
    return out


def section_of(pts, r):
    return [(p.x, p.y) for p in cp.fillet(pts, r, 2, closed=True)]


d = Geo()
bf = Geo()
usf = np.linspace(0.0, uy(-2.315), 21)
off_f = lambda t: -0.0165 + 0.027 * t
ZBF = 0.640
bf.sweep(across(rim_path(usf, off_f, ZBF)),
        section_of([(-0.055, -0.140), (0.030, -0.140), (0.055, -0.105), (0.055, 0.100), (0.036, 0.140), (-0.055, 0.140)], 0.014), "BumperSteel", up=(0, 0, 1))
bf.sweep(across(rim_path(np.linspace(0.0, 0.46, 9), lambda t: off_f(t) + 0.0545, ZBF - 0.035)), cp.rounded_rect(0.008, 0.090, 0.002, 1), "Trim", up=(0, 0, 1))
for sx in (1, -1):
    p = rim_path([0.640], lambda t: off_f(t) + 0.055, ZBF - 0.035)[0]
    bf.rbox((sx * p.x - 0.070, p.y - 0.003, p.z - 0.040), (sx * p.x + 0.070, p.y + 0.020, p.z + 0.040), "Trim", 0.006, 1)
    bf.rbox((sx * p.x - 0.056, p.y - 0.0068, p.z - 0.028), (sx * p.x + 0.056, p.y + 0.010, p.z + 0.028), "LensWhite", 0.004, 1)
bf.to_object("body_panel_bumper_front", body)
br = Geo()
usr = np.linspace(U, uy(2.335), 19)
off_r = lambda t: -0.055 + 0.055 * t
ZBR = 0.655
br.sweep(across(rim_path(usr, off_r, ZBR))[::-1],
         section_of([(-0.035, -0.110), (0.062, -0.110), (0.085, -0.078), (0.085, 0.088), (0.074, 0.110), (-0.035, 0.110)], 0.012), "BumperSteel", up=(0, 0, 1))
br.sweep(across(rim_path(np.linspace(U, U - 0.56, 9), lambda t: off_r(t) + 0.040, ZBR + 0.112))[::-1], cp.rounded_rect(0.066, 0.008, 0.002, 1), "Rubber",
         up=(0, 0, 1))
for x in lin(-0.50, 0.50, 11):
    br.rbox((x - 0.012, YT + 0.012, ZBR + 0.114), (x + 0.012, YT + 0.070, ZBR + 0.120), "Rubber", 0.002, 1)
br.to_object("body_panel_bumper_rear", body)
d.rbox((-0.045, 2.500, 0.455), (0.045, YR - 0.010, 0.535), "Chassis", 0.008, 1)
d.rbox((-0.030, YR - 0.011, 0.470), (0.030, YR - 0.0062, 0.520), "GrilleDark", 0.002, 1)
BAR = [(-0.006, -0.007), (0.007, -0.007), (0.007, 0.007), (-0.006, 0.007)]
gb = Geo()
for z in lin(0.855, 0.975, 4):
    u1 = lerp(GU0, GU1, (z - 0.815) / 0.200) - 0.014
    gb.sweep(across([side.P(u, z, -0.016) for u in (0.0, 0.5 * u1, u1)]), BAR, "TrimGrey", up=(0, 0, 1))
p0, p1 = side.P(0.0, 0.826, -0.014), side.P(0.0, 1.004, -0.014)
gb.bar(p0, p1, 0.030, 0.012, "TrimGrey", (0, -1, 0), 0.003)
cp.merge_into(PO["body_panel_grille"], gb)
gb.bm.free()
ring = [(float(p[0]), float(p[1])) for p in sk.offset_poly(sk.as_poly(sk.dense(sk.as_poly(HOLE), 0.12)), 0.0015)]
YC_BED = 0.5 * (Y_BED0 + Y_BED1)
zw = [Z_RAIL - BED_LIP + 0.0025, 1.120, 0.960, Z_BED - 0.004]
# the bed's inner wall: its straight hind run is the tailgate's inside (goes with the gate), the rest stays
X_GATE = X_BED - 0.035
gate = [i for i, (x, y) in enumerate(ring) if y > Y_BED1 and abs(x) < X_GATE + 1e-4]
k0 = next(i for i in gate if (i - 1) % len(ring) not in gate)
ring = ring[k0:] + ring[:k0]          # the hind run first
ng = len(gate)
inside = lambda c: Vector((-c.x, YC_BED - c.y, 0.0))
d.grid([[(x, y, z) for x, y in ring[ng - 1:] + ring[:1]] for z in zw], "CarPaint", inside)
gw = Geo()
gw.grid([[(x, y, z) for x, y in ring[:ng]] for z in zw], "CarPaint", inside)
# the gate's jambs and sill: what the body shows where the gate was
for sx in (1, -1):
    xj = X_GATE + 0.004
    yt = side.P(G.u_rear(xj), 1.0).y - 0.004
    d.poly([(sx * xj, Y_BED1 + 0.0015, Z_BED - 0.004), (sx * xj, yt, Z_BED - 0.004), (sx * xj, yt, Z_RAIL - 0.004), (sx * xj, Y_BED1 + 0.0015, Z_RAIL - 0.004)],
           "PanelCavity", (-sx, 0, 0))
yt = side.P(U, 0.79).y - 0.004
d.poly([(-X_GATE, Y_BED1 + 0.006, Z_BED - 0.006), (X_GATE, Y_BED1 + 0.006, Z_BED - 0.006), (X_GATE, yt, Z_BED - 0.006), (-X_GATE, yt, Z_BED - 0.006)],
       "PanelCavity", (0, 0, 1))
prof = [(-X_BED - 0.006, 0.0)]
for c in lin(-0.660, 0.660, 12):
    prof += [(c - 0.036, 0.0), (c - 0.024, 0.012), (c + 0.024, 0.012), (c + 0.036, 0.0)]
prof.append((X_BED + 0.006, 0.0))
ysb = lin(Y_BED0 - 0.006, Y_BED1 + 0.006, 9)
d.grid([[(x, y, Z_BED + dz) for y in ysb] for x, dz in prof], "BedMat", (0, 0, 1), smooth=False)
for m in (False, True):
    d.rbox((0.490, AXR - 0.535, Z_BED - 0.020), (X_BED + 0.014, AXR + 0.535, 0.915), "CarPaint", 0.035, 2, mirror=m)
print("BED inside %.3f long, %.3f wide, %.3f deep; between the wheel houses %.3f" % (Y_BED1 - Y_BED0, 2 * X_BED, Z_RAIL - Z_BED, 2 * 0.490))
Y_BAR, ZR0, ZR1 = 0.845, Z_RAIL + 0.004, Z_RAIL + 0.095
Z_HOOP, X_HOOP = 1.705, 0.745
xu = lambda z: lerp(X_CAP, X_HOOP, (z - ZR0) / (Z_HOOP - ZR0))
hoop = cp.fillet([(X_CAP, Y_BAR, ZR0 - 0.010), (X_HOOP, Y_BAR, Z_HOOP), (-X_HOOP, Y_BAR, Z_HOOP), (-X_CAP, Y_BAR, ZR0 - 0.010)], 0.085, 5)
d.tube(hoop, 0.024, "SteelBlack", 8)
for z in (1.585, 1.440):
    d.tube([(-xu(z), Y_BAR, z), (xu(z), Y_BAR, z)], 0.018, "SteelBlack", 8)
for x in lin(-0.50, 0.50, 5):
    d.tube([(x, Y_BAR, 1.440), (x, Y_BAR, 1.585)], 0.011, "SteelBlack", 6)
Lg = Geo()
Lg.tube(cp.fillet([(xu(ZR1), Y_BAR, ZR1), (X_CAP, 2.380, ZR1), (X_CAP, 2.440, ZR0 - 0.010)], 0.045, 4), 0.017, "SteelBlack", 8)
Lg.tube([(xu(1.585), Y_BAR, 1.585), (X_CAP, 1.330, ZR1)], 0.017, "SteelBlack", 8)
for y in (1.330, 1.900):
    Lg.cyl((X_CAP, y, ZR0 - 0.010), (X_CAP, y, ZR1), 0.014, "SteelBlack", 8)
for y in (Y_BAR, 1.330, 1.900, 2.440):
    Lg.rbox((X_CAP - 0.024, y - 0.030, ZR0 + 0.001), (X_CAP + 0.024, y + 0.030, ZR0 + 0.009), "SteelBlack", 0.003, 1)
hg = Geo()
cp.door_handle(hg, SG, -0.140, 1.150, 1, 0.170, "grip", mat_name="Trim")
cp.merge_into(PO["body_panel_door_L"], hg)
cp.merge_into(PO["body_panel_door_R"], hg, mirror=True)
hg.bm.free()
cp.merge_into(PO["body_panel_boot"], gw)
gw.bm.free()
Mg = Geo()
mg = Geo()
x0, x1, y0, y1, z0, z1 = X_MIRROR - 0.125, X_MIRROR, Y_MIR - 0.060, Y_MIR + 0.030, Z_BELT + 0.030, Z_BELT + 0.250
mg.rbox((x0, y0, z0), (x1, y1, z1), "Trim", 0.026, 3)
cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
for v in mg.bm.verts:
    t = clamp((v.co.y - y0) / (y1 - y0), 0.0, 1.0)
    sc = lerp(0.78, 1.0, t ** 0.5)
    v.co.x = cx + (v.co.x - cx) * sc
    v.co.z = cz + (v.co.z - cz) * sc
dx = X_MIRROR - max(v.co.x for v in mg.bm.verts)
for v in mg.bm.verts:
    v.co.x += dx
mg.shade(50)
Mg.stamp(mg)
mg.bm.free()
Mg.poly([(x0 + dx + 0.024, y1 + 0.0032, z0 + 0.024), (x1 - 0.024, y1 + 0.0032, z0 + 0.024), (x1 - 0.024, y1 + 0.0032, z1 - 0.024), (x0 + dx + 0.024, y1 + 0.0032, z1 - 0.024)],
        "Mirror", (0, 1, 0))
xs_ = side.P(uy(Y_MIR), Z_BELT - 0.020).x - 0.008
Mg.rbox((xs_, Y_MIR - 0.045, Z_BELT - 0.045), (x0 + dx + 0.050, Y_MIR + 0.020, Z_BELT + 0.060), "Trim", 0.014, 2)
cp.side_pair(Mg, "body_panel_mirror", body)
print("MIRROR y %.3f, body x %.3f under the belt, head x %.3f..%.3f z %.3f..%.3f" % (Y_MIR, xs_ + 0.008, x0 + dx, x1, z0, z1))
Lg.rbox((0.800, -1.020, 0.335), (0.985, 0.600, 0.372), "SteelBlack", 0.014, 2)
Lg.rbox((0.840, -0.980, 0.3725), (0.972, 0.560, 0.378), "Rubber", 0.002, 1)
for y in (-0.80, 0.38):
    Lg.rbox((0.440, y - 0.020, 0.335), (0.810, y + 0.020, 0.362), "Chassis", 0.006, 1)
Lg.rbox((0.600, AXR + ARX + 0.014, 0.200), (0.905, AXR + ARX + 0.036, 0.500), "Rubber", 0.006, 1)
d.both(Lg)
Lg.bm.free()
cp.wiper(d, SG, (0.52, sh.ycr(0, 0.52) + 0.020), (0.17, sh.ycr(0, 0.17) + 0.085), blade=0.50)
cp.wiper(d, SG, (-0.14, sh.ycr(0, 0.14) + 0.020), (-0.49, sh.ycr(0, 0.49) + 0.085), blade=0.46)
cp.antenna(d, (0.790, -1.320, SG.z(0.790, -1.320)), h=0.55, lean=(0.0, 0.30))
cp.exhaust_tip(d, (X_PIPE, Y_PIPE, Z_PIPE), r=0.036, length=0.26)
d.to_object("body_details", body)

ys = [-1.040, -0.960, -0.880] + list(np.arange(-0.80, 0.68, 0.2)) + [0.698]
wall = [(side.P(uy(y), Z_BELT).x - 0.035, y, min(Z_BELT + 0.004, zt(y) - 0.045)) for y in ys]
ZFL = 0.50
for sx in (1, -1):
    it.grid([[(sx * w[0], w[1], ZFL) for w in wall], [(sx * w[0], w[1], w[2]) for w in wall]], "Interior", (-sx, 0, 0))
    it.grid([[(sx * w[0], w[1], w[2]) for w in wall], [(sx * (w[0] + 0.0325), w[1], w[2]) for w in wall]], "Interior", (0, 0, 1))
it.grid([[(-w[0], w[1], ZFL) for w in wall], [(w[0], w[1], ZFL) for w in wall]], "Interior", (0, 0, 1))
w0, w1 = wall[0], wall[-1]
it.poly([(-w1[0], w1[1], ZFL), (w1[0], w1[1], ZFL), (w1[0], w1[1], Z_RAIL + 0.014), (-w1[0], w1[1], Z_RAIL + 0.014)], "Interior", (0, -1, 0))
Y_DASH = Y_COWL + 0.13
xs_b = lin(-w0[0], w0[0], 33)
bx_ = sh.creases[0][0][0]
def foot(x):
    yc = sh.ycr(0, min(abs(x), bx_))
    return (x, yc - 0.012, t_low(x, yc) - 0.008)
it.grid([[(x, w0[1], ZFL) for x in xs_b], [(x, w0[1], w0[2] - 0.02) for x in xs_b], [foot(x) for x in xs_b]], "Interior", (0, 1, 0))
it.grid([[foot(x) for x in xs_b], [(x, Y_DASH + 0.05, 1.160) for x in xs_b]], "Dash", (0, 0, 1))
xs_c = lin(-0.840, 0.840, 33)
it.grid([[(x, foot(x)[1] - 0.25, 0.950) for x in xs_c], [(x, foot(x)[1] - 0.25, t_low(x, foot(x)[1] - 0.25) - 0.010) for x in xs_c]], "Interior", (0, 1, 0))
cp.dashboard(it, Y_DASH, Y_DASH + 0.31, 1.165, 0.72, 0.82, cluster_x=0.40)
cp.steering_wheel(it, (0.40, Y_COWL + 0.64, 1.150), tilt=24.0, r=0.190, spokes=3, column=0.24)
for sx in (1, -1):
    cp.seat(it, sx * 0.40, -0.52, 0.860, w=0.52, cushion=0.48, back_h=0.62, recline=12.0, bolster=0.04)
    it.rbox((sx * 0.40 - 0.21, -0.46, ZFL), (sx * 0.40 + 0.21, -0.08, 0.760), "Interior", 0.03)
cp.seat(it, 0.0, 0.250, 0.800, w=1.24, cushion=0.30, back_h=0.46, recline=5.0, bench=True)
it.rbox((-0.62, 0.270, ZFL), (0.62, 0.560, 0.700), "Interior", 0.03)
it.rbox((-0.10, Y_COWL + 0.40, ZFL), (0.10, 0.02, 0.740), "Dash", 0.03)
cp.gear_lever(it, 0.0, -0.560, 0.740, h=0.20)
cp.rearview_mirror(it, (0.0, Y_HEAD + 0.030, t_can(0.0, Y_HEAD) - 0.130))
it.to_object("body_interior", body)

ul = Geo()
wells = []
for uc, yc, a0, a1 in ((uAF, AXF, -0.5, 179.5), (uAR, AXR, 4.5, 180.5)):
    rim = [side.P(u, z, LIP) for u, z in arch(uc, 0.0, 40, a0, a1)]
    wells.append((rim, (yc, WR)))
sh.underside(ul, wells, 0.50, 0.41)
for ye, s_ in ((AXF - ARX, -1), (AXF + ARX, 1), (AXR - ARX, -1), (AXR + ARX, 1)):
    z = ZB(ye) + 0.004
    ul.poly([(0.490, ye, z), (0.862, ye, z), (0.862, ye + s_ * 0.090, z), (0.490, ye + s_ * 0.090, z)], "Underbody", (0, 0, -1))
# under the bonnet: a longitudinal turbo-diesel V8, its radiator before it
eg = Geo()
xe, ye0, ye1 = 0.38, -2.16, -1.32
ztop = min(t_low(x, y) for x in np.linspace(-xe, xe, 7) for y in np.linspace(ye0, ye1, 7)) - 0.012 - 0.040
cp.engine(eg, (-xe, ye0, Z_BAY), (xe, ye1, ztop), layout="v", n=8, bank=90.0, along_y=True, front=-1, turbo=True, diesel=True, cover="black", radiator=(0.22, ye0 + 0.02, ztop - 0.14))
zr = min(t_low(x, -2.26) for x in np.linspace(-0.44, 0.44, 5)) - 0.070
eg.rbox((-0.44, -2.29, Z_BAY + 0.02), (0.44, -2.24, zr), "EngineMetal", 0.01, 1)
eg.tube([(0.30, -2.24, zr - 0.06), (0.28, -2.18, zr - 0.10), (0.22, ye0 + 0.02, ztop - 0.14)], 0.026, "Hose", 6)
eg.to_object("body_engine", body)

u_ = Geo()
u_.both(ul)
ul.bm.free()
for sx in (1, -1):
    u_.rbox((sx * 0.400, -2.430, 0.330), (sx * 0.470, 2.520, 0.420), "Chassis", 0.012)
    u_.rbox((sx * 0.520, AXR - 0.640, 0.318), (sx * 0.585, AXR + 0.640, 0.340), "Chassis", 0.008)
    u_.cyl((sx * 0.552, AXR + 0.090, 0.340), (sx * 0.470, AXR + 0.200, 0.700), 0.022, "Chassis", 8)
    u_.cyl((sx * 0.300, AXF - 0.020, 0.300), (sx * 0.690, AXF, WR - 0.130), 0.024, "Chassis", 8)
    u_.cyl((sx * 0.300, AXF + 0.240, 0.300), (sx * 0.690, AXF + 0.020, WR - 0.130), 0.024, "Chassis", 8)
    u_.cyl((sx * 0.410, AXF, 0.420), (sx * 0.690, AXF, WR), 0.018, "Chassis", 8)
for y in (-2.380, -1.050, -0.100, 0.780, 2.460):
    u_.rbox((-0.400, y - 0.035, 0.345), (0.400, y + 0.035, 0.405), "Chassis", 0.010)
u_.rbox((-0.420, -2.480, 0.292), (0.420, -1.980, 0.312), "Chassis", 0.008)
u_.rbox((-0.230, AXF - 0.300, 0.265), (0.230, AXF + 0.380, 0.385), "Chassis", 0.040)
u_.rbox((-0.150, AXF + 0.380, 0.285), (0.150, -0.550, 0.400), "Chassis", 0.040)
u_.cyl((0.0, -0.550, 0.365), (0.0, AXR - 0.150, WR), 0.034, "Chassis", 10)
u_.ball((0.0, AXR, WR), 0.118, "Chassis", 12, 6)
u_.cyl((-0.670, AXR, WR), (0.670, AXR, WR), 0.046, "Chassis", 10)
u_.rbox((-0.380, -0.300, 0.290), (-0.060, 0.620, 0.400), "Chassis", 0.040)
u_.tube([(0.170, AXF + 0.380, 0.330), (0.270, -0.900, 0.325), (0.270, -0.350, 0.325)], 0.030, "Exhaust", 8)
u_.rbox((0.170, -0.350, 0.262), (0.370, 0.420, 0.372), "Exhaust", 0.040)
u_.tube([(0.270, 0.420, 0.325), (0.280, 0.900, 0.400), (0.290, AXR - 0.150, 0.500), (0.290, AXR + 0.200, 0.500), (0.400, AXR + 0.520, 0.360),
         (X_PIPE, AXR + 0.760, Z_PIPE), (X_PIPE, Y_PIPE - 0.150, Z_PIPE)], 0.030, "Exhaust", 8)
u_.rbox((X_PIPE - 0.006, 2.300, Z_PIPE), (X_PIPE + 0.006, 2.330, 0.345), "Chassis", 0.003, 1)
u_.lathe([(0.0, 0.0), (0.0, 0.215), (0.030, 0.345), (0.110, 0.365), (0.190, 0.345), (0.215, 0.215), (0.215, 0.0)], "Tire", (0.0, 2.080, 0.300), (0, 0, 1), 28)
u_.lathe([(-0.004, 0.0), (-0.004, 0.213), (0.040, 0.200), (0.040, 0.0)], "RimShade", (0.0, 2.080, 0.300), (0, 0, 1), 20)
u_.to_object("body_under", body)

W = 0.255
RIM = 0.216
af = cw.flange_a(W)
wheel = dict(R=WR, W=W, rim_R=RIM, N=40, tyre=dict(grooves=3, groove_w=0.016, groove_d=0.010, crown=0.005, blocks=0.007, bulge=0.014),
             disc=dict(r=0.150, a=af - 0.102, th=0.024), caliper=dict(mat="RimShade"),
             face=[dict(kind="disc", prof=[(af - 0.014, 0.050), (af - 0.014, 0.092), (af - 0.040, 0.118), (af - 0.040, 0.168), (af - 0.016, RIM - 0.014)],
                        th=0.007, mat="Rim", wall="RimDark", holes=dict(n=6, shape="trap", r0=0.124, r1=0.164, w0=0.020, w1=0.034, fillet=0.008)),
                   dict(kind="cap", r=0.054, a=af - 0.014, h=0.028, mat="Chrome"),
                   dict(kind="lugs", n=6, r=0.072, a=af - 0.016, mat="RimShade", phase=30.0)])
cw.add_wheels(root, wheel, wheel, TRACK, TRACK, AXF, AXR)

cp.finish(root, rig, NAME, OUT, panels=cp.PANELS4)
