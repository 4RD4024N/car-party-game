"""
The small three-door off-roader ("Niva"): a tall narrow box on big wheels - upright dark front panel with round
lamps and the turn lamps over them, a bonnet that wraps down onto the wings, slab flanks with flared wheel openings,
bright bumper bars with black ends, tall rear lamps, a raked tailgate. Built for Unity (ARABA_MODELI_TEKNIK.md) from
designed surfaces (carskin.py), with the details and wheels of carparts.py / carwheels.py. Same wheelbase, track,
tyre size and bounding box as the model before it. No lettering.

  blender -b --python gen_lada_niva.py -- <out .blend>

Blender: Z up, front -Y, car's left +X, metres, ground Z=0.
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

NAME = "lada-niva"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None

cp.reset()
cp.materials(CarPaint=((0.50, 0.62, 0.78), 0.35, 0.30),
             Seat=((0.26, 0.17, 0.10), 0.0, 0.70))               # brown vinyl

# ------------------------------------------------------------------ the measures the game takes (kept as they were)
AX = 1.10                       # axles at -AX, +AX
TRACK = 0.715                   # half track
WR = 0.345                      # tyre radius
RA = 0.40                       # wheel opening radius
YF, YR, HW = -1.76, 1.77, 0.84  # the body's front and rear faces, its half width
Y_BF, Y_BR = -1.870, 1.875      # the bumpers' faces (the bounding box's ends)
X_MIRROR = 0.91                 # the mirror tips (the bounding box's width)
TAN52 = math.tan(math.radians(52.0))


# ------------------------------------------------------------------ top view: a box with rounded corners
def outline(x, y):
    k = x / HW
    f = smooth01((-1.45 - y) / 0.30)
    r = smooth01((y - 1.45) / 0.30)
    y2 = y + 0.012 * k * k * smooth01((-1.55 - y) / 0.2) - 0.010 * k * k * smooth01((y - 1.55) / 0.2)
    return x * (1 - 0.018 * f * f - 0.018 * r * r), y2


G = sk.Guide([outline(p.x, p.y) for p in sk.arc_path([(0, YF), (HW, YF), (HW, YR), (0, YR)], [0.10, 0.09], 0.004)])
G.T[0], G.T[-1] = (1.0, 0.0), (-1.0, 0.0)
assert np.all(np.diff(G.P[:, 1]) > -1e-9), "outline folds back"
U = G.U
uy = G.u_of_y

# ------------------------------------------------------------------ the lines of the side view
ZBOT = Pchip([-1.80, -1.55, -1.30, -1.00, 1.30, 1.55, 1.80], [0.50, 0.50, 0.40, 0.33, 0.33, 0.46, 0.46])            # lower edge
ZE = Pchip([-1.95, -1.76, -1.20, -0.70, -0.50, 1.00, 1.50, 2.00], [0.955, 0.965, 1.035, 1.100, 1.080, 1.080, 1.000, 1.000])   # wing top / bonnet edge
CR = Pchip([-1.95, -1.76, -1.20, -0.72, -0.60, 2.00], [0.010, 0.014, 0.035, 0.020, 0.0, 0.0])                       # the bonnet's crown
ZPRESS, ZFOOT, ZRAIL = 0.86, 1.10, 1.62          # the flank's pressed line, the foot of the glass, the roof rail


def t_low(x, y):
    return ZE(y) + CR(y) * (1.0 - min(abs(x) / 0.75, 1.2) ** 2.2)


def section(y, cabin):
    """(z, inward offset) rows, bottom to top: sill, the slab flank with its pressed line (row 4), then either the
    shoulder rolling in to the foot of the glass (row 8) and the glass up past the rail, or the wing on past the
    bonnet's edge."""
    zb = ZBOT(y)
    rows = [(zb, 0.045), (zb + 0.03, 0.020), (zb + 0.10, 0.004), (lerp(zb, ZPRESS, 0.55), 0.000), (ZPRESS, 0.000)]
    if cabin:
        return rows + [(0.96, 0.003), (1.05, 0.010), (1.092, 0.040), (ZFOOT, 0.095), (1.36, 0.1675), (ZRAIL, 0.240), (1.85, 0.304)]
    ze = ZE(y)
    return rows + [(ze - 0.05, 0.003), (ze, 0.006), (ze + 0.03, 0.010), (ze + 0.08, 0.020), (ze + 0.25, 0.10), (ze + 0.45, 0.25), (ze + 0.70, 0.50)]


NOSE = [(0.50, 0.040), (0.53, 0.016), (0.57, 0.004), (0.66, 0.000), (0.86, 0.000), (0.915, 0.002), (0.965, 0.006), (0.995, 0.012), (1.045, 0.03),
        (1.20, 0.15), (1.40, 0.35), (1.65, 0.60)]
TAIL = [(0.46, 0.040), (0.49, 0.016), (0.53, 0.004), (0.62, 0.000), (0.86, 0.000), (0.96, 0.002), (1.05, 0.006), (1.10, 0.012), (1.15, 0.03),
        (1.30, 0.15), (1.50, 0.35), (1.75, 0.60)]
SECT = [(-1.55, False), (-1.30, False), (-1.00, False), (-0.76, False), (-0.66, True), (0.00, True), (1.30, True), (1.55, True)]
side = sk.Side(G, [(0.0, NOSE), (0.55, NOSE)] + [(uy(y), section(y, c)) for y, c in SECT] + [(U - 0.55, TAIL), (U, TAIL)],
               kinks={4: [(0.0, 0.0), (0.55, 0.0), (uy(-1.55), 1.0), (uy(1.55), 1.0), (U - 0.55, 0.0), (U, 0.0)],
                      8: [(0.0, 0.0), (uy(-0.76), 0.0), (uy(-0.66), 1.0), (uy(1.55), 1.0), (U - 0.55, 0.0), (U, 0.0)]})

# ------------------------------------------------------------------ the canopy: windscreen, the flat roof, the raked tailgate
ZP = sk.profile([(-1.20, 0.590), (-0.215, 1.615), (0.55, 1.628), (1.335, 1.615), (2.10, 0.652)], [0.12, 4.0, 0.10])


def t_can(x, y):
    k = (abs(x) / 0.80) ** 2
    return ZP(y - 0.05 * k * (1.0 - smooth01((y + 0.2) / 0.4))) - 0.03 * x * x


# ------------------------------------------------------------------ the shell
Y_HOOD, UR_GATE = -0.86, 0.585          # where the bonnet's rear edge and the tailgate's sides cross the rounded edge
SETBACK = Pchip([0.0, 0.70, uy(-1.50), uy(-0.90), uy(-0.60), uy(-0.20), uy(1.30), uy(1.55), U - 0.70, U],
                [0.012, 0.014, 0.035, 0.035, 0.020, 0.028, 0.028, 0.020, 0.012, 0.012])
ZROWS = [0.40, 0.45, 0.50, 0.56, 0.62, 0.68, 0.74, 0.80, 0.91, 0.99, 1.16, 1.22, 1.28, 1.34, 1.40, 1.46, 1.52, 1.58]
sh = sk.Shell(side, t_low, t_can, sk.stations(G, 0.07, 0.03), SETBACK, k=3, cuts=[(uy(Y_HOOD), 0.008), (U - UR_GATE, 0.008)], zrows=ZROWS, top_w=0.9)
Y_COWL = sh.feet[0]                     # the windscreen's foot on the centre line


def zt(y):
    return sh.z_top(uy(y))


def SV(pts):
    """Side view (y, z) -> the side patch's (u, z)."""
    return [(uy(p[0]), p[1]) for p in pts]


def pane(y0, y1, lo, m, rake=None, r=0.03, step=0.04):
    """A side window: from 'lo' over the glass's foot to 'm' under the roof rail / pillar edge; rake: y where a
    hind edge raked like the tailgate meets the foot."""
    ys = list(np.arange(y0, y1 - 1e-6, step)) + [y1]
    n = len(ys)

    def top(y):
        z = zt(y) - m
        return min(z, ZFOOT + lo + (rake - y) * TAN52) if rake is not None else z
    pts = [(y, ZFOOT + lo) for y in ys] + [(y, top(y)) for y in reversed(ys)]
    rr = [0.0] * (2 * n)
    for k in (0, n - 1, n, 2 * n - 1):
        rr[k] = r
    return [(p.x, p.y) for p in sk.round_poly(pts, rr, 3)]


def scan(f, a, b, step=0.004):
    y = a
    while y < b and not f(y):
        y += step
    return y


def tr(a0, z0, a1, z1, r=0.012):
    """A rounded rectangle on the tail, by distance from the tail's centre line."""
    return sk.rrect(U - a1, z0, U - a0, z1, r)


# ------------------------------------------------------------------ lamps (carheadlamps_classic.py): a seven-inch sealed
# beam each side in the dark panel - a bright ring, a domed fluted glass, the reflector bowl and its bulb behind it; over
# it, in a black surround, the parking lamp (white, inboard) and the turn lamp (amber, outboard) with ribbed lenses
PANEL_LVL, SIDE_LVL = -0.006, 0.003         # the dark panel's level, the side lamps' surround
LAMP_C, LAMP_R = (0.600, 0.705), 0.083
HL = cl.Unit(side, sk.ring(LAMP_C, LAMP_R, 32), depth=0.088, base=PANEL_LVL, seat=0.004, crown=0.002, dome=0.010, margin=0.012,
             flutes=dict(dir="v", pitch=0.015, amp=0.0022), gap=0.004, gasket=0.006, wall="LampSilver", edge=0.022, name=NAME + " head")
HL.bezel(0.013, 0.008)
HL.reflector(LAMP_C[0], LAMP_C[1], w=0.148, depth=0.056, flange=0.005, bulb=0.012)
RIBS = dict(dir="h", pitch=0.012, amp=0.0016)
PARK = cl.Unit(side, sk.rrect(0.466, 0.860, 0.583, 0.920, 0.008), depth=0.020, base=SIDE_LVL, seat=0.002, crown=0.003, margin=0.006, flutes=RIBS,
               gap=0.003, lens="LensWhite", name=NAME + " parking")
TURN = cl.Unit(side, sk.rrect(0.595, 0.860, 0.734, 0.920, 0.008), depth=0.020, base=SIDE_LVL, seat=0.002, crown=0.003, margin=0.006, flutes=RIBS,
               gap=0.003, lens="LensAmber", lens_tag="TurnFront", name=NAME + " turn")

# ------------------------------------------------------------------ tail lamps (cartaillamps_classic.py): the tall
# cluster on each rear corner in its black surround - red, amber, white, red from the top down, each cell a solid
# pressed lens (ribbed level, the reverse lens fluted upright) in its own opening. The tailgate's shut line runs well
# inboard (a = 0.585) and under the cluster (z = 0.585): nothing crosses it.
TAIL_LVL = 0.003                # the black surround the cells sit in
TAILS = tc.cluster(side, [(tr(0.605, 0.865, 0.715, 0.942, 0.005), "LensRed", "Brake"),
                          (tr(0.605, 0.791, 0.715, 0.857, 0.005), "LensAmber", "TurnRear"),
                          (tr(0.605, 0.721, 0.715, 0.783, 0.005), "LensWhite", "Reverse"),
                          (tr(0.605, 0.638, 0.715, 0.713, 0.005), "LensRed", "Brake")],
                   gap=0.003, gap_mat="Trim", base=TAIL_LVL, seat=0.003, crown=0.001, margin=0.005, name=NAME + "_tail")


def side_regions(left):
    R, L = [], []
    us = sh.us
    L.append(Line([(u, side.zf[4](u)) for u in us if uy(-1.62) <= u <= uy(1.62)], sharp=True, step=0.3))                                        # pressed line
    L.append(Line([(u, side.zf[8](u)) for u in us if uy(-0.62) <= u <= uy(1.62) and sh.z_top(u) > side.zf[8](u) + 0.03], sharp=True, step=0.3))  # foot of the glass
    # ---- wheel openings: a flare pressed out round each
    for uc in (uy(-AX), uy(AX)):
        R.append(Region(sk.ring((uc, WR), RA + 0.060, 44, -40, 220), inner=sk.ring((uc, WR), RA + 0.014, 44, -40, 220), level=0.022, sharp=(True, True), step=0.2))
        R.append(Region(sk.ring((uc, WR), RA + 0.008, 44, -40, 220), inner=sk.ring((uc, WR), RA, 44, -40, 220), level=-0.010, hole=True, step=0.2, name="arch"))
    R.append(Region(SV(sk.rrect(-0.62, 0.345, 0.62, 0.425, 0.012)), level=0.006, ramp=0.006, mat="Trim"))          # rubbing strip on the door
    # ---- nose: the dark panel in a bright surround, the round lamps' openings in it, the parking / turn lamps over them
    R.append(Region(sk.rrect(-0.2, 0.588, 0.752, 0.822, 0.030), level=0.004, ramp=0.004, mat="Chrome"))
    R.append(Region(sk.rrect(-0.2, 0.598, 0.742, 0.812, 0.024), level=-0.006, ramp=0.006, mat="Trim", name="panel"))
    R += HL.regions()
    R.append(Region(sk.rrect(0.458, 0.852, 0.742, 0.928, 0.010), level=SIDE_LVL, ramp=0.003, mat="Trim"))
    R += PARK.regions() + TURN.regions()
    R.append(Region(SV(sk.rrect(-1.62, 0.872, -1.56, 0.905, 0.008)), level=0.002, ramp=0.003, mat="LensAmber", ramp_mat="Trim"))
    # ---- tail: the tall lamp clusters (red, amber, white, red), the tailgate's lock
    R.append(Region(tr(0.598, 0.628, 0.722, 0.952, 0.010), level=TAIL_LVL, ramp=0.003, mat="Trim"))
    for un in TAILS:
        R += un.regions()
    R.append(Region(tr(-0.2, 0.985, 0.07, 1.025, 0.008), level=0.004, ramp=0.004, mat="Trim"))
    # ---- windows in rubber: door glass (with its quarter light's bar), the rear side window raked like the tailgate
    y0 = scan(lambda y: zt(y) - 0.050 - ZFOOT - 0.028 > 0.10, -0.75, 0.0)
    for nm, a, b, rake in (("glass_f", y0, 0.36, None), ("glass_r", 0.44, 1.30, 1.36)):
        g = pane(a, b, 0.028, 0.050, rake)
        R.append(Region(SV(sk.offset_poly(g, 0.020)), mat="Rubber"))
        R.append(Region(SV(g), level=-0.004, ramp=0.003, mat="Glass", ramp_mat="Rubber", name=nm))
    R.append(Region(sk.strip(SV([(-0.105, ZFOOT + 0.040), (-0.170, zt(-0.17) - 0.062)]), 0.014), level=-0.001, ramp=0.002, mat="Rubber"))
    R.append(Region(sk.strip([(uy(y), zt(y) - 0.016) for y in np.linspace(-0.20, 1.34, 22)], 0.012), level=0.004, ramp=0.002, mat="Chrome"))     # rain gutter
    for z in (1.24, 1.28, 1.32):                                                                                          # air outlets on the rear pillar
        R.append(Region(SV(sk.rrect(1.345, z - 0.007, 1.425, z + 0.007, 0.003)), level=-0.004, ramp=0.002, mat="Trim"))
    if not left:                                                                                                          # the filler flap
        flap = sk.ring((uy(1.50), 0.93), 0.062, 20)
        rg, ln = sk.gap(flap, [flap], width=0.006, depth=0.004)
        R += rg
        L += ln
    # ---- shut lines, over the rest: the door; the bonnet (across the nose over the lamps, back along the wing, up to the
    # scuttle); the tailgate
    GR, GL = [], []
    rg, ln = sk.groove(SV(sk.round_poly([(-0.58, 0.435), (0.42, 0.435), (0.42, 1.085), (-0.58, 1.085)], 0.04, 3)), closed=True)
    GR += rg
    GL += ln
    (a0, a1), _ = sh.cut_ends(0)
    um = 0.5 * (a0[0] + a1[0])
    path = sk.round_poly([(-0.2, 0.940), (uy(-1.55), 0.940), (uy(-0.93), 1.000), (um, 0.5 * (a0[1] + a1[1]))], [0, 0.10, 0.03, 0], 3, closed=False)
    rg, ln = sk.groove(path, end=(a0, a1))
    GR += rg
    GL += ln
    (a0, a1), _ = sh.cut_ends(1)
    um = 0.5 * (a0[0] + a1[0])
    rg, ln = sk.groove(sk.round_poly([(um, 0.5 * (a0[1] + a1[1])), (um, 0.585), (U + 0.2, 0.585)], [0, 0.04, 0], 3, closed=False), start=(a0, a1))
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


def top_regions():
    R, L = [], []
    for c in sh.creases:
        L.append(Line(c, sharp=True, step=0.2))
    # ---- scuttle: the louvred panel before the screen
    R.append(Region([(x, -0.842) for x in np.linspace(0.05, 0.62, 6)] + [(x, sh.ycr(0, x) - 0.022) for x in np.linspace(0.62, 0.05, 6)],
                    level=-0.003, ramp=0.003, mat="Trim"))
    # ---- screens in rubber: the windscreen; the tailgate's glass
    for nm, g in (("glass_front", screen(lambda x: sh.ycr(0, x) + 0.030, lambda x: -0.250 + 0.05 * (x / 0.8) ** 2, lambda y: sh.xB(y) - 0.045)),
                  ("glass_rear", sym([(p.x, p.y) for p in sk.round_poly([(0.0, 1.42), (0.50, 1.42), (0.50, 1.665), (0.0, 1.665)], [0, 0.05, 0.05, 0], 4, closed=False)]))):
        R.append(Region(sk.offset_poly(g, 0.016), mat="Rubber"))
        R.append(Region(g, level=-0.004, ramp=0.003, mat="Glass", ramp_mat="Rubber", name=nm))
    # ---- shut lines: the bonnet's rear edge across the scuttle; the tailgate up beside its glass and across the roof's end
    _, (b0, b1) = sh.cut_ends(0)
    my = 0.5 * (b0[1] + b1[1])
    rg, ln = sk.groove([(0.5 * (b0[0] + b1[0]), my), (0.0, my), (-0.3, my)], start=(b0, b1))
    _, (b0, b1) = sh.cut_ends(1)
    path = sk.round_poly([(0.5 * (b0[0] + b1[0]), 0.5 * (b0[1] + b1[1])), (0.565, 1.40), (0.54, 1.31), (0.0, 1.31), (-0.3, 1.31)], [0, 0, 0.05, 0, 0], 4, closed=False)
    rg2, ln2 = sk.groove(path, start=(b0, b1))
    return R + rg + rg2, L + ln + ln2


root = cp.empty(NAME)
skin, T = sh.build(side_regions, top_regions)
rig = cp.lamp_rig(root, {})
LAMPS = cl.build([HL, PARK, TURN], rig)     # the lamp units and their LampRig shells (Headlight, TurnFront)
TAIL_OBJS = tc.build(TAILS, rig)            # ... the tail lamps' (Brake, TurnRear, Reverse)
it = Geo()
sh.lining(it, lambda y: ZFOOT, Y_COWL - 0.1, YR + 0.1)
body, panes = sh.finish(root, [("glass_front", "LR", "body_glass_front"), ("glass_rear", "LR", "body_glass_rear"), ("glass_f", "L", "body_glass_L1"),
                               ("glass_r", "L", "body_glass_L2"), ("glass_f", "R", "body_glass_R1"), ("glass_r", "R", "body_glass_R2")])
cl.attach(LAMPS, body)
tc.attach(TAIL_OBJS, body)
SG = cp.Surf(body, *panes)


def mx(p, sx):
    return Vector((sx * p.x, p.y, p.z))


def across(pts):
    """A path across the car from its mirror image to itself (pts: the left half, from the centre line outward)."""
    return [Vector((-p.x, p.y, p.z)) for p in reversed(pts[1:])] + list(pts)


# ------------------------------------------------------------------ details
d = Geo()
# bumpers: bright bars standing off the body, black ends at the corners, a rubber strip along the face, two overriders
for sign, yc in ((-1, Y_BF + 0.050), (1, Y_BR - 0.050)):
    d.sweep(cp.bumper_path(0.795, yc, 0.15, 0.05, sign, 0.485), cp.rounded_rect(0.09, 0.15, 0.022, 3), "Chrome", up=(0, 0, 1))
    y0, y1 = sorted((yc + sign * 0.049, yc - sign * 0.16))
    for m in (False, True):
        d.rbox((0.735, y0, 0.403), (0.868, y1, 0.567), "Trim", 0.03, mirror=m)
        d.rbox((0.295, yc + sign * 0.03, 0.40), (0.355, yc + sign * 0.0495, 0.575), "Rubber", 0.012, mirror=m)
    ys_ = sorted((yc + sign * 0.040, yc + sign * 0.0485))
    for x0, x1 in ((0.36, 0.72), (-0.29, 0.29), (-0.72, -0.36)):
        d.box((x0, ys_[0], 0.470), (x1, ys_[1], 0.500), "Rubber")
# the grille's bars between the lamps
LG = 0.002
for z in np.linspace(0.622, 0.787, 6):
    d.sweep(across([side.P(u, z, LG) for u in (0.0, 0.22, 0.44)]), [(-0.005, -0.0045), (0.006, -0.0045), (0.006, 0.0045), (-0.005, 0.0045)], "ChromeDark", up=(0, 0, 1))
for x in (-0.30, -0.15, 0.0, 0.15, 0.30):
    p0, p1 = side.P(abs(x), 0.615, LG), side.P(abs(x), 0.795, LG)
    d.bar(mx(p0, 1 if x >= 0 else -1), mx(p1, 1 if x >= 0 else -1), 0.008, 0.010, "ChromeDark", (0, -1, 0))
# flanks (built for the car's left, mirrored): handle, mirror, mud flaps
Lg = Geo()
cp.door_handle(Lg, SG, 0.28, 0.985, 1, 0.16, "bar")
cp.side_mirror(Lg, (X_MIRROR - 0.150, -0.41, 1.13), 1, w=0.125, h=0.15, d=0.07, arm=0.025, mat_name="Trim", r=0.016)
Lg.rbox((0.64, -0.745, 0.18), (0.84, -0.725, 0.44), "Rubber", 0.006, 1)
Lg.rbox((0.60, 1.50, 0.18), (0.84, 1.52, 0.46), "Rubber", 0.006, 1)
d.both(Lg)
Lg.bm.free()
# scuttle louvres, wipers (two in front, one on the tailgate), aerial, tailpipe
for sx in (1, -1):
    for yy in (-0.822, -0.796, -0.770):
        d.bar((sx * 0.07, yy, SG.z(sx * 0.07, yy) + 0.005), (sx * 0.60, yy, SG.z(sx * 0.60, yy) + 0.005), 0.012, 0.004, "CarPaint")
cp.wiper(d, SG, (0.50, Y_COWL + 0.045), (0.17, Y_COWL + 0.085), blade=0.40)
cp.wiper(d, SG, (-0.08, Y_COWL + 0.045), (-0.41, Y_COWL + 0.085), blade=0.40)
cp.wiper(d, SG, (0.0, 1.690), (-0.26, 1.640), blade=0.36)
cp.antenna(d, (-0.70, -0.92, SG.z(-0.70, -0.92)), h=0.55, lean=(0.0, 0.2))
cp.exhaust_tip(d, (-0.45, YR + 0.07, 0.36), r=0.026, length=0.25)
d.to_object("body_details", body)

# ------------------------------------------------------------------ cabin: the tub's inside, plain dash, thin wheel, three levers
ys = list(np.arange(-0.66, 1.62, 0.2)) + [1.62]
wall = [(side.P(uy(y), ZFOOT).x - 0.03, y, ZFOOT + 0.004) for y in ys]
ZFL = 0.45
for sx in (1, -1):
    it.grid([[(sx * w[0], w[1], ZFL) for w in wall], [(sx * w[0], w[1], w[2]) for w in wall]], "Interior", (-sx, 0, 0))
it.grid([[(-w[0], w[1], ZFL) for w in wall], [(w[0], w[1], ZFL) for w in wall]], "Interior", (0, 0, 1))
w0, w1 = wall[0], wall[-1]
it.poly([(-w0[0], w0[1], ZFL), (w0[0], w0[1], ZFL), (w0[0], w0[1], w0[2]), (-w0[0], w0[1], w0[2])], "Interior", (0, 1, 0))
it.poly([(-w1[0], w1[1], ZFL), (w1[0], w1[1], ZFL), (w1[0], w1[1], w1[2]), (-w1[0], w1[1], w1[2])], "Interior", (0, -1, 0))
it.rbox((-0.70, 0.66, ZFL), (0.70, 1.60, 0.78), "Interior", 0.02)                              # the rear floor over the axle
cp.dashboard(it, -0.645, -0.36, 1.06, 0.69, 0.66, cluster_x=0.36)
cp.steering_wheel(it, (0.36, -0.14, 1.03), tilt=30.0, r=0.20, spokes=2, column=0.24)
for sx in (1, -1):
    cp.seat(it, sx * 0.36, 0.00, 0.72, w=0.48, cushion=0.44, back_h=0.58, recline=14.0)
cp.seat(it, 0.0, 0.74, 0.94, w=1.20, cushion=0.40, back_h=0.46, recline=14.0, bench=True)
cp.gear_lever(it, 0.0, -0.20, 0.45, h=0.30)
cp.gear_lever(it, 0.06, 0.02, 0.45, h=0.18)
cp.gear_lever(it, -0.06, 0.02, 0.45, h=0.18)
cp.rearview_mirror(it, (0.0, -0.255, 1.545))
it.to_object("body_interior", body)

# ------------------------------------------------------------------ underside: wheel wells, floor, four-wheel drive
ul = Geo()
wells = []
for yc in (-AX, AX):
    rim = [side.P(uy(yc) + RA * math.cos(math.radians(a)), WR + RA * math.sin(math.radians(a)), -0.010) for a in lin(-30.0, 210.0, 41)]
    wells.append((rim, (yc, WR)))
sh.underside(ul, wells, 0.50, 0.36)
u_ = Geo()
u_.both(ul)
ul.bm.free()
u_.rbox((-0.16, -0.30, 0.215), (0.16, 0.08, 0.325), "Chassis", 0.04)                                   # transfer case
u_.cyl((0.0, -0.30, 0.265), (0.0, -0.98, 0.255), 0.028, "Chassis", 8)                                  # front prop shaft
u_.cyl((0.0, 0.08, 0.265), (0.0, 0.98, 0.265), 0.030, "Chassis", 8)                                    # rear prop shaft
u_.ball((0.06, -AX, 0.265), 0.105, "Chassis", 12, 6)                                                   # front differential
u_.ball((0.0, AX, 0.270), 0.115, "Chassis", 12, 6)                                                     # rear axle
u_.cyl((-0.50, AX, 0.270), (0.50, AX, 0.270), 0.042, "Chassis", 10)
for sx in (1, -1):
    u_.cyl((sx * 0.49, AX, 0.30), (sx * 0.64, AX, WR), 0.040, "Chassis", 8)
    u_.cyl((sx * 0.15, -AX, 0.27), (sx * 0.64, -AX, WR), 0.022, "Chassis", 8)                          # half shaft
    u_.cyl((sx * 0.49, -AX + 0.14, 0.33), (sx * 0.63, -AX, WR - 0.10), 0.024, "Chassis", 8)            # lower arm
    u_.rbox((sx * 0.40, -1.60, 0.36), (sx * 0.46, 1.62, 0.42), "Chassis", 0.01)                        # chassis rail
u_.rbox((-0.16, -1.02, 0.235), (0.16, -0.62, 0.34), "Chassis", 0.03)                                   # sump
u_.tube([(-0.26, -0.80, 0.30), (-0.30, 0.0, 0.265), (-0.30, 0.70, 0.265)], 0.026, "Exhaust", 8)
u_.rbox((-0.42, 0.70, 0.205), (-0.20, 1.18, 0.300), "Exhaust", 0.04)
u_.tube([(-0.32, 1.18, 0.27), (-0.45, 1.50, 0.36), (-0.45, YR - 0.10, 0.36)], 0.024, "Exhaust", 8)
u_.rbox((0.06, 1.25, 0.30), (0.50, 1.70, 0.44), "Chassis", 0.04)                                       # tank
u_.to_object("body_under", body)

# ------------------------------------------------------------------ wheels: steel wheels, block tyres
W = 0.185
RIM = 0.2032
af = cw.flange_a(W)
wheel = dict(R=WR, W=W, rim_R=RIM, N=48, tyre=dict(grooves=2, groove_w=0.016, groove_d=0.009, blocks=0.007, bulge=0.012),
             face=[dict(kind="disc", prof=[(af - 0.012, 0.045), (af - 0.012, 0.082), (af - 0.034, 0.105), (af - 0.034, 0.150), (af - 0.014, RIM - 0.014)],
                        th=0.006, mat="Rim", wall="RimDark", holes=dict(n=8, shape="trap", r0=0.110, r1=0.147, w0=0.015, w1=0.022, fillet=0.006)),
                   dict(kind="cap", r=0.050, a=af - 0.012, h=0.030, mat="Chrome"),
                   dict(kind="lugs", n=5, r=0.066, a=af - 0.014, mat="RimShade")])
cw.add_wheels(root, wheel, wheel, TRACK, TRACK, -AX, AX)

# ------------------------------------------------------------------ z-fighting, checks, report, save
cp.finish(root, rig, NAME, OUT)
