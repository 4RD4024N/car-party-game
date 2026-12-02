"""
The hot hatch ("Hatchback"): an original compact five-door of today, two boxes - a short low bonnet, the screen
standing well forward over the front wheels, a roof that falls away early into a long raked tailgate under a
spoiler, a short tail. One dark band with the slim lamps across the nose over one wide intake, a wedge of a belt
line, wings drawn out over the wheels, tail lamps joined by a light bar, a pipe each side of the diffuser. Not a
copy of any real car; no lettering, no emblems, no plates. Built for Unity (ARABA_MODELI_TEKNIK.md) from designed
surfaces (carskin.py), with the details and wheels of carparts.py / carwheels.py. It takes the Kenney model's slot
(same name), so the game drives it with that car's tuning.

  blender -b --python gen_hatchback_sports.py -- <out .blend>

Blender: Z up, front -Y, car's left +X, metres, ground Z=0.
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

NAME = "hatchback-sports"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None

cp.reset()
cp.materials(CarPaint=((0.045, 0.200, 0.600), 0.35, 0.30),
             Seat=((0.050, 0.050, 0.056), 0.0, 0.72),
             TrimGrey=((0.045, 0.047, 0.050), 0.0, 0.65))

# ------------------------------------------------------------------ the measures the game takes
AXF, AXR = -1.230, 1.370        # axles (wheelbase 2.60)
TRACK = 0.760                   # half track
WR = 0.325                      # tyre radius (225/40 R18)
RA = 0.380                      # wheel opening radius
YF, YR = -2.030, 2.030          # the bumpers' faces (the bounding box's ends)
HW = 0.900                      # half width over the wings
X_MIRROR = 0.985                # the mirror tips (the bounding box's width)
Y_PIPE = 2.015                  # the tailpipes' mouths
X_PIPE, Z_PIPE = 0.395, 0.245   # ... a pipe each side (CarFx.ExhaustLocations: .30 across, .16 up)
UN, UT = 0.50, 0.62             # nose and tail keep their section this far from the centre line, then the corners turn
LIP = -0.012                    # the wheel openings' turned-in edge
TAN = 0.66                      # the tailgate's rake (rise over run)
QTAN = 0.80                     # ... and the quarter light's hind edge (the rear pillar leans forward)

# ------------------------------------------------------------------ top view: round front corners, a slight waist at the
# doors, widest over the rear wheels
WID = Pchip([-2.03, -1.78, -1.23, -0.70, 0.30, 1.00, 1.37, 1.75, 2.03], [0.850, 0.878, 0.897, 0.884, 0.882, 0.894, 0.900, 0.890, 0.868])


def outline(x, y):
    k = x / HW
    y2 = y + 0.110 * k * k * smooth01((-1.66 - y) / 0.37) - 0.045 * k * k * smooth01((y - 1.77) / 0.26)
    return x * WID(clamp(y, YF, YR)) / HW, y2


G = sk.Guide([outline(p.x, p.y) for p in sk.arc_path([(0, YF), (HW, YF), (HW, YR), (0, YR)], [0.36, 0.22], 0.004)])
G.T[0], G.T[-1] = (1.0, 0.0), (-1.0, 0.0)
assert np.all(np.diff(G.P[:, 1]) > -1e-9), "outline folds back"
U = G.U
uy = G.u_of_y

# ------------------------------------------------------------------ the lines of the side view (functions of y)
ZB = Pchip([-2.06, -1.76, -1.56, -0.90, 0.90, 1.72, 1.92, 2.06], [0.160, 0.160, 0.170, 0.175, 0.175, 0.200, 0.225, 0.230])     # lower edge
ZE = Pchip([-2.20, -2.03, -1.90, -1.70, -1.45, -1.23, -1.05, -0.88, -0.70, 0.10, 0.60, 2.30],
           [0.675, 0.700, 0.735, 0.785, 0.845, 0.882, 0.903, 0.914, 0.918, 0.900, 0.700, 0.680])       # bonnet edge: short and low (under the cabin: out of the way)
CRN = Pchip([-2.20, -2.03, -1.80, -1.40, -1.10, -0.90, 2.30], [0.010, 0.012, 0.018, 0.022, 0.020, 0.018, 0.015])                 # the bonnet's crown: nearly flat
ZS = Pchip([-2.03, -1.66, -1.23, -0.70, 0.30, 1.37, 1.81, 2.03], [0.675, 0.725, 0.770, 0.800, 0.830, 0.880, 0.900, 0.900])       # shoulder crease
BELT = Pchip([-1.10, -0.94, 0.30, 1.30, 1.81, 2.06], [0.922, 0.926, 0.955, 0.990, 1.005, 1.005])                                # the foot of the glass
Z3 = Pchip([-1.66, -1.23, -0.80, 0.30, 1.00, 1.37, 1.81], [0.460, 0.460, 0.410, 0.450, 0.500, 0.500, 0.490])                    # the widest line: a crease rising along the doors
X_HUMP = (0.34, 0.44)           # the bonnet's raised middle: flat to the first, down to the bonnet by the second


def t_low(x, y):
    ax = abs(x)
    hump = 0.008 * clamp((X_HUMP[1] - ax) / (X_HUMP[1] - X_HUMP[0]), 0.0, 1.0) * smooth01((y + 1.86) / 0.35)
    return ZE(y) + max(0.0, CRN(y)) * (1.0 - min(ax / 0.80, 1.2) ** 2.2) + hump


def shelf(y):
    """How far the rear bumper's end stands out of the body above it (it fades out toward the rear wheel)."""
    return 0.030 * smooth01((y - 1.47) / 0.30)


def section(y, cabin):
    """(z, inward offset) rows, bottom to top: 0-2 the lower body's roll (drawn in under the doors: a scallop below
    their crease), 3 the widest line, 4-5 the bumper's upper edge (a step only on the rear bumper's ends), 6 the
    shoulder crease, then the wing on past the bonnet's edge, or the shoulder leaning in to the belt (7) and the glass."""
    zb, e = ZB(y), shelf(y)
    s = 0.018 * smooth01((y + 0.80) / 0.25) * (1.0 - smooth01((y - 0.70) / 0.25))
    rows = [(zb, 0.055 + s), (zb + 0.040, 0.028 + 1.2 * s), (zb + 0.120, 0.010 + 1.3 * s), (Z3(y), 0.000), (0.600, 0.002), (0.645, 0.004 + e)]
    if cabin:
        z7, a7 = BELT(y), 0.050 + 0.6 * e
        return rows + [(ZS(y), 0.014 + e), (z7, a7), (z7 + 0.19, a7 + 0.095), (z7 + 0.40, a7 + 0.205), (z7 + 0.62, a7 + 0.330)]
    ze = ZE(y)
    return rows + [(min(ZS(y), ze - 0.07), 0.012), (ze - 0.020, 0.030), (ze + 0.030, 0.058), (ze + 0.14, 0.16), (ze + 0.36, 0.42)]


# nose and tail, row for row at the heights of the sides' rows. Nose: a low face leaning back into the bonnet's
# leading edge. Tail: the bumper (3), a shelf on top of it (4-5), the tailgate's panel leaning forward to the foot of
# its glass (7) and on, less raked than the glass, so the two meet in an edge.
NOSE = [(0.160, 0.050), (0.200, 0.022), (0.280, 0.006), (0.400, 0.000), (0.520, 0.008), (0.600, 0.026), (0.675, 0.060), (0.720, 0.095),
        (0.780, 0.180), (0.900, 0.420), (1.150, 0.950)]
TAIL = [(0.230, 0.055), (0.270, 0.028), (0.350, 0.010), (0.480, 0.000), (0.600, 0.003), (0.645, 0.034), (0.900, 0.070), (0.985, 0.118),
        (1.100, 0.180), (1.280, 0.270), (1.500, 0.400)]
Y_S0, Y_S1 = -1.66, 1.81                # the first and the last section of the side
Y_W, Y_C = -1.08, -0.94                 # the last section of the front wing, the first of the cabin (over the front wheel)
SECT = [(Y_S0, False), (-1.45, False), (AXF, False), (Y_W, False), (Y_C, True), (-0.45, True), (-0.10, True), (0.30, True),
        (0.65, True), (0.95, True), (AXR, True), (1.60, True), (Y_S1, True)]
ENDS = [(0.0, 0.0), (uy(1.38), 0.0), (uy(1.60), 1.0), (U, 1.0)]
side = sk.Side(G, [(0.0, NOSE), (UN, NOSE)] + [(uy(y), section(y, c)) for y, c in SECT] + [(U - UT, TAIL), (U, TAIL)],
               kinks={3: [(0.0, 0.0), (uy(-0.95), 0.0), (uy(-0.70), 0.9), (uy(0.80), 0.9), (uy(1.05), 0.0), (U, 0.0)],
                      4: ENDS, 5: ENDS,
                      6: [(0.0, 0.0), (UN, 0.0), (uy(Y_S0), 0.5), (uy(AXF), 0.9), (uy(1.77), 0.9), (U - UT, 0.0), (U, 0.0)],
                      7: [(0.0, 0.0), (uy(Y_W), 0.0), (uy(Y_C), 1.0), (uy(1.40), 1.0), (uy(1.56), 0.0), (U, 0.0)]})

# ------------------------------------------------------------------ the canopy: the screen from over the front wheels, a
# roof that is highest over the front seats and falls to its end over the rear wheels, the long raked tailgate
ZP = sk.profile([(-1.70, 0.608), (-0.18, 1.398), (0.30, 1.436), (1.30, 1.385), (2.20, 1.385 - TAN * 0.90)], [0.50, 3.0, 0.40])
CROWN = Pchip([-1.00, 1.10, 1.80, 2.30], [0.085, 0.085, 0.045, 0.045])       # the roof's crown; the tailgate is flatter across


def t_can(x, y):
    k = (abs(x) / 0.80) ** 2
    wf = 1.0 - smooth01((y + 0.28) / 0.50)          # the windscreen: swept back toward the pillars
    wr = smooth01((y - 1.00) / 0.40)                # the tailgate: a little rounder
    return ZP(y - 0.15 * k * wf + 0.025 * k * wr) - CROWN(y) * x * x


# ------------------------------------------------------------------ the shell
UR_GATE = 0.600                 # where the tailgate's sides come over the tail's edge (from the centre line)
SETBACK = Pchip([0.0, UN, uy(-1.66), uy(-1.23), uy(-1.02), uy(-0.82), uy(-0.40), uy(0.30), uy(1.10), uy(1.50), uy(1.81), U - UT, U],
                [0.028, 0.030, 0.034, 0.038, 0.032, 0.026, 0.028, 0.032, 0.032, 0.034, 0.030, 0.022, 0.020])
ZROWS = [0.22, 0.26, 0.31, 0.37, 0.43, 0.49, 0.55, 0.61, 0.67, 0.73, 0.79, 0.85, 0.91, 0.97, 1.03, 1.09, 1.15, 1.21, 1.27, 1.33]
sh = sk.Shell(side, t_low, t_can, sk.stations(G, 0.07, 0.03, at=(UN, U - UT)), SETBACK, k=3, cuts=[(U - UR_GATE, 0.008)], zrows=ZROWS,
              top_w=0.95, crease_x=(X_HUMP, ()))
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
    return min(BELT(y) - 0.012, zt(y) - 0.016)


for y in lin(-2.0, 2.0, 21):
    print("LINE y %6.2f  edge z %.3f  half width %.3f  belt %.3f" % (y, zt(y), side.P(uy(y), 0.5).x, BELT(y)))
print("NOSE top z %.3f  TAIL top z %.3f  cowl y %.3f" % (sh.z_top(0.0), sh.z_top(U), Y_COWL))
print("EDGE nose  " + "  ".join("%.2f:%.3f" % (u, sh.z_top(u)) for u in lin(0.0, 1.4, 15)))
print("EDGE tail  " + "  ".join("%.2f:%.3f" % (a, sh.z_top(U - a)) for a in lin(0.0, 1.3, 14)))
Y_DLO = scan(lambda y: zt(y) - 0.020 - BELT(y) > 0.012, -1.00, 0.0)                    # where the windows' band starts under the screen pillar
Y_GA = scan(lambda y: zt(y) - 0.046 - BELT(y) - 0.022 > 0.045, -1.00, 0.0)            # ... and the front door's glass
Y_MIR = Y_GA - 0.010                                                                    # the door mirror stands at the glass's front corner
V = sh.z_top(0.0) - 0.035                                                               # the upper edge of the nose's dark band
print("WINDOWS band from y %.3f, glass from y %.3f; nose band top z %.3f" % (Y_DLO, Y_GA, V))

# ------------------------------------------------------------------ head lamps (carheadlamps.py): slim wedges from the ends
# of the nose's dark band round the corners - the upper edge under the bonnet's, the lower one rising, the tail swept
# up into the wing; the inner edge leans (its foot stands further out). In each: two projectors, a light guide along
# the upper edge that hooks down the inner one, the turn lamp along the foot of the tail.
HL_U0, HL_U1, HL_LEAN = 0.335, 1.090, 0.70


def hl_top(u):
    return sh.z_top(u) - 0.024


def hl_bot(u):
    return 0.603 + 0.060 * smooth01((u - 0.50) / 0.45) + 0.062 * smooth01((u - 0.92) / 0.18)


def hl_edge(z):
    """u of the units' leaning inner edge at height z."""
    return HL_U0 + HL_LEAN * (hl_top(HL_U0) - z)


def hl_outline(n=26):
    pts = [(u + HL_LEAN * (hl_top(HL_U0) - z) * (1.0 - smooth01((u - HL_U0) / 0.16)), z) for u, z in hl.band(HL_U0, HL_U1, hl_bot, hl_top, n)]
    rr = [0.0] * (2 * n)
    rr[0], rr[n - 1], rr[n], rr[2 * n - 1] = 0.006, 0.010, 0.010, 0.012
    return sk.round_poly(pts, rr, 3)


HL = hl.Unit(side, hl_outline(), depth=lambda u, z: lerp(0.064, 0.022, smooth01((u - 0.74) / 0.30)), name=NAME)
for uc in (0.485, 0.585):
    HL.projector(uc, 0.5 * (hl_bot(uc) + hl_top(uc)) - 0.012, r=0.029, ring=0.009)
HL.guide([(u, hl_top(u) - 0.019) for u in np.linspace(1.010, 0.410, 13)] + [(hl_edge(0.698) + 0.024, 0.698), (hl_edge(0.622) + 0.024, 0.622)],
         width=0.018, taper=lambda t: lerp(0.50, 1.0, smooth01(t / 0.35)))
HL.guide([(u, hl_bot(u) + 0.016) for u in np.linspace(0.660, 0.940, 8)], width=0.014, mat="LensAmber", tag="TurnFront")

# ------------------------------------------------------------------ tail lamps (cartaillamps.py): slim units round the
# corners, split by the tailgate's shut line into a unit on the gate and one on the wing. A red light guide runs along
# the top of both (the red bar across the gate carries it on); on the gate the white reverse lamp below it and a
# ribbed red field beside it, on the wing the amber turn lamp below it and ribbed red optics toward the tip.
def tl_edge(a):
    return sh.z_top(U - a)


def tl_hi(a):
    return min(0.905, tl_edge(a) - 0.024)                                   # the lamps' upper edge keeps under the tail's


def tl_lo(a):
    return 0.790 + 0.085 * smooth01((a - 0.78) / 0.21)                      # ... the lower one rises to the tip


def tl_band(a0, a1, f0, f1, n=14, r=(0.008, 0.008, 0.008, 0.008)):
    """An outline on the tail between z = f0(a) and z = f1(a) from a0 to a1 (distance from the tail's centre line),
    corners rounded by r (inner foot, outer foot, outer top, inner top)."""
    aa = np.linspace(a0, a1, n)
    pts = tp([(a, f0(a)) for a in aa] + [(a, f1(a)) for a in aa[::-1]])
    rr = [0.0] * (2 * n)
    rr[0], rr[n - 1], rr[n], rr[2 * n - 1] = r
    return [(p.x, p.y) for p in sk.round_poly(pts, rr, 3)]


A_TL0, A_TIP = 0.312, 0.985
TL_G1, TL_W0 = UR_GATE - 0.016, UR_GATE + 0.020                             # either side of the tailgate's shut line
TLW = tl.Unit(side, tl_band(TL_W0, A_TIP, tl_lo, tl_hi, 16, (0.006, 0.010, 0.014, 0.006)),
              depth=lambda u, z: lerp(0.048, 0.024, smooth01((U - u - 0.80) / 0.18)), name=NAME + "_wing")
TLW.bar(tp([(a, tl_hi(a) - 0.016) for a in np.linspace(TL_W0 + 0.014, A_TIP - 0.045, 12)]), width=0.012,
        taper=lambda t: lerp(1.0, 0.6, smooth01((t - 0.6) / 0.4)))
TLW.block(tl_band(TL_W0 + 0.016, 0.790, lambda a: tl_lo(a) + 0.010, lambda a: tl_lo(a) + 0.056, 8, (0.004,) * 4), mat="LensAmber", tag="TurnRear")
TLW.louvres(tl_band(0.806, 0.935, lambda a: tl_lo(a) + 0.008, lambda a: tl_hi(a) - 0.030, 8, (0.003,) * 4), pitch=0.009)
TLG = tl.Unit(side, tl_band(A_TL0, TL_G1, tl_lo, tl_hi, 10, (0.008, 0.006, 0.006, 0.008)), depth=0.046, name=NAME + "_gate")
TLG.bar(tp([(a, tl_hi(a) - 0.016) for a in np.linspace(A_TL0 + 0.014, TL_G1 - 0.014, 10)]), width=0.012)
TLG.block(tl_band(A_TL0 + 0.014, 0.466, lambda a: tl_lo(a) + 0.010, lambda a: tl_lo(a) + 0.056, 6, (0.004,) * 4), mat="LensWhite", tag="Reverse")
TLG.louvres(tl_band(0.482, TL_G1 - 0.014, lambda a: tl_lo(a) + 0.008, lambda a: tl_hi(a) - 0.030, 6, (0.003,) * 4), pitch=0.009)
TAIL_UNITS = [TLW, TLG]


def side_regions(left):
    R, L = [], []
    us, zf = sh.us, side.zf
    # ---- creases: the rear bumper's upper edge round the corners, the doors' lower crease, the shoulder line (the belt is the lower edge
    # of the windows' band)
    for k in (4, 5):
        L.append(Line([(u, zf[k](u)) for u in us if u >= uy(1.60)], sharp=True, step=0.3))
    L.append(Line([(u, zf[3](u)) for u in us if uy(-0.74) <= u <= uy(0.86)], sharp=True, step=0.3))
    L.append(Line([(u, zf[6](u)) for u in us if uy(-1.52) <= u <= uy(1.77) and sh.z_top(u) > zf[6](u) + 0.03], sharp=True, step=0.3))
    # ---- the dark blade round the whole car (splitter, sills, the diffuser's edge), deeper along the sills
    lo = [(u, zf[0](u) + 0.004) for u in us]
    hi = [(u, zf[1](u) + 0.030) for u in us]
    R.append(Region([(-0.1, lo[0][1])] + lo + [(U + 0.1, lo[-1][1]), (U + 0.1, hi[-1][1])] + hi[::-1] + [(-0.1, hi[0][1])],
                    level=None, mat="Trim", step=0.2, name="blade"))
    ys = list(np.linspace(AXF + RA + 0.11, AXR - RA - 0.11, 12))
    R.append(Region(SV([(y, ZB(y) - 0.02) for y in ys] + [(y, ZB(y) + 0.095) for y in reversed(ys)]), level=0.010, ramp=0.010, mat="Trim",
                    ramp_mat="Trim", step=0.2, name="skirt"))
    # ---- wheel openings: the wings drawn out round them, the edge turned in
    for uc in (uAF, uAR):
        R.append(Region(sk.ring((uc, WR), RA + 0.075, 44, -40, 220), inner=sk.ring((uc, WR), RA + 0.028, 44, -40, 220), level=0.010,
                        sharp=(False, False), step=0.2, name="flare"))
        R.append(Region(sk.ring((uc, WR), RA + 0.014, 44, -40, 220), inner=sk.ring((uc, WR), RA, 44, -40, 220), level=LIP, hole=True,
                        step=0.2, name="arch"))
    # ---- nose: one dark band across it between the head lamps (their openings: carheadlamps), in it a slim grille
    # and one light blade along its top that the lamps' light guides carry on; below, one wide intake
    R.append(Region([(-0.20, V - 0.086), (hl_edge(V - 0.086) - 0.004, V - 0.086), (hl_edge(V) - 0.004, V), (-0.20, V)], level=-0.003, ramp=0.002,
                    mat="Trim", ramp_mat="Trim", name="visor"))
    R += HL.regions()
    R.append(Region(sk.strip([(u, V - 0.0125) for u in (-0.20, 0.05, 0.300)], 0.009), level=-0.0025, mat="LensWhite", name="Headlight"))
    R.append(Region(sk.rrect(-0.20, V - 0.079, 0.270, V - 0.026, 0.010), level=-0.022, ramp=0.007, mat="GrilleDark", ramp_mat="Trim", name="grille"))
    R.append(Region(sk.round_poly([(-0.30, 0.240), (0.640, 0.240), (0.545, 0.490), (-0.30, 0.490)], 0.04, 4), level=-0.040, ramp=0.016,
                    mat="GrilleDark", ramp_mat="Trim", name="intake"))
    # ---- tail: the lamp units' openings (cartaillamps), a red bar between them across the tailgate; the dark diffuser with a cut-out for each pipe; a reflector in each corner of the bumper
    for un in TAIL_UNITS:
        R += un.regions()
    R.append(Region(tr(-0.20, 0.852, 0.298, 0.900, 0.004), level=-0.001, ramp=0.002, mat="Trim", ramp_mat="Trim", name="bar_frame"))
    R.append(Region(tr(-0.20, 0.859, 0.294, 0.893, 0.004), level=-0.003, ramp=0.002, mat="LensRedDeep", ramp_mat="Trim", name="bar"))
    R.append(Region(tr(-0.20, 0.868, 0.288, 0.884, 0.003), level=0.0005, ramp=0.003, mat="LensRed", name="Brake"))
    R.append(Region(tp(sk.round_poly([(-0.20, 0.235), (0.670, 0.235), (0.590, 0.440), (-0.20, 0.440)], 0.03, 3)), level=-0.006, ramp=0.006,
                    mat="Trim", name="diffuser"))
    R.append(Region(tr(-0.20, 0.262, X_PIPE - 0.130, 0.405, 0.02), level=-0.018, ramp=0.008, mat="GrilleDark", ramp_mat="Trim", name="tunnel"))
    R.append(Region(tr(X_PIPE - 0.095, 0.04, X_PIPE + 0.095, 0.330, 0.03), level=-0.026, ramp=0.008, hole=True, ramp_mat="TrimGrey", name="pipe"))
    R.append(Region(tr(0.690, 0.468, 0.860, 0.490, 0.005), level=0.001, ramp=0.002, mat="LensRedDeep", ramp_mat="Trim", name="reflector"))
    # ---- windows: one dark band along the flank; door, door and quarter light in it
    R.append(Region(SV(pane(Y_DLO, 1.475, 0.0, 0.020, 1.50, r=0.0)), level=-0.003, ramp=0.003, mat="Trim", ramp_mat="Trim", name="dlo"))
    for nm, a, b, rake in (("glass_a", Y_GA, 0.200, None), ("glass_b", 0.270, 0.975, None), ("glass_c", 1.035, 1.400, 1.445)):
        R.append(Region(SV(pane(a, b, 0.022, 0.046, rake)), level=-0.006, ramp=0.003, mat="Glass", ramp_mat="Rubber", name=nm))
    # ---- flush handles: a dark recess, a flap in the body's colour
    for a, b in ((0.030, 0.160), (0.800, 0.930)):
        zh = BELT(0.5 * (a + b)) - 0.092
        R.append(Region(SV(sk.rrect(a, zh, b, zh + 0.036, 0.008)), level=-0.014, ramp=0.006, mat="Trim", ramp_mat="Trim"))
        R.append(Region(SV(sk.rrect(a + 0.012, zh + 0.012, b - 0.012, zh + 0.031, 0.004)), level=-0.004, ramp=0.006, mat="CarPaint", ramp_mat="Trim"))
    # ---- shut lines, over the rest: the doors (the rear one's hind edge round the wheel arch), the filler flap
    # (right), the tailgate (up over the tail's edge)
    GR, GL = [], []
    RD = RA + 0.045
    arc = [(AXR + RD * math.cos(math.radians(a)), WR + RD * math.sin(math.radians(a))) for a in np.arange(177.0, 149.0, -3.0)]
    top = [(y, belt_run(y)) for y in np.linspace(1.005, -0.70, 22)]
    C = sk.round_poly([(-0.70, 0.305), (AXR - RD, 0.305)] + arc + [(1.005, arc[-1][1] + 0.045)] + top,
                      [0.04, 0.03] + [0] * len(arc) + [0.04, 0.03] + [0] * 20 + [0.03], 3)
    paths = [(SV(C), True), (SV([(0.235, 0.305), (0.235, belt_run(0.235))]), False)]
    if not left:
        paths.append((SV(sk.rrect(1.640, 0.705, 1.750, 0.805, 0.02)), True))
    for path, closed in paths:
        rg, ln = sk.groove(path, closed=closed)
        GR += rg
        GL += ln
    (a0, a1), _ = sh.cut_ends(0)
    um = 0.5 * (a0[0] + a1[0])
    rg, ln = sk.groove(sk.round_poly([(um, 0.5 * (a0[1] + a1[1])), (um, 0.662), (U + 0.2, 0.662)], [0, 0.04, 0], 3, closed=False), start=(a0, a1))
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


Y_HEAD = -0.330                 # the windscreen's upper edge on the centre line
Y_GATE = 1.150                  # the tailgate's hinge line across the roof
GLASS_R = (1.385, 0.500, 1.835, 0.555)      # the tailgate's glass: upper edge y, its half width, lower edge y, its half width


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
            L.append(Line([(s * x, y) for y in np.arange(-1.70, sh.ycr(0, x) - 0.125, 0.07)], step=0.2))
    xc = B[iA][0] - 0.06
    R.append(Region(sym([(x, sh.ycr(0, x) - 0.080) for x in np.linspace(0, xc, 8)] + [(x, sh.ycr(0, x) - 0.008) for x in np.linspace(xc, 0, 8)]),
                    level=-0.003, ramp=0.003, mat="Trim", ramp_mat="Trim", name="scuttle"))
    # ---- screens in rubber: the windscreen; the tailgate's glass
    y0, x0, y1, x1 = GLASS_R
    for nm, g in (("glass_front", screen(lambda x: sh.ycr(0, x) + 0.030, lambda x: Y_HEAD + 0.14 * (x / 0.8) ** 2, lambda y: sh.xB(y) - 0.045)),
                  ("glass_rear", sym([(p.x, p.y) for p in sk.round_poly([(0.0, y0), (x0, y0), (x1, y1), (0.0, y1)], [0, 0.05, 0.05, 0], 4, closed=False)]))):
        R.append(Region(sk.offset_poly(g, 0.016), mat="Rubber", name=nm + "_seal"))
        R.append(Region(g, level=-0.004, ramp=0.003, mat="Glass", ramp_mat="Rubber", name=nm))
    # ---- roof: the mouldings along its edges, the sunroof
    R.append(Region(sk.strip([(sh.xB(y) - 0.050, y) for y in np.linspace(-0.12, 1.08, 14)], 0.012), level=-0.002, ramp=0.002, mat="Trim", ramp_mat="Trim", name="moulding"))
    sun = sk.rrect(-0.36, -0.04, 0.36, 0.46, 0.07, 4)
    rg, ln = sk.gap(sun, [sun], width=0.007, depth=0.005)
    R += rg
    L += ln
    # ---- the tailgate's shut line: up beside its glass, across the roof's end
    _, (b0, b1) = sh.cut_ends(0)
    path = sk.round_poly([(0.5 * (b0[0] + b1[0]), 0.5 * (b0[1] + b1[1])), (0.600, 1.840), (0.585, 1.260), (0.555, Y_GATE), (0.0, Y_GATE), (-0.3, Y_GATE)],
                         [0, 0, 0, 0.05, 0, 0], 4, closed=False)
    rg, ln = sk.groove(path, start=(b0, b1))
    bnd = sk.as_poly(sh.bnd_top)
    for r in R + rg:                # nothing may leave the top patch (its border is shared with the rounded edge)
        P = np.array([p for p in r.out if p[0] > 1e-4])
        if len(P) and not sk.pip(P, bnd).all() and r.level is not None:
            bad = P[~sk.pip(P, bnd)][0]
            print("WARN top region %s leaves the patch at x %.3f y %.3f" % (r.name, bad[0], bad[1]))
    return R + rg, L + ln


root = cp.empty(NAME)
skin, T = sh.build(side_regions, top_regions)
rig = cp.lamp_rig(root, {})
HL.build(rig, extra={"Headlight": {s: sh.tagged(s, "Headlight") for s in "LR"}})      # (the blade on the band lights up with them)
TL_OBJS = tl.build(TAIL_UNITS, rig, extra={"Brake": {s: sh.tagged(s, "Brake") for s in "LR"}})     # (... and the red bar across the gate with the tail lamps)
it = Geo()
sh.lining(it, BELT, Y_COWL - 0.1, YR + 0.1)
body, panes = sh.finish(root, [("glass_front", "LR", "body_glass_front"), ("glass_rear", "LR", "body_glass_rear"), ("glass_a", "L", "body_glass_L1"),
                               ("glass_b", "L", "body_glass_L2"), ("glass_c", "L", "body_glass_L3"), ("glass_a", "R", "body_glass_R1"),
                               ("glass_b", "R", "body_glass_R2"), ("glass_c", "R", "body_glass_R3")])
HL.attach(body)
tl.attach(TL_OBJS, body)
SG = cp.Surf(body, *panes)


def across(pts):
    """A path across the car from its mirror image to itself (pts: the left half, from the centre line outward)."""
    return [Vector((-p.x, p.y, p.z)) for p in reversed(pts[1:])] + list(pts)


# ------------------------------------------------------------------ details
d = Geo()
# slats in the grille and in the intake
BAR = [(-0.005, -0.004), (0.005, -0.004), (0.005, 0.004), (-0.005, 0.004)]
for z in (V - 0.061, V - 0.044):
    d.sweep(across([side.P(u, z, -0.014) for u in (0.0, 0.13, 0.257)]), [(-0.004, -0.0025), (0.004, -0.0025), (0.004, 0.0025), (-0.004, 0.0025)],
            "ChromeDark", up=(0, 0, 1))
for z in (0.288, 0.334, 0.380, 0.426, 0.458):
    u1 = lerp(0.640, 0.545, (z - 0.24) / 0.25) - 0.034
    d.sweep(across([side.P(u, z, -0.027) for u in np.linspace(0.0, u1, 8)]), BAR, "TrimGrey", up=(0, 0, 1))
# the diffuser's strakes, flush with the bumper's face
for a in (0.075, 0.195):
    for sx in (1, -1):
        p0, p1 = side.P(U - a, 0.272, -0.009), side.P(U - a, 0.395, -0.009)
        d.bar((sx * p0.x, p0.y, p0.z), (sx * p1.x, p1.y, p1.z), 0.012, 0.018, "TrimGrey", (0, 1, 0), 0.003)
# the roof spoiler: the roof's line carried on over the top of the tailgate's glass (section: forward, up)
Y_SP = 1.165
zr = SG.z(0.0, Y_SP)
lip = [(Y_SP, -0.003), (Y_SP + 0.080, 0.004), (Y_SP + 0.190, -0.002), (Y_SP + 0.305, -0.022), (Y_SP + 0.307, -0.031), (Y_SP + 0.250, -0.046),
       (Y_SP + 0.205, SG.z(0.0, Y_SP + 0.205) - zr - 0.006)]
print("SPOILER roof z %.3f, body under it %.3f / %.3f, its tail at z %.3f" % (zr, SG.z(0.0, Y_SP + 0.205), SG.z(0.0, Y_SP + 0.305), zr - 0.031))
d.sweep([Vector((x, 0.0, SG.z(x, Y_SP))) for x in lin(-0.575, 0.575, 11)], [(-y, v) for y, v in lip], "CarPaint", up=(0, 0, 1))
d.rbox((-0.150, Y_SP + 0.3025, zr - 0.0305), (0.150, Y_SP + 0.3095, zr - 0.0225), "LensRedDeep", 0.002, 1)   # the third brake lamp in its trailing edge
# the aerial: a fin on the roof
fin = [(0.880, -0.004), (1.095, -0.010), (1.090, 0.024), (1.050, 0.038), (0.985, 0.028)]
zf_ = SG.z(0.0, 0.99)
d.prism([(y, zf_ + v) for y, v in fin], "Trim", (-0.018, 0.0, 0.0), (0, 1, 0), (0, 0, 1), 0.036, bevel=0.008, seg=2)
# a tailpipe each side, in the diffuser's cut-outs
for sx in (1, -1):
    cp.exhaust_tip(d, (sx * X_PIPE, Y_PIPE, Z_PIPE), r=0.038, length=0.20)
# door mirrors: a head in the body's colour on a solid black foot that grows out of the door at the glass's front corner
Lg = Geo()
mg = Geo()
zb_ = BELT(Y_MIR)
x0, x1, y0, y1, z0, z1 = X_MIRROR - 0.150, X_MIRROR, Y_MIR - 0.055, Y_MIR + 0.050, zb_ + 0.032, zb_ + 0.142
mg.rbox((x0, y0, z0), (x1, y1, z1), "CarPaint", 0.032, 3)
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
Lg.stamp(mg)
mg.bm.free()
Lg.poly([(x0 + dx + 0.022, y1 + 0.003, z0 + 0.020), (x1 - 0.020, y1 + 0.003, z0 + 0.020), (x1 - 0.020, y1 + 0.003, z1 - 0.020), (x0 + dx + 0.022, y1 + 0.003, z1 - 0.020)],
        "Mirror", (0, 1, 0))
xs_ = side.P(uy(Y_MIR), zb_ + 0.078).x - 0.006
Lg.rbox((xs_, Y_MIR - 0.046, zb_ + 0.002), (X_MIRROR - 0.085, Y_MIR + 0.038, zb_ + 0.078), "Trim", 0.014, 2)
print("MIRROR y %.3f, body x %.3f at the belt, foot from x %.3f, head x %.3f..%.3f z %.3f..%.3f" % (Y_MIR, side.P(uy(Y_MIR), zb_).x, xs_, x0 + dx, x1, z0, z1))
d.both(Lg)
Lg.bm.free()
# wipers: two in front, one on the tailgate
cp.wiper(d, SG, (0.50, sh.ycr(0, 0.50) + 0.020), (0.16, sh.ycr(0, 0.16) + 0.080), blade=0.50)
cp.wiper(d, SG, (-0.12, sh.ycr(0, 0.12) + 0.020), (-0.46, sh.ycr(0, 0.46) + 0.080), blade=0.42)
cp.wiper(d, SG, (0.0, GLASS_R[2] + 0.022), (-0.23, GLASS_R[2] - 0.022), blade=0.30)
d.to_object("body_details", body)

# ------------------------------------------------------------------ cabin
ys = list(np.arange(-0.84, 1.74, 0.2)) + [1.74]            # from behind the front wheel houses to the tail
wall = [(side.P(uy(y), BELT(y)).x - 0.035, y, BELT(y) + 0.004) for y in ys]
ZFL = 0.30
for sx in (1, -1):
    it.grid([[(sx * w[0], w[1], ZFL) for w in wall], [(sx * w[0], w[1], w[2]) for w in wall]], "Interior", (-sx, 0, 0))
it.grid([[(-w[0], w[1], ZFL) for w in wall], [(w[0], w[1], ZFL) for w in wall]], "Interior", (0, 0, 1))
w0, w1 = wall[0], wall[-1]
it.poly([(-w0[0], w0[1], ZFL), (w0[0], w0[1], ZFL), (w0[0], w0[1], w0[2]), (-w0[0], w0[1], w0[2])], "Interior", (0, 1, 0))
it.poly([(-w1[0], w1[1], ZFL), (w1[0], w1[1], ZFL), (w1[0], w1[1], w1[2]), (-w1[0], w1[1], w1[2])], "Interior", (0, -1, 0))
it.rbox((-0.46, 1.30, ZFL), (0.46, 1.74, 0.74), "Interior", 0.02)                               # the boot between the wheel houses
it.rbox((-0.66, 1.28, 0.72), (0.66, 1.74, 0.86), "Interior", 0.02)                              # ... and under its cover
cp.dashboard(it, Y_COWL + 0.08, Y_COWL + 0.40, BELT(Y_C) - 0.020, 0.70, 0.715, cluster_x=0.36)   # shallow: the front wheel houses are under its ends
cp.steering_wheel(it, (0.36, Y_COWL + 0.60, BELT(Y_C) - 0.040), tilt=20.0, r=0.175, spokes=3, column=0.22)
for sx in (1, -1):
    cp.seat(it, sx * 0.36, -0.30, 0.50, w=0.50, cushion=0.46, back_h=0.62, recline=14.0, bolster=0.05)
cp.seat(it, 0.0, 0.62, 0.52, w=0.94, cushion=0.42, back_h=0.50, recline=18.0, bench=True)     # between the wheel houses
it.rbox((-0.08, Y_COWL + 0.38, 0.29), (0.08, 0.36, 0.46), "Dash", 0.03)
cp.gear_lever(it, 0.0, -0.34, 0.46, h=0.14)
cp.rearview_mirror(it, (0.0, Y_HEAD - 0.05, 1.212))
it.to_object("body_interior", body)

# ------------------------------------------------------------------ underside: transverse engine, drive to the front
ul = Geo()
wells = []
for yc in (AXF, AXR):
    rim = [side.P(uy(yc) + RA * math.cos(math.radians(a)), WR + RA * math.sin(math.radians(a)), LIP) for a in lin(-20.0, 200.0, 41)]
    wells.append((rim, (yc, WR)))
sh.underside(ul, wells, 0.48, 0.19)
u_ = Geo()
u_.both(ul)
ul.bm.free()
u_.rbox((-0.36, AXF - 0.25, 0.105), (0.32, AXF + 0.23, 0.180), "Chassis", 0.03)                                  # sump / gearbox
u_.cyl((-0.62, AXR - 0.14, 0.235), (0.62, AXR - 0.14, 0.235), 0.034, "Chassis", 10)                    # the rear axle's beam
for sx in (1, -1):
    u_.cyl((sx * 0.25, AXF, 0.17), (sx * 0.66, AXF, WR), 0.020, "Chassis", 8)
    u_.cyl((sx * 0.47, AXF + 0.14, 0.19), (sx * 0.65, AXF, WR - 0.09), 0.024, "Chassis", 8)
    u_.cyl((sx * 0.58, AXR - 0.46, 0.22), (sx * 0.64, AXR, WR - 0.05), 0.028, "Chassis", 8)             # trailing arms
u_.tube([(0.10, AXF + 0.23, 0.135), (0.08, -0.20, 0.130), (0.0, 0.50, 0.130), (0.0, 1.56, 0.150)], 0.028, "Exhaust", 8)
u_.rbox((-0.34, 1.56, 0.115), (0.34, 1.80, 0.205), "Exhaust", 0.035)                                   # the silencer across the tail
for sx in (1, -1):
    u_.tube([(sx * 0.30, 1.74, 0.165), (sx * X_PIPE, 1.83, Z_PIPE), (sx * X_PIPE, Y_PIPE - 0.13, Z_PIPE)], 0.030, "Exhaust", 8)
u_.rbox((-0.42, 0.56, 0.105), (0.42, 1.02, 0.175), "Chassis", 0.04)                                    # tank
u_.to_object("body_under", body)

# ------------------------------------------------------------------ wheels: dark ten-spoke alloys with a bright rim, red calipers
W = 0.225
RIM = 0.232
af = cw.flange_a(W)
wheel = dict(R=WR, W=W, rim_R=RIM, N=40, rim_mat="Rim", barrel_mat="RimShade", tyre=dict(grooves=4, groove_w=0.010, bulge=0.007),
             disc=dict(r=0.162, a=af - 0.078, th=0.024), caliper=dict(mat="Caliper"),
             face=[dict(kind="spokes", n=10, r0=0.048, r1=RIM - 0.005, a0=af - 0.054, a1=af - 0.010, w0=0.026, w1=0.019, th=0.026, mat="RimShade",
                        side_mat="RimDark", curve=0.7),
                   dict(kind="ring", prof=[(af - 0.072, 0.0), (af - 0.072, 0.066), (af - 0.034, 0.066), (af - 0.034, 0.0)], mat="RimShade", N=20),
                   dict(kind="cap", r=0.030, a=af - 0.034, h=0.008, mat="RimDark", shape="flat"),
                   dict(kind="lugs", n=5, r=0.049, a=af - 0.036, mat="Rim", size=0.008, h=0.010, phase=54.0)])
cw.add_wheels(root, wheel, wheel, TRACK, TRACK, AXF, AXR)

# ------------------------------------------------------------------ z-fighting, checks, report, save
cp.finish(root, rig, NAME, OUT)
