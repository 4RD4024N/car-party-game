"""
The big German saloon of the late eighties ("W124"): a calm three-box body - an upright bright grille between
wide lamps, grey planks and bumpers round the lower body with a rubbing strip, a soft shoulder under flush glass, a
high boot whose lid reaches down between ribbed tail lamps. Built for Unity (ARABA_MODELI_TEKNIK.md) from designed
surfaces (carskin.py), with the details and wheels of carparts.py / carwheels.py. Same wheelbase, track, tyre size
and bounding box as the model before it. No lettering, no emblems.

  blender -b --python gen_mercedes_w124.py -- <out .blend>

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

NAME = "mercedes-w124"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None

cp.reset()
cp.materials(CarPaint=((0.26, 0.35, 0.49), 0.35, 0.30),
             Cladding=((0.055, 0.058, 0.064), 0.0, 0.70),         # the grey lower panels and bumpers
             Seat=((0.36, 0.31, 0.24), 0.0, 0.70))                # mushroom cloth

# ------------------------------------------------------------------ the measures the game takes (kept as they were)
AX = 1.40                       # axles at -AX, +AX
TRACK = 0.754                   # half track
WR = 0.316                      # tyre radius
RA = 0.362                      # wheel opening radius
STRIP = 0.007                   # how far the bumpers' bright line stands out of them
YF, YR, HW = -2.268 + STRIP, 2.500 - STRIP, 0.872      # the bumpers' faces (the bounding box: with the bright line), half width
X_MIRROR = 0.948                # the mirror tips (the bounding box's width)
Z_PLANK = 0.525                 # the top edge of planks and bumpers
YB = 0.20                       # the centre pillar

# ------------------------------------------------------------------ top view: square at the nose, drawn in toward the tail
WID = Pchip([-2.27, -2.05, -1.40, 1.00, 1.80, 2.30, 2.50], [0.800, 0.862, 0.872, 0.872, 0.860, 0.835, 0.800])


def outline(x, y):
    k = x / HW
    y2 = y + 0.045 * k * k * smooth01((-1.95 - y) / 0.25) - 0.035 * k * k * smooth01((y - 2.20) / 0.25)
    return x * WID(clamp(y, YF, YR)) / HW, y2


G = sk.Guide([outline(p.x, p.y) for p in sk.arc_path([(0, YF), (HW, YF), (HW, YR), (0, YR)], [0.13, 0.12], 0.004)])
G.T[0], G.T[-1] = (1.0, 0.0), (-1.0, 0.0)
assert np.all(np.diff(G.P[:, 1]) > -1e-9), "outline folds back"
U = G.U
uy = G.u_of_y

# ------------------------------------------------------------------ the lower deck: bonnet (with its raised middle), boot lid
ZE = Pchip([-2.35, -2.19, -2.06, -1.93, -1.55, -1.15, -0.82, -0.40, 1.30, 1.70, 2.10, 2.30, 2.38, 2.44, 2.55],
           [0.790, 0.803, 0.830, 0.855, 0.895, 0.935, 0.962, 0.930, 0.940, 0.990, 1.000, 0.995, 0.985, 0.960, 0.940])   # at the edges
CRN = Pchip([-2.35, -2.19, -1.93, -1.55, -1.15, -0.82, -0.60, 1.50, 1.70, 2.10, 2.44, 2.55],
            [0.008, 0.010, 0.018, 0.024, 0.024, 0.018, 0.0, 0.0, 0.010, 0.014, 0.008, 0.008])                        # the crown over them
DOME = Pchip([-2.35, -2.19, -1.90, -1.00, -0.84, -0.70], [0.004, 0.008, 0.012, 0.012, 0.008, 0.0])
WE = 0.80


def t_low(x, y):
    ax = abs(x)
    z = ZE(y) + max(0.0, CRN(y)) * (1.0 - min(ax / WE, 1.2) ** 2.2)
    if y < -0.70:
        hw = lerp(0.27, 0.38, smooth01((y + 2.2) / 1.3))
        z += max(0.0, DOME(y)) * (1.0 - smooth01((ax - hw) / 0.08))
    return z


# ------------------------------------------------------------------ sections: (z, inward offset), bottom to top. Row 3: the
# planks' / bumpers' face (the outline), 4-5 the step at their top edge, 8 the belt (on nose and tail: toward the lid's
# edge), 9-11 the glass leaning in, on past the roof.
LOW = [(0.200, 0.060), (0.225, 0.036), (0.300, 0.006), (0.460, 0.000), (Z_PLANK, 0.000), (0.535, 0.010), (0.720, 0.006)]


def cabin(zb, ab, ar):
    return LOW + [(zb - 0.11, 0.014), (zb, ab), (0.5 * (zb + 1.40), 0.5 * (ab + ar) - 0.006), (1.40, ar), (1.60, ar + 0.10)]


def wing(y):
    ze = ZE(y)
    return LOW + [(ze - 0.07, 0.014), (ze + 0.04, 0.062), (ze + 0.12, 0.12), (ze + 0.28, 0.30), (ze + 0.50, 0.60)]


NOSE = [(0.215, 0.085), (0.260, 0.066), (0.340, 0.012), (0.460, 0.000), (Z_PLANK, 0.006), (0.545, 0.060), (0.660, 0.065), (0.785, 0.074), (0.840, 0.10),
        (0.95, 0.24), (1.15, 0.50), (1.40, 0.85)]
TAIL = [(0.215, 0.085), (0.260, 0.066), (0.340, 0.012), (0.460, 0.000), (Z_PLANK, 0.006), (0.545, 0.050), (0.700, 0.052), (0.900, 0.058), (0.975, 0.075),
        (1.05, 0.18), (1.20, 0.42), (1.40, 0.75)]
side = sk.Side(G, [(0.0, NOSE), (0.50, NOSE), (uy(-1.85), wing(-1.85)), (uy(-AX), wing(-AX)), (uy(-0.82), cabin(0.960, 0.100, 0.270)),
                   (uy(0.20), cabin(0.965, 0.072, 0.282)), (uy(1.00), cabin(0.968, 0.080, 0.300)), (uy(1.45), cabin(0.975, 0.105, 0.300)),
                   (uy(1.95), wing(1.95)), (U - 0.50, TAIL), (U, TAIL)],
               kinks={4: [(0.0, 1.0), (U, 1.0)], 5: [(0.0, 1.0), (U, 1.0)],
                      8: [(0.0, 0.0), (uy(-AX), 0.0), (uy(-0.82), 1.0), (uy(1.00), 1.0), (uy(1.45), 0.35), (uy(1.95), 0.0), (U, 0.0)]})
z_belt = side.zf[8]

# ------------------------------------------------------------------ the canopy: windscreen, roof, rear window
ZP = sk.profile([(-1.40, 0.586), (-0.27, 1.406), (0.30, 1.427), (1.06, 1.410), (2.10, 0.817)], [0.30, 2.5, 0.45])


def t_can(x, y):
    k = (abs(x) / 0.80) ** 2
    wf = 1.0 - smooth01((y + 0.10) / 0.60)
    wr = smooth01((y - 0.60) / 0.55)
    return ZP(y - 0.10 * k * wf + 0.07 * k * wr) - 0.065 * x * x


# ------------------------------------------------------------------ the shell
UR_LID = 0.70                   # where the boot lid's shut line comes over the tail's edge (from the centre line)
SETBACK = Pchip([0.0, 0.60, uy(-1.85), uy(-1.00), uy(-0.80), uy(-0.55), uy(-0.15), uy(0.30), uy(1.00), uy(1.40), uy(1.75), uy(2.05), U - 0.50, U],
                [0.022, 0.024, 0.040, 0.045, 0.036, 0.024, 0.028, 0.032, 0.032, 0.034, 0.040, 0.042, 0.026, 0.024])
ZROWS = [0.235, 0.265, 0.34, 0.39, 0.60, 0.66, 0.78, 0.83, 0.87, 1.02, 1.08, 1.14, 1.20, 1.26, 1.32]
sh = sk.Shell(side, t_low, t_can, sk.stations(G, 0.072, 0.036), SETBACK, k=4, cuts=[(U - UR_LID, 0.008)], zrows=ZROWS, top_w=0.9)
Y_COWL, Y_BACK = sh.feet                # where the screens stand on the centre line
TAN = math.tan(math.radians(56.0))


def zt(y):
    return sh.z_top(uy(y))


def zb(y):
    return z_belt(uy(y))


def SV(pts):
    """Side view (y, z) -> the side patch's (u, z)."""
    return [(uy(p[0]), p[1]) for p in pts]


def dtop(y, m, off):
    """Upper edge of the side windows: under the roof rail / screen pillar, and before the rear pillar's raked edge."""
    return min(zt(y) - m, zb(y) + (1.12 + off - y) * TAN)


def band(y0, y1, lo, m, off, step=0.04, r=0.0):
    ys = list(np.arange(y0, y1 - 1e-6, step)) + [y1]
    n = len(ys)
    pts = [(y, zb(y) + lo) for y in ys] + [(y, dtop(y, m, off)) for y in reversed(ys)]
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


def tr(a0, z0, a1, z1, r=0.012):
    """A rounded rectangle on the tail, by distance from the tail's centre line."""
    return sk.rrect(U - a1, z0, U - a0, z1, r)


# ------------------------------------------------------------------ lamps (carheadlamps_classic.py): in one bright surround
# a side, the wide head lamp - fluted glass over a squared main reflector and, inboard, the round reflector of the fog
# lamp - and the amber turn lamp round the corner, its lens ribbed level
LAMP_LVL = 0.004                # the surround's level: the lenses sit in it
HL = cl.Unit(side, sk.rrect(0.340, 0.607, 0.622, 0.764, 0.012), depth=0.078, base=LAMP_LVL, seat=0.004, crown=0.0015, margin=0.010,
             flutes=dict(dir="v", pitch=0.017, amp=0.0022), gap=0.004, gasket=0.006, wall="LampSilver", name=NAME + " head")
HL.reflector(0.536, 0.6855, w=0.150, h=0.124, depth=0.052, bulb=0.012)
HL.reflector(0.398, 0.6855, w=0.090, depth=0.038, flange=0.005, bulb=0.009)
TURN = cl.Unit(side, sk.rrect(0.634, 0.607, 0.797, 0.764, 0.012), depth=0.026, base=LAMP_LVL, seat=0.004, crown=0.0015, margin=0.008,
               flutes=dict(dir="h", pitch=0.017, amp=0.0026), gap=0.004, lens="LensAmber", lens_tag="TurnFront", step=0.020, edge=0.016,
               name=NAME + " turn")

# ------------------------------------------------------------------ tail lamps (cartaillamps_classic.py): the ribbed
# cluster in its bright surround - amber over red, then the reversing lamp inboard of the lower red cell. Each cell a
# solid pressed lens with level ribs, dark dividers between them.
TAIL_LVL = 0.004                # the bright surround the cells sit in
TAILS = tc.cluster(side, [(tr(0.449, 0.7255, 0.771, 0.781, 0.005), "LensAmber", "TurnRear"),
                          (tr(0.449, 0.672, 0.771, 0.7165, 0.005), "LensRed", "Brake"),
                          (tr(0.576, 0.618, 0.771, 0.663, 0.005), "LensRed", "Brake"),
                          (tr(0.449, 0.618, 0.566, 0.663, 0.005), "LensWhite", "Reverse")],
                   gap=0.0035, gap_mat="Trim", base=TAIL_LVL, seat=0.003, crown=0.001, margin=0.005, name=NAME + "_tail")


def belt_run(y1, y0):
    return [(y, min(zb(y) - 0.012, zt(y) - 0.016)) for y in np.linspace(y1, y0, max(2, int((y1 - y0) / 0.08) + 1))]


def side_regions(left):
    R, L = [], []
    us = sh.us
    for k in (4, 5):                                                        # the step above planks and bumpers
        L.append(Line([(u, side.zf[k](u)) for u in us], sharp=True, step=0.3))
    L.append(Line([(u, side.zf[8](u)) for u in us if uy(-0.80) <= u <= uy(1.30) and sh.z_top(u) > side.zf[8](u) + 0.03], sharp=True, step=0.3))
    # ---- grey planks and bumpers, the rubbing strip round the car with its bright line
    R.append(Region([(-0.3, 0.05), (U + 0.3, 0.05), (U + 0.3, 0.530), (-0.3, 0.530)], level=None, mat="Cladding", step=0.15, name="cladding"))
    R.append(Region([(-0.3, 0.440), (U + 0.3, 0.440), (U + 0.3, 0.490), (-0.3, 0.490)], level=0.004, ramp=0.004, mat="Trim", step=0.15))
    R.append(Region([(-0.3, 0.461), (U + 0.3, 0.461), (U + 0.3, 0.469), (-0.3, 0.469)], level=STRIP, ramp=0.002, mat="Chrome", step=0.15))
    for uc in (uy(-AX), uy(AX)):
        R.append(Region(sk.ring((uc, WR), RA + 0.014, 44, -40, 220), inner=sk.ring((uc, WR), RA, 44, -40, 220), level=-0.030, hole=True, step=0.2, name="arch"))
    # ---- nose: the lamp units' openings in their bright surround, the upright bright grille, the apron's intake
    R.append(Region(sk.rrect(0.328, 0.596, 0.807, 0.775, 0.012), level=LAMP_LVL, ramp=0.004, mat="Chrome"))
    R += HL.regions() + TURN.regions()
    R.append(Region(sk.rrect(-0.3, 0.585, 0.280, 0.775, 0.030), level=0.030, ramp=0.012, mat="Chrome", ramp_mat="Chrome", name="shell"))
    R.append(Region(sk.rrect(-0.3, 0.610, 0.254, 0.750, 0.014), level=0.006, ramp=0.010, mat="GrilleDark", ramp_mat="Chrome"))
    R.append(Region(sk.rrect(-0.3, 0.228, 0.520, 0.288, 0.012), level=-0.020, ramp=0.006, mat="GrilleDark"))
    R.append(Region(SV(sk.rrect(-1.02, 0.640, -0.95, 0.668, 0.008)), level=0.002, ramp=0.003, mat="LensAmber", ramp_mat="Trim"))
    # ---- tail: ribbed lamps - amber over red, the reversing lamp inboard below
    R.append(Region(tr(0.438, 0.607, 0.782, 0.792, 0.012), level=TAIL_LVL, ramp=0.004, mat="Chrome"))
    for un in TAILS:
        R += un.regions()
    # ---- windows: a bright surround along the flank, a pane in each door, the dark centre pillar between
    yA = scan(lambda y: dtop(y, 0.022, 0.03) - zb(y) > 0.010, -0.85, 0.0)
    yE = 1.15 - 0.010 / TAN
    R.append(Region(SV(band(yA, yE, 0.0, 0.022, 0.03)), mat="Chrome", name="dlo"))
    R.append(Region(SV(band(yA + 0.02, yE - 0.012, 0.010, 0.032, 0.018)), level=-0.002, ramp=0.002, mat="Trim"))
    yg0 = scan(lambda y: dtop(y, 0.050, 0.0) - zb(y) - 0.024 > 0.085, -0.85, 0.0)
    yg1 = 1.12 - 0.109 / TAN
    R.append(Region(SV(band(yg0, YB - 0.040, 0.024, 0.050, 0.0, r=0.03)), level=-0.006, ramp=0.003, mat="Glass", ramp_mat="Rubber", name="glass_f"))
    R.append(Region(SV(band(YB + 0.040, yg1, 0.024, 0.050, 0.0, r=0.03)), level=-0.006, ramp=0.003, mat="Glass", ramp_mat="Rubber", name="glass_r"))
    if not left:                                                            # the filler flap
        flap = SV(sk.rrect(1.80, 0.72, 1.94, 0.86, 0.022))
        rg, ln = sk.gap(flap, [flap], width=0.006, depth=0.004)
        R += rg
        L += ln
    # ---- shut lines, over the rest: the doors (the rear one's hind edge round the wheel arch); the boot lid over the
    # tail's edge, in above the lamps and down between them to the bumper
    GR, GL = [], []
    RD = RA + 0.047
    arc = [(AX + RD * math.cos(math.radians(a)), WR + RD * math.sin(math.radians(a))) for a in np.arange(177.0, 112.0, -3.0)]
    br = belt_run(1.26, -0.82)
    C = sk.round_poly([(-0.82, 0.245), (AX - RD, 0.245)] + arc + [(1.26, arc[-1][1] + 0.05)] + br,
                      [0.04, 0.03] + [0] * len(arc) + [0.05, 0.03] + [0] * (len(br) - 2) + [0.03], 3)
    for path, closed in ((SV(C), True), (SV([(YB, 0.245), (YB, zb(YB) - 0.012)]), False)):
        rg, ln = sk.groove(path, closed=closed)
        GR += rg
        GL += ln
    (a0, a1), _ = sh.cut_ends(0)
    um = 0.5 * (a0[0] + a1[0])
    path = sk.round_poly([(um, 0.5 * (a0[1] + a1[1])), (um, 0.818), (U - 0.418, 0.818), (U - 0.418, 0.572), (U + 0.2, 0.572)], [0, 0.03, 0.03, 0.03, 0], 3, closed=False)
    rg, ln = sk.groove(path, start=(a0, a1))
    return R + GR + rg, L + GL + ln


def sym(half):
    half = [(max(0.0, float(p[0])), float(p[1])) for p in half]
    half[0], half[-1] = (0.0, half[0][1]), (0.0, half[-1][1])
    return half + [(-x, y) for x, y in reversed(half) if x > 1e-6]


def screen(e1, e2, xs_of, r=0.05):
    """A screen's outline between two edges y = e(x) and its sides x = xs_of(y)."""
    x1 = x2 = 0.6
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
    B, iA = sh.B, sh.us.index(sh.kinks[0])
    for c in sh.creases:
        L.append(Line(c, sharp=True, step=0.2))
    # ---- bonnet: its shut line (behind the grille, along the wings, before the scuttle), the dark scuttle panel
    hood = [tuple(p) for p in sk.offset_line(B[:iA + 1], -0.040) if p[1] < sh.ycr(0, p[0]) - 0.14]
    k = len(hood)
    hood += [(x, sh.ycr(0, x) - 0.105) for x in np.linspace(hood[-1][0], 0.0, 8)]
    hood = sym([(p.x, p.y) for p in sk.round_poly(hood, [0.0] * k + [0.05] + [0.0] * 7, 4, closed=False)])
    rg, ln = sk.gap(hood, [hood])
    R += rg
    L += ln
    xc = B[iA][0] - 0.06
    R.append(Region(sym([(x, sh.ycr(0, x) - 0.090) for x in np.linspace(0, xc, 8)] + [(x, sh.ycr(0, x) - 0.008) for x in np.linspace(xc, 0, 8)]),
                    level=-0.003, ramp=0.003, mat="Trim"))
    # ---- screens in a bright surround
    for name, e1, e2, m in (("glass_front", lambda x: sh.ycr(0, x) + 0.030, lambda x: -0.300 + 0.10 * (x / 0.8) ** 2, 0.045),
                            ("glass_rear", lambda x: sh.ycr(1, x) - 0.030, lambda x: 1.120 - 0.07 * (x / 0.8) ** 2, 0.050)):
        g = screen(e1, e2, lambda y, m=m: sh.xB(y) - m)
        R.append(Region(sk.offset_poly(g, 0.012), mat="Chrome"))
        R.append(Region(g, level=-0.004, ramp=0.003, mat="Glass", ramp_mat="Rubber", name=name))
    # ---- roof: the sunroof
    sun = sk.rrect(-0.39, -0.08, 0.39, 0.46, 0.07, 4)
    rg, ln = sk.gap(sun, [sun], width=0.007, depth=0.005)
    R += rg
    L += ln
    # ---- boot lid: its shut line runs behind the rear window and back along the wings to the deck's edge
    _, (b0, b1) = sh.cut_ends(0)
    xf = 0.6
    for _ in range(8):
        xf = sh.xB(sh.ycr(1, xf) + 0.075) - 0.050
    front = [(x, sh.ycr(1, x) + 0.075) for x in np.linspace(xf, 0.0, 8)]
    path = sk.round_poly([(0.5 * (b0[0] + b1[0]), 0.5 * (b0[1] + b1[1]))] + front + [(-front[-2][0], front[-2][1])], [0, 0.06] + [0] * len(front), 4, closed=False)
    rg, ln = sk.groove(path, start=(b0, b1))
    return R + rg, L + ln


root = cp.empty(NAME)
skin, T = sh.build(side_regions, top_regions)
rig = cp.lamp_rig(root, {})
LAMPS = cl.build([HL, TURN], rig)           # the lamp units and their LampRig shells (Headlight, TurnFront)
TAIL_OBJS = tc.build(TAILS, rig)            # ... the tail lamps' (Brake, TurnRear, Reverse)
it = Geo()
sh.lining(it, zb, Y_COWL - 0.15, Y_BACK + 0.1)
body, panes = sh.finish(root, [("glass_front", "LR", "body_glass_front"), ("glass_rear", "LR", "body_glass_rear"), ("glass_f", "L", "body_glass_L1"),
                               ("glass_r", "L", "body_glass_L2"), ("glass_f", "R", "body_glass_R1"), ("glass_r", "R", "body_glass_R2")])
cl.attach(LAMPS, body)
tc.attach(TAIL_OBJS, body)
SG = cp.Surf(body, *panes)


def across(pts):
    """A path across the car from its mirror image to itself (pts: the left half, from the centre line outward)."""
    return [Vector((-p.x, p.y, p.z)) for p in reversed(pts[1:])] + list(pts)


# ------------------------------------------------------------------ details
d = Geo()
# the grille's bright slats and its upright bar; slats in the apron's intake; tail pipes
SLAT = [(-0.005, -0.0035), (0.006, -0.0035), (0.006, 0.0035), (-0.005, 0.0035)]
for z in np.linspace(0.632, 0.728, 5):
    d.sweep(across([side.P(u, z, 0.012) for u in (0.0, 0.12, 0.245)]), SLAT, "Chrome", up=(0, 0, 1))
d.bar(side.P(0.0, 0.612, 0.014), side.P(0.0, 0.748, 0.014), 0.010, 0.012, "Chrome", (0, -1, 0))
for z in (0.248, 0.268):
    d.sweep(across([side.P(u, z, -0.010) for u in (0.0, 0.25, 0.51)]), SLAT, "Cladding", up=(0, 0, 1))
for x in (0.50, 0.575):
    cp.exhaust_tip(d, (x, YR - 0.012, 0.250), r=0.024, length=0.18)
# flanks (built for the car's left, mirrored): pull handles, the door mirror in the body's colour
Lg = Geo()
cp.door_handle(Lg, SG, 0.085, 0.80, 1, 0.19, "grip")
cp.door_handle(Lg, SG, 1.10, 0.80, 1, 0.19, "grip")
mg = Geo()
x0, x1, y0, y1, z0, z1 = X_MIRROR - 0.165, X_MIRROR, -0.685, -0.580, 0.975, 1.085
mg.rbox((x0, y0, z0), (x1, y1, z1), "CarPaint", 0.038, 3)
cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
for v in mg.bm.verts:
    t = clamp((v.co.y - y0) / (y1 - y0), 0.0, 1.0)
    sc = lerp(0.68, 1.0, t ** 0.5)
    v.co.x = cx + (v.co.x - cx) * sc
    v.co.z = cz + (v.co.z - cz) * sc - (1 - sc) * 0.010
dx = X_MIRROR - max(v.co.x for v in mg.bm.verts)
for v in mg.bm.verts:
    v.co.x += dx
mg.shade(50)
Lg.stamp(mg)
mg.bm.free()
Lg.poly([(p.x, y1 + 0.0012, p.y) for p in sk.round_poly([(x0 + dx + 0.024, z0 + 0.020), (x1 - 0.020, z0 + 0.020), (x1 - 0.020, z1 - 0.020), (x0 + dx + 0.024, z1 - 0.020)], 0.02, 3)],
        "Mirror", (0, 1, 0))
foot = side.P(uy(-0.63), zb(-0.63) + 0.030)
Lg.bar(foot + Vector((-0.015, 0, 0)), Vector((x0 + dx + 0.05, -0.635, z0 + 0.035)), 0.075, 0.045, "Trim", (0, 0, 1), 0.014)
d.both(Lg)
Lg.bm.free()
# the single wiper, the aerial on the rear wing
cp.wiper(d, SG, (0.0, Y_COWL + 0.050), (-0.34, Y_COWL + 0.105), blade=0.60)
cp.antenna(d, (0.70, 2.12, SG.z(0.70, 2.12)), h=0.50, lean=(0.0, 0.30))
d.to_object("body_details", body)

# ------------------------------------------------------------------ cabin
ys = list(np.arange(-0.80, 1.30, 0.2)) + [1.30]
wall = [(side.P(uy(y), zb(y)).x - 0.04, y, zb(y) + 0.004) for y in ys]
ZFL = 0.34
for sx in (1, -1):
    it.grid([[(sx * w[0], w[1], ZFL) for w in wall], [(sx * w[0], w[1], w[2]) for w in wall]], "Interior", (-sx, 0, 0))
it.grid([[(-w[0], w[1], ZFL) for w in wall], [(w[0], w[1], ZFL) for w in wall]], "Interior", (0, 0, 1))
w0, w1 = wall[0], wall[-1]
it.poly([(-w0[0], w0[1], ZFL), (w0[0], w0[1], ZFL), (w0[0], w0[1], w0[2]), (-w0[0], w0[1], w0[2])], "Interior", (0, 1, 0))
it.poly([(-w1[0], w1[1], ZFL), (w1[0], w1[1], ZFL), (w1[0], w1[1], w1[2] - 0.04), (-w1[0], w1[1], w1[2] - 0.04)], "Interior", (0, -1, 0))
it.poly([(-w1[0], w1[1], w1[2] - 0.04), (w1[0], w1[1], w1[2] - 0.04), (w1[0] - 0.05, Y_BACK - 0.03, w1[2] - 0.03), (-w1[0] + 0.05, Y_BACK - 0.03, w1[2] - 0.03)],
        "Interior", (0, 0, 1))
cp.dashboard(it, -0.82, -0.50, 0.93, 0.725, 0.56, cluster_x=0.36)
cp.steering_wheel(it, (0.36, -0.29, 0.915), tilt=22.0, r=0.195, spokes=4, column=0.24)
for sx in (1, -1):
    cp.seat(it, sx * 0.36, -0.15, 0.56, w=0.50, cushion=0.48, back_h=0.60, recline=15.0)
cp.seat(it, 0.0, 0.66, 0.56, w=1.20, cushion=0.46, back_h=0.52, recline=20.0, bench=True)
it.rbox((-0.09, -0.52, 0.33), (0.09, 0.42, 0.52), "Dash", 0.03)
cp.gear_lever(it, 0.0, -0.20, 0.52, h=0.13)
cp.rearview_mirror(it, (0.0, -0.335, 1.335))
it.to_object("body_interior", body)

# ------------------------------------------------------------------ underside
ul = Geo()
wells = []
for yc in (-AX, AX):
    rim = [side.P(uy(yc) + RA * math.cos(math.radians(a)), WR + RA * math.sin(math.radians(a)), -0.030) for a in lin(-18.0, 198.0, 41)]
    wells.append((rim, (yc, WR)))
sh.underside(ul, wells, 0.48, 0.22)
u_ = Geo()
u_.both(ul)
ul.bm.free()
u_.tube([(0.24, -1.10, 0.165), (0.26, -0.2, 0.160), (0.26, 0.75, 0.160)], 0.028, "Exhaust", 8)
u_.rbox((0.16, 0.75, 0.105), (0.38, 1.20, 0.195), "Exhaust", 0.04)
u_.tube([(0.30, 1.20, 0.160), (0.42, 1.75, 0.180), (0.52, 1.95, 0.20)], 0.026, "Exhaust", 8)
u_.rbox((0.30, 1.92, 0.150), (0.74, 2.30, 0.250), "Exhaust", 0.05)                                    # rear silencer
u_.cyl((0.0, -0.55, 0.165), (0.0, 1.30, 0.175), 0.032, "Chassis", 10)                                 # prop shaft
u_.ball((0.0, AX, 0.20), 0.095, "Chassis", 12, 6)                                                     # differential
for sx in (1, -1):
    u_.cyl((sx * 0.08, AX, 0.21), (sx * 0.68, AX, WR), 0.022, "Chassis", 8)                           # half shaft
    u_.cyl((sx * 0.47, AX - 0.16, 0.22), (sx * 0.66, AX, WR - 0.08), 0.025, "Chassis", 8)             # trailing link
    u_.cyl((sx * 0.47, -AX, 0.30), (sx * 0.66, -AX, WR), 0.020, "Chassis", 8)                         # track rod
    u_.cyl((sx * 0.47, -AX + 0.12, 0.22), (sx * 0.66, -AX, WR - 0.09), 0.024, "Chassis", 8)           # lower arm
u_.rbox((-0.52, -1.46, 0.135), (0.52, -1.34, 0.205), "Chassis", 0.02)                                 # front subframe
u_.rbox((-0.15, -1.30, 0.115), (0.15, -0.90, 0.205), "Chassis", 0.03)                                 # sump
u_.rbox((-0.12, -0.90, 0.130), (0.12, -0.50, 0.205), "Chassis", 0.04)                                 # gearbox
u_.rbox((-0.34, 1.70, 0.130), (0.26, 2.28, 0.205), "Chassis", 0.05)                                   # spare wheel well
u_.to_object("body_under", body)

# ------------------------------------------------------------------ wheels: fifteen-hole alloys
W = 0.196
RIM = 0.19
af = cw.flange_a(W)
wheel = dict(R=WR, W=W, rim_R=RIM, N=40, tyre=dict(grooves=3, bulge=0.010), disc=dict(r=0.125, a=af - 0.062),
             face=[dict(kind="disc", prof=[(af - 0.020, 0.0), (af - 0.020, 0.058), (af - 0.008, 0.10), (af - 0.005, RIM - 0.014)],
                        th=0.014, mat="Rim", wall="RimShade", holes=dict(n=15, shape="slot", r=0.150, len=0.034, wid=0.017)),
                   dict(kind="cap", r=0.036, a=af - 0.020, h=0.007, mat="Rim", shape="flat"),
                   dict(kind="lugs", n=5, r=0.056, a=af - 0.022, mat="RimShade", size=0.009, h=0.010)])
cw.add_wheels(root, wheel, wheel, TRACK, TRACK, -AX, AX)

# ------------------------------------------------------------------ z-fighting, checks, report, save
cp.finish(root, rig, NAME, OUT)
