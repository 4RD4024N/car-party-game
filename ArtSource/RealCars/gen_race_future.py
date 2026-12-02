"""
The electric hypercar of the near future ("Fütüristik", in the slot of the Kenney kit's race-future): a low nose with
a splitter and one light blade across it from head lamp to head lamp, fenders standing over the front wheels either side of a windscreen that
starts at the front axle and wraps far round, one dark canopy - glass, pillars and all - running from the cowl over
the roof and down the back as a teardrop, a channel pressed into each door that feeds an intake before the rear
wheel, a cut-off tail with a light blade, a diffuser and two thruster nozzles (where the boost flames come out),
covered aero wheels with a teal ring.
Built for Unity (ARABA_MODELI_TEKNIK.md) from designed surfaces (carskin.py), with the details and wheels of
carparts.py / carwheels.py. No lettering, no emblems, no plates.

  blender -b --python gen_race_future.py -- <out .blend>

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

NAME = "race-future"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None

cp.reset()
cp.materials(CarPaint=((0.70, 0.73, 0.77), 0.45, 0.28),
             Glass=((0.010, 0.014, 0.020), 0.0, 0.05, 0.80),                             # a dark canopy: little to see inside
             Accent=((0.03, 0.62, 0.56), 0.0, 0.35, 1.0, (0.05, 0.90, 0.80, 1.5)),       # the teal light lines glow by themselves
             Screen=((0.02, 0.07, 0.09), 0.0, 0.30, 1.0, (0.10, 0.55, 0.60, 0.6)),       # the display on the dashboard
             RimAero=((0.075, 0.080, 0.090), 0.5, 0.45),                                 # the wheels' covers
             Seat=((0.20, 0.21, 0.23), 0.0, 0.65))                                       # grey seats: shapes under the dark glass

# ------------------------------------------------------------------ the measures the game takes
AXF, AXR = -1.32, 1.32          # axles
TF, TR = 0.805, 0.815           # half tracks
WR = 0.345                      # tyre radius (front and rear)
WF_, WRR = 0.255, 0.295         # tyre widths
RA = 0.400                      # wheel openings
YF, YR = -2.130, 2.120          # the nose's tip, the tail's face (the bounding box's ends)
HW = 0.985                      # half width over the rear wheels (the bounding box's width)

# ------------------------------------------------------------------ top view: a round nose, a waist at the doors, widest
# over the rear wheels, a cut-off tail
WID = Pchip([-2.13, -1.90, -1.60, -1.32, -0.95, -0.40, 0.20, 0.75, 1.10, 1.32, 1.65, 1.95, 2.12],
            [0.905, 0.930, 0.950, 0.958, 0.955, 0.942, 0.940, 0.953, 0.975, 0.985, 0.983, 0.968, 0.955])


def outline(x, y):
    k = x / HW
    y2 = y + 0.105 * k * k * smooth01((-1.72 - y) / 0.41) - 0.030 * k * k * smooth01((y - 1.80) / 0.32)
    return x * WID(clamp(y, YF, YR)) / HW, y2


G = sk.Guide([outline(p.x, p.y) for p in sk.arc_path([(0, YF), (HW, YF), (HW, YR), (0, YR)], [0.34, 0.14], 0.004)])
G.T[0], G.T[-1] = (1.0, 0.0), (-1.0, 0.0)
assert np.all(np.diff(G.P[:, 1]) > -1e-9), "outline folds back"
U = G.U
uy = G.u_of_y
UN, UT = 0.55, 0.74             # the nose's and the tail's sections are held this far from the centre line

# ------------------------------------------------------------------ the lines of the side view (functions of y)
ZB = Pchip([-2.20, -1.85, -1.70, -0.90, 0.90, 1.75, 1.95, 2.12, 2.20], [0.130, 0.130, 0.150, 0.160, 0.160, 0.205, 0.255, 0.300, 0.300])      # lower edge
ZW = Pchip([-1.80, -1.32, -0.80, 0.00, 0.80, 1.32, 1.95, 2.20], [0.500, 0.600, 0.615, 0.625, 0.665, 0.700, 0.665, 0.650])                    # waist crease
ZSH = Pchip([-0.90, -0.64, -0.30, 0.25, 0.60, 0.86, 1.10], [0.802, 0.796, 0.787, 0.786, 0.796, 0.815, 0.835])                              # door top (the glass's sill)
DEPTH = Pchip([-0.90, -0.76, -0.30, 0.25, 0.62, 0.74, 0.80, 0.86, 0.95], [0.0, 0.0, 0.022, 0.050, 0.074, 0.078, 0.042, 0.0, 0.0])           # the door's channel
# the lower deck: the short nose, dished between the fenders that stand over the wheels. The dish is kept to the
# middle: over the wheel houses (which reach in to x 0.50, 0.745 high) the skin is already well up the fender.
ZC = Pchip([-2.40, -2.13, -1.95, -1.70, -1.45, -1.25, -1.05, -0.80, -0.40, 0.50, 0.90, 2.40],
           [0.330, 0.450, 0.518, 0.595, 0.668, 0.725, 0.768, 0.783, 0.788, 0.790, 0.600, 0.400])       # on the centre line
ZE = Pchip([-2.40, -2.13, -1.95, -1.70, -1.32, -1.00, -0.70, -0.30, 0.50, 0.90, 2.40],
           [0.330, 0.450, 0.552, 0.712, 0.845, 0.835, 0.812, 0.798, 0.792, 0.600, 0.400])              # the fenders' crests
X_CREST = 0.78                  # the fenders' crests: a ridge over each front wheel, fading out toward nose and screen
PROF = Pchip([0.0, 0.30, 0.50, 0.65, X_CREST, 0.95, 1.10], [0.0, 0.03, 0.45, 0.88, 1.00, 0.92, 0.86], kinks={4: 1.0})    # centre to crest and on, by |x|


def t_low(x, y):
    zc = ZC(y)
    return zc + (ZE(y) - zc) * PROF(abs(x))


# the canopy: windscreen, roof and the long back in one line; behind the doors it draws in to a spine between two
# flat shoulders (X0: where its flank starts, FL: the flank's width, ZH: the shoulders' height). The flank is kept
# shallower than the side glass, so the edge between them comes down from the roof rail gradually.
ZP = sk.profile([(-2.05, 0.400), (-0.25, 1.095), (0.45, 1.105), (2.40, 0.835)], [1.2, 2.4])
CROWN = Pchip([-1.30, -0.60, 0.20, 1.00, 1.60, 2.20], [0.040, 0.060, 0.100, 0.100, 0.080, 0.060])
X0 = Pchip([-0.20, 0.10, 0.30, 0.45, 0.60, 0.80, 1.00, 1.32, 1.70, 2.12, 2.40], [1.60, 1.05, 0.78, 0.62, 0.53, 0.42, 0.36, 0.30, 0.25, 0.22, 0.20])
FL = 0.45
ZH = Pchip([0.30, 0.60, 0.80, 1.00, 1.32, 1.70, 1.95, 2.12, 2.30], [0.846, 0.862, 0.878, 0.895, 0.905, 0.880, 0.845, 0.812, 0.790])


def t_can(x, y):
    ax = abs(x)
    z = ZP(y - 0.09 * (ax / 0.6) ** 2 * (1.0 - smooth01((y + 0.20) / 0.5))) - CROWN(y) * x * x
    x0 = X0(y)
    if ax > x0:
        z += (ZH(y) - z) * smooth01((ax - x0) / FL)
    return z


def zedge(y):
    """The upper surfaces' height where the body's side meets them (fender top in front, shoulder behind)."""
    x = WID(y) - 0.034
    return max(t_low(x, y), t_can(x, y))


def section(y, kind):
    """(z, inward offset) rows, bottom to top. 0-1: the sill blade; 2: its ledge / the foot of the door's channel;
    3: the channel; 4: the waist crease; then 'wing': 5-6 the fender's top edge, on past it - 'cabin': 5 the door's
    top, 6 the foot of the glass, the flat side glass leaning in to the roof rail (8) and on."""
    zb, zw, dd = ZB(y), ZW(y), DEPTH(y)
    rows = [(zb, 0.055), (zb + 0.035, 0.022 + 0.25 * dd), (zb + 0.095, 0.016 + dd), (lerp(zb + 0.095, zw, 0.55), 0.008 + dd), (zw, 0.0)]
    if kind == 'cabin':
        zs, a5 = ZSH(y), 0.045
        return rows + [(zs, a5), (zs + 0.020, a5 + 0.012), (zs + 0.1325, a5 + 0.1485), (zs + 0.245, a5 + 0.285), (zs + 0.355, a5 + 0.395),
                       (zs + 0.505, a5 + 0.545)]
    ze = zedge(y)
    return rows + [(ze - 0.035, 0.022), (ze, 0.034), (ze + 0.05, 0.060), (ze + 0.16, 0.16), (ze + 0.30, 0.30), (ze + 0.46, 0.46)]


# nose: 0-1 the splitter's edge, 2 its shelf, 3 the intake's face leaning forward to the leading edge (4), over which
# the nose's upper surface starts; tail: an upright face over the diffuser's edge
NOSE = [(0.130, 0.000), (0.150, 0.000), (0.157, 0.050), (0.270, 0.040), (0.395, 0.000), (0.420, 0.003), (0.440, 0.010), (0.475, 0.035),
        (0.55, 0.11), (0.69, 0.32), (0.90, 0.72)]
TAIL = [(0.300, 0.050), (0.325, 0.022), (0.360, 0.010), (0.460, 0.004), (0.600, 0.000), (0.770, 0.002), (0.805, 0.004), (0.860, 0.006),
        (0.97, 0.010), (1.11, 0.016), (1.27, 0.022)]
Y_W, Y_C = -0.78, -0.64         # the last fender section, the first of the cabin (the screen pillar's foot between them)
SECT = [(-1.75, 'wing'), (-1.55, 'wing'), (-1.32, 'wing'), (-1.05, 'wing'), (-0.90, 'wing'), (Y_W, 'wing'),
        (Y_C, 'cabin'), (-0.45, 'cabin'), (-0.20, 'cabin'), (0.00, 'cabin'), (0.25, 'cabin'), (0.50, 'cabin'), (0.62, 'cabin'), (0.74, 'cabin'),
        (0.80, 'cabin'), (0.86, 'cabin'), (1.00, 'wing'), (1.15, 'wing'), (1.32, 'wing'), (1.55, 'wing'), (1.75, 'wing'), (1.92, 'wing')]
side = sk.Side(G, [(0.0, NOSE), (UN, NOSE)] + [(uy(y), section(y, k)) for y, k in SECT] + [(U - UT, TAIL), (U, TAIL)],
               kinks={1: [(0.0, 1.0), (UN, 1.0), (uy(-1.75), 0.0), (U, 0.0)],
                      2: [(0.0, 1.0), (UN, 1.0), (uy(-1.75), 0.0), (uy(-0.86), 0.0), (uy(-0.70), 1.0), (uy(0.74), 1.0), (uy(0.86), 0.0), (U, 0.0)],
                      4: [(0.0, 0.0), (UN, 0.0), (uy(-1.75), 0.6), (uy(-1.32), 0.9), (uy(1.32), 0.9), (uy(1.92), 0.5), (U - UT, 0.0), (U, 0.0)],
                      5: [(0.0, 0.0), (uy(Y_W), 0.0), (uy(Y_C), 1.0), (uy(0.62), 1.0), (uy(1.00), 0.0), (U, 0.0)],
                      6: [(0.0, 0.0), (uy(Y_W), 0.0), (uy(Y_C), 1.0), (uy(0.86), 1.0), (uy(1.00), 0.0), (U, 0.0)]})

# ------------------------------------------------------------------ the shell: round fenders and shoulders, a crisp roof
# rail and tail edge
SETBACK = Pchip([0.0, UN, uy(-1.75), uy(-1.32), uy(-0.90), uy(Y_C), uy(-0.40), uy(0.50), uy(0.80), uy(1.00), uy(1.55), uy(1.92), U - UT, U],
                [0.025, 0.028, 0.045, 0.055, 0.045, 0.022, 0.012, 0.012, 0.018, 0.035, 0.035, 0.018, 0.008, 0.008])
ZROWS = [0.20, 0.24, 0.28, 0.33, 0.38, 0.43, 0.48, 0.53, 0.58, 0.66, 0.72, 0.77, 0.83, 0.87, 0.91, 0.95, 0.99, 1.03]
sh = sk.Shell(side, t_low, t_can, sk.stations(G, 0.07, 0.03, at=[UN] + [uy(y) for y in (Y_W, Y_C, 0.74, 0.80, 0.86)] + [U - UT]),
              SETBACK, k=3, zrows=ZROWS, top_w=1.0)
Y_COWL = sh.feet[0]                       # the windscreen's foot on the centre line
uAF, uAR = uy(AXF), uy(AXR)
# the canopy is dark from the screen pillar's foot (iK) to where the side glass runs out against the shoulder (iB);
# the side window's frame has room from iA on
iK = sh.us.index(sh.kinks[0])
room = [sh.ZA[i] - side.zf[6](u) for i, u in enumerate(sh.us)]
iA = next(i for i in range(iK, len(sh.us)) if room[i] > 0.008)
iB = next(i for i in range(sh.us.index(uy(0.74)), len(sh.us)) if room[i] < 0.008)
sh.seam.mat = lambda i: "Trim" if iK <= i < iB else None
print("CANOPY stations", iK, iA, iB, "y", [round(G.at(sh.us[i])[1], 3) for i in (iK, iA, iB)])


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


def band(y0, y1, lo, m, r=0.0, step=0.04):
    """The side window's outline: from 'lo' over the glass's foot to 'm' under the roof rail."""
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
    """The first y from a toward b where f holds."""
    y, s = a, (step if b > a else -step)
    while (y - b) * s < 0 and not f(y):
        y += s
    return y


def tr(a0, z0, a1, z1, r=0.012):
    """A rounded rectangle on the tail, by distance from the tail's centre line."""
    return sk.rrect(U - a1, z0, U - a0, z1, r)


def tp(pts):
    """Points given on the tail (distance from its centre line, z) -> the side patch's (u, z)."""
    return [(U - a, z) for a, z in pts]


# ------------------------------------------------------------------ head lamps (carheadlamps.py): one long blade under glass
# each side of the nose, wrapped over its leading edge - slim beside the centre, deepening toward the corner, then
# swept up round it to a point in the fender. In each, in a deep dark housing: a light guide along the whole upper
# edge (a light blade on the nose's dark visor carries the line on from one unit to the other), a row of four small
# projector modules standing through a carrier plate, and the turn lamp as an amber guide along the foot of the tail.
HL_U0, HL_U1 = 0.215, 1.105


def hl_top(u):
    return sh.z_top(u) - 0.022


def hl_bot(u):
    return 0.308 + 0.064 * (1.0 - smooth01((u - HL_U0) / 0.27)) + 0.275 * clamp((u - 0.60) / 0.505, 0.0, 1.0) ** 1.8


def hl_mid(u):
    """The middle of the room under the light guide."""
    return 0.5 * (hl_bot(u) + hl_top(u) - 0.031)


def hl_outline(n=34):
    rr = [0.0] * (2 * n)
    rr[0], rr[n - 1], rr[n], rr[2 * n - 1] = 0.005, 0.005, 0.005, 0.005
    return sk.round_poly(hl.band(HL_U0, HL_U1, hl_bot, hl_top, n), rr, 3)


HL = hl.Unit(side, hl_outline(), depth=lambda u, z: lerp(0.066, 0.024, smooth01((u - 0.80) / 0.28)), grid=0.030, name=NAME)
HL.pad(sk.round_poly(hl.band(0.345, 0.780, lambda u: hl_bot(u) + 0.013, lambda u: hl_top(u) - 0.044, 12), [0.010] + [0.0] * 10 + [0.010] * 2 + [0.0] * 10 + [0.010], 3),
       depth=0.042, mat="LampBezel", base="LampBezel", thick=0, tag=None)
for uc in (0.420, 0.525, 0.630, 0.735):
    HL.projector(uc, hl_mid(uc) + 0.004, r=0.021, ring=0.007, N=12)
HL.guide([(u, hl_top(u) - 0.020) for u in np.linspace(0.245, 1.072, 26)], width=0.022, taper=lambda t: lerp(1.0, 0.55, smooth01((t - 0.80) / 0.20)))
HL.guide([(u, hl_bot(u) + 0.021) for u in np.linspace(0.808, 1.000, 8)], width=0.026, mat="LensAmber", tag="TurnFront")

# ------------------------------------------------------------------ tail lamps (cartaillamps.py): a slim blade unit a side
# in the tail's dark visor, from beside the centre out to its end: the red light guide carries the light blade across
# the centre (a lit strip on the skin) on through the unit, the amber turn lamp fills the unit's outer end. The white
# reverse lamp stays the centre lamp over the diffuser (on the skin).
def tl_band(a0, a1, f0, f1, n=14, r=(0.008, 0.008, 0.008, 0.008)):
    """An outline on the tail between z = f0(a) and z = f1(a) from a0 to a1 (distance from the tail's centre line),
    corners rounded by r (inner foot, outer foot, outer top, inner top)."""
    aa = np.linspace(a0, a1, n)
    pts = tp([(a, f0(a)) for a in aa] + [(a, f1(a)) for a in aa[::-1]])
    rr = [0.0] * (2 * n)
    rr[0], rr[n - 1], rr[n], rr[2 * n - 1] = r
    return [(p.x, p.y) for p in sk.round_poly(pts, rr, 3)]


def tl_lo(a):
    return 0.662 + 0.010 * smooth01((a - 0.85) / 0.10)          # the foot rises a little at the end, clear of the visor's
                                                                # lower edge rising to its corner


def tl_hi(a):
    return 0.712


TL_A0, TL_A1 = 0.300, 0.955
TLU = tl.Unit(side, tl_band(TL_A0, TL_A1, tl_lo, tl_hi, 16, (0.004, 0.008, 0.008, 0.004)),
              depth=lambda u, z: lerp(0.042, 0.028, smooth01((U - u - 0.75) / 0.20)), name=NAME)
TLU.bar(tp([(a, 0.686) for a in np.linspace(TL_A0 + 0.012, 0.752, 16)]), width=0.020)
TLU.block(tl_band(0.770, TL_A1 - 0.012, lambda a: tl_lo(a) + 0.008, lambda a: tl_hi(a) - 0.008, 8, (0.003, 0.006, 0.006, 0.003)),
          mat="LensAmber", tag="TurnRear")
TAIL_UNITS = [TLU]


def side_regions(left):
    R, L = [], []
    us = sh.us
    # ---- creases: the waist, the door's top and the foot of the glass; the splitter's edge
    L.append(Line([(u, side.zf[4](u)) for u in us if uy(-1.74) <= u <= uy(1.92)], sharp=True, step=0.3))
    for k in (5, 6):
        L.append(Line([(u, side.zf[k](u)) for u in us if uy(Y_C) <= u <= uy(0.86) and sh.z_top(u) > side.zf[k](u) + 0.03], sharp=True, step=0.3))
    L.append(Line([(u, side.zf[1](u)) for u in us if u <= UN + 0.25], sharp=True, step=0.3))
    # ---- the dark blade round the whole car: splitter, sills, the diffuser's edge; a light line along each sill
    lo = [(u, side.zf[0](u) + 0.005) for u in us]
    hi = [(u, side.zf[2](u)) for u in us]
    R.append(Region([(-0.1, lo[0][1])] + lo + [(U + 0.1, lo[-1][1]), (U + 0.1, hi[-1][1])] + hi[::-1] + [(-0.1, hi[0][1])],
                    level=None, mat="Trim", step=0.2, name="blade"))
    ys = list(np.linspace(-0.74, 0.70, 13))
    R.append(Region(SV([(y, ZB(y) + 0.056) for y in ys] + [(y, ZB(y) + 0.070) for y in reversed(ys)]), level=0.001, mat="Accent", step=0.2, name="line"))
    # ---- wheel openings with a slim dark lip
    for uc in (uAF, uAR):
        R.append(Region(sk.ring((uc, WR), RA + 0.014, 44, -40, 220), inner=sk.ring((uc, WR), RA, 44, -40, 220), level=-0.028, hole=True,
                        ramp_mat="Trim", step=0.2, name="arch"))
    # ---- nose: the intake under the leading edge, an air curtain at each corner; the head lamps' openings
    # (carheadlamps) and between them a slim dark visor with the light blade that links their light guides
    R.append(Region(sk.round_poly([(-0.30, 0.178), (0.56, 0.178), (0.47, 0.288), (-0.30, 0.288)], 0.03, 3), level=-0.035, ramp=0.012,
                    mat="GrilleDark", ramp_mat="Trim", name="mouth"))
    R.append(Region(sk.rrect(0.665, 0.200, 0.725, 0.288, 0.02), level=-0.030, ramp=0.008, mat="GrilleDark", ramp_mat="Trim", name="curtain"))
    v0, v1, zl = hl_bot(HL_U0) + 0.005, hl_top(HL_U0) - 0.005, hl_top(HL_U0) - 0.020
    R.append(Region([(-0.20, v0), (HL_U0 - 0.004, v0), (HL_U0 - 0.004, v1), (-0.20, v1)], level=-0.003, ramp=0.002, mat="Trim", ramp_mat="Trim",
                    name="visor"))
    R += HL.regions()
    R.append(Region(sk.strip([(u, zl) for u in (-0.20, 0.0, HL_U0 - 0.030)], 0.022), level=0.0, ramp=0.002, mat="LensWhite", ramp_mat="Trim",
                    name="Headlight"))                  # (flush with the nose: its glow shell is the car's foremost point, as the old blade's was)
    # ---- flank: the outlet behind the front wheel, the intake at the end of the door's channel
    R.append(Region(SV(sk.rrect(-0.875, 0.34, -0.825, 0.56, 0.015)), level=-0.020, ramp=0.008, mat="GrilleDark", ramp_mat="Trim", name="outlet"))
    R.append(Region(SV(sk.round_poly([(0.752, zrow(2, 0.752) + 0.03), (0.850, zrow(2, 0.850) + 0.03), (0.850, zrow(4, 0.850) - 0.035),
                                      (0.752, zrow(4, 0.752) - 0.035)], 0.02, 3)), level=None, mat="GrilleDark", name="intake"))
    # ---- side window: the canopy's dark side from the foot of the glass up to the roof rail itself (its upper
    # edge is the patch's border, station for station), the pane in it running out to a point behind the door
    R.append(Region([(us[i], sh.ZA[i]) for i in range(iA, iB + 1)] + [(us[i], side.zf[6](us[i]) + 0.004) for i in range(iB - 1, iA, -1)],
                    level=None, mat="Trim", step=0.3, name="dlo"))
    f = lambda m, lo_, h: (lambda y: zt(y) - m - zg(y) - lo_ > h)
    yA, yB = scan(f(0.034, 0.020, 0.05), Y_C, 0.2), scan(f(0.034, 0.020, 0.03), 0.95, 0.3)
    R.append(Region(SV(band(yA, yB, 0.020, 0.034, r=0.02)), level=-0.005, ramp=0.003, mat="Glass", ramp_mat="Rubber", name="glass_side"))
    # ---- tail: the dark visor with the red blade and the turn lamps in its ends; the diffuser; the centre lamp
    R.append(Region(tp(sk.round_poly([(-0.20, 0.622), (0.80, 0.622), (1.00, 0.668), (1.00, 0.748), (-0.20, 0.748)], [0, 0.03, 0.01, 0.02, 0], 3)),
                    level=-0.004, ramp=0.004, mat="Trim", name="tailvisor"))
    R.append(Region(tr(-0.20, 0.670, 0.284, 0.702, 0.004), level=-0.001, ramp=0.002, mat="LensRed", name="Brake"))
    for un in TAIL_UNITS:                   # the lamps' openings (cartaillamps)
        R += un.regions()
    R.append(Region(tp(sk.round_poly([(-0.20, 0.312), (0.70, 0.312), (0.62, 0.468), (-0.20, 0.468)], 0.03, 3)), level=-0.040, ramp=0.014,
                    mat="GrilleDark", ramp_mat="Trim", name="diffuser"))
    R.append(Region(tr(-0.20, 0.515, 0.105, 0.545, 0.006), level=0.002, ramp=0.003, mat="LensWhite", ramp_mat="Trim", name="Reverse"))
    # ---- shut lines, over the rest: the door (its front edge raked like the screen pillar), the charging flap (left)
    ys = list(np.linspace(0.52, -0.58, 14))
    C = sk.round_poly([(-0.78, 0.270), (0.52, 0.270)] + [(y, min(zrow(5, y) - 0.012, zt(y) - 0.016)) for y in ys],
                      [0.03, 0.03, 0.03] + [0] * 12 + [0.04], 3)
    rg, ln = sk.groove(SV(C), closed=True)
    R += rg
    L += ln
    if left:
        rg, ln = sk.groove(SV(sk.rrect(1.625, 0.708, 1.745, 0.796, 0.02)), closed=True, width=0.006, depth=0.004)
        R += rg
        L += ln
    return R, L


def sym(half):
    half = [(max(0.0, float(p[0])), float(p[1])) for p in half]
    half[0], half[-1] = (0.0, half[0][1]), (0.0, half[-1][1])
    return half + [(-x, y) for x, y in reversed(half) if x > 1e-6]


def screen(e1, e2, xs_of, r=0.04, n1=7):
    """A pane's outline between two edges y = e(x) and its sides x = xs_of(y)."""
    x1 = x2 = 0.5
    for _ in range(12):
        x1 = xs_of(e1(x1))
        x2 = xs_of(e2(x2))
    pts = [(x, e1(x)) for x in np.linspace(0.0, x1, n1)]
    pts += [(xs_of(y), y) for y in np.linspace(e1(x1), e2(x2), 7)[1:-1]]
    pts += [(x, e2(x)) for x in np.linspace(x2, 0.0, 6)]
    rr = [0.0] * len(pts)
    rr[n1 - 1] = rr[n1 + 5] = r
    return sym([(p.x, p.y) for p in sk.round_poly(pts, rr, 4, closed=False)])


XG = Pchip([0.30, 0.60, 0.90, 1.30, 1.70, 2.00], [0.72, 0.56, 0.47, 0.38, 0.29, 0.22])       # the canopy glass's half width behind the doors
Y_T1, Y_T2 = 0.78, 0.81                                                                     # the bow between roof pane and back pane


def xg(y):
    return min(sh.xB(y) - 0.034, XG(y))


def head(x):
    """The bow between windscreen and roof pane."""
    return -0.02 + 0.10 * (x / 0.6) ** 2


def top_regions():
    R, L = [], []
    for c in sh.creases:
        L.append(Line(c, sharp=True, step=0.2))
    L.append(Line([(X_CREST, y) for y in np.linspace(-1.80, -0.82, 15)], sharp=True, step=0.2))      # the fender's ridge
    # ---- the outlet in the nose
    duct = sym([(p.x, p.y) for p in sk.round_poly([(0.0, -1.74), (0.27, -1.74), (0.34, -1.56), (0.0, -1.56)], [0, 0.03, 0.03, 0], 3, closed=False)])
    R.append(Region(duct, level=-0.022, ramp=0.012, mat="GrilleDark", ramp_mat="Trim", name="duct"))
    # ---- the canopy's dark surround: from the roof rail (the patch's border, station for station) in to the glass,
    # and behind the doors the flank down to the shoulder, running out in a point along the back pane
    (bx, by), (ex, ey) = sh.B[iK], sh.B[iB]
    y2 = ey + 0.34
    R.append(Region([sh.B[i] for i in range(iK, iB + 1)] + [(XG(y2) + 0.010, y2)] + [(xg(y) - 0.050, y) for y in np.linspace(y2 - 0.04, by + 0.07, 34)],
                    level=None, mat="Trim", step=0.3, name="canopy"))
    # ---- windscreen, roof pane and the teardrop of a back pane, dark bows between them
    w1 = screen(lambda x: sh.ycr(0, x) + 0.030, head, xg, n1=11)
    w2 = screen(lambda x: head(x) + 0.030, lambda x: Y_T1, xg)
    ys = list(np.linspace(Y_T2, 1.90, 12))
    half = [(0.0, Y_T2)] + [(xg(y), y) for y in ys] + [(0.12, 2.00), (0.0, 2.005)]
    w3 = sym([(p.x, p.y) for p in sk.round_poly(half, [0, 0.03] + [0] * 10 + [0.06, 0.05, 0], 4, closed=False)])
    for g in (w1, w2, w3):
        R.append(Region(sk.offset_poly(g, 0.016), mat="Trim"))
    for g, nm in ((w1, "glass_front"), (w2, "glass_roof"), (w3, "glass_rear")):
        R.append(Region(g, level=-0.004, ramp=0.003, mat="Glass", ramp_mat="Rubber", name=nm))
    # ---- a louvred vent in each shoulder over the rear wheel
    x1 = min(sh.xB(y) for y in (1.14, 1.32, 1.50)) - 0.030
    R.append(Region(sk.rrect(x1 - 0.085, 1.14, x1, 1.50, 0.02), level=-0.010, ramp=0.006, mat="GrilleDark", ramp_mat="Trim", name="vent"))
    return R, L


root = cp.empty(NAME)
skin, T = sh.build(side_regions, top_regions)
rig = cp.lamp_rig(root, {s_: sh.tagged(s_[-1], "Reverse") for s_ in ("Reverse_L", "Reverse_R")})     # the centre lamp (skin)
HL.build(rig, extra={"Headlight": {s: sh.tagged(s, "Headlight") for s in "LR"}})      # (the blade on the visor lights up with them)
TL_OBJS = tl.build(TAIL_UNITS, rig, extra={"Brake": {s: sh.tagged(s, "Brake") for s in "LR"}})     # (... and the blade across the tail with the tail lamps)
it = Geo()
sh.lining(it, zg, Y_COWL - 0.1, 2.06)
body, panes = sh.finish(root, [("glass_front", "LR", "body_glass_front"), ("glass_roof", "LR", "body_glass_roof"), ("glass_rear", "LR", "body_glass_rear"),
                               ("glass_side", "L", "body_glass_L"), ("glass_side", "R", "body_glass_R")])
HL.attach(body)
tl.attach(TL_OBJS, body)
SG = cp.Surf(body, *panes)


def both(pts):
    """A path across the car from its mirror image to itself (pts: the left half, centre line outward)."""
    return [Vector((-p.x, p.y, p.z)) for p in reversed(pts[1:])] + list(pts)


# ------------------------------------------------------------------ details
d = Geo()
SLAT = [(-0.006, -0.004), (0.006, -0.004), (0.006, 0.004), (-0.006, 0.004)]
for z in (0.213, 0.257):                                                                     # two blades across the nose intake
    d.sweep(both([side.P(u, z, -0.014) for u in np.linspace(0.0, 0.46, 7)]), SLAT, "Trim", up=(0, 0, 1))
for y in (-1.700, -1.650, -1.600):                                                           # the nose outlet's slats
    d.slab((0.0, y, SG.z(0.0, y) + 0.010), (1, 0, 0), (0, math.cos(0.6), math.sin(0.6)), (0.24, 0.016, 0.003), "Trim", 0.001, 1)
# the diffuser's fins and the two thruster nozzles (a teal glow deep inside each)
for x in (0.12, 0.235, 0.475, 0.59):
    for sx in (1, -1):
        y0 = SG.yr(sx * x, 0.39)
        d.rbox((sx * x - 0.006, y0 - 0.02, 0.330), (sx * x + 0.006, y0 + 0.034, 0.450), "Trim", 0.003, 1)
NOZ_X, NOZ_Z, NOZ_R, NOZ_L = 0.355, 0.386, 0.056, 0.13
for sx in (1, -1):
    ym = side.P(U - NOZ_X, NOZ_Z).y - 0.004
    cp.exhaust_tip(d, (sx * NOZ_X, ym, NOZ_Z), r=NOZ_R, length=NOZ_L, mat_name="ChromeDark", N=16)
    d.disc((sx * NOZ_X, ym - NOZ_L * 0.8 + 0.004, NOZ_Z), (0, 1, 0), NOZ_R * 0.78 - 0.003, "Accent", 14)
# flanks (built for the car's left, mirrored): the camera pod that stands in for a mirror, the shoulder vent's louvres
Lg = Geo()
xs = SG.x(-0.50, 0.790)
Lg.rbox((xs - 0.012, -0.545, 0.782), (xs + 0.045, -0.485, 0.798), "Trim", 0.006, 1)
Lg.rbox((xs + 0.030, -0.570, 0.772), (xs + 0.072, -0.450, 0.812), "Trim", 0.012, 2)
Lg.disc((xs + 0.051, -0.4495, 0.792), (0, 1, 0), 0.011, "LensDeep", 10)
xv = min(sh.xB(y) for y in (1.14, 1.32, 1.50)) - 0.030 - 0.0425
for y in np.linspace(1.185, 1.455, 5):
    Lg.slab((xv, y, SG.z(xv, y) + 0.006), (1, 0, 0), (0, math.cos(0.45), math.sin(0.45)), (0.034, 0.014, 0.0025), "Trim", 0.001, 1)
d.both(Lg)
Lg.bm.free()
# one wiper, parked along the cowl; the aerial fin on the spine
cp.wiper(d, SG, (0.10, Y_COWL + 0.05), (-0.34, Y_COWL + 0.15), blade=0.62)
z0, z1 = SG.z(0.0, 1.45), SG.z(0.0, 1.68)
d.prism([(1.45, z0 - 0.004), (1.68, z1 - 0.004), (1.686, z1 + 0.040), (1.655, z1 + 0.047)], "Trim", (-0.011, 0.0, 0.0), (0, 1, 0), (0, 0, 1), 0.022)
d.to_object("body_details", body)

# ------------------------------------------------------------------ cockpit: two seats either side of a console, a yoke,
# a display across the deep dashboard under the screen; a tray under the back pane with the drive unit's cover
ys = list(np.arange(-0.62, 0.80, 0.2)) + [0.82]
wall = [(side.P(uy(y), zg(y)).x - 0.03 - DEPTH(y), y, zg(y) + 0.004) for y in ys]
ZFL = 0.20
for sx in (1, -1):
    it.grid([[(sx * w[0], w[1], ZFL) for w in wall], [(sx * w[0], w[1], w[2]) for w in wall]], "Interior", (-sx, 0, 0))
it.grid([[(-w[0], w[1], ZFL) for w in wall], [(w[0], w[1], ZFL) for w in wall]], "Interior", (0, 0, 1))
w0, w1 = wall[0], wall[-1]
it.poly([(-w0[0], w0[1], ZFL), (w0[0], w0[1], ZFL), (w0[0], w0[1], 0.42), (-w0[0], w0[1], 0.42)], "Interior", (0, 1, 0))      # under the dashboard
xb = list(np.linspace(-w1[0], w1[0], 11))
it.grid([[(x, w1[1], ZFL) for x in xb], [(x, w1[1], min(sh.top.z(x, w1[1]) - 0.04, 0.99)) for x in xb]], "Interior", (0, -1, 0))
yT = list(np.linspace(w1[1], 2.02, 9))
it.grid([[(t * (XG(y) + 0.10), y, sh.top.z(t * (XG(y) + 0.10), y) - 0.075) for y in yT] for t in np.linspace(-1.0, 1.0, 9)], "Interior", (0, 0, 1))
zc = sh.top.z(0.0, 1.35)
ay = Vector((0.0, 1.0, -0.139)).normalized()
it.slab((0.0, 1.35, zc - 0.062), (1, 0, 0), ay, (0.17, 0.40, 0.010), "Dash", 0.006, 1)
for sx in (1, -1):
    it.slab((sx * 0.10, 1.35, zc - 0.0505), (1, 0, 0), ay, (0.008, 0.36, 0.002), "Accent")
# the dashboard's top: a tray under the windscreen from the cowl back, as wide as the glass over it
cow = list(reversed(sh.creases[0]))                       # the cowl from the centre line outward: (x, y)


def xdash(y):
    return min(float(np.interp(y, [p[1] for p in cow], [p[0] for p in cow])), xg(y)) + 0.05


Y_D = -0.42
yD = list(np.linspace(Y_COWL + 0.02, Y_D, 9))
it.grid([[(t * xdash(y), y, min(0.745, sh.top.z(t * xdash(y), y) - 0.035)) for y in yD] for t in np.linspace(-1.0, 1.0, 9)], "Dash", (0, 0, 1))
xd = list(np.linspace(-xdash(Y_D), xdash(Y_D), 9))
it.grid([[(x, Y_D, min(0.745, sh.top.z(x, Y_D) - 0.035)) for x in xd], [(x, Y_D + 0.05, 0.56) for x in xd], [(x, Y_D - 0.04, 0.40) for x in xd]],
        "Dash", (0, 1, 0))
it.rbox((-0.36, Y_D - 0.050, 0.752), (0.36, Y_D - 0.036, 0.862), "Dash", 0.006, 1)             # the display
it.poly([(-0.345, Y_D - 0.0355, 0.762), (0.345, Y_D - 0.0355, 0.762), (0.345, Y_D - 0.0355, 0.852), (-0.345, Y_D - 0.0355, 0.852)], "Screen", (0, 1, 0))
# the yoke: two grips, a bar under the hub, its column
a = math.radians(20.0)
ax = Vector((0.0, math.cos(a), math.sin(a)))                 # toward the driver and up
vu, vw = Vector((0.0, -math.sin(a), math.cos(a))), Vector((1.0, 0.0, 0.0))
C = Vector((0.36, -0.20, 0.665))
for s in (1, -1):
    it.bar(C + vw * (s * 0.150) - vu * 0.050, C + vw * (s * 0.150) + vu * 0.070, 0.034, 0.030, "Dash", ax, 0.010)
    it.bar(C + vw * (s * 0.030), C + vw * (s * 0.150) + vu * 0.005, 0.030, 0.018, "Dash", ax, 0.006)
it.bar(C - vw * 0.150 - vu * 0.042, C + vw * 0.150 - vu * 0.042, 0.030, 0.022, "Dash", ax, 0.008)
it.cyl(C - ax * 0.035, C + ax * 0.012, 0.050, "Dash", 12)
it.cyl(C - ax * 0.26, C - ax * 0.03, 0.022, "Dash", 8)
for sx in (1, -1):
    cp.seat(it, sx * 0.37, -0.02, 0.37, w=0.46, cushion=0.44, back_h=0.58, recline=28.0, bolster=0.05)
it.rbox((-0.12, -0.50, 0.19), (0.12, 0.62, 0.40), "Dash", 0.03)                                # the console
it.to_object("body_interior", body)

# ------------------------------------------------------------------ underside: flat, the battery under the floor
ul = Geo()
wells = []
for uc, yc in ((uAF, AXF), (uAR, AXR)):
    rim = [side.P(uc + RA * math.cos(math.radians(a)), WR + RA * math.sin(math.radians(a)), -0.028) for a in lin(-40.0, 220.0, 41)]
    wells.append((rim, (yc, WR)))
sh.underside(ul, wells, 0.50, 0.19)
u_ = Geo()
u_.both(ul)
ul.bm.free()
u_.rbox((-0.50, -0.80, 0.118), (0.50, 0.84, 0.166), "Chassis", 0.02)                           # the battery
for sx in (1, -1):
    for yc in (AXF, AXR):
        u_.cyl((sx * 0.50, yc, 0.33), (sx * 0.66, yc, WR), 0.026, "Chassis", 8)                # half shaft
        u_.cyl((sx * 0.50, yc - 0.17, 0.22), (sx * 0.64, yc, WR - 0.11), 0.022, "Chassis", 8)  # wishbone
        u_.cyl((sx * 0.50, yc + 0.17, 0.22), (sx * 0.64, yc, WR - 0.11), 0.022, "Chassis", 8)
u_.to_object("body_under", body)

# ------------------------------------------------------------------ wheels: covers with nine slim slots and a teal ring
RIM = 0.262


def aero(Wd, dish):
    af = cw.flange_a(Wd)
    a0 = af - dish
    return dict(R=WR, W=Wd, rim_R=RIM, N=44, tyre=dict(grooves=4, bulge=0.008, groove_w=0.010, groove_d=0.006),
                disc=dict(r=0.185, a=a0 - 0.060),
                face=[dict(kind="disc", prof=[(a0 + 0.004, 0.0), (a0 + 0.004, 0.055), (a0, 0.075), (a0, 0.215), (af - 0.014, RIM - 0.012)],
                           th=0.012, mat="RimAero", wall="RimDark", N=48,
                           holes=dict(n=9, shape="trap", r0=0.105, r1=0.200, w0=0.007, w1=0.017, fillet=0.004)),
                      dict(kind="ring", prof=[(a0 + 0.001, 0.243), (a0 + 0.005, 0.239), (a0 + 0.005, 0.227), (a0 + 0.001, 0.223)], mat="Accent", N=48),
                      dict(kind="cap", r=0.040, a=a0 + 0.004, h=0.006, mat="RimShade", shape="flat")])


cw.add_wheels(root, aero(WF_, 0.012), aero(WRR, 0.018), TF, TR, AXF, AXR)

# ------------------------------------------------------------------ z-fighting, checks, report, save
cp.finish(root, rig, NAME, OUT)
