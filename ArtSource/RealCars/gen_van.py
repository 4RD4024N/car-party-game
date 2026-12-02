"""
The panel van ("Van"): an original medium-wheelbase, medium-roof delivery van of today with a diesel on the rear
wheels - a short sloping bonnet, a steep one-piece windscreen running up into a painted brow, a tall slab-sided box
with a waist crease and pressed panels where the windows of a bus would be, a sliding door on the right (shut line,
rail along the rear quarter, grip), twin barn doors with a window each, tall lamps on the rear corners, a black
bumper each end, rubbing strips along the flanks, sixteen-inch steel wheels with plain centre covers. Not a copy of
any real van; no lettering, no emblems, no plates. Built for Unity (ARABA_MODELI_TEKNIK.md) from designed surfaces
(carskin.py), with the details and wheels of carparts.py / carwheels.py. It takes the Kenney model's slot (same
name), so the game drives it with that car's tuning.

  blender -b --python gen_van.py -- <out .blend>

Blender: Z up, front -Y, car's left +X, metres, ground Z=0.

How this body is drawn: the outline in the top view (the Guide) is the BASE body - the grille's face, the flanks,
the rear doors. Both bumpers are rows of the section with an offset OUTWARD (negative) that fades out inside the
wheel openings. The roof's edge is rounded by the section itself (flanks and tail lean in, row for row, before they
meet the roof), so it runs round the rear corners as one edge.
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

NAME = "van"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None

cp.reset()
cp.materials(CarPaint=((0.80, 0.81, 0.80), 0.30, 0.34),
             Bumper=((0.034, 0.036, 0.040), 0.0, 0.75),             # grained black plastic: bumpers, strips, mirrors
             TrimGrey=((0.060, 0.062, 0.066), 0.0, 0.65),
             Seat=((0.110, 0.115, 0.125), 0.0, 0.80),               # grey cloth
             Steel=((0.40, 0.42, 0.44), 0.6, 0.45),                 # the wheels
             Cover=((0.56, 0.58, 0.60), 0.5, 0.40))                 # ... and their centre covers

# ------------------------------------------------------------------ the measures the game takes
AXF, AXR = -1.570, 1.630        # axles (wheelbase 3.20): 0.93 of nose before the front one, 0.87 of tail behind the rear
TRACK = 0.820                   # half track
WR = 0.355                      # tyre radius (235/65 R16 C)
RA = 0.432                      # wheel opening radius
YF, YR = -2.500, 2.500          # the bumpers' faces (the bounding box's ends)
HW = 0.980                      # half width of the body
X_MIRROR = 1.100                # the mirror tips (the bounding box's width)
Z_ROOF = 2.262                  # the roof's highest point (its ribs stand 8 mm over it: the bounding box's top is 2.270)
X_PIPE, Z_PIPE = 0.484, 0.318   # the tailpipe, on the car's left under the bumper (CarFx.ExhaustLocations: .28 across the mirrors' width, .14 of 2.270 up)
Y_PIPE = 2.470                  # ... its mouth
RN, RT = 0.040, 0.060           # how far the bumpers stand out of the grille's face and of the rear doors
YN, YT = YF + RN, YR - RT       # the grille's face, the rear doors
RGN, RGT = 0.260, 0.200         # the base body's corner radii
BOW = 0.090                     # how far the nose's corners lie behind its middle
LIP = -0.014                    # the wheel openings' turned-in edge

# ------------------------------------------------------------------ top view: a box, the nose bowed and a little narrower
WG = Pchip([YN, -2.05, AXF, -1.00, 0.0, AXR, 2.15, YT], [0.950, 0.966, 0.977, HW, HW, HW, 0.977, 0.970])


def outline(x, y):
    k = x / HW
    y2 = y + BOW * k * k * smooth01((YN + 0.40 - y) / 0.40) - 0.020 * k * k * smooth01((y - YT + 0.25) / 0.25)
    return x * WG(clamp(y, YN, YT)) / HW, y2


G = sk.Guide([outline(p.x, p.y) for p in sk.arc_path([(0, YN), (HW, YN), (HW, YT), (0, YT)], [RGN, RGT], 0.004)])
G.T[0], G.T[-1] = (1.0, 0.0), (-1.0, 0.0)
assert np.all(np.diff(G.P[:, 1]) > -1e-9), "outline folds back"
U = G.U
uy = G.u_of_y
UN = G.u_front((HW - RGN) * WG(YN) / HW - 0.004)           # nose and tail keep their section this far from the centre line
UT = U - G.u_rear((HW - RGT) * WG(YT) / HW - 0.004)

# ------------------------------------------------------------------ the lines of the side view (functions of y)
ZB = Pchip([-2.55, -2.15, -1.95, -1.12, 1.18, 2.05, 2.25, 2.55], [0.250, 0.250, 0.275, 0.345, 0.345, 0.385, 0.400, 0.400])     # lower edge
ZS = Pchip([-2.55, -1.60, 1.60, 2.55], [0.660, 0.660, 0.600, 0.600])                                                           # the bumpers' upper edge
Z3 = Pchip([-2.55, -1.00, 1.20, 2.10, 2.55], [0.480, 0.480, 0.480, 0.530, 0.530])                                             # ... the middle of their face
ZE = Pchip([-2.60, YN, -2.25, -2.00, -1.75, -1.55, -1.35, -1.00, -0.50, 2.60],
           [1.030, 1.060, 1.118, 1.172, 1.222, 1.248, 1.255, 1.150, 0.800, 0.780])       # bonnet edge (under the cabin: out of the way)
CRN = Pchip([-2.60, YN, -2.20, -1.90, -1.60, 2.60], [0.020, 0.024, 0.034, 0.038, 0.036, 0.030])                                # the bonnet's crown
BELT = Pchip([-1.75, -1.40, -0.95, 2.60], [1.285, 1.295, 1.315, 1.315])                                                       # the foot of the glass
Z_WAIST = 1.150                 # the crease along the flanks
ZW1 = 1.925                     # the side windows' upper edge
X_HUMP = (0.400, 0.500)         # the bonnet's raised middle: flat to the first, down to the bonnet by the second


def t_low(x, y):
    ax = abs(x)
    hump = 0.010 * clamp((X_HUMP[1] - ax) / (X_HUMP[1] - X_HUMP[0]), 0.0, 1.0) * smooth01((y - YN - 0.10) / 0.25)
    return ZE(y) + max(0.0, CRN(y)) * (1.0 - min(ax / 0.80, 1.2) ** 2.2) + hump


def e_of(y):
    """How far the bumpers' ends stand out of the flank (they fade out inside the wheel openings)."""
    return RN * smooth01((AXF - 0.09 - y) / 0.36) + RT * smooth01((y - AXR - 0.03) / 0.36)


def section(y, cabin):
    """(z, inward offset) rows, bottom to top; negative offsets stand OUT of the base body. Rows 0-2 the lower body's
    roll, 3 the bumper's face, 4-5 its upper edge (a step only on the bumpers' ends), 6 the waist crease, then the wing
    on past the bonnet's edge, or the wall leaning in to the foot of the glass (7) and on, rounding over (10-13) into
    the roof."""
    zb, e, zs = ZB(y), e_of(y), ZS(y)
    rows = [(zb, 0.050 - e), (zb + 0.035, 0.022 - e), (zb + 0.080, 0.005 - e), (Z3(y), -e), (zs, -e), (zs + 0.014, 0.000)]
    if cabin:
        return rows + [(Z_WAIST, 0.000), (BELT(y), 0.008), (1.600, 0.034), (1.930, 0.062), (2.080, 0.082), (2.170, 0.110), (2.240, 0.165),
                       (2.320, 0.300)]
    ze = ZE(y)
    return rows + [(min(Z_WAIST, ze - 0.075), 0.004), (ze - 0.022, 0.026), (ze + 0.030, 0.056), (ze + 0.140, 0.160), (ze + 0.360, 0.420),
                   (ze + 0.600, 0.720), (ze + 0.800, 0.980), (ze + 1.000, 1.250)]


# nose and tail, row for row at the heights of the sides' rows. Nose: the bumper, the grille's face leaning back to
# the bonnet's leading edge. Tail: the bumper with its shelf, the doors all but upright, rounding over into the roof
# as the flanks do.
ZN = ZE(YN)
NOSE = [(0.250, 0.050 - RN), (0.285, 0.022 - RN), (0.330, 0.005 - RN), (0.480, -RN), (0.660, -RN), (0.674, 0.000), (0.900, 0.018),
        (ZN - 0.040, 0.036), (ZN + 0.010, 0.050), (ZN + 0.060, 0.085), (ZN + 0.150, 0.220), (ZN + 0.360, 0.620), (ZN + 0.600, 1.100), (ZN + 0.850, 1.600)]
TAIL = [(0.400, 0.050 - RT), (0.435, 0.022 - RT), (0.480, 0.005 - RT), (0.530, -RT), (0.600, -RT), (0.614, 0.000), (Z_WAIST, 0.000),
        (1.315, 0.005), (1.600, 0.016), (1.930, 0.030), (2.080, 0.042), (2.170, 0.064), (2.240, 0.112), (2.320, 0.240)]
Y_S0, Y_S1 = -2.150, 2.200              # the first and the last section of the side
Y_W, Y_C = -1.800, -1.660               # the last section of the front wing, the first of the cabin (the screen's foot follows)
SECT = [(Y_S0, False), (-2.00, False), (Y_W, False), (Y_C, True), (-1.30, True), (-0.80, True), (0.00, True), (0.80, True), (AXR, True),
        (2.00, True), (Y_S1, True)]
uS0, uS1, uW, uC = uy(Y_S0), uy(Y_S1), uy(Y_W), uy(Y_C)
ENDS = [(0.0, 1.0), (uS0, 1.0), (uy(AXF), 0.0), (uy(AXR), 0.0), (uS1, 1.0), (U, 1.0)]
side = sk.Side(G, [(0.0, NOSE), (UN, NOSE)] + [(uy(y), section(y, c)) for y, c in SECT] + [(U - UT, TAIL), (U, TAIL)],
               kinks={4: ENDS, 5: ENDS,
                      6: [(0.0, 0.0), (uW, 0.0), (uC, 0.8), (uy(2.00), 0.8), (uS1, 0.3), (U - UT, 0.0), (U, 0.0)]})

# ------------------------------------------------------------------ the canopy: the steep screen, the brow over it, the
# long roof (it runs on past the tail: flanks and tail round over into it)
Y_FOOT = -1.800                 # the windscreen's foot on the centre line
TAN = 1.300                     # the windscreen's rake (rise over run)
Z_FOOT = t_low(0.0, Y_FOOT)
Z_BROW = 2.020                  # where the screen turns into the brow
Y_BROW = Y_FOOT + (Z_BROW - Z_FOOT) / TAN
ZP = sk.profile([(Y_FOOT - 0.65, Z_FOOT - 0.65 * TAN), (Y_BROW, Z_BROW), (-0.600, Z_ROOF), (2.900, Z_ROOF - 0.022)], [0.20, 0.45])
CROWN = 0.045
SWEEP = 0.140                   # how far the screen is swept back toward the pillars (at x 0.80)


def t_can(x, y):
    k = (abs(x) / 0.80) ** 2
    return ZP(y - SWEEP * k * (1.0 - smooth01((y + 1.10) / 0.70))) - CROWN * x * x


# ------------------------------------------------------------------ the shell
SETBACK = Pchip([0.0, UN, uS0, uy(-1.80), uy(-1.45), uy(-1.00), uy(-0.30), uy(1.90), U - UT, U],
                [0.026, 0.028, 0.030, 0.028, 0.026, 0.030, 0.050, 0.050, 0.045, 0.045])
ZROWS = [0.30, 0.36, 0.43, 0.50, 0.57, 0.64, 0.72, 0.80, 0.88, 0.97, 1.06, 1.23, 1.32, 1.41, 1.50, 1.59, 1.68, 1.77, 1.86, 1.95, 2.04, 2.12]
sh = sk.Shell(side, t_low, t_can, sk.stations(G, 0.075, 0.035, at=(UN, U - UT)), SETBACK, k=3, zrows=ZROWS, top_step=0.085, top_w=1.0, crease_x=(X_HUMP, ()))
Y_COWL = sh.feet[0]                     # the windscreen's foot on the centre line
uAF, uAR = uy(AXF), uy(AXR)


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


def pane(y0, y1, lo, m, zmax=ZW1, r=0.03, step=0.04):
    """A side window: from 'lo' over the belt to zmax, or to 'm' under the screen pillar's edge where that is lower."""
    ys = list(np.arange(y0, y1 - 1e-6, step)) + [y1]
    n = len(ys)
    pts = [(y, BELT(y) + lo) for y in ys] + [(y, min(zmax, zt(y) - m)) for y in reversed(ys)]
    rr = [0.0] * (2 * n)
    for k in (0, n - 1, n, 2 * n - 1):
        rr[k] = r
    return [(p.x, p.y) for p in sk.round_poly(pts, rr, 3)] if r > 0 else pts


def scan(f, a, b, step=0.004):
    y = a
    while y < b and not f(y):
        y += step
    return y


for y in lin(-2.1, 2.1, 22):
    print("LINE y %6.2f  edge z %.3f  half width at .90 %.3f at 1.60 %.3f  belt %.3f" % (y, zt(y), side.P(uy(y), 0.90).x, side.P(uy(y), 1.60).x, BELT(y)))
print("NOSE top z %.3f  TAIL top z %.3f  cowl y %.3f  UN %.3f UT %.3f U %.3f" % (sh.z_top(0.0), sh.z_top(U), Y_COWL, UN, UT, U))
print("EDGE nose  " + "  ".join("%.2f:%.3f" % (u, sh.z_top(u)) for u in lin(0.0, 1.4, 15)))
print("EDGE tail  " + "  ".join("%.2f:%.3f" % (a, sh.z_top(U - a)) for a in lin(0.0, 1.3, 14)))
for u in lin(0.5, 1.2, 8):
    n_ = side.nrm(u, 0.85)
    print("NOSE CORNER u %.2f  y %.3f x %.3f  facing %.0f deg off straight ahead" % (u, side.P(u, 0.85).y, side.P(u, 0.85).x, math.degrees(math.atan2(n_.x, -n_.y))))

Y_FD, Y_BP = -1.040, 0.030              # the cab door: its leading edge (behind the wheel opening), the pillar behind it
Y_SD0, Y_SD1 = 0.085, 1.100             # the sliding door (right)
Z_D0, Z_DT = 0.392, 1.985               # the side doors' lower and upper edges
A_DOOR = 0.765                          # the rear doors' hinge edges, from the centre line
Z_T0, Z_T1 = 0.655, 2.060               # ... their lower and upper edges
Z_RUB = 0.705                           # the rubbing strips
Y_DLO = scan(lambda y: zt(y) - 0.020 - BELT(y) > 0.012, Y_C, -0.8)                     # where the windows' band starts under the screen pillar
Y_GQ = scan(lambda y: zt(y) - 0.046 - BELT(y) - 0.022 > 0.050, Y_C, -0.8)              # ... and the quarter light's glass
Y_MIR = Y_FD + 0.075                                                                    # the door mirrors
print("WINDOWS band from y %.3f, quarter light from y %.3f; pillar edge at the door's front z %.3f" % (Y_DLO, Y_GQ, zt(Y_FD)))

# ------------------------------------------------------------------ head lamps (carheadlamps.py): tall units from beside
# the grille round the corners and on up the wings under the bonnet's edge, the lower edge sweeping up to meet it. In
# each: two round reflectors, a light guide along the whole lower edge, a bright bar under the upper one, the turn lamp
# high in the outer end.
HL_U0, HL_U1 = 0.500, 1.260


def hl_top(u):
    return sh.z_top(u) - 0.034


def hl_bot(u):
    return 0.742 + 0.060 * smooth01((u - 0.62) / 0.40) + 0.235 * smooth01((u - 0.90) / 0.40)


HL = hl.Unit(side, sk.round_poly(hl.band(HL_U0, HL_U1, hl_bot, hl_top, 30), [0.028] + [0.0] * 28 + [0.020, 0.020] + [0.0] * 28 + [0.028], 4),
             depth=lambda u, z: lerp(0.082, 0.030, smooth01((u - 0.85) / 0.35)), gap=0.008, name=NAME)
HL.reflector(0.612, 0.905, w=0.150, depth=0.052)
HL.reflector(0.782, 0.912, w=0.108, depth=0.042)
HL.guide([(u, hl_bot(u) + 0.026) for u in np.linspace(0.535, 1.185, 16)], width=0.022, taper=lambda t: lerp(1.0, 0.60, smooth01((t - 0.6) / 0.4)))
HL.guide([(u, hl_top(u) - 0.024) for u in np.linspace(0.535, 0.900, 7)], width=0.011, thick=0.006, mat="LampSilver", tag=None)
HL.pad(sk.round_poly(hl.band(0.930, 1.165, lambda u: hl_bot(u) + 0.064, lambda u: hl_top(u) - 0.026, 9),
                     [0.014] + [0.0] * 7 + [0.010, 0.010] + [0.0] * 7 + [0.014], 3), depth=0.018, crown=0.003)


# ------------------------------------------------------------------ tail lamps (cartaillamps.py): one tall unit on each
# rounded corner, outboard of the rear doors' hinges. A red light guide runs along its top and down its inner edge;
# beside it the red stop field and the amber turn lamp, under them the white reverse lamp across the whole width and
# a red reflector at the foot.
TA0, TA1, TZ0, TZ1 = 0.818, 0.990, 0.976, 1.534                 # the opening (distance from the tail's centre line, z)
TL = tl.Unit(side, tr(TA0, TZ0, TA1, TZ1, 0.018), depth=lambda u, z: lerp(0.046, 0.036, smooth01((U - u - 0.84) / 0.14)), name=NAME)
TL.bar(tp([(0.960, TZ1 - 0.016), (TA0 + 0.022, TZ1 - 0.016), (TA0 + 0.014, TZ1 - 0.024), (TA0 + 0.014, 1.172)]), width=0.010, step=0.025)
TL.block(tr(0.846, 1.318, 0.974, 1.502, 0.006))
TL.block(tr(0.846, 1.172, 0.974, 1.302, 0.006), mat="LensAmber", tag="TurnRear")
TL.block(tr(0.834, 1.066, 0.974, 1.156, 0.006), mat="LensWhite", tag="Reverse")
TL.block(tr(0.834, 0.992, 0.974, 1.050, 0.006), mat="LensRedDeep", tag=None, crown=0.001)
TAIL_UNITS = [TL]

def door_top(y):
    """The cab door's upper edge: under the roof's edge, and under the screen pillar's where that comes down."""
    return min(Z_DT, zt(y) - 0.024)


def side_regions(left):
    R, L = [], []
    us, zf = sh.us, side.zf
    # ---- creases: the bumpers' upper edges (round the corners, up to the wheel openings), the waist
    L.append(Line([(u, zf[4](u)) for u in us if u <= uy(AXF - 0.42)], sharp=True, step=0.3))
    L.append(Line([(u, zf[4](u)) for u in us if u >= uy(AXR + 0.42)], sharp=True, step=0.3))
    L.append(Line([(u, zf[6](u)) for u in us if uC <= u <= uS1], sharp=True, step=0.3))
    # ---- the bumpers: black from the lower edge to the top of their shelf, to the middle of the wheel openings
    top = [(u, zf[5](u)) for u in us if u <= uAF]
    R.append(Region([(-0.25, 0.05), (top[-1][0], 0.05)] + top[::-1] + [(-0.25, top[0][1])], level=None, mat="Bumper", step=0.25, name="bumper_f"))
    top = [(u, zf[5](u)) for u in us if u >= uAR]
    R.append(Region([(top[0][0], 0.05), (U + 0.25, 0.05), (U + 0.25, top[-1][1])] + top[::-1], level=None, mat="Bumper", step=0.25, name="bumper_r"))
    # ---- wheel openings: the panel drawn out round them, the edge turned in; the rubbing strip between them
    for uc in (uAF, uAR):
        R.append(Region(sk.ring((uc, WR), RA + 0.085, 44, -40, 220), inner=sk.ring((uc, WR), RA + 0.035, 44, -40, 220), level=0.012,
                        sharp=(False, False), step=0.2, name="flare"))
        R.append(Region(sk.ring((uc, WR), RA + 0.014, 44, -40, 220), inner=sk.ring((uc, WR), RA, 44, -40, 220), level=LIP, hole=True,
                        step=0.2, name="arch"))
    R.append(Region(SV(sk.rrect(AXF + 0.425, Z_RUB - 0.036, AXR - 0.425, Z_RUB + 0.036, 0.016)), level=0.011, ramp=0.009, mat="Bumper",
                    ramp_mat="Bumper", step=0.2, name="rub"))
    R.append(Region(SV(sk.rrect(-1.335, 0.945, -1.262, 0.973, 0.006)), level=0.002, ramp=0.003, mat="LensAmber", ramp_mat="Trim", name="repeater"))
    # ---- nose: the head lamps' openings (carheadlamps) round the corners, the grille between them; in the bumper one
    # wide intake and a fog lamp each side
    R += HL.regions()
    zg = min(1.020, sh.z_top(0.0) - 0.046)
    R.append(Region(sk.rrect(-0.30, 0.726, 0.452, zg, 0.016), level=-0.024, ramp=0.008, mat="GrilleDark", ramp_mat="Trim", name="grille"))
    R.append(Region(sk.round_poly([(-0.30, 0.345), (0.600, 0.345), (0.540, 0.520), (-0.30, 0.520)], 0.03, 4), level=-0.032, ramp=0.012,
                    mat="GrilleDark", ramp_mat="Bumper", name="intake"))
    R.append(Region(sk.ring((0.790, 0.440), 0.056, 16), inner=sk.ring((0.790, 0.440), 0.042, 14), level=-0.016, mat="LensWhite", ramp_mat="Trim",
                    name="fog", step=0.2))
    # ---- tail: the tall lamps on the corners (red, amber, white, a reflector), a window in each door, the grip on the
    # right door, the third brake lamp over them, a reflector in each end of the bumper
    for un in TAIL_UNITS:
        R += un.regions()
    g = tr(0.125, 1.370, 0.665, 1.870, 0.05)
    R.append(Region(sk.offset_poly(g, 0.020), mat="Rubber", name="glass_rear_seal"))
    R.append(Region(g, level=-0.004, ramp=0.003, mat="Glass", ramp_mat="Rubber", name="glass_rear"))
    if not left:
        R.append(Region(tr(0.040, 1.030, 0.185, 1.090, 0.012), level=-0.015, ramp=0.006, mat="Trim", ramp_mat="Trim", name="grip_r"))
        R.append(Region(tr(0.052, 1.050, 0.173, 1.083, 0.005), level=-0.004, ramp=0.006, mat="Bumper", ramp_mat="Trim", name="grip_r_flap"))
    R.append(Region(tr(-0.20, 2.092, 0.135, 2.124, 0.006), level=0.003, ramp=0.003, mat="LensRedDeep", ramp_mat="Trim", name="third_lamp"))
    R.append(Region(tr(0.560, 0.538, 0.740, 0.576, 0.006), level=0.002, ramp=0.002, mat="LensRedDeep", ramp_mat="Trim", name="bumper_reflector"))
    R.append(Region([(U - 0.006, Z_T0), (U + 0.20, Z_T0), (U + 0.20, Z_T1), (U - 0.006, Z_T1)], level=-0.006, ramp=0.004, mat="Trim", ramp_mat="Trim",
                    step=0.3, name="split"))                                    # the doors' meeting edges: half of the gap, on the centre line
    # ---- windows: one dark band from the screen pillar to the cab door's hind edge; the quarter light and the door's glass in it
    R.append(Region(SV(pane(Y_DLO, Y_BP - 0.045, 0.0, 0.020, ZW1 + 0.024, r=0.0)), level=-0.003, ramp=0.003, mat="Trim", ramp_mat="Trim", name="dlo"))
    for nm, a, b in (("glass_q", Y_GQ, Y_FD - 0.036), ("glass_a", Y_FD + 0.036, Y_BP - 0.090)):
        R.append(Region(SV(pane(a, b, 0.022, 0.046)), level=-0.006, ramp=0.003, mat="Glass", ramp_mat="Rubber", name=nm))
    # ---- the panels pressed into the box's upper sides (where a bus has its windows); on the right the sliding door's
    # rail along the rear quarter
    for a, b in ((0.205, 0.980), (1.240, 2.100)):
        R.append(Region(SV(sk.rrect(a, 1.370, b, 1.900, 0.07, 4)), level=-0.007, ramp=0.022, sharp=(False, False), step=0.15, name="press"))
    if not left:
        R.append(Region(SV(sk.rrect(1.140, 1.190, 2.215, 1.240, 0.012)), level=-0.012, ramp=0.006, mat="Trim", ramp_mat="Trim", step=0.2, name="rail"))
    # ---- shut lines, over the rest: the cab door (its leading edge up to the screen pillar, then along it), the sliding
    # door (right), the filler flap (left), the rear doors
    GR, GL = [], []
    top = [(y, door_top(y)) for y in np.linspace(Y_BP, Y_FD, 24)]
    C = sk.round_poly([(Y_FD, Z_D0), (Y_BP, Z_D0)] + top, [0.04, 0.04, 0.04] + [0] * 22 + [0.02], 3)
    paths = [(SV(C), True),
             (sk.round_poly([(U + 0.2, Z_T0), (U - A_DOOR, Z_T0), (U - A_DOOR, Z_T1), (U + 0.2, Z_T1)], [0, 0.03, 0.03, 0], 3, closed=False), False)]
    if not left:
        paths.append((SV(sk.rrect(Y_SD0, Z_D0, Y_SD1, Z_DT, 0.05)), True))
    else:
        paths.append((SV(sk.rrect(0.140, 0.925, 0.275, 1.055, 0.022)), True))
    for path, closed in paths:
        rg, ln = sk.groove(path, closed=closed)
        GR += rg
        GL += ln
    return R + GR, L + GL


def sym(half):
    half = [(max(0.0, float(p[0])), float(p[1])) for p in half]
    half[0], half[-1] = (0.0, half[0][1]), (0.0, half[-1][1])
    return half + [(-x, y) for x, y in reversed(half) if x > 1e-6]


def screen(e1, e2, xs_of, r=0.06):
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


Y_HEAD = Y_BROW - 0.070         # the windscreen's upper edge on the centre line


def top_regions():
    R, L = [], []
    B, iA = sh.B, sh.us.index(sh.kinks[0])
    for c in sh.creases:
        L.append(Line(c, sharp=True, step=0.2))
    # ---- bonnet: its shut line, the flanks of its raised middle, the dark scuttle panel
    hood = [tuple(p) for p in sk.offset_line(B[:iA + 1], -0.034) if p[1] < sh.ycr(0, p[0]) - 0.11]
    k = len(hood)
    hood += [(x, sh.ycr(0, x) - 0.085) for x in np.linspace(hood[-1][0], 0.0, 8)]
    hood = sym([(p.x, p.y) for p in sk.round_poly(hood, [0.0] * k + [0.04] + [0.0] * 7, 4, closed=False)])
    rg, ln = sk.gap(hood, [hood])
    R += rg
    L += ln
    for x in X_HUMP:
        for s in (1, -1):
            L.append(Line([(s * x, y) for y in np.arange(YN + 0.14, sh.ycr(0, x) - 0.115, 0.07)], step=0.2))
    xc = B[iA][0] - 0.06
    R.append(Region(sym([(x, sh.ycr(0, x) - 0.070) for x in np.linspace(0, xc, 8)] + [(x, sh.ycr(0, x) - 0.008) for x in np.linspace(xc, 0, 8)]),
                    level=-0.003, ramp=0.003, mat="Trim", ramp_mat="Trim", name="scuttle"))
    # ---- the windscreen in rubber
    g = screen(lambda x: sh.ycr(0, x) + 0.030, lambda x: Y_HEAD + SWEEP * (x / 0.8) ** 2, lambda y: sh.xB(y) - 0.048)
    R.append(Region(sk.offset_poly(g, 0.016), mat="Rubber", name="glass_front_seal"))
    R.append(Region(g, level=-0.004, ramp=0.003, mat="Glass", ramp_mat="Rubber", name="glass_front"))
    # ---- roof: the ribs pressed along it, the joints along its edges
    for x in (0.0, 0.280, 0.560):
        R.append(Region(sk.rrect(x - 0.050, -0.300, x + 0.050, 2.120, 0.03), level=0.010, ramp=0.018, sharp=(False, False), step=0.25, name="rib"))
    R.append(Region(sk.strip([(sh.xB(y) - 0.030, y) for y in np.linspace(-0.45, 2.16, 24)], 0.014), level=-0.003, ramp=0.002, mat="Trim", ramp_mat="Trim",
                    name="joint"))
    bnd = sk.as_poly(sh.bnd_top)
    for r in R:                     # nothing may leave the top patch (its border is shared with the rounded edge)
        P = np.array([p for p in r.out if p[0] > 1e-4])
        if len(P) and not sk.pip(P, bnd).all() and r.level is not None:
            bad = P[~sk.pip(P, bnd)][0]
            print("WARN top region %s leaves the patch at x %.3f y %.3f" % (r.name, bad[0], bad[1]))
    return R, L


root = cp.empty(NAME)
skin, T = sh.build(side_regions, top_regions)
rig = cp.lamp_rig(root, {})
HL.build(rig)                           # the head lamp units and their LampRig shells (Headlight, TurnFront)
TL_OBJS = tl.build(TAIL_UNITS, rig)     # ... the tail lamps' (Brake, TurnRear, Reverse)
# the inside of the skin: the whole cab above the foot of its glass, and the tail round the rear doors (the box between
# them gets plain walls)
Y_BULK = 0.100                  # the bulkhead behind the seats
Y_BOX1 = 2.220                  # where the tail's lining takes over from the box's walls
ZFL = 0.600                     # the floor
it = Geo()
sh.lining(it, lambda y: 1.280 if y < Y_BULK + 0.02 else (ZFL - 0.05 if y > Y_BOX1 - 0.04 else 9.0), Y_COWL - 0.1, YR + 0.1)
drop = [f for f in it.bm.faces if f.calc_center_median().y > 1.0 and min(v.co.y for v in f.verts) < Y_BOX1 - 0.07]      # (clear of the wheel opening)
bmesh.ops.delete(it.bm, geom=drop, context='FACES')
body, panes = sh.finish(root, [("glass_front", "LR", "body_glass_front"), ("glass_rear", "L", "body_glass_rear_L"), ("glass_rear", "R", "body_glass_rear_R"),
                               ("glass_q", "L", "body_glass_L0"), ("glass_a", "L", "body_glass_L1"), ("glass_q", "R", "body_glass_R0"),
                               ("glass_a", "R", "body_glass_R1")])
HL.attach(body)
tl.attach(TL_OBJS, body)
SG = cp.Surf(body, *panes)


def across(pts):
    """A path across the car from its mirror image to itself (pts: the left half, from the centre line outward)."""
    return [Vector((-p.x, p.y, p.z)) for p in reversed(pts[1:])] + list(pts)


# ------------------------------------------------------------------ details
d = Geo()
# bars in the grille, slats in the intake
BAR = [(-0.006, -0.005), (0.006, -0.005), (0.006, 0.005), (-0.006, 0.005)]
zg = min(1.020, sh.z_top(0.0) - 0.046)
for z in lin(0.726, zg, 7)[1:-1]:
    d.sweep(across([side.P(u, z, -0.013) for u in (0.0, 0.15, 0.30, 0.436)]), BAR, "TrimGrey", up=(0, 0, 1))
for z in (0.392, 0.432, 0.472):
    u1 = lerp(0.600, 0.540, (z - 0.345) / 0.175) - 0.030
    d.sweep(across([side.P(u, z, -0.020) for u in np.linspace(0.0, u1, 6)]), BAR, "TrimGrey", up=(0, 0, 1))
# the rear doors' hinges: three on each corner
Lg = Geo()
for z in (0.840, 1.360, 1.900):
    p = side.P(U - A_DOOR - 0.022, z)
    Lg.rbox((p.x - 0.020, p.y - 0.006, z - 0.040), (p.x + 0.020, p.y + 0.014, z + 0.040), "Bumper", 0.006, 1)
# door mirrors: tall black heads on a foot at the front of the door's glass
mg = Geo()
Z_MIR = BELT(Y_MIR) + 0.048
x0, x1, y0, y1, z0, z1 = X_MIRROR - 0.118, X_MIRROR, Y_MIR - 0.050, Y_MIR + 0.045, Z_MIR, Z_MIR + 0.275
mg.rbox((x0, y0, z0), (x1, y1, z1), "Bumper", 0.030, 3)
cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
for v in mg.bm.verts:
    t = clamp((v.co.y - y0) / (y1 - y0), 0.0, 1.0)
    sc = lerp(0.76, 1.0, t ** 0.5)
    v.co.x = cx + (v.co.x - cx) * sc
    v.co.z = cz + (v.co.z - cz) * sc
dx = X_MIRROR - max(v.co.x for v in mg.bm.verts)
for v in mg.bm.verts:
    v.co.x += dx
mg.shade(50)
Lg.stamp(mg)
mg.bm.free()
Lg.poly([(x0 + dx + 0.016, y1 + 0.0012, z0 + 0.020), (x1 - 0.016, y1 + 0.0012, z0 + 0.020), (x1 - 0.016, y1 + 0.0012, z1 - 0.020), (x0 + dx + 0.016, y1 + 0.0012, z1 - 0.020)],
        "Mirror", (0, 1, 0))
xs_ = side.P(uy(Y_MIR), Z_MIR + 0.06).x - 0.008
Lg.rbox((xs_, Y_MIR - 0.040, Z_MIR + 0.015), (x0 + dx + 0.040, Y_MIR + 0.030, Z_MIR + 0.105), "Bumper", 0.014, 2)
print("MIRROR y %.3f, body x %.3f, foot from x %.3f, head x %.3f..%.3f z %.3f..%.3f" % (Y_MIR, side.P(uy(Y_MIR), Z_MIR + 0.06).x, xs_, x0 + dx, x1, z0, z1))
# the cab doors' grips
cp.door_handle(Lg, SG, Y_BP - 0.140, 1.085, 1, 0.17, "grip", mat_name="Bumper")
d.both(Lg)
Lg.bm.free()
# the sliding door's grip (right), at its leading edge
cp.door_handle(d, SG, Y_SD0 + 0.140, 1.085, -1, 0.17, "grip", mat_name="Bumper")
# wipers, the tailpipe (left, under the bumper)
cp.wiper(d, SG, (0.56, sh.ycr(0, 0.56) + 0.022), (0.18, sh.ycr(0, 0.18) + 0.110), blade=0.58)
cp.wiper(d, SG, (-0.16, sh.ycr(0, 0.16) + 0.022), (-0.54, sh.ycr(0, 0.54) + 0.110), blade=0.52)
cp.exhaust_tip(d, (X_PIPE, Y_PIPE, Z_PIPE), r=0.030, length=0.20, mat_name="Exhaust")
d.to_object("body_details", body)

# ------------------------------------------------------------------ cab and box
def xin(y, z):
    """The inner wall's half width (taken above the bumpers' shelf: lower down the section stands out with them)."""
    return side.P(uy(y), max(z, 0.720)).x - 0.035


# the cab: walls below the glass, floor, the raised floor over the front wheels (a step and a top only: its sides
# would stand in the wheel openings), bulkhead
Z_STEP, Y_STEP, Y_TOE = 0.840, -1.100, -1.620
ZWL = 1.284
ys = list(np.arange(Y_STEP, Y_BULK - 1e-6, 0.2)) + [Y_BULK]
wall = [(side.P(uy(y), 1.28).x - 0.030, y) for y in ys]
for sx in (1, -1):
    it.grid([[(sx * x, y, ZFL) for x, y in wall], [(sx * x, y, Z_STEP) for x, y in wall]], "Interior", (-sx, 0, 0))
it.grid([[(-x, y, ZFL) for x, y in wall], [(x, y, ZFL) for x, y in wall]], "Interior", (0, 0, 1))
ys = [Y_TOE, -1.540, -1.460, -1.400] + list(np.arange(-1.300, Y_BULK - 1e-6, 0.2)) + [Y_BULK]      # (under the wing's edge at the pillar's foot)
wall = [(side.P(uy(y), 1.20).x - 0.030, y) for y in ys]
for sx in (1, -1):
    it.grid([[(sx * x, y, Z_STEP) for x, y in wall], [(sx * x, y, min(ZWL, zt(y) - 0.050)) for x, y in wall]], "Interior", (-sx, 0, 0))
ys = list(np.arange(Y_TOE, Y_STEP - 1e-6, 0.13)) + [Y_STEP]
toe = [(side.P(uy(y), 0.90).x - 0.045, y) for y in ys]
it.grid([[(-x, y, Z_STEP) for x, y in toe], [(x, y, Z_STEP) for x, y in toe]], "Interior", (0, 0, 1))
x_ = toe[-1][0]
it.poly([(-x_, Y_STEP, ZFL), (x_, Y_STEP, ZFL), (x_, Y_STEP, Z_STEP), (-x_, Y_STEP, Z_STEP)], "Interior", (0, 1, 0))
it.poly([(-0.80, Y_TOE, Z_STEP), (0.80, Y_TOE, Z_STEP), (0.80, Y_TOE, 1.200), (-0.80, Y_TOE, 1.200)], "Interior", (0, 1, 0))
ZC = [ZFL, Z_WAIST, 1.600, 1.930, 2.130]
bulk = [(xin(Y_BULK, z), z) for z in ZC]
ring_ = [(-x, z) for x, z in bulk] + [(x, z) for x, z in reversed(bulk)]
it.poly([(x, Y_BULK - 0.030, z) for x, z in ring_], "Interior", (0, -1, 0))
it.poly([(x, Y_BULK, z) for x, z in ring_], "Interior", (0, 1, 0))
# the box: walls, roof, floor (on to the rear doors), the rear wheel houses
ys = list(np.arange(Y_BULK, Y_BOX1 - 1e-6, 0.34)) + [Y_BOX1]
for sx in (1, -1):
    it.grid([[(sx * xin(y, z), y, z) for y in ys] for z in ZC], "Interior", (-sx, 0, 0))
it.grid([[(-xin(y, ZC[-1]), y, ZC[-1]) for y in ys], [(xin(y, ZC[-1]), y, ZC[-1]) for y in ys]], "Interior", (0, 0, -1))
X_WH, Y_WH0, Y_WH1 = 0.450, AXR - 0.500, AXR + 0.500         # the wheel houses: the floor stops at them
ys = sorted(set(ys[:-1]) | {Y_WH0, Y_WH1}) + [Y_BOX1, 2.300, 2.350, 2.395]
it.grid([[(-X_WH, y, ZFL) for y in ys], [(X_WH, y, ZFL) for y in ys]], "Interior", (0, 0, 1))
for sx in (1, -1):
    for part in ([y for y in ys if y <= Y_WH0], [y for y in ys if y >= Y_WH1]):
        it.grid([[(sx * X_WH, y, ZFL) for y in part], [(sx * xin(y, ZFL), y, ZFL) for y in part]], "Interior", (0, 0, 1))
for sx in (1, -1):                      # (the houses' outer sides would stand in the wheel openings)
    x0, x1, y0, y1 = sx * X_WH, sx * xin(AXR, 0.84), Y_WH0, Y_WH1
    it.poly([(x0, y0, 0.840), (x1, y0, 0.840), (x1, y1, 0.840), (x0, y1, 0.840)], "Interior", (0, 0, 1))
    it.poly([(x0, y0, ZFL), (x0, y1, ZFL), (x0, y1, 0.840), (x0, y0, 0.840)], "Interior", (-sx, 0, 0))
    it.poly([(x0, y0, ZFL), (x1, y0, ZFL), (x1, y0, 0.840), (x0, y0, 0.840)], "Interior", (0, -1, 0))
    it.poly([(x0, y1, ZFL), (x1, y1, ZFL), (x1, y1, 0.840), (x0, y1, 0.840)], "Interior", (0, 1, 0))
# dashboard, wheel, seats (the driver's, a bench for two beside it)
cp.dashboard(it, Y_COWL + 0.200, Y_COWL + 0.500, 1.250, 0.800, 0.840, cluster_x=0.44)
cp.steering_wheel(it, (0.44, Y_COWL + 0.700, 1.320), tilt=38.0, r=0.200, spokes=3, column=0.26)
cp.gear_lever(it, 0.08, Y_COWL + 0.505, 1.090, h=0.12)
for x, w, bench in ((0.44, 0.50, False), (-0.36, 0.92, True)):
    it.rbox((x - w / 2 + 0.03, -0.760, ZFL - 0.02), (x + w / 2 - 0.03, -0.380, 0.960), "Interior", 0.03)
    cp.seat(it, x, -0.800, 1.060, w=w, cushion=0.46, back_h=0.62, recline=10.0, bench=bench)
it.to_object("body_interior", body)

# ------------------------------------------------------------------ underside: a diesel lengthways, a live axle on leaf springs
def well(uc, yc, n=41):
    """A wheel opening's inner rim, from where it leaves the body's lower edge behind the wheel to where it meets it
    before it."""
    def ang(s):
        a = 0.0
        for _ in range(30):
            a = math.asin(clamp((side.zbot(uc + s * RA * math.cos(a)) + 0.004 - WR) / RA, -1.0, 1.0))
        return math.degrees(a)
    return [side.P(uc + RA * math.cos(math.radians(a)), WR + RA * math.sin(math.radians(a)), LIP) for a in lin(ang(1), 180.0 - ang(-1), n)], (yc, WR)


ul = Geo()
sh.underside(ul, [well(uAF, AXF), well(uAR, AXR)], 0.48, 0.345)
u_ = Geo()
u_.both(ul)
ul.bm.free()
u_.rbox((-0.20, AXF - 0.30, 0.215), (0.20, AXF + 0.30, 0.330), "Chassis", 0.04)                        # sump
u_.rbox((-0.13, AXF + 0.30, 0.235), (0.13, AXF + 0.95, 0.330), "Chassis", 0.04)                        # gearbox
u_.cyl((0.0, AXF + 0.95, 0.285), (0.0, AXR - 0.11, 0.300), 0.032, "Chassis", 10)                       # prop shaft
u_.ball((0.0, AXR, 0.300), 0.105, "Chassis", 12, 6)                                                    # differential
u_.cyl((-0.50, AXR, 0.300), (0.50, AXR, 0.300), 0.042, "Chassis", 10)
u_.cyl((-0.60, AXF, 0.250), (0.60, AXF, 0.250), 0.030, "Chassis", 8)                                   # front cross member
for sx in (1, -1):
    u_.cyl((sx * 0.48, AXR, 0.305), (sx * 0.66, AXR, WR), 0.040, "Chassis", 8)
    u_.cyl((sx * 0.30, AXF, 0.250), (sx * 0.66, AXF, WR - 0.07), 0.024, "Chassis", 8)
    u_.cyl((sx * 0.46, AXF + 0.16, 0.250), (sx * 0.65, AXF, WR - 0.10), 0.024, "Chassis", 8)
    u_.rbox((sx * 0.37, -2.05, 0.270), (sx * 0.45, 2.30, 0.340), "Chassis", 0.012)                     # chassis rail
    u_.rbox((sx * 0.550, AXR - 0.62, 0.300), (sx * 0.610, AXR + 0.62, 0.332), "Chassis", 0.008)        # leaf spring
u_.tube([(0.15, AXF + 0.30, 0.290), (0.27, -0.70, 0.290), (0.29, 0.20, 0.290)], 0.027, "Exhaust", 8)
u_.rbox((0.185, 0.200, 0.225), (0.395, 0.850, 0.338), "Exhaust", 0.04)                                 # the silencer
u_.tube([(0.29, 0.85, 0.285), (0.31, 1.25, 0.250), (0.33, AXR, 0.222), (0.40, 2.00, 0.270), (X_PIPE, 2.20, Z_PIPE), (X_PIPE, Y_PIPE - 0.12, Z_PIPE)],
        0.026, "Exhaust", 8)                                                                           # under the axle, out on the left
u_.rbox((-0.42, 0.25, 0.215), (-0.08, 1.05, 0.338), "Chassis", 0.04)                                   # tank
u_.to_object("body_under", body)

# ------------------------------------------------------------------ wheels: sixteen-inch steel wheels with ten round holes and
# a plain cover over the hub
W = 0.230
RIM = 0.208
af = cw.flange_a(W)
wheel = dict(R=WR, W=W, rim_R=RIM, N=36, rim_mat="Steel", barrel_mat="RimShade", tyre=dict(grooves=4, groove_w=0.010, bulge=0.012),
             disc=dict(r=0.150, a=af - 0.082, th=0.022),
             face=[dict(kind="disc", prof=[(af - 0.004, 0.052), (af - 0.004, 0.100), (af - 0.030, 0.124), (af - 0.036, 0.170), (af - 0.014, RIM - 0.012)],
                        th=0.007, mat="Steel", wall="RimDark", N=40, holes=dict(n=10, shape="round", r=0.148, d=0.030, seg=10)),
                   dict(kind="cap", r=0.097, a=af - 0.004, h=0.016, mat="Cover", shape="flat")])
cw.add_wheels(root, wheel, wheel, TRACK, TRACK, AXF, AXR)

# ------------------------------------------------------------------ z-fighting, checks, report, save
cp.finish(root, rig, NAME, OUT)
