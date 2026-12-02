"""
The family saloon ("Sedan"): an original mid-size four-door of today, three boxes - a rounded nose with slim lamps
either side of a framed grille, a bonnet with two soft lines running back to the screen pillars, a tall airy cabin
with six side windows over a bright belt moulding, a long roof, a short high boot whose lid reaches down between
the wrap-round tail lamps, one tailpipe on the left. Calm, upright, practical. Not a copy of any real car; no
lettering, no emblems, no plates. Built for Unity (ARABA_MODELI_TEKNIK.md) from designed surfaces (carskin.py), with
the details and wheels of carparts.py / carwheels.py. It takes the Kenney model's slot (same name), so the game
drives it with that car's tuning.

  blender -b --python gen_sedan.py -- <out .blend>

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

NAME = "sedan"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None

cp.reset()
cp.materials(CarPaint=((0.50, 0.47, 0.41), 0.50, 0.28),             # champagne silver
             Seat=((0.110, 0.115, 0.125), 0.0, 0.75),               # grey cloth
             TrimGrey=((0.045, 0.047, 0.050), 0.0, 0.65),
             CaliperGrey=((0.110, 0.112, 0.118), 0.3, 0.55))

# ------------------------------------------------------------------ the measures the game takes
AXF, AXR = -1.450, 1.350        # axles (wheelbase 2.80): 0.93 of nose before the front one, 1.03 of tail behind the rear
TRACK = 0.790                   # half track
WR = 0.334                      # tyre radius (215/55 R17)
RA = 0.388                      # wheel opening radius
YF, YR = -2.380, 2.380          # the bumpers' faces (the bounding box's ends)
HW = 0.915                      # half width over the rear wings
X_MIRROR = 1.000                # the mirror tips (the bounding box's width)
Y_PIPE = 2.368                  # the tailpipe's mouth
X_PIPE, Z_PIPE = 0.440, 0.247   # ... on the car's left (CarFx.ExhaustLocations: .28 across, .17 up)
UN, UT = 0.46, 0.58             # nose and tail keep their section this far from the centre line, then the corners turn
LIP = -0.012                    # the wheel openings' turned-in edge
TANR = 0.52                     # the rear window's rake (rise over run)
QTAN = 1.10                     # the quarter light's hind edge
YB = 0.20                       # the centre pillar
Y_DF, Y_DR = -0.900, 1.050      # the front door's leading edge, the rear door's hind edge above the wheel arch

# ------------------------------------------------------------------ top view: a rounded nose, all but parallel flanks,
# widest over the rear wheels, the tail drawn in a little
WID = Pchip([-2.38, -2.10, -1.45, -0.80, 0.30, 1.00, 1.35, 1.85, 2.38], [0.846, 0.884, 0.912, 0.904, 0.903, 0.911, 0.915, 0.902, 0.858])


def outline(x, y):
    k = x / HW
    y2 = y + 0.115 * k * k * smooth01((-1.97 - y) / 0.41) - 0.062 * k * k * smooth01((y - 2.06) / 0.32)
    return x * WID(clamp(y, YF, YR)) / HW, y2


G = sk.Guide([outline(p.x, p.y) for p in sk.arc_path([(0, YF), (HW, YF), (HW, YR), (0, YR)], [0.36, 0.26], 0.004)])
G.T[0], G.T[-1] = (1.0, 0.0), (-1.0, 0.0)
assert np.all(np.diff(G.P[:, 1]) > -1e-9), "outline folds back"
U = G.U
uy = G.u_of_y

# ------------------------------------------------------------------ the lines of the side view (functions of y)
ZB = Pchip([-2.42, -2.10, -1.85, -1.00, 0.90, 1.90, 2.20, 2.42], [0.165, 0.165, 0.175, 0.180, 0.180, 0.205, 0.230, 0.235])     # lower edge
ZE = Pchip([-2.55, -2.38, -2.22, -1.98, -1.70, -1.45, -1.20, -1.02, -0.85, -0.40, 0.60, 1.30, 1.62, 1.90, 2.15, 2.31, 2.50],
           [0.752, 0.765, 0.790, 0.822, 0.852, 0.875, 0.894, 0.904, 0.908, 0.910, 0.910, 0.960, 1.005, 1.028, 1.044, 1.052, 1.048])
#          the deck's edge: the bonnet rising to the scuttle, (under the cabin: out of the way), the boot lid with a lip at its end
CRN = Pchip([-2.55, -2.38, -2.10, -1.60, -1.25, -1.00, -0.75, 1.40, 1.75, 2.10, 2.50],
            [0.006, 0.010, 0.022, 0.030, 0.028, 0.022, 0.010, 0.010, 0.016, 0.018, 0.014])                                      # the crown over it
ZS = Pchip([-2.38, -1.98, -1.45, -0.70, 0.30, 1.35, 1.95, 2.38], [0.700, 0.740, 0.778, 0.802, 0.822, 0.848, 0.866, 0.872])       # shoulder crease
BELT = Pchip([-1.25, -0.90, 0.20, 1.30, 1.70, 2.40], [0.920, 0.926, 0.954, 0.984, 0.994, 1.000])                                # the foot of the glass
Z3 = Pchip([-1.98, -1.45, -0.90, 0.30, 1.00, 1.35, 2.12], [0.450, 0.450, 0.420, 0.445, 0.480, 0.480, 0.480])                    # the widest line: a crease rising along the doors
HUMP = 0.010                    # the bonnet's raised middle between two lines that open out toward the screen pillars


def hump_x(y):
    """The bonnet lines: (where the raised middle ends, where its flank has come down to the bonnet) at y."""
    x0 = lerp(0.300, 0.500, clamp((y - YF - 0.10) / 1.10, 0.0, 1.0))
    return x0, x0 + 0.085


X_HUMP = hump_x(0.0)            # ... at the scuttle (they run straight from before it)


def t_low(x, y):
    ax = abs(x)
    x0, x1 = hump_x(y)
    hump = HUMP * clamp((x1 - ax) / (x1 - x0), 0.0, 1.0) * smooth01((y - YF - 0.18) / 0.40) * (1.0 - smooth01((y - 0.20) / 0.30))
    return ZE(y) + max(0.0, CRN(y)) * (1.0 - min(ax / 0.82, 1.2) ** 2.2) + hump


def shelf(y):
    """How far the rear bumper's end stands out of the body above it (it fades out toward the rear wheel)."""
    return 0.022 * smooth01((y - 1.62) / 0.30)


def section(y, kind):
    """(z, inward offset) rows, bottom to top: 0-2 the lower body's roll (drawn in under the doors: a scallop below
    their crease), 3 the widest line, 4-5 the bumper's upper edge (a step only on the rear bumper's ends), 6 the
    shoulder crease, then - 'wing': the front wing on past the bonnet's edge; 'cabin': the shoulder leaning in to the
    belt (7) and the glass; 'deck': the rear wing rolling over into the boot lid's edge."""
    zb, e = ZB(y), shelf(y)
    s = 0.016 * smooth01((y + 0.95) / 0.25) * (1.0 - smooth01((y - 0.75) / 0.25))
    rows = [(zb, 0.052 + s), (zb + 0.038, 0.026 + 1.2 * s), (zb + 0.115, 0.009 + 1.3 * s), (Z3(y), 0.000), (0.595, 0.002), (0.645, 0.005 + e)]
    if kind == "cabin":
        z7, a7 = BELT(y), 0.054 + 0.6 * e
        return rows + [(ZS(y), 0.014 + e), (z7, a7), (z7 + 0.19, a7 + 0.082), (z7 + 0.40, a7 + 0.188), (z7 + 0.62, a7 + 0.312)]
    ze = ZE(y)
    if kind == "wing":
        return rows + [(min(ZS(y), ze - 0.075), 0.012), (ze - 0.022, 0.032), (ze + 0.030, 0.062), (ze + 0.14, 0.17), (ze + 0.36, 0.44)]
    return rows + [(ZS(y), 0.014 + e), (ze - 0.022, 0.050 + 0.5 * e), (ze + 0.030, 0.082 + 0.5 * e), (ze + 0.14, 0.19), (ze + 0.36, 0.46)]


# nose and tail, row for row at the heights of the sides' rows. Nose: an upright bumper, the face with the grille and
# the lamps leaning back into the bonnet's leading edge. Tail: the bumper (3), a shelf on top of it (4-5), the upright
# panel with the lamps, rolling over into the boot lid's lip.
NOSE = [(0.165, 0.055), (0.205, 0.026), (0.290, 0.008), (0.440, 0.000), (0.580, 0.004), (0.670, 0.014), (0.745, 0.032), (0.782, 0.056),
        (0.830, 0.125), (0.950, 0.380), (1.200, 0.900)]
TAIL = [(0.235, 0.055), (0.275, 0.028), (0.355, 0.010), (0.480, 0.000), (0.595, 0.003), (0.645, 0.027), (0.872, 0.040), (1.026, 0.058),
        (1.078, 0.090), (1.190, 0.220), (1.410, 0.600)]
Y_S0, Y_S1 = -2.02, 2.12                # the first and the last section of the side
Y_W, Y_C = -1.08, -0.95                 # the last section of the front wing, the first of the cabin (at the screen pillar's foot)
Y_P, Y_D = 1.50, 1.92                   # the last section of the cabin (the rear pillar), the first of the rear wing
SECT = [(Y_S0, "wing"), (-1.74, "wing"), (AXF, "wing"), (-1.22, "wing"), (Y_W, "wing"), (Y_C, "cabin"), (-0.50, "cabin"), (0.05, "cabin"),
        (0.45, "cabin"), (0.85, "cabin"), (1.20, "cabin"), (Y_P, "cabin"), (Y_D, "deck"), (Y_S1, "deck")]
ENDS = [(0.0, 0.0), (uy(1.55), 0.0), (uy(1.85), 1.0), (U, 1.0)]
side = sk.Side(G, [(0.0, NOSE), (UN, NOSE)] + [(uy(y), section(y, k)) for y, k in SECT] + [(U - UT, TAIL), (U, TAIL)],
               kinks={3: [(0.0, 0.0), (uy(-0.95), 0.0), (uy(-0.70), 0.9), (uy(0.80), 0.9), (uy(1.05), 0.0), (U, 0.0)],
                      4: ENDS, 5: ENDS,
                      6: [(0.0, 0.0), (UN, 0.0), (uy(Y_S0), 0.5), (uy(AXF), 0.9), (uy(Y_S1), 0.9), (U - UT, 0.0), (U, 0.0)],
                      7: [(0.0, 0.0), (uy(Y_W), 0.0), (uy(Y_C), 1.0), (uy(1.40), 1.0), (uy(1.62), 0.0), (U, 0.0)]})

# ------------------------------------------------------------------ the canopy: the screen from behind the front wheels, a
# long roof that is highest over the front seats, the rear window down to the boot lid
ZP = sk.profile([(-2.10, 0.384), (-0.30, 1.392), (0.20, 1.461), (1.08, 1.412), (2.40, 1.412 - TANR * 1.32)], [0.45, 3.0, 0.40])
CROWN = Pchip([-1.00, 1.00, 1.80, 2.40], [0.075, 0.075, 0.055, 0.055])       # the roof's crown; the rear window is flatter across


def t_can(x, y):
    k = (abs(x) / 0.80) ** 2
    wf = 1.0 - smooth01((y + 0.40) / 0.55)          # the windscreen: swept back toward the pillars
    wr = smooth01((y - 0.62) / 0.50)                # the rear window: wrapped forward a little
    return ZP(y - 0.160 * k * wf + 0.070 * k * wr) - CROWN(y) * x * x


# ------------------------------------------------------------------ the shell
UR_LID = 0.720                  # where the boot lid's shut line comes over the tail's edge (from the centre line)
SETBACK = Pchip([0.0, UN, uy(Y_S0), uy(AXF), uy(-1.20), uy(-0.98), uy(-0.55), uy(0.30), uy(1.10), uy(1.50), uy(1.80), uy(Y_S1), U - UT, U],
                [0.028, 0.030, 0.038, 0.042, 0.036, 0.028, 0.030, 0.034, 0.034, 0.036, 0.040, 0.036, 0.024, 0.022])
ZROWS = [0.22, 0.26, 0.31, 0.37, 0.43, 0.49, 0.55, 0.61, 0.67, 0.73, 0.79, 0.85, 0.91, 0.97, 1.03, 1.09, 1.15, 1.21, 1.27, 1.33, 1.39]
sh = sk.Shell(side, t_low, t_can, sk.stations(G, 0.075, 0.032, at=(UN, U - UT)), SETBACK, k=3, cuts=[(U - UR_LID, 0.008)], zrows=ZROWS,
              top_w=0.95, crease_x=(X_HUMP, ()))
Y_COWL, Y_BACK = sh.feet                # where the screens stand on the centre line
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
    return min(BELT(y) - 0.020, zt(y) - 0.016)


for y in lin(-2.3, 2.3, 24):
    print("LINE y %6.2f  edge z %.3f  half width %.3f  belt %.3f" % (y, zt(y), side.P(uy(y), 0.5).x, BELT(y)))
print("NOSE top z %.3f  TAIL top z %.3f  cowl y %.3f  rear window's foot y %.3f" % (sh.z_top(0.0), sh.z_top(U), Y_COWL, Y_BACK))
print("EDGE nose  " + "  ".join("%.2f:%.3f" % (u, sh.z_top(u)) for u in lin(0.0, 1.4, 15)))
print("EDGE tail  " + "  ".join("%.2f:%.3f" % (a, sh.z_top(U - a)) for a in lin(0.0, 1.3, 14)))
Y_DLO = scan(lambda y: zt(y) - 0.020 - BELT(y) > 0.016, -1.15, 0.0)                     # where the windows' band starts under the screen pillar
Y_GA = scan(lambda y: zt(y) - 0.046 - BELT(y) - 0.022 > 0.045, -1.15, 0.0)             # ... and the front door's glass
Y_QE = scan(lambda y: zt(y) - 0.046 - BELT(y) - 0.022 < 0.075, 1.20, 1.90)             # where the quarter light ends under the rear pillar
Y_QR = Y_QE + 0.060                                                                     # ... its raked hind edge's foot
Y_MIR = Y_GA - 0.010                                                                    # the door mirror stands at the glass's front corner
V = sh.z_top(0.0) - 0.020                                                               # the upper edge of the grille and of the lamps
A_PIPE = U - G.u_rear(X_PIPE)                                                           # the tailpipe on the tail (from its centre line)
A_TIP = 1.120                                                                           # the tail lamps' tips, round the corners
print("WINDOWS band from y %.3f, glass from y %.3f, quarter light to y %.3f; nose band top z %.3f; lamp tip y %.3f; pipe at a %.3f" % (
    Y_DLO, Y_GA, Y_QE, V, G.at(U - A_TIP)[1], A_PIPE))

# ------------------------------------------------------------------ head lamps (carheadlamps.py): long soft units from
# beside the grille round the corners into the wings - the upper edge under the bonnet's, the lower one rising in one
# sweep to a rounded tip; the inner edge leans with the grille's side. In each: a round reflector and a projector, a
# light guide along the whole lower edge, the turn lamp along the upper edge of the outer half.
HL_U0, HL_U1, HL_LEAN = 0.368, 1.130, 0.20


def hl_top(u):
    return sh.z_top(u) - 0.022


def hl_bot(u):
    return 0.620 + 0.050 * smooth01((u - 0.50) / 0.50) + 0.070 * smooth01((u - 0.95) / 0.20)


def hl_outline(n=26):
    z0 = hl_top(HL_U0)
    pts = [(u + HL_LEAN * (z0 - z) * (1.0 - smooth01((u - HL_U0) / 0.12)), z) for u, z in hl.band(HL_U0, HL_U1, hl_bot, hl_top, n)]
    rr = [0.0] * (2 * n)
    rr[0], rr[n - 1], rr[n], rr[2 * n - 1] = 0.030, 0.014, 0.014, 0.020
    return sk.round_poly(pts, rr, 4)


HL = hl.Unit(side, hl_outline(), depth=lambda u, z: lerp(0.068, 0.024, smooth01((u - 0.80) / 0.30)), name=NAME)
HL.reflector(0.480, hl_bot(0.480) + 0.076, w=0.080, flange=0.005, depth=0.040)
HL.projector(0.592, hl_bot(0.592) + 0.076, r=0.030, ring=0.009)
HL.guide([(u, hl_bot(u) + 0.018) for u in np.linspace(0.425, 1.085, 16)], width=0.018, taper=lambda t: lerp(1.0, 0.55, smooth01((t - 0.55) / 0.45)))
HL.guide([(u, hl_top(u) - 0.018) for u in np.linspace(0.700, 1.020, 8)], width=0.014, mat="LensAmber", tag="TurnFront")

# ------------------------------------------------------------------ tail lamps (cartaillamps.py): round the corners,
# split by the boot lid's shut line into a unit on the wing and one on the lid. A red light guide runs along the top of
# both; on the wing the amber turn lamp below it and ribbed red optics toward the tip, on the lid the white reverse
# lamp at the inner end and a ribbed red field beside it.
def tl_edge(a):
    return sh.z_top(U - a)


def tl_hi(a):
    return min(0.944 - 0.014 * smooth01((a - 0.70) / 0.38), tl_edge(a) - 0.030)            # the lamps' upper edge


def tl_lo(a):
    return 0.838 + 0.042 * smooth01((a - 0.66) / 0.44)                                    # ... the lower one rises to the tip


def tl_band(a0, a1, f0, f1, n=14, r=(0.008, 0.008, 0.008, 0.008)):
    """An outline on the tail between z = f0(a) and z = f1(a) from a0 to a1 (distance from the tail's centre line),
    corners rounded by r (inner foot, outer foot, outer top, inner top)."""
    aa = np.linspace(a0, a1, n)
    pts = tp([(a, f0(a)) for a in aa] + [(a, f1(a)) for a in aa[::-1]])
    rr = [0.0] * (2 * n)
    rr[0], rr[n - 1], rr[n], rr[2 * n - 1] = r
    return [(p.x, p.y) for p in sk.round_poly(pts, rr, 3)]


TL_LID0, TL_LID1, TL_W0 = 0.306, UR_LID - 0.016, UR_LID + 0.020                          # either side of the shut line
TLW = tl.Unit(side, tl_band(TL_W0, A_TIP, tl_lo, tl_hi, 16, (0.006, 0.010, 0.022, 0.006)), depth=lambda u, z: lerp(0.050, 0.026, smooth01((U - u - 0.85) / 0.25)),
              name=NAME + "_wing")
TLW.bar(tp([(a, tl_hi(a) - 0.017) for a in np.linspace(TL_W0 + 0.014, A_TIP - 0.040, 12)]), width=0.012,
        taper=lambda t: lerp(1.0, 0.6, smooth01((t - 0.6) / 0.4)))
TLW.block(tl_band(TL_W0 + 0.016, 0.940, lambda a: tl_lo(a) + 0.010, lambda a: tl_lo(a) + 0.042, 8, (0.004,) * 4), mat="LensAmber", tag="TurnRear")
TLW.louvres(tl_band(0.958, A_TIP - 0.050, lambda a: tl_lo(a) + 0.008, lambda a: tl_hi(a) - 0.032, 8, (0.003,) * 4), pitch=0.009)
TLL = tl.Unit(side, tl_band(TL_LID0, TL_LID1, tl_lo, tl_hi, 10, (0.010, 0.006, 0.006, 0.010)), depth=0.046, name=NAME + "_lid")
TLL.bar(tp([(a, tl_hi(a) - 0.017) for a in np.linspace(TL_LID0 + 0.016, TL_LID1 - 0.014, 10)]), width=0.012)
TLL.block(tl_band(TL_LID0 + 0.016, 0.478, lambda a: tl_lo(a) + 0.010, lambda a: tl_lo(a) + 0.048, 6, (0.004,) * 4), mat="LensWhite", tag="Reverse")
TLL.louvres(tl_band(0.494, TL_LID1 - 0.014, lambda a: tl_lo(a) + 0.008, lambda a: tl_hi(a) - 0.032, 6, (0.003,) * 4), pitch=0.009)
TAIL_UNITS = [TLW, TLL]
HANDLES = ((YB - 0.240, YB - 0.050), (Y_DR - 0.250, Y_DR - 0.060))                      # the door handles (y0, y1)


def handle_z(y):
    return BELT(y) - 0.088


def grille_u(z):
    """The grille's half width at z."""
    return lerp(0.250, 0.345, (z - 0.492) / 0.108) if z < 0.600 else lerp(0.345, 0.320, (z - 0.600) / (V - 0.604))


def side_regions(left):
    R, L = [], []
    us, zf = sh.us, side.zf
    # ---- creases: the rear bumper's upper edge round the corners, the doors' lower crease, the shoulder line from the
    # head lamps' tips to the tail lamps' (the belt is the lower edge of the windows' band)
    for k in (4, 5):
        L.append(Line([(u, zf[k](u)) for u in us if u >= uy(1.80)], sharp=True, step=0.3))
    L.append(Line([(u, zf[3](u)) for u in us if uy(-0.74) <= u <= uy(0.84)], sharp=True, step=0.3))
    L.append(Line([(u, zf[6](u)) for u in us if uy(-1.80) <= u <= U - A_TIP - 0.05 and sh.z_top(u) > zf[6](u) + 0.03], sharp=True, step=0.3))
    # ---- the dark lower edge round the whole car, the sills' dark insert, a bright strip along the doors
    lo = [(u, zf[0](u) + 0.004) for u in us]
    hi = [(u, zf[1](u) + 0.014) for u in us]
    R.append(Region([(-0.1, lo[0][1])] + lo + [(U + 0.1, lo[-1][1]), (U + 0.1, hi[-1][1])] + hi[::-1] + [(-0.1, hi[0][1])],
                    level=None, mat="Trim", step=0.2, name="blade"))
    ys = list(np.linspace(AXF + RA + 0.10, AXR - RA - 0.10, 12))
    R.append(Region(SV([(y, ZB(y) - 0.02) for y in ys] + [(y, ZB(y) + 0.078) for y in reversed(ys)]), level=0.008, ramp=0.008, mat="Trim",
                    ramp_mat="Trim", step=0.2, name="skirt"))
    R.append(Region(SV(sk.rrect(Y_DF + 0.060, 0.338, AXR - RA - 0.085, 0.354, 0.006)), level=0.004, ramp=0.003, mat="Chrome", step=0.2, name="strip"))
    # ---- wheel openings: the wings drawn out a little round them, the edge turned in
    for uc in (uAF, uAR):
        R.append(Region(sk.ring((uc, WR), RA + 0.066, 44, -40, 220), inner=sk.ring((uc, WR), RA + 0.026, 44, -40, 220), level=0.007,
                        sharp=(False, False), step=0.2, name="flare"))
        R.append(Region(sk.ring((uc, WR), RA + 0.014, 44, -40, 220), inner=sk.ring((uc, WR), RA, 44, -40, 220), level=LIP, hole=True,
                        step=0.2, name="arch"))
    # ---- nose: the head lamps' openings (carheadlamps) either side of a framed grille; below, one wide intake and a
    # slot in each corner
    R += HL.regions()
    grille = [(p.x, p.y) for p in sk.round_poly([(-0.30, 0.492), (0.250, 0.492), (0.345, 0.600), (0.320, V - 0.004), (-0.30, V - 0.004)],
                                                [0.0, 0.030, 0.035, 0.030, 0.0], 4)]
    R.append(Region(sk.offset_poly(grille, 0.012), level=0.003, ramp=0.003, mat="Chrome", ramp_mat="Chrome", name="surround"))
    R.append(Region(grille, level=-0.026, ramp=0.012, mat="GrilleDark", ramp_mat="ChromeDark", name="grille"))
    R.append(Region(sk.round_poly([(-0.30, 0.240), (0.600, 0.240), (0.520, 0.395), (-0.30, 0.395)], 0.035, 4), level=-0.036, ramp=0.014,
                    mat="GrilleDark", ramp_mat="Trim", name="intake"))
    R.append(Region(sk.round_poly([(0.690, 0.266), (0.935, 0.304), (0.935, 0.374), (0.690, 0.362)], 0.016, 3), level=-0.016, ramp=0.008,
                    mat="Trim", ramp_mat="Trim", name="slot"))
    R.append(Region(sk.round_poly([(0.732, 0.318), (0.895, 0.336), (0.895, 0.354), (0.732, 0.340)], 0.006, 2), level=-0.012, ramp=0.003,
                    mat="LensClear", ramp_mat="ChromeDark", name="fog"))
    # ---- tail: lamps round the corners, crossed by the boot lid's shut line (brake along the top; turn and reverse
    # below), a bright strip between them across the lid; the dark valance with a cut-out for the pipe; a reflector in
    # each corner of the bumper
    for un in TAIL_UNITS:
        R += un.regions()
    R.append(Region(tr(-0.20, 0.906, 0.284, 0.926, 0.005), level=0.004, ramp=0.003, mat="Chrome", ramp_mat="Chrome", name="garnish"))
    R.append(Region(tp(sk.round_poly([(-0.20, 0.243), (0.720, 0.243), (0.650, 0.405), (-0.20, 0.405)], 0.03, 3)), level=-0.005, ramp=0.006,
                    mat="Trim", ramp_mat="Trim", name="valance"))
    if left:
        R.append(Region(tr(A_PIPE - 0.085, 0.04, A_PIPE + 0.085, 0.328, 0.03), level=-0.022, ramp=0.008, hole=True, ramp_mat="TrimGrey", name="pipe"))
    R.append(Region(tr(0.740, 0.452, 0.930, 0.476, 0.005), level=0.001, ramp=0.002, mat="LensRedDeep", ramp_mat="Trim", name="reflector"))
    # ---- windows: one dark band along the flank with a bright moulding along the belt; door, door and quarter light
    R.append(Region(SV(pane(Y_DLO, Y_QE + 0.040, -0.008, 0.020, Y_QR + 0.050, r=0.0)), level=-0.003, ramp=0.003, mat="Trim", ramp_mat="Trim", name="dlo"))
    R.append(Region(sk.strip([(uy(y), BELT(y) + 0.006) for y in np.linspace(Y_GA - 0.030, Y_QE + 0.025, 32)], 0.014), level=0.0015, ramp=0.0015,
                    mat="Chrome", ramp_mat="Chrome", step=0.2, name="belt"))
    for nm, a, b, rake in (("glass_a", Y_GA, YB - 0.038, None), ("glass_b", YB + 0.038, Y_DR - 0.030, None), ("glass_c", Y_DR + 0.035, Y_QE, Y_QR)):
        R.append(Region(SV(pane(a, b, 0.022, 0.046, rake)), level=-0.006, ramp=0.003, mat="Glass", ramp_mat="Rubber", name=nm))
    # ---- the pull handles' recesses
    for a, b in HANDLES:
        zh = handle_z(0.5 * (a + b))
        R.append(Region(SV(sk.rrect(a, zh - 0.027, b, zh + 0.027, 0.012)), level=-0.011, ramp=0.008, mat="Trim", ramp_mat="CarPaint", name="recess"))
    # ---- shut lines, over the rest: the doors (the rear one's hind edge round the wheel arch), the filler flap
    # (right), the boot lid (over the tail's edge, down through the lamps to the bumper and across)
    GR, GL = [], []
    RD = RA + 0.045
    arc = [(AXR + RD * math.cos(math.radians(a)), WR + RD * math.sin(math.radians(a))) for a in np.arange(177.0, 149.0, -3.0)]
    top = [(y, belt_run(y)) for y in np.linspace(Y_DR, Y_DF, 25)]
    C = sk.round_poly([(Y_DF, 0.300), (AXR - RD, 0.300)] + arc + [(Y_DR, arc[-1][1] + 0.075)] + top,
                      [0.04, 0.03] + [0] * len(arc) + [0.05, 0.03] + [0] * (len(top) - 2) + [0.03], 3)
    paths = [(SV(C), True), (SV([(YB, 0.300), (YB, belt_run(YB))]), False)]
    if not left:
        paths.append((SV(sk.rrect(1.675, 0.728, 1.795, 0.833, 0.02)), True))
    for path, closed in paths:
        rg, ln = sk.groove(path, closed=closed)
        GR += rg
        GL += ln
    (a0, a1), _ = sh.cut_ends(0)
    um = 0.5 * (a0[0] + a1[0])
    rg, ln = sk.groove(sk.round_poly([(um, 0.5 * (a0[1] + a1[1])), (um, 0.676), (U + 0.2, 0.676)], [0, 0.04, 0], 3, closed=False), start=(a0, a1))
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


Y_HEAD = -0.440                 # the windscreen's upper edge on the centre line
Y_REAR = 1.175                  # the rear window's upper edge on the centre line


def top_regions():
    R, L = [], []
    B, iA = sh.B, sh.us.index(sh.kinks[0])
    for c in sh.creases:
        L.append(Line(c, sharp=True, step=0.2))
    # ---- bonnet: its shut line, the two lines of its raised middle, the dark scuttle panel
    hood = [tuple(p) for p in sk.offset_line(B[:iA + 1], -0.035) if p[1] < sh.ycr(0, p[0]) - 0.13]
    k = len(hood)
    hood += [(x, sh.ycr(0, x) - 0.095) for x in np.linspace(hood[-1][0], 0.0, 8)]
    hood = sym([(p.x, p.y) for p in sk.round_poly(hood, [0.0] * k + [0.05] + [0.0] * 7, 4, closed=False)])
    rg, ln = sk.gap(hood, [hood])
    R += rg
    L += ln
    for j in (0, 1):
        for s in (1, -1):
            L.append(Line([(s * hump_x(y)[j], y) for y in np.arange(YF + 0.42, sh.ycr(0, X_HUMP[j]) - 0.125, 0.07)], step=0.2))
    xc = B[iA][0] - 0.06
    R.append(Region(sym([(x, sh.ycr(0, x) - 0.080) for x in np.linspace(0, xc, 8)] + [(x, sh.ycr(0, x) - 0.008) for x in np.linspace(xc, 0, 8)]),
                    level=-0.003, ramp=0.003, mat="Trim", ramp_mat="Trim", name="scuttle"))
    # ---- screens in rubber: the windscreen; the rear window
    for nm, g in (("glass_front", screen(lambda x: sh.ycr(0, x) + 0.030, lambda x: Y_HEAD + 0.16 * (x / 0.8) ** 2, lambda y: sh.xB(y) - 0.045)),
                  ("glass_rear", screen(lambda x: sh.ycr(1, x) - 0.032, lambda x: Y_REAR - 0.07 * (x / 0.8) ** 2, lambda y: sh.xB(y) - 0.052))):
        R.append(Region(sk.offset_poly(g, 0.016), mat="Rubber", name=nm + "_seal"))
        R.append(Region(g, level=-0.004, ramp=0.003, mat="Glass", ramp_mat="Rubber", name=nm))
    # ---- roof: the mouldings along its edges, the sunroof
    R.append(Region(sk.strip([(sh.xB(y) - 0.050, y) for y in np.linspace(-0.25, 1.02, 14)], 0.012), level=-0.002, ramp=0.002, mat="Trim", ramp_mat="Trim", name="moulding"))
    sun = sk.rrect(-0.38, -0.16, 0.38, 0.40, 0.07, 4)
    rg, ln = sk.gap(sun, [sun], width=0.007, depth=0.005)
    R += rg
    L += ln
    # ---- boot lid: its shut line runs behind the rear window and back along the wings to the deck's edge
    _, (b0, b1) = sh.cut_ends(0)
    xf = 0.6
    for _ in range(8):
        xf = sh.xB(sh.ycr(1, xf) + 0.075) - 0.085
    front = [(x, sh.ycr(1, x) + 0.075) for x in np.linspace(xf, 0.0, 8)]
    path = sk.round_poly([(0.5 * (b0[0] + b1[0]), 0.5 * (b0[1] + b1[1]))] + front + [(-front[-2][0], front[-2][1])], [0, 0.06] + [0] * len(front), 4, closed=False)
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
HL.build(rig)                           # the head lamp units and their LampRig shells (Headlight, TurnFront)
TL_OBJS = tl.build(TAIL_UNITS, rig)     # ... the tail lamps' (Brake, TurnRear, Reverse)
it = Geo()
sh.lining(it, lambda y: BELT(y) - 0.030, Y_COWL - 0.12, Y_BACK + 0.10)       # down behind the tub's cappings
PANES = [("glass_front", "LR", "body_glass_front"), ("glass_rear", "LR", "body_glass_rear"), ("glass_a", "L", "body_glass_L1"),
         ("glass_b", "L", "body_glass_L2"), ("glass_c", "L", "body_glass_L3"), ("glass_a", "R", "body_glass_R1"),
         ("glass_b", "R", "body_glass_R2"), ("glass_c", "R", "body_glass_R3")]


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
HL.attach(body)
tl.attach(TL_OBJS, body)
SG = cp.Surf(body, *panes)


def across(pts):
    """A path across the car from its mirror image to itself (pts: the left half, from the centre line outward)."""
    return [Vector((-p.x, p.y, p.z)) for p in reversed(pts[1:])] + list(pts)


# ------------------------------------------------------------------ details
d = Geo()
# slats in the grille and in the intake
for z in np.linspace(0.532, V - 0.040, 5):
    u1 = grille_u(z) - 0.022
    d.sweep(across([side.P(u, z, -0.015) for u in np.linspace(0.0, u1, 5)]), [(-0.005, -0.0045), (0.005, -0.0045), (0.005, 0.0045), (-0.005, 0.0045)],
            "ChromeDark", up=(0, 0, 1))
BAR = [(-0.005, -0.004), (0.005, -0.004), (0.005, 0.004), (-0.005, 0.004)]
for z in (0.292, 0.342):
    u1 = lerp(0.600, 0.520, (z - 0.240) / 0.155) - 0.034
    d.sweep(across([side.P(u, z, -0.024) for u in np.linspace(0.0, u1, 8)]), BAR, "TrimGrey", up=(0, 0, 1))
# the aerial: a fin at the roof's end
fin = [(0.830, -0.004), (1.035, -0.010), (1.030, 0.022), (0.990, 0.036), (0.930, 0.027)]
zf_ = SG.z(0.0, 0.935)
d.prism([(y, zf_ + v) for y, v in fin], "Trim", (-0.018, 0.0, 0.0), (0, 1, 0), (0, 0, 1), 0.036, bevel=0.008, seg=2)
# the tailpipe (the car's left), in the valance's cut-out
cp.exhaust_tip(d, (X_PIPE, Y_PIPE, Z_PIPE), r=0.034, length=0.20)
# flanks (built for the car's left, mirrored): pull handles in the body's colour over their recesses; door mirrors - a
# head in the body's colour on a black foot that grows out of the door at the glass's front corner
Lg = Geo()
GRIP = [(p.x, p.y) for p in sk.round_poly([(-0.006, -0.011), (0.006, -0.011), (0.006, 0.011), (-0.006, 0.011)], 0.004, 2)]
for a, b in HANDLES:
    zh = handle_z(0.5 * (a + b))
    ys = [a + 0.010, a + 0.030] + list(np.linspace(a + 0.045, b - 0.045, 4)) + [b - 0.030, b - 0.010]
    lf = [-0.008, 0.008] + [0.012] * 4 + [0.008, -0.008]
    fs = Lg.sweep([side.P(uy(y), zh, l) for y, l in zip(ys, lf)], GRIP, "CarPaint", up=(0, 0, 1))
    Lg.shade(50, fs)
mg = Geo()
zb_ = BELT(Y_MIR)
x0, x1, y0, y1, z0, z1 = X_MIRROR - 0.155, X_MIRROR, Y_MIR - 0.055, Y_MIR + 0.050, zb_ + 0.030, zb_ + 0.142
mg.rbox((x0, y0, z0), (x1, y1, z1), "CarPaint", 0.034, 3)
cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
for v in mg.bm.verts:
    t = clamp((v.co.y - y0) / (y1 - y0), 0.0, 1.0)
    sc = lerp(0.70, 1.0, t ** 0.5)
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
Lg.rbox((xs_, Y_MIR - 0.046, zb_ + 0.002), (X_MIRROR - 0.090, Y_MIR + 0.038, zb_ + 0.078), "Trim", 0.014, 2)
print("MIRROR y %.3f, body x %.3f at the belt, foot from x %.3f, head x %.3f..%.3f z %.3f..%.3f" % (Y_MIR, side.P(uy(Y_MIR), zb_).x, xs_, x0 + dx, x1, z0, z1))
d.both(Lg)
Lg.bm.free()
# wipers, parked along the scuttle
cp.wiper(d, SG, (0.52, sh.ycr(0, 0.52) + 0.020), (0.17, sh.ycr(0, 0.17) + 0.085), blade=0.52)
cp.wiper(d, SG, (-0.10, sh.ycr(0, 0.10) + 0.020), (-0.45, sh.ycr(0, 0.45) + 0.085), blade=0.44)
d.to_object("body_details", body)

# ------------------------------------------------------------------ cabin: a tub under the belt (stepped in over the rear
# wheel houses), capped up to the skin under the glass; the parcel shelf up to the rear window's foot
X_WELL = 0.600                                              # the rear wheel houses' inner faces
XN = X_WELL - 0.012                                         # ... the tub between them
Y_T0, Y_STEP, Y_WALL = -1.045, AXR - RA - 0.030, 1.360      # the tub's front, where the wheel houses begin, the boot's bulkhead
ZFL, Z_STEP = 0.30, WR + RA + 0.040                         # the floor, the wheel houses' tops


def wall_at(y, x=None):
    """The tub's wall at y: (x, the height of its upper edge - under the belt, and under the skin where that is lower)."""
    xw = side.P(uy(min(y, 1.70)), BELT(y)).x - 0.035 if x is None else x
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
            (xa, ya, za), (xb, yb, zb_) = pts[i], pts[i + 1]
            if za > zs[i] + 1e-4 or zb_ > zs[i + 1] + 1e-4:
                it.grid([[(sx * xa, ya, zs[i]), (sx * xb, yb, zs[i + 1])], [(sx * xa, ya, za), (sx * xb, yb, zb_)]], "Interior", (-sx, 0, 0))
            ca, cb = caps[i], caps[i + 1]
            if ca[1] > za + 1e-4 or cb[1] > zb_ + 1e-4:
                it.grid([[(sx * xa, ya, za), (sx * xb, yb, zb_)], [(sx * ca[0], ya, ca[1]), (sx * cb[0], yb, cb[1])]], "Interior", (0, 0, 1))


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
ZSH = w_b[-1][2] - 0.030                                    # the parcel shelf at the bulkhead
it.poly([(-XN, Y_WALL, ZFL), (XN, Y_WALL, ZFL), (XN, Y_WALL, Z_STEP), (-XN, Y_WALL, Z_STEP)], "Interior", (0, -1, 0))
it.poly([(-XS, Y_WALL, Z_STEP), (XS, Y_WALL, Z_STEP), (XS, Y_WALL, ZSH), (-XS, Y_WALL, ZSH)], "Interior", (0, -1, 0))


def shelf_pt(x, t):
    ye = sh.ycr(1, x) + 0.022                               # just behind the rear window's foot, up under the boot lid
    y = lerp(Y_WALL, ye, t)
    return (x, y, lerp(ZSH, sh.top.z(x, ye) - 0.007, t * t))


TS = lin(0.0, 1.0, 6)
it.grid([[shelf_pt(c * XS, t) for c in lin(-1.0, 1.0, 9)] for t in TS], "Interior", (0, 0, 1))
edge_ = [shelf_pt(XS, t) for t in TS]
walls([(x, y, max(z, wall_at(y, XS)[1])) for x, y, z in edge_], [z for x, y, z in edge_])
ZD = BELT(Y_C) - 0.035                                      # the dashboard's top: under the scuttle at its ends
cp.dashboard(it, Y_COWL + 0.10, Y_COWL + 0.42, ZD, 0.76, 0.700, cluster_x=0.37)
xs = lin(-w_a[0][0], w_a[0][0], 13)                         # the dashboard's top carried forward, up under the scuttle
it.grid([[(x, sh.ycr(0, x) - 0.060, t_low(x, sh.ycr(0, x) - 0.060) - 0.008) for x in xs], [(x, sh.ycr(0, x) - 0.020, t_low(x, sh.ycr(0, x) - 0.020) - 0.030) for x in xs],
         [(x, Y_COWL + 0.115, ZD - 0.012) for x in xs]], "Dash", (0, 0, 1))
cp.steering_wheel(it, (0.37, Y_COWL + 0.62, ZD - 0.025), tilt=22.0, r=0.180, spokes=3, column=0.24)
Y_SEAT = Y_COWL + 0.83
for sx in (1, -1):
    cp.seat(it, sx * 0.37, Y_SEAT, 0.50, w=0.50, cushion=0.48, back_h=0.62, recline=16.0, bolster=0.04)
cp.seat(it, 0.0, 0.70, 0.50, w=1.15, cushion=0.46, back_h=0.54, recline=22.0, bench=True)      # between the wheel houses
it.rbox((-0.085, Y_COWL + 0.40, 0.29), (0.085, Y_SEAT + 0.52, 0.47), "Dash", 0.03)             # the tunnel console
cp.gear_lever(it, 0.0, Y_SEAT + 0.02, 0.47, h=0.13)
cp.rearview_mirror(it, (0.0, Y_HEAD - 0.05, SG.z(0.0, Y_HEAD - 0.05) - 0.085))
it.to_object("body_interior", body)

# ------------------------------------------------------------------ underside: transverse engine, drive to the front
ul = Geo()
X_IN, Z_IN = 0.48, 0.19                                     # the front wheel houses' inner faces (room to steer), the floor between the wheels
rims = [[side.P(uy(yc) + RA * math.cos(math.radians(a)), WR + RA * math.sin(math.radians(a)), LIP) for a in lin(-20.0, 200.0, 41)] for yc in (AXF, AXR)]
for i, u in enumerate(sh.us):                              # the floor's edge behind the valance's cut-out (no rim there)
    if sh.floor_pts[i] is None and u > uAR + 0.6:
        sh.floor_pts[i] = side.P(u, side.zbot(u)) + Vector((0.0, -0.075, -0.040))
sh.underside(ul, [(rims[0], (AXF, WR))], X_IN, Z_IN)
back = [(X_WELL, p[1], p[2]) for p in rims[1]]             # the rear ones are shallower: the seat sits between them
ul.grid([rims[1], back], "Underbody", lambda c: Vector((0.0, AXR - c.y, WR - c.z)))
ul.poly(back, "Underbody", (1, 0, 0), smooth=False)
ul.poly([(X_IN, AXR - 0.37, Z_IN), (X_WELL, AXR - 0.37, Z_IN), (X_WELL, AXR + 0.37, Z_IN), (X_IN, AXR + 0.37, Z_IN)], "Underbody", (0, 0, -1))
u_ = Geo()
u_.both(ul)
ul.bm.free()
u_.rbox((-0.38, AXF - 0.27, 0.110), (0.34, AXF + 0.25, 0.185), "Chassis", 0.03)                        # sump / gearbox
u_.rbox((-0.54, AXF + 0.20, 0.135), (0.54, AXF + 0.30, 0.200), "Chassis", 0.02)                        # front subframe
u_.cyl((-0.64, AXR - 0.12, 0.240), (0.64, AXR - 0.12, 0.240), 0.034, "Chassis", 10)                    # the rear axle's beam
for sx in (1, -1):
    u_.cyl((sx * 0.26, AXF, 0.18), (sx * 0.68, AXF, WR), 0.020, "Chassis", 8)                          # drive shafts
    u_.cyl((sx * 0.48, AXF + 0.15, 0.19), (sx * 0.67, AXF, WR - 0.09), 0.024, "Chassis", 8)            # lower arms
    u_.cyl((sx * 0.60, AXR - 0.48, 0.22), (sx * 0.66, AXR, WR - 0.05), 0.028, "Chassis", 8)            # trailing arms
u_.tube([(0.10, AXF + 0.25, 0.140), (0.08, -0.40, 0.135), (0.0, 0.40, 0.135), (0.0, 1.00, 0.140), (0.16, 1.62, 0.160)], 0.028, "Exhaust", 8)
u_.rbox((-0.26, 0.05, 0.105), (0.26, 0.50, 0.170), "Exhaust", 0.04)                                    # the middle silencer
u_.rbox((0.06, 1.62, 0.120), (0.66, 1.98, 0.225), "Exhaust", 0.045)                                    # the rear silencer, across the tail
u_.tube([(X_PIPE, 1.94, 0.185), (X_PIPE, 2.06, Z_PIPE), (X_PIPE, Y_PIPE - 0.13, Z_PIPE)], 0.030, "Exhaust", 8)
u_.rbox((X_PIPE - 0.130, 2.150, 0.100), (X_PIPE + 0.130, 2.262, 0.365), "Underbody", 0.01)                # the heat shield behind the valance's cut-out
u_.rbox((-0.46, 0.62, 0.110), (0.46, 1.10, 0.180), "Chassis", 0.04)                                    # tank
u_.rbox((-0.50, 1.66, 0.150), (-0.02, 2.14, 0.225), "Chassis", 0.05)                                   # the spare wheel's well
u_.to_object("body_under", body)

# ------------------------------------------------------------------ wheels: bright seven-spoke alloys
W = 0.215
RIM = 0.222
af = cw.flange_a(W)
wheel = dict(R=WR, W=W, rim_R=RIM, N=40, rim_mat="Rim", barrel_mat="RimShade", tyre=dict(grooves=4, groove_w=0.009, bulge=0.009),
             disc=dict(r=0.150, a=af - 0.076, th=0.024), caliper=dict(mat="CaliperGrey"),
             face=[dict(kind="spokes", n=7, r0=0.046, r1=RIM - 0.005, a0=af - 0.050, a1=af - 0.012, w0=0.040, w1=0.030, th=0.024, mat="Rim",
                        side_mat="RimShade", curve=0.7),
                   dict(kind="ring", prof=[(af - 0.070, 0.0), (af - 0.070, 0.068), (af - 0.036, 0.068), (af - 0.036, 0.0)], mat="Rim", N=20),
                   dict(kind="cap", r=0.031, a=af - 0.036, h=0.008, mat="RimShade", shape="flat"),
                   dict(kind="lugs", n=5, r=0.050, a=af - 0.038, mat="RimShade", size=0.008, h=0.010, phase=54.0)])
cw.add_wheels(root, wheel, wheel, TRACK, TRACK, AXF, AXR)

# ------------------------------------------------------------------ z-fighting, checks, report, save
cp.finish(root, rig, NAME, OUT)
