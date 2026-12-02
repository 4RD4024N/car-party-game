"""
The wedge supercar ("Countach", the late 5000 four-valve cars with the tail wing): a knife of a nose, bonnet and
windscreen all but one straight line up to a short roof 1.07 m off the ground, flat facets met in sharp folds. Chin
spoiler under the nose, the slim lamp units in its undercut face, the pop-up lamps' lids closed in the wing tops.
Slanted flat-topped wheel openings in boxy arch extensions - the rear ones far wider - joined by a sill skirt; a
long triangular duct pressed into the door and the rear wing, deepening rearward to its dark mouth; behind the side
windows the air boxes: their dark mouths open forward beside the glass, their tops run down into the engine deck.
Between them a slit of a rear window, the engine cover with its raised middle and louvres, then the boot lid under
the arrow-shaped wing on two struts. The tail leans out to the deck's edge over a black panel with the lamps; four
pipes under it. Deep-dished five-hole wheels. No lettering, no emblems, no plates. Built for Unity
(ARABA_MODELI_TEKNIK.md) from designed surfaces (carskin.py), with the details and wheels of carparts.py /
carwheels.py. Wheelbase, tracks, tyre size and bounding box are those of the model before it.

  blender -b --python gen_lamborghini_countach.py -- <out .blend>

Blender: Z up, front -Y, car's left +X, metres, ground Z=0.

How this body is drawn: the outline in the top view (the Guide) is the bare body at its fold line - the nose's
face, the flanks, the tail's lower face. What stands out of it is an OUTWARD (negative) offset in the sections (the
spoiler's lip, the nose's edge, the tail leaning out to the deck) or a region raised out of the skin (the arch
extensions, the skirt). Below the fold the flank stands upright, above it it leans in: nothing on the front wings,
the doors' upper halves, and all the way up the rear wings. There the section does not turn into glass at the
doors' height but runs straight on up as the air box's wall; the step between the cabin's last section and the
box's first, one station wide, is the air box's mouth. The fold runs low along the doors and up over the rear
wheel, so the arch extension has an upright face to stand on, as wide as the tyre is.
"""
import bpy, bmesh, math, sys, os
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import carparts as cp
import carwheels as cw
import carskin as sk
import cartaillamps_classic as tc
from carparts import Geo, lerp, lin, clamp, smooth01
from carskin import Pchip, Region, Line
from mathutils import Vector

NAME = "lamborghini-countach"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None

cp.reset()
cp.materials(CarPaint=((0.74, 0.73, 0.70), 0.30, 0.30),
             Seat=((0.42, 0.30, 0.17), 0.0, 0.60),               # tan leather
             TrimGrey=((0.045, 0.047, 0.050), 0.0, 0.65))

# ------------------------------------------------------------------ the measures the game takes (kept as they were)
AXF, AXR = -1.100, 1.350        # axles (wheelbase 2.45; 1.00 of nose before the front one, 0.72 of tail behind the rear)
TF, TR = 0.745, 0.800           # half tracks
WR = 0.310                      # tyre radius (front and rear)
W_F, W_R = 0.224, 0.340         # tyre widths
YF, YR = -2.100, 2.070          # the chin spoiler's lip (the bounding box's front end), the deck's trailing edge
Y_PIPE = 2.087                  # the tailpipes' mouths (the bounding box's rear end)
X_PIPES, Z_PIPE = (0.315, 0.405), 0.228     # two pipes a side (CarFx.ExhaustLocations: .32 / .68 across, .19 of the height - the wing, 1.15 - up)
X_MAX = 0.997                   # the rear arch extensions (the bounding box's width)
Z_WING = 1.150                  # the wing's end plates (the bounding box's height)
YN, YT = -2.060, 2.000          # the nose's face and the tail's lower face (the Guide)
RGN, RGT = 0.090, 0.070         # the outline's corner radii
HW = 0.935                      # half width of the bare body (at the rear axle)
FL_F, FL_R = 0.034, X_MAX - HW              # how far the arch extensions stand out of it
LIP = -0.010                    # the wheel openings' turned-in edge
X_IN = 0.52                     # the wheel houses' inner walls

# ------------------------------------------------------------------ top view: a wedge, narrow at the nose, widest over the
# rear wheels; flat ends, small corners
WID = Pchip([YN, -1.80, -1.45, AXF, -0.70, -0.20, 0.40, 0.80, 1.10, AXR, 1.70, YT],
            [0.770, 0.806, 0.832, 0.843, 0.850, 0.855, 0.868, 0.890, 0.920, HW, 0.930, 0.905])


def outline(x, y):
    k = x / HW
    y2 = y + 0.028 * k * k * smooth01((YN + 0.20 - y) / 0.20) - 0.016 * k * k * smooth01((y - YT + 0.20) / 0.20)
    return x * WID(clamp(y, YN, YT)) / HW, y2


G = sk.Guide([outline(p.x, p.y) for p in sk.arc_path([(0, YN), (HW, YN), (HW, YT), (0, YT)], [RGN, RGT], 0.004)])
G.T[0], G.T[-1] = (1.0, 0.0), (-1.0, 0.0)
assert np.all(np.diff(G.P[:, 1]) > -1e-9), "outline folds back"
U = G.U
uy = G.u_of_y
UN = G.u_front((HW - RGN) * WID(YN) / HW - 0.004)          # nose and tail keep their section this far from the centre line
UT = U - G.u_rear((HW - RGT) * WID(YT) / HW - 0.004)

# ------------------------------------------------------------------ the lines of the side view (functions of y)
ZB = Pchip([-2.30, -1.60, 0.90, AXR, 1.75, 1.95, 2.30], [0.170, 0.170, 0.170, 0.190, 0.255, 0.290, 0.290])                  # lower edge
ZW = Pchip([-2.30, -1.88, AXF, -0.70, 0.00, 0.80, 0.94, 1.12, AXR, 1.62, 1.88, 2.30],
           [0.395, 0.395, 0.470, 0.505, 0.518, 0.537, 0.600, 0.705, 0.725, 0.705, 0.640, 0.600])        # the fold along the flank: low on the doors, up over the rear wheel
ZS = Pchip([-0.92, -0.84, -0.50, 0.40, 0.80, 0.86, AXR, 1.88, 2.30], [0.760, 0.762, 0.767, 0.776, 0.785, 0.795, 0.815, 0.800, 0.800])   # the doors' upper edge
XR = Pchip([-0.90, -0.10, 0.80], [0.515, 0.515, 0.545])                                                                     # the roof rail's half width
ZR = 1.045
LEAN = 0.30                     # above the fold the flank leans in this much per metre of height: the rear wings and, straight on
Y_L0, Y_L1 = -0.95, -0.45       # up, the air boxes' walls; the doors (from nothing on the front wing: Y_L0 to Y_L1)
# the lower deck. In front one straight line from the nose's edge to the windscreen's foot; the wing tops stand a
# little over it (the wheels are under them). Under the cabin it is out of the way; behind it the engine deck.
ZC = Pchip([-2.30, -2.092, -1.70, -1.30, -0.90, -0.60, 0.60, 0.90, 0.975, 1.55, 2.07, 2.30],
           [0.370, 0.425, 0.527, 0.632, 0.737, 0.745, 0.745, 0.953, 0.9515, 0.925, 0.890, 0.875], kinks={4: 1.0})
ZE = Pchip([-2.30, -2.092, -1.70, -1.34, AXF, -0.92, -0.70, -0.50, 0.60, 0.90, 0.975, 1.55, 2.07, 2.30],
           [0.370, 0.425, 0.530, 0.652, 0.710, 0.748, 0.766, 0.745, 0.745, 0.953, 0.9515, 0.925, 0.890, 0.875])
X_DISH = (0.30, 0.44)           # the front lid lies between the wing tops: level to the first, up to them by the second


def t_low(x, y):
    ax = abs(x)
    z = ZC(y) + (ZE(y) - ZC(y)) * smooth01((ax - X_DISH[0]) / (X_DISH[1] - X_DISH[0]))
    return z - 0.012 * ax * ax * smooth01((y - 0.80) / 0.20)


def lower(y):
    """Rows 0-4, sill to the flank's fold: the body rolls in under the sill, the rest stands upright."""
    zb, zw = ZB(y), ZW(y)
    return [(zb, 0.045), (zb + 0.035, 0.020), (zb + 0.125, 0.004), (0.5 * (zb + 0.125 + zw), 0.0), (zw, 0.0)]


def section(y, kind):
    """(z, inward offset) rows, bottom to top. 0-4: see lower(). 'hood': the wing's upright side on past the wing
    top's edge. 'cabin': 5 the door's upper edge, 6 the foot of the glass, 8 the roof rail, the flat glass between.
    'box': the rear wing leaning in from the fold, straight on up as the air box's wall."""
    w, zw = WID(y), ZW(y)
    rows = lower(y)
    if kind == 'hood':
        ze = ZE(y)
        return rows + [(ze - 0.030, 0.0), (ze + 0.030, 0.004), (ze + 0.12, 0.05), (ze + 0.25, 0.20), (ze + 0.42, 0.42), (ze + 0.60, 0.70)]
    zs = ZS(y)
    if kind == 'cabin':
        a5, a8 = LEAN * (zs - zw) * smooth01((y - Y_L0) / (Y_L1 - Y_L0)), w - XR(y)
        return rows + [(zs, a5), (zs + 0.020, a5 + 0.012), (0.5 * (zs + 0.020 + ZR), 0.5 * (a5 + 0.012 + a8)), (ZR, a8), (ZR + 0.11, a8 + 0.12),
                       (ZR + 0.26, a8 + 0.29)]
    return rows + [(z, LEAN * (z - zw)) for z in (zs, zs + 0.02, zs + 0.12, zs + 0.24, zs + 0.36)] + [(zs + 0.52, LEAN * (zs + 0.52 - zw) + 0.10)]


def a_tail(z):
    """The tail's face: one plane leaning out from the valance's lower edge to the deck's (YR - YT out at .89)."""
    return 0.030 - (z - 0.290) / 6.0


assert abs(YT - a_tail(0.890) - YR) < 1e-6 and abs(YN - 0.040 - YF) < 1e-6


# nose: 0-1 the chin spoiler's lip, its face leaning back to the undercut (3), from there the lamps' face leaning
# forward to the knife edge where the bonnet begins. Tail: the valance rolled under (0-1), then the leaning face.
NOSE = [(0.170, -0.036), (0.205, -0.040), (0.295, -0.010), (0.325, 0.000), (0.395, -0.0224), (0.412, -0.0278), (0.446, -0.0387), (0.52, 0.06),
        (0.65, 0.30), (0.85, 0.65), (1.10, 1.00)]
TAIL = [(0.290, 0.050), (0.325, 0.026), (0.415, a_tail(0.415)), (0.5075, a_tail(0.5075)), (0.600, a_tail(0.600)), (0.800, a_tail(0.800)),
        (0.820, a_tail(0.820)), (0.870, a_tail(0.870)), (0.930, a_tail(0.930)), (1.050, -0.060), (1.250, 0.200)]
Y_S0, Y_S1 = -1.88, 1.88                # the first and the last section of the side
Y_H, Y_C = -0.92, -0.84                 # the last section of the front wing, the first of the cabin
Y_M0, Y_M1 = 0.80, 0.86                 # the air box's mouth: the cabin's last section, the box's first
SECT = [(Y_S0, 'hood'), (-1.70, 'hood'), (-1.34, 'hood'), (AXF, 'hood'), (Y_H, 'hood'), (Y_C, 'cabin'), (-0.50, 'cabin'), (-0.10, 'cabin'),
        (0.40, 'cabin'), (Y_M0, 'cabin'), (Y_M1, 'box'), (1.10, 'box'), (AXR, 'box'), (1.60, 'box'), (Y_S1, 'box')]
uS0, uS1, uH, uC, uM0, uM1 = uy(Y_S0), uy(Y_S1), uy(Y_H), uy(Y_C), uy(Y_M0), uy(Y_M1)
side = sk.Side(G, [(0.0, NOSE), (UN, NOSE)] + [(uy(y), section(y, k)) for y, k in SECT] + [(U - UT, TAIL), (U, TAIL)],
               kinks={1: [(0.0, 1.0), (UN, 1.0), (uS0, 0.3), (uy(-1.60), 0.0), (U, 0.0)],
                      3: [(0.0, 1.0), (UN, 1.0), (uS0, 0.0), (U, 0.0)],
                      4: [(0.0, 0.0), (UN, 0.0), (uS0, 0.6), (uH, 0.6), (uy(-0.70), 1.0), (uS1, 1.0), (U - UT, 0.0), (U, 0.0)],
                      5: [(0.0, 0.0), (uH, 0.0), (uC, 1.0), (uM0, 1.0), (uM1, 0.0), (U, 0.0)],
                      6: [(0.0, 0.0), (uH, 0.0), (uC, 1.0), (uM0, 1.0), (uM1, 0.0), (U, 0.0)]})

# ------------------------------------------------------------------ the canopy: the windscreen (one line with the front
# lid), the short roof; behind it the air boxes run down into the deck, with the engine bay between them
Y_RE = 0.880                    # the roof's rear edge over the rear window
R_SLOPE = 1.00                  # the rear window's rake (fall over run)
XW, WW = 0.50, 0.03             # the engine bay between the air boxes: half width, the walls' width
ZPS = sk.profile([(-1.60, 0.500), (0.02, 1.049), (0.40, 1.081), (0.84, 1.050), (1.62, 0.915), (2.40, 0.800)], [0.20, 1.2, 0.25, 2.0])


def t_can(x, y):
    ax = abs(x)
    wf = 1.0 - smooth01((y + 0.25) / 0.45)          # the windscreen: flatter across than the roof, a little swept
    z = ZPS(y - 0.04 * (ax / 0.8) ** 2 * wf) - (0.040 - 0.020 * wf) * x * x
    if y > Y_RE:
        z -= R_SLOPE * (y - Y_RE) * (1.0 - smooth01((ax - (XW - WW)) / WW))
    return z


# ------------------------------------------------------------------ the shell: sharp edges everywhere
SETBACK = Pchip([0.0, UN, uS0, uH, uy(-0.60), uM0, uM1, uy(1.50), uS1, U - UT, U],
                [0.006, 0.006, 0.008, 0.009, 0.012, 0.012, 0.010, 0.010, 0.008, 0.007, 0.007])
ZROWS = [0.215, 0.255, 0.300, 0.345, 0.390, 0.440, 0.490, 0.540, 0.590, 0.640, 0.690, 0.740, 0.850, 0.900, 0.950, 1.000]
AT = (UN, U - UT, uH, uC, uM0, uy(0.5 * (Y_M0 + Y_M1)), uM1)
sh = sk.Shell(side, t_low, t_can, sk.stations(G, 0.065, 0.025, at=AT), SETBACK, k=2, zrows=ZROWS, top_w=1.0,
              crease_x=((X_DISH[0], 0.37, X_DISH[1]), (XW + 0.006, XW, XW - WW / 3, XW - 2 * WW / 3, XW - WW, XW - WW - 0.006)))
Y_COWL, Y_BULK = sh.feet                  # the windscreen's foot, the rear window's foot (centre line)


def zrow(k, y):
    return side.zf[k](uy(y))


def zt(y):
    return sh.z_top(uy(y))


def zg(y):
    """The foot of the side glass."""
    return zrow(6, y)


def SV(pts):
    """Side view (y, z) -> the side patch's (u, z)."""
    return [(uy(p[0]), p[1]) for p in pts]


def tr(a0, z0, a1, z1, r=0.012):
    """A rounded rectangle on the tail, by distance from the tail's centre line."""
    return sk.rrect(U - a1, z0, U - a0, z1, r)


# wheel openings about (axle, wheel centre), (rearward, up): flat tops that slant - the front one with the wing top
# over it, the rear one down toward the tail - and chamfered corners
FRONT = [(-0.375, -0.40), (-0.375, 0.02), (-0.24, 0.297), (0.20, 0.377), (0.36, 0.14), (0.36, -0.40)]
REAR = [(-0.39, -0.40), (-0.39, 0.12), (-0.21, 0.385), (0.25, 0.335), (0.385, 0.15), (0.385, -0.40)]


def arch(pts, yc, grow=0.0):
    """A wheel opening in the side patch, 'grow' bigger all round."""
    P = [(yc + p.x, WR + p.y) for p in sk.round_poly(pts, 0.055, 4)]
    if grow:
        P = [tuple(p) for p in sk.offset_poly(P, grow)]
    return SV(P)


def within(P, lo, hi):
    """An outline kept 'lo' over the side patch's lower border and 'hi' under its upper one."""
    return [(u, clamp(z, side.zbot(u) + lo, sh.z_top(u) - hi)) for u, z in sk.dense(P, 0.03)]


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
    while y < b and not f(y):
        y += step
    return y


for y in lin(-2.0, 2.0, 21):
    print("LINE y %6.2f  edge z %.3f  half width at .30 %.3f at the fold %.3f at the edge %.3f" % (
        y, zt(y), side.P(uy(y), 0.30).x, side.P(uy(y), ZW(y)).x, side.P(uy(y), zt(y)).x))
print("NOSE top z %.3f  TAIL top z %.3f  cowl y %.3f  bulkhead y %.3f  UN %.3f UT %.3f U %.3f" % (sh.z_top(0.0), sh.z_top(U), Y_COWL, Y_BULK, UN, UT, U))
for nm, pts, yc in (("front", FRONT, AXF), ("rear", REAR, AXR)):       # the wheel houses' roofs must stay under the skin
    worst = min(min(sh.top.z(x, G.at(u)[1]) for x in (X_IN, 0.62, 0.72)) - z for u, z in sk.dense(arch(pts, yc), 0.03) if z > 0.3)
    print("ARCH %s: its top to z %.3f, the upper surface at least %.3f over the wheel house" % (nm, max(z for u, z in arch(pts, yc)), worst))
Y_DLO = scan(lambda y: zt(y) - 0.016 - zg(y) - 0.004 > 0.012, -0.90, 0.0)          # where the windows' dark band starts under the screen pillar
Y_GA = scan(lambda y: zt(y) - 0.034 - zg(y) - 0.020 > 0.045, -0.90, 0.0)           # ... the door's glass
Y_BAR = scan(lambda y: zt(y) - 0.034 - zg(y) - 0.090 > 0.040, -0.90, 0.0)          # ... and the bar across it
print("WINDOWS band from y %.3f, glass from y %.3f, bar from y %.3f" % (Y_DLO, Y_GA, Y_BAR))
Y_D0, Y_D1 = -0.605, 0.640              # the door's front and hind edge at the sill (both lean a little)

# ------------------------------------------------------------------ tail lamps (cartaillamps_classic.py): at each end of the
# black tail panel a row of tall cells - amber at the corner, red, red, then the white reversing lamp - each a solid
# pressed lens with level ribs (upright flutes on the white one) in its own opening, black dividers between them.
TAIL_LVL = -0.016               # the black panel the cells sit in
TAILS = tc.cluster(side, [(tr(a0, 0.578, a1, 0.738, 0.006), m, nm) for a0, a1, m, nm in (
                              (0.665, 0.785, "LensAmber", "TurnRear"), (0.545, 0.655, "LensRed", "Brake"), (0.425, 0.535, "LensRed", "Brake"),
                              (0.335, 0.415, "LensWhite", "Reverse"))],
                   gap=0.004, gap_mat="Trim", base=TAIL_LVL, seat=0.003, crown=0.002, margin=0.006, depth=0.034, name=NAME + "_tail")


def side_regions(left):
    R, L = [], []
    us, zf = sh.us, side.zf
    # ---- folds: the spoiler's lip and the undercut over it (round the nose's corners), the flank's fold, the doors'
    # upper edge and the foot of the glass
    for k in (1, 3):
        L.append(Line([(u, zf[k](u)) for u in us if u <= uS0], sharp=True, step=0.3))
    L.append(Line([(u, zf[4](u)) for u in us if uS0 <= u <= uS1], sharp=True, step=0.3))
    for k in (5, 6):
        L.append(Line([(u, zf[k](u)) for u in us if uC <= u <= uM0 and sh.z_top(u) > zf[k](u) + 0.03], sharp=True, step=0.3))
    # ---- the skirt along the sill, from arch to arch
    ys = list(np.linspace(AXF + 0.40, AXR - 0.43, 12))
    R.append(Region(SV([(y, ZB(y) + 0.022) for y in ys] + [(y, 0.285) for y in reversed(ys)]), level=0.014, ramp=0.012, step=0.2, name="skirt"))
    # ---- the arch extensions: flat bands round the openings (the front one up to the wing top's edge; both end
    # where the body rolls under, so the lower rim keeps its place), the openings themselves with a turned-in edge
    for pts, yc, wd, lv in ((FRONT, AXF, 0.080, FL_F), (REAR, AXR, 0.100, FL_R)):
        R.append(Region(within(arch(pts, yc, wd), 0.034, 0.008), inner=within(arch(pts, yc, wd - 0.045), 0.070, 0.017), level=lv, step=0.08, name="flare"))
        R.append(Region(arch(pts, yc, 0.012), inner=arch(pts, yc), level=LIP, hole=True, step=0.06, name="arch"))
    # ---- nose: the lamp units in the undercut face (clear, then amber toward the corner); in the spoiler one wide
    # intake and a duct each side with a driving lamp in it; a repeater on the wing
    R.append(Region(sk.rrect(0.245, 0.331, 0.665, 0.393, 0.006), level=-0.005, ramp=0.003, mat="Trim", ramp_mat="Trim", name="unit"))
    R.append(Region(sk.rrect(0.255, 0.339, 0.455, 0.385, 0.005), level=-0.002, ramp=0.002, mat="LensClear", name="Headlight"))
    R.append(Region(sk.rrect(0.465, 0.339, 0.655, 0.385, 0.005), level=-0.002, ramp=0.002, mat="LensAmber", name="TurnFront"))
    R.append(Region(sk.rrect(-0.30, 0.218, 0.250, 0.282, 0.010), level=-0.030, ramp=0.008, mat="GrilleDark", ramp_mat="Trim", name="intake"))
    R.append(Region(sk.rrect(0.330, 0.218, 0.640, 0.282, 0.010), level=-0.030, ramp=0.008, mat="GrilleDark", ramp_mat="Trim", name="duct"))
    R.append(Region(sk.rrect(0.500, 0.227, 0.628, 0.273, 0.006), level=-0.021, ramp=0.004, mat="LensWhite", ramp_mat="ChromeDark", name="Headlight"))
    R.append(Region(SV(sk.rrect(-1.790, 0.432, -1.730, 0.456, 0.006)), level=0.002, ramp=0.003, mat="LensAmber", ramp_mat="Trim", name="repeater"))
    # ---- flank: the long triangular duct pressed into the door and the rear wing, deepening rearward to its dark mouth
    # (all of it in the leaning panel above the fold: sunk across the fold, the skin would cross itself)
    tri = sk.round_poly([(-0.20, 0.706), (0.805, 0.562), (0.805, 0.752)], [0.010, 0.020, 0.020], 3)
    R.append(Region(SV(tri), inner=SV([(0.46, 0.650), (0.782, 0.587), (0.782, 0.732), (0.46, 0.716)]), level=-0.060, step=0.08, name="scoop"))
    R.append(Region(SV(sk.rrect(0.748, 0.594, 0.800, 0.738, 0.004)), level=None, mat="GrilleDark", name="scoop_mouth"))
    # ---- side windows: a dark band; in it the door's glass with the bar across it and the quarter light; behind
    # them the air box's mouth, open to the front
    R.append(Region(SV(band(Y_DLO, 0.792, 0.004, 0.016)), level=-0.002, ramp=0.002, mat="Trim", ramp_mat="Trim", name="dlo"))
    R.append(Region(SV(band(Y_GA, 0.535, 0.020, 0.034, r=0.02)), level=-0.005, ramp=0.003, mat="Glass", ramp_mat="Rubber", name="glass_door"))
    R.append(Region(SV(band(0.585, 0.772, 0.020, 0.034, r=0.02)), level=-0.005, ramp=0.003, mat="Glass", ramp_mat="Rubber", name="glass_quarter"))
    R.append(Region(sk.strip(SV([(y, zg(y) + 0.090) for y in np.linspace(Y_BAR, 0.515, 9)]), 0.014), level=-0.002, ramp=0.002, mat="Trim", ramp_mat="Trim",
                    name="bar"))
    ya, yb = Y_M0 + 0.006, Y_M1 - 0.006
    R.append(Region(SV([(ya, zg(ya) + 0.014), (yb, zg(yb) + 0.014), (yb, zt(yb) - 0.020), (ya, zt(ya) - 0.020)]), level=None, mat="GrilleDark", name="mouth"))
    # ---- tail: a black panel across it with the lamps at its ends (amber, red, red, white from the corner in) and a
    # slatted vent between them; a dark mesh in the valance over the pipes
    R.append(Region(tr(-0.30, 0.548, 0.800, 0.768, 0.012), level=-0.016, ramp=0.010, mat="Trim", ramp_mat="Trim", name="panel"))
    for un in TAILS:
        R += un.regions()
    R.append(Region(tr(-0.30, 0.592, 0.290, 0.724, 0.010), level=-0.034, ramp=0.008, mat="GrilleDark", ramp_mat="Trim", name="vent"))
    R.append(Region(tr(-0.30, 0.318, 0.520, 0.408, 0.012), level=-0.020, ramp=0.008, mat="GrilleDark", ramp_mat="Trim", name="mesh"))
    # ---- the door's shut line (both ends lean), over the rest
    ys = list(np.linspace(Y_D1 - 0.040, Y_D0 - 0.025, 14))
    C = sk.round_poly([(Y_D0, 0.305), (Y_D1, 0.305)] + [(y, ZS(y) - 0.010) for y in ys], [0.03, 0.03, 0.03] + [0] * 12 + [0.03], 3)
    rg, ln = sk.groove(SV(C), closed=True)
    return R + rg, L + ln


def sym(half):
    half = [(max(0.0, float(p[0])), float(p[1])) for p in half]
    half[0], half[-1] = (0.0, half[0][1]), (0.0, half[-1][1])
    return half + [(-x, y) for x, y in reversed(half) if x > 1e-6]


def screen(e1, e2, xs_of, r=0.04):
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


Y_HEAD = -0.045                 # the windscreen's upper edge on the centre line
HUMP = (0.255, Y_BULK + 0.050, 1.500)                   # the engine cover's raised middle: half width, front, rear
WELL = (0.305, 0.435, Y_BULK + 0.060, 1.470)            # the louvres' well beside it: x from, to, y from, to
LID = (0.560, 1.590, 2.015)                             # the boot lid: half width, front, rear
VENT = (0.555, 0.715, 0.985, 1.300)                     # the radiators' outlet in each air box's top: x from, to, y from, to


def top_regions():
    R, L = [], []
    for c in sh.creases:
        L.append(Line(c, sharp=True, step=0.2))
    # ---- the roof's rear edge over the rear window, the air boxes' inner walls
    L.append(Line([(-0.30, Y_RE), (XW - WW, Y_RE), (XW, Y_RE)], sharp=True, step=0.15))
    L.append(Line([(XW, y) for y in np.linspace(Y_RE, sh.ycr(1, XW), 9)], sharp=True, step=0.3))
    L.append(Line([(XW - WW, y) for y in np.linspace(Y_RE, sh.ycr(1, XW - WW), 3)], sharp=True, step=0.3))
    # ---- front: where the lid's level turns up to the wing tops; the lid's shut line; the pop-up lamps' lids
    for x in X_DISH:
        L.append(Line([(x, y) for y in np.arange(-1.96, sh.ycr(0, x) - 0.06, 0.08)], step=0.2))
    lid = panel([(0.0, -1.985), (0.385, -1.985), (0.455, -1.020), (0.0, -1.020)], [0, 0.03, 0.03, 0])
    pod = sk.rrect(0.495, -1.830, 0.735, -1.530, 0.02)
    for o in (lid, pod):
        rg, ln = sk.gap(o, [o], width=0.007, depth=0.005)
        R += rg
        L += ln
    # ---- the huge windscreen in a dark surround; a shallow channel along the roof; the slit of a rear window
    g = screen(lambda x: sh.ycr(0, x) + 0.030, lambda x: Y_HEAD + 0.03 * (x / 0.5) ** 2, lambda y: sh.xB(y) - 0.034)
    R.append(Region(sk.offset_poly(g, 0.016), mat="Trim", name="screen_frame"))
    R.append(Region(g, level=-0.004, ramp=0.003, mat="Glass", ramp_mat="Rubber", name="glass_front"))
    R.append(Region(sk.rrect(-0.170, 0.040, 0.170, 0.800, 0.03), level=-0.009, ramp=0.025, sharp=(False, False), name="channel"))
    rw = sk.rrect(-0.400, Y_RE + 0.013, 0.400, Y_BULK - 0.011, 0.010)
    R.append(Region(sk.offset_poly(rw, 0.007), mat="Trim", name="rear_frame"))
    R.append(Region(rw, level=-0.002, ramp=0.002, mat="Glass", ramp_mat="Rubber", name="glass_rear"))
    # ---- engine cover between the air boxes: its shut line, the raised middle, a dark well each side (the louvres
    # stand in it); behind it the boot lid
    cover = panel([(0.0, Y_BULK + 0.022), (XW - WW - 0.016, Y_BULK + 0.022), (XW - WW - 0.016, 1.545), (0.0, 1.545)], [0, 0.02, 0.02, 0])
    boot = panel([(0.0, LID[1]), (LID[0], LID[1]), (LID[0], LID[2]), (0.0, LID[2])], [0, 0.03, 0.03, 0])
    for o in (cover, boot):
        rg, ln = sk.gap(o, [o], width=0.007, depth=0.005)
        R += rg
        L += ln
    R.append(Region(sk.rrect(-HUMP[0], HUMP[1], HUMP[0], HUMP[2], 0.03), level=0.042, ramp=0.035, name="hump"))
    for x0, x1, y0, y1 in (WELL, VENT):
        R.append(Region(sk.rrect(x0, y0, x1, y1, 0.012), level=-0.008, ramp=0.005, mat="GrilleDark", ramp_mat="Trim", name="well"))
    bnd = sk.as_poly(sh.bnd_top)
    for r in R:                     # nothing may leave the top patch (its border is shared with the rounded edge)
        P = np.array([p for p in r.out if p[0] > 1e-4])
        if len(P) and not sk.pip(P, bnd).all() and r.level is not None:
            bad = P[~sk.pip(P, bnd)][0]
            print("WARN top region %s leaves the patch at x %.3f y %.3f" % (r.name, bad[0], bad[1]))
    return R, L


root = cp.empty(NAME)
skin, T = sh.build(side_regions, top_regions)
lamps = {}
for s in "LR":
    for nm in ("Headlight", "TurnFront"):
        lamps[nm + "_" + s] = sh.tagged(s, nm)
rig = cp.lamp_rig(root, lamps)
TAIL_OBJS = tc.build(TAILS, rig)            # the tail lamps and their LampRig shells (Brake, TurnRear, Reverse)
it = Geo()
sh.lining(it, zg, Y_COWL - 0.1, Y_RE)
body, panes = sh.finish(root, [("glass_front", "LR", "body_glass_front"), ("glass_rear", "LR", "body_glass_rear"),
                               ("glass_door", "L", "body_glass_L1"), ("glass_quarter", "L", "body_glass_L2"),
                               ("glass_door", "R", "body_glass_R1"), ("glass_quarter", "R", "body_glass_R2")])
tc.attach(TAIL_OBJS, body)
SG = cp.Surf(body, *panes)


def across(pts):
    """A path across the car from its mirror image to itself (pts: the left half, from the centre line outward)."""
    return [Vector((-p.x, p.y, p.z)) for p in reversed(pts[1:])] + list(pts)


# ------------------------------------------------------------------ details
d = Geo()
SLAT = [(-0.005, -0.004), (0.005, -0.004), (0.005, 0.004), (-0.005, 0.004)]
# bars across the spoiler's intake; the slats of the tail's vent
for z in (0.240, 0.262):
    d.sweep(across([side.P(u, z, -0.022) for u in (0.0, 0.12, 0.238)]), SLAT, "TrimGrey", up=(0, 0, 1))
for z in (0.625, 0.658, 0.691):
    d.sweep(across([side.P(U - a, z, -0.026) for a in (0.0, 0.14, 0.278)])[::-1], [(-0.006, -0.005), (0.006, -0.005), (0.006, 0.005), (-0.006, 0.005)],
            "TrimGrey", up=(0, 0, 1))
# four tailpipes under the valance
for sx in (1, -1):
    for x in X_PIPES:
        cp.exhaust_tip(d, (sx * x, Y_PIPE, Z_PIPE), r=0.036, length=0.17)
# the louvres over the engine, either side of the cover's raised middle, and in the air boxes' tops
for (x0, x1, y0, y1), n in ((WELL, 8), (VENT, 6)):
    xl, pitch = 0.5 * (x0 + x1), (y1 - y0 - 0.052) / (n - 1)
    for sx in (1, -1):
        for i in range(n):
            y = y0 + 0.026 + i * pitch
            d.slab((sx * xl, y, SG.z(sx * xl, y) + 0.010), (1, 0, 0), (0, math.cos(0.38), math.sin(0.38)), (0.5 * (x1 - x0) - 0.004, 0.020, 0.004),
                   "CarPaint", 0.002, 1)
# the wing: an arrow in the top view (its middle foremost), tilted up to its trailing edge, a small plate at each
# tip; two struts leaning in from the boot lid
X_W, Y_W0, SWEEP = 0.930, 1.715, 0.085
FOIL = [(0.00, 0.004), (0.07, 0.019), (0.32, 0.030), (0.72, 0.024), (1.00, 0.012), (1.00, 0.003), (0.60, -0.004), (0.18, -0.004), (0.02, -0.003)]


def wing_at(x):
    """(leading edge y, chord, leading edge z) of the wing at x."""
    t = abs(x) / X_W
    return Y_W0 + SWEEP * t, lerp(0.300, 0.235, t), 1.090


def wing_z(x, y, v=0.0):
    y0, c, z0 = wing_at(x)
    return z0 + 0.14 * (y - y0) + v


wg = Geo()
rings = []
for x in lin(-X_W, X_W, 13):
    y0, c, z0 = wing_at(x)
    rings.append([(x, y0 + s * c, z0 + 0.14 * s * c + v) for s, v in FOIL])
fs = wg.grid(rings, "CarPaint", closed=True)
fs += wg.poly(rings[0], "CarPaint") + wg.poly(rings[-1], "CarPaint")
wg.solid(fs)
wg.shade(35)
d.stamp(wg)
wg.bm.free()
y0, c, z0 = wing_at(X_W)
plate = [(y0 - 0.012, z0 - 0.034), (y0 + c + 0.012, z0 + 0.14 * c - 0.020), (y0 + c + 0.012, Z_WING), (y0 + 0.5 * c, Z_WING - 0.010), (y0 - 0.012, z0 + 0.026)]
for m in (False, True):
    d.prism(plate, "CarPaint", (X_W - 0.004, 0.0, 0.0), (0, 1, 0), (0, 0, 1), 0.018, bevel=0.003, mirror=m)
    g = Geo()
    xb, xt, th = 0.535, 0.490, 0.024
    yb0, yb1, yt0, yt1 = 1.745, 1.965, 1.800, 1.930
    zb0, zb1 = SG.z(xb, yb0) - 0.015, SG.z(xb, yb1) - 0.015
    zt0, zt1 = wing_z(xt, yt0, 0.004), wing_z(xt, yt1, 0.004)
    g.hexa([(xb, yb0, zb0), (xb + th, yb0, zb0), (xb + th, yb1, zb1), (xb, yb1, zb1),
            (xt, yt0, zt0), (xt + th, yt0, zt0), (xt + th, yt1, zt1), (xt, yt1, zt1)], "CarPaint")
    d.stamp(g, mirror=m)
    g.bm.free()
print("WING leading edge z %.3f, trailing edge z %.3f over the deck at %.3f; plates to z %.3f, y %.3f" % (
    1.090, wing_z(0.0, Y_W0 + 0.300, 0.012), SG.z(0.0, 2.0), Z_WING, y0 + c + 0.012))
# door mirrors: small black heads on stalks at the doors' front corners
Lg = Geo()
ym = -0.555
pb = side.P(uy(ym), ZS(ym) - 0.004)
Lg.rbox((pb.x - 0.020, ym - 0.022, ZS(ym) - 0.012), (0.875, ym + 0.022, ZS(ym) + 0.040), "Trim", 0.008, 1)
Lg.rbox((0.845, ym - 0.045, 0.790), (0.955, ym + 0.030, 0.868), "Trim", 0.018, 2)
Lg.poly([(0.865, ym + 0.0315, 0.810), (0.935, ym + 0.0315, 0.810), (0.935, ym + 0.0315, 0.848), (0.865, ym + 0.0315, 0.848)], "Mirror", (0, 1, 0))
d.both(Lg)
Lg.bm.free()
# one long wiper, parked along the screen's foot
cp.wiper(d, SG, (0.06, Y_COWL + 0.050), (-0.30, sh.ycr(0, 0.30) + 0.110), blade=0.56)
d.to_object("body_details", body)

# ------------------------------------------------------------------ cockpit: two low seats either side of the wide tunnel
ZFL = 0.25
Y_TUB = AXF + FRONT[-1][0] + 0.020         # the tub begins behind the front wheel houses


def wall_at(y):
    """The tub's wall: well inside the door (the duct pressed into it is 6 cm deep). (x, y, z of its top, x of the glass's foot)."""
    xg = side.P(uy(y), zg(y)).x
    return (xg - 0.050, y, min(zg(y) - 0.010, sh.top.z(xg - 0.050, y) - 0.020), xg + 0.004)


wall = [wall_at(y) for y in list(np.arange(Y_TUB, Y_M0 - 0.01, 0.152)) + [Y_M0]]
for sx in (1, -1):
    it.grid([[(sx * w[0], w[1], ZFL) for w in wall], [(sx * w[0], w[1], w[2]) for w in wall]], "Interior", (-sx, 0, 0))
    it.grid([[(sx * w[0], w[1], w[2]) for w in wall], [(sx * w[3], w[1], w[2]) for w in wall]], "Interior", (0, 0, 1))      # the door's cap under the glass
it.grid([[(-w[0], w[1], ZFL) for w in wall], [(w[0], w[1], ZFL) for w in wall]], "Interior", (0, 0, 1))
w0, w1 = wall[0], wall[-1]
it.poly([(-w0[0], w0[1], ZFL), (w0[0], w0[1], ZFL), (w0[0], w0[1], w0[2]), (-w0[0], w0[1], w0[2])], "Interior", (0, 1, 0))
xr = side.P(uM0, zt(Y_M0)).x                    # the bulkhead behind the seats: the tub's width, above the doors out to the glass and up into the roof
it.poly([(-w1[0], w1[1], ZFL), (w1[0], w1[1], ZFL), (w1[0], w1[1], w1[2]), (-w1[0], w1[1], w1[2])], "Interior", (0, -1, 0))
it.poly([(-w1[3], w1[1], w1[2]), (w1[3], w1[1], w1[2]), (xr - 0.010, w1[1], zt(Y_M0) - 0.012), (-xr + 0.010, w1[1], zt(Y_M0) - 0.012)], "Interior", (0, -1, 0))
it.poly([(-XW + WW, Y_M0, 0.925), (XW - WW, Y_M0, 0.925), (XW - WW, Y_BULK + 0.010, 0.925), (-XW + WW, Y_BULK + 0.010, 0.925)], "Interior", (0, 0, 1))   # the shelf under the rear window
ysc = Y_COWL + 0.020                            # the scuttle: from the dashboard's front edge up to the screen's foot
xsc = lin(-0.80, 0.80, 17)
it.grid([[(x, ysc, 0.670) for x in xsc], [(x, ysc, sh.top.z(x, ysc) - 0.003) for x in xsc]], "Interior", (0, 1, 0))
cp.dashboard(it, ysc, Y_COWL + 0.500, 0.705, 0.775, 0.665, cluster_x=0.37, console=False)      # a shallow lid: the wheel houses are under its ends
cp.steering_wheel(it, (0.37, Y_COWL + 0.650, 0.690), tilt=18.0, r=0.160, spokes=3, column=0.20)
for sx in (1, -1):
    cp.seat(it, sx * 0.37, -0.12, 0.37, w=0.46, cushion=0.44, back_h=0.52, recline=28.0, bolster=0.05)
it.rbox((-0.13, Y_TUB + 0.02, 0.23), (0.13, Y_M0 - 0.03, 0.43), "Dash", 0.03)                 # the wide tunnel
cp.gear_lever(it, 0.0, -0.04, 0.43, h=0.11)
cp.rearview_mirror(it, (0.0, Y_HEAD + 0.075, 0.955), w=0.16, h=0.04)
it.to_object("body_interior", body)

# ------------------------------------------------------------------ underside: the V12 lengthwise behind the seats
ul = Geo()
wells = []
for pts, yc in ((FRONT, AXF), (REAR, AXR)):
    rim = [(u, z) for u, z in sk.dense(arch(pts, yc), 0.015) if z > side.zbot(u)]      # close set: the skin's edge bends over the flank's fold
    rim = [side.P(u, z, LIP) for u, z in [(rim[0][0], side.zbot(rim[0][0]))] + rim + [(rim[-1][0], side.zbot(rim[-1][0]))]]
    wells.append((rim, (yc, WR)))
sh.underside(ul, wells, X_IN, 0.20)
u_ = Geo()
u_.both(ul)
ul.bm.free()
u_.rbox((-0.30, 0.86, 0.11), (0.30, 1.62, 0.20), "Chassis", 0.04)                                      # sump
u_.rbox((-0.50, 1.70, 0.185), (0.50, 1.95, 0.315), "Exhaust", 0.06)                                    # silencer across the tail
for sx in (1, -1):
    u_.cyl((sx * 0.28, AXR, 0.20), (sx * 0.62, AXR, WR), 0.026, "Chassis", 8)                          # half shaft
    u_.cyl((sx * 0.50, AXR - 0.20, 0.22), (sx * 0.60, AXR, WR - 0.10), 0.024, "Chassis", 8)
    u_.cyl((sx * 0.50, AXF, 0.30), (sx * 0.62, AXF, WR), 0.020, "Chassis", 8)
    u_.cyl((sx * 0.50, AXF + 0.14, 0.22), (sx * 0.61, AXF, WR - 0.10), 0.022, "Chassis", 8)
    u_.tube([(sx * 0.20, 1.50, 0.16), (sx * 0.30, 1.72, 0.22)], 0.028, "Exhaust", 8)
    for x in X_PIPES:
        u_.cyl((sx * x, 1.90, Z_PIPE), (sx * x, Y_PIPE - 0.15, Z_PIPE), 0.031, "Exhaust", 8)
u_.to_object("body_under", body)

# ------------------------------------------------------------------ wheels: "telephone dial" rims - five round holes in a
# dished disc - the rears far wider and deeper
RIM = 0.190


def dial(Wd, dish):
    af = cw.flange_a(Wd)
    a0 = af - dish
    return dict(R=WR, W=Wd, rim_R=RIM, N=40, tyre=dict(grooves=3 if Wd < 0.3 else 4, bulge=0.010, groove_w=0.012),
                disc=dict(r=0.135, a=a0 - 0.055),
                face=[dict(kind="disc", prof=[(a0 - 0.004, 0.0), (a0 - 0.004, 0.050), (a0, 0.100), (a0 + 0.011, 0.158), (af - 0.018, RIM - 0.013)],
                           th=0.016, mat="Rim", wall="RimShade", holes=dict(n=5, shape="round", r=0.108, d=0.080, seg=14, phase=90.0)),
                      dict(kind="cap", r=0.032, a=a0 - 0.004, h=0.010, mat="Rim", shape="flat"),
                      dict(kind="lugs", n=5, r=0.058, a=a0 - 0.006, mat="RimShade", size=0.008, h=0.012, phase=54.0)])


cw.add_wheels(root, dial(W_F, 0.022), dial(W_R, 0.080), TF, TR, AXF, AXR)

# ------------------------------------------------------------------ z-fighting, checks, report, save
cp.finish(root, rig, NAME, OUT)
