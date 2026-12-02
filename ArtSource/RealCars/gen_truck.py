"""
The pickup ("Kamyonet"): an original mid-size rear-drive diesel work truck with an extended cab - a tall square nose
with a raised middle to the bonnet, a big grille between upright lamps over a steel bumper, two doors and a short
rear-hinged access panel behind each with a small window, an upright back to the cab, then the long open load bed:
a real tub (ribbed floor, inner walls, wheel houses) under black rail caps, tie-down rails and a cab protection bar,
a tailgate between tall lamps on the corners, a steel step bumper under it. Steel wheels, all-terrain tyres, room
over them. Not a copy of any real car; no lettering, no emblems, no plates. Built for Unity (ARABA_MODELI_TEKNIK.md)
from designed surfaces (carskin.py), with the details and wheels of carparts.py / carwheels.py. It takes the Kenney
model's slot (same name), so the game drives it with that car's tuning.

  blender -b --python gen_truck.py -- <out .blend>

Blender: Z up, front -Y, car's left +X, metres, ground Z=0.

How the bed is made: behind the cab the lower deck of the top patch IS the bed's rail (flat, at Z_RAIL); the load
space is a hole in it with a turned-down lip, and the tub under the hole (walls, floor, wheel houses) is built in
body_details from the hole's own outline. The cab's back wall is the canopy's steep hind face (the rear window is
drawn on it in the wall's own height and mapped into the patch).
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
             Seat=((0.085, 0.082, 0.078), 0.0, 0.78),                # grey work cloth
             TrimGrey=((0.045, 0.047, 0.050), 0.0, 0.65),
             BumperSteel=((0.440, 0.450, 0.465), 0.6, 0.45),         # painted steel bumpers
             SteelBlack=((0.030, 0.031, 0.034), 0.2, 0.55),          # the bars over the bed, the steps
             BedMat=((0.040, 0.040, 0.043), 0.0, 0.85))              # the bed's ribbed floor

# ------------------------------------------------------------------ the measures the game takes
AXF, AXR = -1.690, 1.410        # axles (wheelbase 3.10)
TRACK = 0.780                   # half track
WR = 0.385                      # tyre radius (265/65 R17)
ARX, ARZ, ARP = 0.485, 0.475, 2.4       # wheel openings: half length, height over the wheel's centre, how square
YF, YR = -2.625, 2.655          # the bumpers' faces (the bounding box's ends)
YN, YT = -2.555, 2.570          # the nose's face, the tailgate's
HW = 0.925                      # half width of the body
X_MIRROR = 1.030                # the mirror tips (the bounding box's width)
RGN, RGT = 0.200, 0.075         # the outline's corner radii, nose and tail
Z_ROOF = 1.780                  # the roof's highest point (the bounding box's height)
Z_RAIL, Z_BED = 1.270, 0.800    # the bed's rail, its floor
X_BED = 0.775                   # the bed's inner half width
Y_BED0, Y_BED1 = 0.800, 2.495   # ... and its inner ends
X_PIPE, Y_PIPE, Z_PIPE = 0.515, 2.640, 0.285    # the tailpipe's mouth, on the car's left under the bumper (CarFx.ExhaustLocations:
                                                # .25 across the mirrors, .16 of the roof's height up)
LIP = -0.028                    # the wheel openings' turned-in edge

# ------------------------------------------------------------------ top view: parallel sides, a blunt nose that is a
# little narrower, tight corners at the tail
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
UN = G.u_front((HW - RGN) * WID(YN) / HW - 0.004)          # nose and tail keep their section this far from the centre line
UT = U - G.u_rear((HW - RGT) * WID(YT) / HW - 0.004)

# ------------------------------------------------------------------ the lines of the side view (functions of y)
ZB = Pchip([-2.70, -2.30, -1.20, 0.60, 1.90, 2.30, 2.47, 2.70], [0.420, 0.420, 0.400, 0.400, 0.440, 0.500, 0.530, 0.560])     # lower edge
ZE = Pchip([-2.70, YN, -2.20, AXF, -1.30, -1.05, -0.60, 0.20, 0.64, 2.80],
           [1.075, 1.085, 1.105, 1.130, 1.152, 1.162, 1.165, 1.165, Z_RAIL, Z_RAIL])      # bonnet edge; behind the cab the bed's rail
CRN = Pchip([-2.70, YN, -2.20, AXF, -1.20, -0.90, 0.20, 2.80], [0.010, 0.012, 0.018, 0.022, 0.020, 0.012, 0.0, 0.0])            # the bonnet's crown
ZS = 1.080                      # shoulder crease
Z_BELT = 1.235                  # the foot of the glass
X_HUMP = (0.400, 0.500)         # the bonnet's raised middle: flat to the first, down to the bonnet by the second


def BELT(y):
    return Z_BELT


def t_low(x, y):
    ax = abs(x)
    hump = (0.016 * clamp((X_HUMP[1] - ax) / (X_HUMP[1] - X_HUMP[0]), 0.0, 1.0) * smooth01((y - YN - 0.05) / 0.30)
            * (1.0 - smooth01((y + 0.20) / 0.40)))
    return ZE(y) + max(0.0, CRN(y)) * (1.0 - min(ax / 0.80, 1.2) ** 2.2) + hump


def section(y, kind):
    """(z, inward offset) rows, bottom to top: 0-2 the lower body's roll, 3 a crease low on the doors and the bed, 4
    the widest line, 5 the shoulder crease, 6 the belt / the bed's upper edge (on the wing: the bonnet's edge), then the
    glass leaning in ("cab"), the bed's wall standing on ("bed") or the wing rolling over to the bonnet ("wing")."""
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


# nose and tail, row for row at the heights of the sides' rows: an upright nose under the bonnet's leading edge; the
# tailgate, all but flat, standing up past the rail
ZN = ZE(YN)
NOSE = [(0.420, 0.050), (0.455, 0.022), (0.530, 0.006), (0.700, 0.000), (0.900, 0.000), (ZN - 0.070, 0.004), (ZN - 0.020, 0.020), (ZN + 0.030, 0.056),
        (ZN + 0.14, 0.20), (ZN + 0.36, 0.60), (ZN + 0.60, 1.00)]
TAIL = [(0.560, 0.030), (0.585, 0.014), (0.630, 0.004), (0.700, 0.000), (0.900, 0.000), (ZS, 0.003), (Z_BELT, 0.008), (Z_BELT + 0.17, 0.010),
        (Z_BELT + 0.34, 0.012), (Z_BELT + 0.51, 0.014), (Z_BELT + 0.72, 0.016)]
Y_S0, Y_S1 = -2.300, 2.470              # the first and the last section of the side
Y_W, Y_C = -1.150, -1.010               # the last section of the front wing, the first of the cabin
Y_K0, Y_K1 = 0.725, 0.790               # the cabin's last section (behind its back wall), the bed's first
SECT = [(Y_S0, "wing"), (-2.00, "wing"), (AXF, "wing"), (-1.40, "wing"), (Y_W, "wing"), (Y_C, "cab"), (-0.60, "cab"), (0.00, "cab"), (0.45, "cab"),
        (Y_K0, "cab"), (Y_K1, "bed"), (1.00, "bed"), (AXR, "bed"), (2.00, "bed"), (Y_S1, "bed")]
uS0, uS1, uW, uC = uy(Y_S0), uy(Y_S1), uy(Y_W), uy(Y_C)
side = sk.Side(G, [(0.0, NOSE), (UN, NOSE)] + [(uy(y), section(y, k)) for y, k in SECT] + [(U - UT, TAIL), (U, TAIL)],
               kinks={3: [(0.0, 0.0), (UN, 0.0), (uS0, 0.3), (uC, 0.8), (uS1, 0.8), (U - UT, 0.0), (U, 0.0)],
                      5: [(0.0, 0.0), (UN, 0.0), (uS0, 0.6), (uy(AXF), 1.0), (uS1, 1.0), (U - UT, 0.3), (U, 0.3)],
                      6: [(0.0, 0.0), (uW, 0.0), (uC, 1.0), (U, 1.0)]})

# ------------------------------------------------------------------ the canopy: the windscreen, a roof highest over the
# seats, the cab's upright back wall (its foot below the bed's rail)
Y_WALL0, Y_WALL1 = 0.640, 0.715         # the back wall's upper corner; where its line passes z 1.20
Z_RIB = 0.007                   # the roof's pressed ribs stand this high (their tops are the highest point)
ZP = sk.profile([(-1.830, 0.500), (-0.493, 1.763), (0.100, Z_ROOF - Z_RIB), (Y_WALL0, 1.758), (Y_WALL1, 1.193), (0.800, 0.553)], [0.30, 4.0, 0.045, 0.0])
CROWN = 0.035


def t_can(x, y):
    k = (abs(x) / 0.80) ** 2
    wf = 1.0 - smooth01((y + 0.55) / 0.45)          # the windscreen: swept back toward the pillars
    return ZP(y - 0.075 * k * wf) - CROWN * x * x


# ------------------------------------------------------------------ the shell
UR_GATE = 0.740                 # where the tailgate's sides come over the tail's edge (from the centre line)
Y_GAP = 0.742                   # the gap between cab and bed
W_GAP = 0.016
WALL_YS = (0.598, 0.612, 0.624, 0.634, 0.641, 0.647)       # the roof's rounded hind edge wants stations (and mesh lines) of its own
SETBACK = Pchip([0.0, UN, uS0, uy(AXF), uy(-1.10), uy(-0.80), uy(-0.30), uy(0.45), uy(0.66), uy(0.76), uS1, U - UT, U],
                [0.034, 0.034, 0.034, 0.034, 0.030, 0.034, 0.045, 0.045, 0.032, 0.022, 0.022, 0.020, 0.020])
ZROWS = [0.44, 0.49, 0.54, 0.60, 0.66, 0.74, 0.80, 0.86, 0.94, 1.00, 1.14, 1.19, 1.29, 1.35, 1.41, 1.47, 1.53, 1.59, 1.65, 1.71]
AT = (UN, U - UT, uW, uy(0.5 * (Y_W + Y_C)), uC) + tuple(uy(y) for y in WALL_YS) + (uy(0.675), uy(Y_K1))
sh = sk.Shell(side, t_low, t_can, sk.stations(G, 0.075, 0.030, at=AT), SETBACK, k=3, cuts=[(U - UR_GATE, 0.008), (uy(Y_GAP), W_GAP)], zrows=ZROWS,
              top_w=0.95, crease_x=(X_HUMP, ()))
Y_COWL, Y_FOOT = sh.feet[0], sh.feet[1]         # the windscreen's foot and the back wall's, on the centre line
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


def pane(y0, y1, lo, m, r=0.03, step=0.04):
    """A side window: from 'lo' over the belt to 'm' under the roof rail / pillar edge."""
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
    """The doors' upper edge: under the belt, and under the wing's edge where the bonnet's corner comes down to it."""
    return min(Z_BELT - 0.012, zt(y) - 0.016)


def y_wall(x, z):
    """y of the cab's back wall at height z (at |x|)."""
    lo, hi = 0.560, 0.790
    for _ in range(44):
        mid = 0.5 * (lo + hi)
        if t_can(x, mid) > z:
            lo = mid
        else:
            hi = mid
    return 0.5 * (lo + hi)


def WALL(pts):
    """An outline drawn on the back wall as (x, z) -> the top patch's (x, y)."""
    return [(float(p[0]), y_wall(abs(float(p[0])), float(p[1]))) for p in pts]


for y in lin(-2.5, 2.5, 26):
    print("LINE y %6.2f  edge z %.3f  half width at .90 %.3f  lower edge %.3f" % (y, zt(y), side.P(uy(y), 0.90).x, ZB(y)))
print("NOSE top z %.3f  TAIL top z %.3f  cowl y %.3f  wall foot y %.3f  UN %.3f UT %.3f U %.3f" % (sh.z_top(0.0), sh.z_top(U), Y_COWL, Y_FOOT, UN, UT, U))
print("EDGE nose  " + "  ".join("%.2f:%.3f" % (u, sh.z_top(u)) for u in lin(0.0, 1.4, 15)))
print("EDGE tail  " + "  ".join("%.2f:%.3f" % (a, sh.z_top(U - a)) for a in lin(0.0, 1.3, 14)))
print("EDGE wall  " + "  ".join("%.3f:%.3f" % (y, zt(y)) for y in lin(0.56, 0.80, 13)))

Y_FD, Y_BP, Y_AP = -1.060, 0.000, 0.520         # the door's front edge, the pillar between door and access panel, the panel's hind edge
Y_GA = scan(lambda y: zt(y) - 0.050 - Z_BELT - 0.022 > 0.050, -1.10, 0.0)      # where the door's glass starts under the screen pillar
Y_MIR = Y_GA + 0.020                                                            # the door mirror stands at the glass's front corner
print("WINDOWS door glass from y %.3f; roof edge z %.3f at the pillar" % (Y_GA, zt(Y_BP)))
GU0, GU1 = 0.425, 0.480                         # the grille's half width at its lower and at its upper edge
GRILLE = sk.round_poly([(-0.30, 0.815), (GU0, 0.815), (GU1, 1.015), (-0.30, 1.015)], 0.020, 3)

# ------------------------------------------------------------------ head lamps (carheadlamps.py): upright units from beside
# the grille round the corners, in a bright housing. In each: a big squared reflector for the dipped beam, a round one
# for the main beam, the parking lamp as a bar under them, the turn lamp upright round the corner.
LU0, LU1, LZ0, LZ1 = 0.532, 0.992, 0.828, 1.038
HL = hl.Unit(side, sk.rrect(LU0, LZ0, LU1, LZ1, 0.018), depth=lambda u, z: lerp(0.072, 0.036, smooth01((u - 0.80) / 0.19)), gap=0.009,
             wall="LampSilver", name=NAME)
HL.reflector(0.630, 0.950, w=0.150, h=0.136, depth=0.050)
HL.reflector(0.775, 0.958, w=0.100, depth=0.040)
HL.guide([(LU0 + 0.026, LZ0 + 0.026), (0.840, LZ0 + 0.026)], width=0.020)
HL.pad(sk.rrect(0.866, LZ0 + 0.016, LU1 - 0.016, LZ1 - 0.016, 0.012), depth=0.018, crown=0.003)


# ------------------------------------------------------------------ tail lamps (cartaillamps.py): one tall unit on each
# corner, outboard of the tailgate's shut line, wrapping round into the bed's side. A red light guide rings the stop
# field at the top; under it the amber turn lamp, then the white reverse lamp.
TA0, TA1, TZ0, TZ1 = 0.772, 0.998, 0.858, 1.202                 # the opening (distance from the tail's centre line, z)
TL = tl.Unit(side, tr(TA0, TZ0, TA1, TZ1, 0.014), depth=lambda u, z: lerp(0.044, 0.034, smooth01((U - u - 0.82) / 0.12)), name=NAME)
TL.ring(tr(0.788, 1.086, 0.982, 1.186, 0.010), width=0.010)
TL.block(tr(0.804, 1.102, 0.966, 1.170, 0.005))
TL.block(tr(0.788, 0.978, 0.982, 1.070, 0.006), mat="LensAmber", tag="TurnRear")
TL.block(tr(0.788, 0.874, 0.982, 0.962, 0.006), mat="LensWhite", tag="Reverse")
TAIL_UNITS = [TL]

def side_regions(left):
    R, L = [], []
    us, zf = sh.us, side.zf
    # ---- creases: low on the doors and on the bed either side of its wheel, the shoulder, the belt along the cab
    L.append(Line([(u, zf[3](u)) for u in us if uy(-1.00) <= u <= uy(0.86)], sharp=True, step=0.3))
    L.append(Line([(u, zf[3](u)) for u in us if uy(1.96) <= u <= uy(2.40)], sharp=True, step=0.3))
    L.append(Line([(u, zf[5](u)) for u in us if uS0 <= u <= uy(2.40) and sh.z_top(u) > zf[5](u) + 0.03], sharp=True, step=0.3))
    L.append(Line([(u, zf[6](u)) for u in us if uC <= u <= uy(0.66) and sh.z_top(u) > zf[6](u) + 0.03], sharp=True, step=0.3))
    # ---- the black valance under the front bumper
    R.append(Region([(-0.2, 0.30), (uy(AXF - ARX - 0.04), 0.30), (uy(AXF - ARX - 0.04), 0.525), (-0.2, 0.525)], level=None, mat="Trim", step=0.2,
                    name="valance"))
    # ---- wheel openings: the wings drawn out round them, the edge turned in
    for uc in (uAF, uAR):
        R.append(Region(arch(uc, 0.085), inner=arch(uc, 0.034), level=0.014, mat="CarPaint", ramp_mat="CarPaint", sharp=(False, False), step=0.2,
                        name="flare"))
        R.append(Region(arch(uc, 0.012), inner=arch(uc, 0.0), level=LIP, hole=True, step=0.2, name="arch"))
    R.append(Region(SV(sk.rrect(-1.150, 0.990, -1.090, 1.012, 0.005)), level=0.002, ramp=0.003, mat="LensAmber", ramp_mat="Trim", name="repeater"))
    # ---- nose: the grille in a bright frame; the head lamps' openings (carheadlamps) round the corners
    R.append(Region(sk.offset_poly(GRILLE, 0.028), level=0.004, ramp=0.004, mat="Chrome", ramp_mat="Chrome", name="frame"))
    R.append(Region(GRILLE, level=-0.030, ramp=0.010, mat="GrilleDark", ramp_mat="Trim", name="grille"))
    R += HL.regions()
    # ---- tail: the tailgate's pressed panel and its handle; tall lamps on the corners (brake, turn, reverse)
    R.append(Region(tr(-0.20, 0.865, 0.620, 1.075, 0.030), level=-0.008, ramp=0.016, sharp=(False, False), name="stamp"))
    R.append(Region(tr(-0.20, 1.125, 0.095, 1.180, 0.010), level=-0.014, ramp=0.006, mat="Trim", ramp_mat="Trim", name="handle"))
    R.append(Region(tr(-0.20, 1.138, 0.078, 1.168, 0.005), level=-0.006, ramp=0.004, mat="TrimGrey", ramp_mat="Trim", name="pull"))
    for un in TAIL_UNITS:
        R += un.regions()
    # ---- windows in rubber: the door's, the access panel's
    for nm, a, b in (("glass_a", Y_GA, Y_BP - 0.055), ("glass_b", Y_BP + 0.055, 0.455)):
        g = pane(a, b, 0.022, 0.050)
        R.append(Region(SV(sk.offset_poly(g, 0.018)), mat="Rubber", name=nm + "_seal"))
        R.append(Region(SV(g), level=-0.005, ramp=0.003, mat="Glass", ramp_mat="Rubber", name=nm))
    # ---- shut lines, over the rest: door and access panel (one opening: the panel is hinged at its hind edge), the pillar
    # between them, the filler flap (left), the gap between cab and bed, the tailgate (up over the tail's edge)
    GR, GL = [], []
    Z_SC = 0.475
    door = sk.round_poly([(Y_FD, belt_run(Y_FD)), (Y_FD, Z_SC), (Y_AP, Z_SC), (Y_AP, zt(Y_AP) - 0.034)], [0, 0.04, 0.04, 0], 3, closed=False)
    paths = [(SV(door), False), (SV([(Y_BP, Z_SC), (Y_BP, zt(Y_BP) - 0.034)]), False)]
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
    (a0, a1), _ = sh.cut_ends(0)
    um = 0.5 * (a0[0] + a1[0])
    rg, ln = sk.groove(sk.round_poly([(um, 0.5 * (a0[1] + a1[1])), (um, 0.800), (U + 0.2, 0.800)], [0, 0.03, 0], 3, closed=False), start=(a0, a1))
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


Y_HEAD = -0.645                 # the windscreen's upper edge on the centre line
GLASS_R = (1.335, 0.690, 1.655, 0.630)          # the rear window on the back wall: lower edge z, its half width, upper edge z, its half width
HOLE = sym([(p.x, p.y) for p in sk.round_poly([(0.0, Y_BED0), (X_BED, Y_BED0), (X_BED, Y_BED1), (0.0, Y_BED1)], [0, 0.035, 0.035, 0], 4, closed=False)])
BED_LIP = 0.030                 # how far the opening's edge is turned down
X_CAP = 0.832                   # the middle of the rail caps


def top_regions():
    R, L = [], []
    B, iA = sh.B, sh.us.index(sh.kinks[0])
    for c in sh.creases:
        L.append(Line(c, sharp=True, step=0.2))
    # ---- bonnet: its shut line, the flanks of its raised middle, the dark scuttle panel
    hood = [tuple(p) for p in sk.offset_line(B[:iA + 1], -0.035) if p[1] < sh.ycr(0, p[0]) - 0.13]
    k = len(hood)
    hood += [(x, sh.ycr(0, x) - 0.095) for x in np.linspace(hood[-1][0], 0.0, 8)]
    hood = sym([(p.x, p.y) for p in sk.round_poly(hood, [0.0] * k + [0.05] + [0.0] * 7, 4, closed=False)])
    rg, ln = sk.gap(hood, [hood])
    R += rg
    L += ln
    for x in X_HUMP:
        for s in (1, -1):
            L.append(Line([(s * x, y) for y in np.arange(YN + 0.12, sh.ycr(0, x) - 0.125, 0.07)], step=0.2))
    xc = B[iA][0] - 0.06
    R.append(Region(sym([(x, sh.ycr(0, x) - 0.080) for x in np.linspace(0, xc, 8)] + [(x, sh.ycr(0, x) - 0.008) for x in np.linspace(xc, 0, 8)]),
                    level=-0.003, ramp=0.003, mat="Trim", ramp_mat="Trim", name="scuttle"))
    # ---- the windscreen in rubber
    g = screen(lambda x: sh.ycr(0, x) + 0.030, lambda x: Y_HEAD + 0.075 * (x / 0.8) ** 2, lambda y: sh.xB(y) - 0.045)
    R.append(Region(sk.offset_poly(g, 0.016), mat="Rubber", name="glass_front_seal"))
    R.append(Region(g, level=-0.004, ramp=0.003, mat="Glass", ramp_mat="Rubber", name="glass_front"))
    # ---- roof: three pressed ribs
    for x in (0.0, 0.32):
        R.append(Region(sk.rrect(x - 0.060, -0.36, x + 0.060, 0.50, 0.04), level=Z_RIB, ramp=0.018, sharp=(False, False), name="rib"))
    # ---- the back wall: mesh lines round the roof's hind edge; the rear window, drawn in the wall's own height
    for yv in WALL_YS:
        L.append(Line([(x, yv) for x in np.linspace(0.0, sh.xB(yv) - 0.012, 10)], step=0.2))
    z0, x0, z1, x1 = GLASS_R
    g = sym([(p.x, p.y) for p in sk.round_poly([(0.0, z1), (x1, z1), (x0, z0), (0.0, z0)], [0, 0.045, 0.045, 0], 4, closed=False)])
    R.append(Region(WALL(sk.offset_poly(g, 0.016)), mat="Rubber", name="glass_rear_seal"))
    R.append(Region(WALL(g), inner=WALL(sk.offset_poly(g, -0.003)), level=-0.004, mat="Glass", ramp_mat="Rubber", name="glass_rear"))
    # ---- the bed: the opening with its edge turned down, black caps along the rails
    R.append(Region(sk.offset_poly(HOLE, 0.012), inner=HOLE, level=-BED_LIP, hole=True, step=0.15, name="bed"))
    R.append(Region(sk.strip([(X_CAP, y) for y in np.linspace(Y_BED0 + 0.010, Y_BED1 - 0.010, 12)], 0.054), level=0.006, ramp=0.005, mat="Trim",
                    ramp_mat="Trim", name="cap"))
    # ---- the gap between cab and bed, across the rail; the tailgate's shut lines, over its upper edge into the bed
    _, (b0, b1) = sh.cut_ends(1)
    bm_ = (0.5 * (b0[0] + b1[0]), 0.5 * (b0[1] + b1[1]))
    rg1, ln1 = sk.groove([bm_, (-0.3, bm_[1])], width=W_GAP, depth=0.014, start=(b0, b1))
    _, (b0, b1) = sh.cut_ends(0)
    bm_ = (0.5 * (b0[0] + b1[0]), 0.5 * (b0[1] + b1[1]))
    rg2, ln2 = sk.groove([bm_, (bm_[0], Y_BED1 - 0.030)], start=(b0, b1))
    bnd = sk.as_poly(sh.bnd_top)
    for r in R + rg1 + rg2:         # nothing may leave the top patch (its border is shared with the rounded edge)
        P = np.array([p for p in r.out if p[0] > 1e-4])
        if len(P) and not sk.pip(P, bnd).all() and r.level is not None:
            bad = P[~sk.pip(P, bnd)][0]
            print("WARN top region %s leaves the patch at x %.3f y %.3f" % (r.name, bad[0], bad[1]))
    return R + rg1 + rg2, L + ln1 + ln2


root = cp.empty(NAME)
skin, T = sh.build(side_regions, top_regions)
rig = cp.lamp_rig(root, {})
HL.build(rig)                           # the head lamp units and their LampRig shells (Headlight, TurnFront)
TL_OBJS = tl.build(TAIL_UNITS, rig)     # ... the tail lamps' (Brake, TurnRear, Reverse)
it = Geo()
sh.lining(it, lambda y: Z_BELT if y > -0.90 else 1.10, Y_COWL - 0.1, Y_FOOT + 0.03)     # down to the scuttle at the screen's foot
body, panes = sh.finish(root, [("glass_front", "LR", "body_glass_front"), ("glass_rear", "LR", "body_glass_rear"), ("glass_a", "L", "body_glass_L1"),
                               ("glass_b", "L", "body_glass_L2"), ("glass_a", "R", "body_glass_R1"), ("glass_b", "R", "body_glass_R2")])
HL.attach(body)
tl.attach(TL_OBJS, body)
SG = cp.Surf(body, *panes)


def across(pts):
    """A path across the car from its mirror image to itself (pts: the left half, from the centre line outward)."""
    return [Vector((-p.x, p.y, p.z)) for p in reversed(pts[1:])] + list(pts)


def rim_path(us, off, z):
    """Points 'off' outside the body's outline (off: a number, or a function of how far the outline runs across the
    car there, 1 on the nose and the tail, 0 along the sides) at the stations us, at height z."""
    out = []
    for u in us:
        x, y, tx, ty = G.at(float(u))
        o = off(abs(tx)) if callable(off) else off
        out.append(Vector((x + ty * o, y - tx * o, z)))
    return out


def section_of(pts, r):
    return [(p.x, p.y) for p in cp.fillet(pts, r, 2, closed=True)]


# ------------------------------------------------------------------ details
d = Geo()
# ---- the front bumper: a steel bar round the corners, a black strip let into its face, a driving lamp at each end
usf = np.linspace(0.0, uy(-2.315), 21)
off_f = lambda t: -0.0165 + 0.027 * t
ZBF = 0.640
d.sweep(across(rim_path(usf, off_f, ZBF)),
        section_of([(-0.055, -0.140), (0.030, -0.140), (0.055, -0.105), (0.055, 0.100), (0.036, 0.140), (-0.055, 0.140)], 0.014), "BumperSteel", up=(0, 0, 1))
d.sweep(across(rim_path(np.linspace(0.0, 0.46, 9), lambda t: off_f(t) + 0.0545, ZBF - 0.035)), cp.rounded_rect(0.008, 0.090, 0.002, 1), "Trim", up=(0, 0, 1))
for sx in (1, -1):
    p = rim_path([0.640], lambda t: off_f(t) + 0.055, ZBF - 0.035)[0]
    d.rbox((sx * p.x - 0.070, p.y - 0.003, p.z - 0.040), (sx * p.x + 0.070, p.y + 0.020, p.z + 0.040), "Trim", 0.006, 1)
    d.rbox((sx * p.x - 0.056, p.y - 0.0068, p.z - 0.028), (sx * p.x + 0.056, p.y + 0.010, p.z + 0.028), "LensWhite", 0.004, 1)
# ---- the rear bumper: a step bumper under the tailgate, a ribbed black tread on it
usr = np.linspace(U, uy(2.335), 19)
off_r = lambda t: -0.055 + 0.055 * t
ZBR = 0.655
d.sweep(across(rim_path(usr, off_r, ZBR))[::-1],
        section_of([(-0.035, -0.110), (0.062, -0.110), (0.085, -0.078), (0.085, 0.088), (0.074, 0.110), (-0.035, 0.110)], 0.012), "BumperSteel", up=(0, 0, 1))
d.sweep(across(rim_path(np.linspace(U, U - 0.56, 9), lambda t: off_r(t) + 0.040, ZBR + 0.112))[::-1], cp.rounded_rect(0.066, 0.008, 0.002, 1), "Rubber",
        up=(0, 0, 1))
for x in lin(-0.50, 0.50, 11):
    d.rbox((x - 0.012, YT + 0.012, ZBR + 0.114), (x + 0.012, YT + 0.070, ZBR + 0.120), "Rubber", 0.002, 1)
d.rbox((-0.045, 2.500, 0.455), (0.045, YR - 0.010, 0.535), "Chassis", 0.008, 1)                 # the tow bar's socket
d.rbox((-0.030, YR - 0.011, 0.470), (0.030, YR - 0.0062, 0.520), "GrilleDark", 0.002, 1)
# ---- slats in the grille, an upright in its middle
BAR = [(-0.006, -0.007), (0.007, -0.007), (0.007, 0.007), (-0.006, 0.007)]
for z in lin(0.855, 0.975, 4):
    u1 = lerp(GU0, GU1, (z - 0.815) / 0.200) - 0.014
    d.sweep(across([side.P(u, z, -0.016) for u in (0.0, 0.5 * u1, u1)]), BAR, "TrimGrey", up=(0, 0, 1))
p0, p1 = side.P(0.0, 0.826, -0.014), side.P(0.0, 1.004, -0.014)
d.bar(p0, p1, 0.030, 0.012, "TrimGrey", (0, -1, 0), 0.003)
# ---- the load bed: walls down from the opening's lip, the ribbed floor, the wheel houses
ring = [(float(p[0]), float(p[1])) for p in sk.offset_poly(sk.as_poly(sk.dense(sk.as_poly(HOLE), 0.12)), 0.0015)]
YC_BED = 0.5 * (Y_BED0 + Y_BED1)
zw = [Z_RAIL - BED_LIP + 0.0025, 1.120, 0.960, Z_BED - 0.004]
d.grid([[(x, y, z) for x, y in ring] for z in zw], "CarPaint", lambda c: Vector((-c.x, YC_BED - c.y, 0.0)), closed=True)
prof = [(-X_BED - 0.006, 0.0)]
for c in lin(-0.660, 0.660, 12):
    prof += [(c - 0.036, 0.0), (c - 0.024, 0.012), (c + 0.024, 0.012), (c + 0.036, 0.0)]
prof.append((X_BED + 0.006, 0.0))
ysb = lin(Y_BED0 - 0.006, Y_BED1 + 0.006, 9)
d.grid([[(x, y, Z_BED + dz) for y in ysb] for x, dz in prof], "BedMat", (0, 0, 1), smooth=False)
for m in (False, True):
    d.rbox((0.490, AXR - 0.535, Z_BED - 0.020), (X_BED + 0.014, AXR + 0.535, 0.915), "CarPaint", 0.035, 2, mirror=m)
print("BED inside %.3f long, %.3f wide, %.3f deep; between the wheel houses %.3f" % (Y_BED1 - Y_BED0, 2 * X_BED, Z_RAIL - Z_BED, 2 * 0.490))
# ---- the cab protection bar on the bed's front corners, braced back to the tie-down rails along the bed's sides
Y_BAR, ZR0, ZR1 = 0.845, Z_RAIL + 0.004, Z_RAIL + 0.095
Z_HOOP, X_HOOP = 1.705, 0.745
xu = lambda z: lerp(X_CAP, X_HOOP, (z - ZR0) / (Z_HOOP - ZR0))         # the uprights lean in with the cab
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
    Lg.rbox((X_CAP - 0.024, y - 0.030, ZR0 + 0.001), (X_CAP + 0.024, y + 0.030, ZR0 + 0.009), "SteelBlack", 0.003, 1)   # the feet
# ---- flanks (built for the car's left, mirrored): door handle, mirror, step, mud flap
cp.door_handle(Lg, SG, -0.140, 1.150, 1, 0.170, "grip", mat_name="Trim")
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
Lg.stamp(mg)
mg.bm.free()
Lg.poly([(x0 + dx + 0.024, y1 + 0.0032, z0 + 0.024), (x1 - 0.024, y1 + 0.0032, z0 + 0.024), (x1 - 0.024, y1 + 0.0032, z1 - 0.024), (x0 + dx + 0.024, y1 + 0.0032, z1 - 0.024)],
        "Mirror", (0, 1, 0))
xs_ = side.P(uy(Y_MIR), Z_BELT - 0.020).x - 0.008
Lg.rbox((xs_, Y_MIR - 0.045, Z_BELT - 0.045), (x0 + dx + 0.050, Y_MIR + 0.020, Z_BELT + 0.060), "Trim", 0.014, 2)
print("MIRROR y %.3f, body x %.3f under the belt, head x %.3f..%.3f z %.3f..%.3f" % (Y_MIR, xs_ + 0.008, x0 + dx, x1, z0, z1))
Lg.rbox((0.800, -1.020, 0.335), (0.985, 0.600, 0.372), "SteelBlack", 0.014, 2)                  # the step under the doors
Lg.rbox((0.840, -0.980, 0.3725), (0.972, 0.560, 0.378), "Rubber", 0.002, 1)
for y in (-0.80, 0.38):
    Lg.rbox((0.440, y - 0.020, 0.335), (0.810, y + 0.020, 0.362), "Chassis", 0.006, 1)
Lg.rbox((0.600, AXR + ARX + 0.014, 0.200), (0.905, AXR + ARX + 0.036, 0.500), "Rubber", 0.006, 1)   # mud flap
d.both(Lg)
Lg.bm.free()
# ---- wipers, aerial, tailpipe
cp.wiper(d, SG, (0.52, sh.ycr(0, 0.52) + 0.020), (0.17, sh.ycr(0, 0.17) + 0.085), blade=0.50)
cp.wiper(d, SG, (-0.14, sh.ycr(0, 0.14) + 0.020), (-0.49, sh.ycr(0, 0.49) + 0.085), blade=0.46)
cp.antenna(d, (0.790, -1.320, SG.z(0.790, -1.320)), h=0.55, lean=(0.0, 0.30))
cp.exhaust_tip(d, (X_PIPE, Y_PIPE, Z_PIPE), r=0.036, length=0.26)
d.to_object("body_details", body)

# ------------------------------------------------------------------ cabin: two seats, a jump bench behind them
ys = [-1.040, -0.960, -0.880] + list(np.arange(-0.80, 0.68, 0.2)) + [0.698]
wall = [(side.P(uy(y), Z_BELT).x - 0.035, y, min(Z_BELT + 0.004, zt(y) - 0.045)) for y in ys]      # under the wing's edge before the screen pillar
ZFL = 0.50
for sx in (1, -1):
    it.grid([[(sx * w[0], w[1], ZFL) for w in wall], [(sx * w[0], w[1], w[2]) for w in wall]], "Interior", (-sx, 0, 0))
    it.grid([[(sx * w[0], w[1], w[2]) for w in wall], [(sx * (w[0] + 0.0325), w[1], w[2]) for w in wall]], "Interior", (0, 0, 1))   # the sills under the glass
it.grid([[(-w[0], w[1], ZFL) for w in wall], [(w[0], w[1], ZFL) for w in wall]], "Interior", (0, 0, 1))
w0, w1 = wall[0], wall[-1]
it.poly([(-w1[0], w1[1], ZFL), (w1[0], w1[1], ZFL), (w1[0], w1[1], Z_RAIL + 0.014), (-w1[0], w1[1], Z_RAIL + 0.014)], "Interior", (0, -1, 0))
# the bulkhead up to the screen's foot (just under the scuttle), a shelf from there back to the dashboard
Y_DASH = Y_COWL + 0.13
xs_b = lin(-w0[0], w0[0], 33)           # close enough to follow the bonnet's raised middle
bx_ = sh.creases[0][0][0]
def foot(x):
    yc = sh.ycr(0, min(abs(x), bx_))
    return (x, yc - 0.012, t_low(x, yc) - 0.008)
it.grid([[(x, w0[1], ZFL) for x in xs_b], [(x, w0[1], w0[2] - 0.02) for x in xs_b], [foot(x) for x in xs_b]], "Interior", (0, 1, 0))
it.grid([[foot(x) for x in xs_b], [(x, Y_DASH + 0.05, 1.160) for x in xs_b]], "Dash", (0, 0, 1))
xs_c = lin(-0.840, 0.840, 33)           # a second baffle under the bonnet: nothing of the engine bay shows past the first
it.grid([[(x, foot(x)[1] - 0.25, 0.950) for x in xs_c], [(x, foot(x)[1] - 0.25, t_low(x, foot(x)[1] - 0.25) - 0.010) for x in xs_c]], "Interior", (0, 1, 0))
cp.dashboard(it, Y_DASH, Y_DASH + 0.31, 1.165, 0.72, 0.82, cluster_x=0.40)
cp.steering_wheel(it, (0.40, Y_COWL + 0.64, 1.150), tilt=24.0, r=0.190, spokes=3, column=0.24)
for sx in (1, -1):
    cp.seat(it, sx * 0.40, -0.52, 0.860, w=0.52, cushion=0.48, back_h=0.62, recline=12.0, bolster=0.04)
    it.rbox((sx * 0.40 - 0.21, -0.46, ZFL), (sx * 0.40 + 0.21, -0.08, 0.760), "Interior", 0.03)
cp.seat(it, 0.0, 0.250, 0.800, w=1.24, cushion=0.30, back_h=0.46, recline=5.0, bench=True)
it.rbox((-0.62, 0.270, ZFL), (0.62, 0.560, 0.700), "Interior", 0.03)
it.rbox((-0.10, Y_COWL + 0.40, ZFL), (0.10, 0.02, 0.740), "Dash", 0.03)                        # the tunnel's console
cp.gear_lever(it, 0.0, -0.560, 0.740, h=0.20)
cp.rearview_mirror(it, (0.0, Y_HEAD + 0.030, t_can(0.0, Y_HEAD) - 0.130))
it.to_object("body_interior", body)

# ------------------------------------------------------------------ underside: a ladder frame, the engine lengthwise,
# a live axle on leaf springs, the spare wheel under the bed's tail, the pipe out under the bumper on the left
ul = Geo()
wells = []
for uc, yc, a0, a1 in ((uAF, AXF, -0.5, 179.5), (uAR, AXR, 4.5, 180.5)):
    rim = [side.P(u, z, LIP) for u, z in arch(uc, 0.0, 40, a0, a1)]
    wells.append((rim, (yc, WR)))
sh.underside(ul, wells, 0.50, 0.41)
for ye, s_ in ((AXF - ARX, -1), (AXF + ARX, 1), (AXR - ARX, -1), (AXR + ARX, 1)):      # the floor up to the wells' ends
    z = ZB(ye) + 0.004
    ul.poly([(0.490, ye, z), (0.862, ye, z), (0.862, ye + s_ * 0.090, z), (0.490, ye + s_ * 0.090, z)], "Underbody", (0, 0, -1))
u_ = Geo()
u_.both(ul)
ul.bm.free()
for sx in (1, -1):
    u_.rbox((sx * 0.400, -2.430, 0.330), (sx * 0.470, 2.520, 0.420), "Chassis", 0.012)                 # frame rail
    u_.rbox((sx * 0.520, AXR - 0.640, 0.318), (sx * 0.585, AXR + 0.640, 0.340), "Chassis", 0.008)      # leaf spring
    u_.cyl((sx * 0.552, AXR + 0.090, 0.340), (sx * 0.470, AXR + 0.200, 0.700), 0.022, "Chassis", 8)    # damper
    u_.cyl((sx * 0.300, AXF - 0.020, 0.300), (sx * 0.690, AXF, WR - 0.130), 0.024, "Chassis", 8)       # lower arms
    u_.cyl((sx * 0.300, AXF + 0.240, 0.300), (sx * 0.690, AXF + 0.020, WR - 0.130), 0.024, "Chassis", 8)
    u_.cyl((sx * 0.410, AXF, 0.420), (sx * 0.690, AXF, WR), 0.018, "Chassis", 8)                       # track rods
for y in (-2.380, -1.050, -0.100, 0.780, 2.460):
    u_.rbox((-0.400, y - 0.035, 0.345), (0.400, y + 0.035, 0.405), "Chassis", 0.010)                   # cross members
u_.rbox((-0.420, -2.480, 0.292), (0.420, -1.980, 0.312), "Chassis", 0.008)                             # skid plate
u_.rbox((-0.230, AXF - 0.300, 0.265), (0.230, AXF + 0.380, 0.385), "Chassis", 0.040)                   # sump
u_.rbox((-0.150, AXF + 0.380, 0.285), (0.150, -0.550, 0.400), "Chassis", 0.040)                        # gearbox
u_.cyl((0.0, -0.550, 0.365), (0.0, AXR - 0.150, WR), 0.034, "Chassis", 10)                             # prop shaft
u_.ball((0.0, AXR, WR), 0.118, "Chassis", 12, 6)                                                       # differential
u_.cyl((-0.670, AXR, WR), (0.670, AXR, WR), 0.046, "Chassis", 10)                                      # axle tube
u_.rbox((-0.380, -0.300, 0.290), (-0.060, 0.620, 0.400), "Chassis", 0.040)                             # tank (right)
u_.tube([(0.170, AXF + 0.380, 0.330), (0.270, -0.900, 0.325), (0.270, -0.350, 0.325)], 0.030, "Exhaust", 8)
u_.rbox((0.170, -0.350, 0.262), (0.370, 0.420, 0.372), "Exhaust", 0.040)                               # the silencer
u_.tube([(0.270, 0.420, 0.325), (0.280, 0.900, 0.400), (0.290, AXR - 0.150, 0.500), (0.290, AXR + 0.200, 0.500), (0.400, AXR + 0.520, 0.360),
         (X_PIPE, AXR + 0.760, Z_PIPE), (X_PIPE, Y_PIPE - 0.150, Z_PIPE)], 0.030, "Exhaust", 8)        # over the axle, out under the rail
u_.rbox((X_PIPE - 0.006, 2.300, Z_PIPE), (X_PIPE + 0.006, 2.330, 0.345), "Chassis", 0.003, 1)          # its hanger
u_.lathe([(0.0, 0.0), (0.0, 0.215), (0.030, 0.345), (0.110, 0.365), (0.190, 0.345), (0.215, 0.215), (0.215, 0.0)], "Tire", (0.0, 2.080, 0.300), (0, 0, 1), 28)
u_.lathe([(-0.004, 0.0), (-0.004, 0.213), (0.040, 0.200), (0.040, 0.0)], "RimShade", (0.0, 2.080, 0.300), (0, 0, 1), 20)    # the spare, face down
u_.to_object("body_under", body)

# ------------------------------------------------------------------ wheels: silver steel wheels with six slots, a cap
# over the hub, all-terrain tyres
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

# ------------------------------------------------------------------ z-fighting, checks, report, save
cp.finish(root, rig, NAME, OUT)
