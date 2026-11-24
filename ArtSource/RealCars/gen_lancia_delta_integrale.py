"""
The boxy rally hatchback ("Delta Integrale"): a crisp five-door on wings swollen out over the wheels - four round
lamps in dark panels either side of a mesh grille with a red line round it, a deep bumper full of intakes, a hump
and louvres in the bonnet, an upright tail with tall lamps, a lip over the raked tailgate. Built for Unity
(ARABA_MODELI_TEKNIK.md) from designed surfaces (carskin.py), with the details and wheels of carparts.py /
carwheels.py. Same wheelbase, track, tyre size and bounding box as the model before it. No lettering, no emblems.

  blender -b --python gen_lancia_delta_integrale.py -- <out .blend>

Blender: Z up, front -Y, car's left +X, metres, ground Z=0.
"""
import bpy, bmesh, math, sys, os
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import carparts as cp
import carwheels as cw
import carskin as sk
from carparts import Geo, lerp, lin, clamp, smooth01
from carskin import Pchip, Region, Line
from mathutils import Vector

NAME = "lancia-delta-integrale"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None

cp.reset()
cp.materials(CarPaint=((0.21, 0.33, 0.48), 0.35, 0.30),
             Seat=((0.15, 0.19, 0.17), 0.0, 0.80),                # grey-green alcantara
             GrilleRed=((0.55, 0.02, 0.03), 0.0, 0.40))

# ------------------------------------------------------------------ the measures the game takes (kept as they were)
AX = 1.245                      # axles at -AX, +AX
TRACK = 0.750                   # half track
WR = 0.305                      # tyre radius
RA = 0.375                      # wheel opening radius
YF, YR = -1.960, 1.950          # the bumpers' faces (YF: the bounding box's front end)
Y_PIPE = 1.962                  # the tailpipe's mouth (the bounding box's rear end)
X_MIRROR = 0.905                # the mirror tips (the bounding box's width)
HW = 0.890                      # half width over the swollen wings
XB = 0.836                      # ... and of the body between them
RN, RT = 0.088, 0.072           # how far the bumpers stand out of the nose and of the tail
UN, UT = 0.76, 0.75             # nose and tail run straight this far from the centre line, then the corners turn
TAN = math.tan(math.radians(55.0))

# ------------------------------------------------------------------ top view: the wings stand out over the wheels, the
# doors lie between them
WID = Pchip([-1.96, -1.70, -1.10, -0.75, 0.75, 1.10, 1.80, 1.96], [0.888, 0.890, 0.888, XB, XB, 0.888, 0.890, 0.888])


def outline(x, y):
    k = x / HW
    y2 = y + 0.012 * k * k * smooth01((-1.75 - y) / 0.15) - 0.012 * k * k * smooth01((y - 1.75) / 0.15)
    return x * WID(clamp(y, YF, YR)) / HW, y2


G = sk.Guide([outline(p.x, p.y) for p in sk.arc_path([(0, YF), (HW, YF), (HW, YR), (0, YR)], [HW - UN, HW - UT], 0.004)])
G.T[0], G.T[-1] = (1.0, 0.0), (-1.0, 0.0)
assert np.all(np.diff(G.P[:, 1]) > -1e-9), "outline folds back"
U = G.U
uy = G.u_of_y

# ------------------------------------------------------------------ the lines of the side view
ZE = Pchip([-2.05, -1.86, -1.70, -1.40, -1.10, -0.88, -0.73, -0.50, 2.10], [0.672, 0.700, 0.728, 0.790, 0.850, 0.895, 0.925, 0.900, 0.880])   # bonnet edge
CRN = Pchip([-2.05, -1.86, -1.70, -1.40, -1.10, -0.88, -0.73, -0.60, 2.10], [0.002, 0.004, 0.010, 0.018, 0.022, 0.020, 0.010, 0.0, 0.0])
BELT = Pchip([-0.80, 0.30, 1.10, 1.90], [0.925, 0.925, 0.940, 0.945])
X_HUMP = (0.30, 0.38)           # the hump in the bonnet: flat to the first, down to the bonnet by the second
SHELF = Pchip([-2.0, -1.40, 1.40, 2.0], [0.462, 0.462, 0.535, 0.535])                          # the bumpers' upper edge, carried along the sides
RET = Pchip([-2.0, -1.62, -1.40, 1.40, 1.62, 2.0], [0.012, 0.012, 0.0, 0.0, 0.012, 0.012])     # how far the bumpers' ends stand out of the wings


def t_low(x, y):
    ax = abs(x)
    hump = 0.018 * clamp((X_HUMP[1] - ax) / (X_HUMP[1] - X_HUMP[0]), 0.0, 1.0) * smooth01((y + 1.82) / 0.30)
    return ZE(y) + max(0.0, CRN(y)) * (1.0 - min(ax / 0.75, 1.2) ** 2.2) + hump


def z_step(y):
    """The upper edge of the swollen wing: under the bonnet's edge in front, level behind."""
    return min(0.76, ZE(y) - 0.085)


def section(y, cabin):
    """(z, inward offset) rows, bottom to top: 0-3 the lower body, 4-5 the bumper's upper edge (a step only on the
    bumpers' ends), 6-7 the upper edge of the swollen wing (a step that fades out along the doors), then the wing on
    past the bonnet's edge, or the shoulder rolling in to the belt (9) and the glass."""
    d = WID(y) - XB
    e = max(0.0, RET(y))
    ze, zs = ZE(y), SHELF(y)
    z4 = 0.76 if cabin else z_step(y)
    rows = [(0.17, 0.060), (0.20, 0.030), (0.28, 0.008), (0.45, 0.000), (zs, 0.000), (zs + 0.010, e), (z4, e), (z4 + 0.04, max(d, e))]
    if cabin:
        zb = BELT(y)
        return rows + [(0.87, d + 0.010), (zb, d + 0.084), (0.5 * (zb + 1.36), d + 0.1605), (1.36, d + 0.237), (1.60, d + 0.322), (1.80, d + 0.400)]
    return rows + [(ze - 0.03, d + 0.004), (ze + 0.03, d + 0.012), (ze + 0.10, d + 0.05), (ze + 0.25, d + 0.20), (ze + 0.45, d + 0.45), (ze + 0.70, d + 0.80)]


# nose and tail, row for row at the heights of the wings' rows: 3 the bumper's face, 4-5 the shelf on top of it, then
# the upright face with lamps and grille / the tail panel
Y_S0, Y_S1 = -1.82, 1.80                # the first and the last section of the side
ZN, ZS = ZE(Y_S0), z_step(Y_S0)
NOSE = [(0.185, 0.050), (0.22, 0.016), (0.30, 0.000), (0.40, 0.000), (0.462, 0.004), (0.472, RN), (ZS, RN + 0.008), (ZS + 0.04, RN + 0.011),
        (ZN - 0.03, RN + 0.013), (ZN + 0.03, RN + 0.022), (ZN + 0.10, RN + 0.06), (ZN + 0.25, RN + 0.26), (ZN + 0.45, RN + 0.61), (ZN + 0.70, RN + 1.01)]
TAIL = [(0.185, 0.050), (0.22, 0.016), (0.30, 0.000), (0.42, 0.000), (0.535, 0.004), (0.545, RT), (0.76, RT + 0.002), (0.80, RT + 0.003),
        (0.87, RT + 0.005), (BELT(Y_S1), RT + 0.010), (1.15, 0.33), (1.36, 0.70), (1.60, 1.10), (1.80, 1.45)]
SECT = [(Y_S0, False), (-1.62, False), (-1.40, False), (-1.10, False), (-0.90, False), (-0.72, True), (0.00, True), (0.75, True), (1.10, True),
        (1.40, True), (1.62, True), (Y_S1, True)]
U_S0, U_S1 = uy(Y_S0), uy(Y_S1)
ENDS = [(0.0, 1.0), (uy(-1.62), 1.0), (uy(-1.40), 0.0), (uy(1.40), 0.0), (uy(1.62), 1.0), (U, 1.0)]
WING = [(0.0, 0.0), (UN, 0.0), (U_S0, 1.0), (uy(-0.80), 1.0), (uy(-0.70), 0.0), (uy(0.70), 0.0), (uy(0.80), 1.0), (U_S1, 1.0), (U - UT, 0.0), (U, 0.0)]
side = sk.Side(G, [(0.0, NOSE), (UN, NOSE)] + [(uy(y), section(y, c)) for y, c in SECT] + [(U - UT, TAIL), (U, TAIL)],
               kinks={4: ENDS, 5: ENDS, 6: WING, 7: WING,
                      9: [(0.0, 0.0), (uy(-0.90), 0.0), (uy(-0.72), 1.0), (uy(1.75), 1.0), (U - UT, 0.0), (U, 0.0)]})

# ------------------------------------------------------------------ the canopy: windscreen, roof, the raked tailgate
ZP = sk.profile([(-1.20, 0.479), (-0.265, 1.396), (0.50, 1.404), (1.20, 1.392), (2.10, 0.822)], [0.14, 4.0, 0.14])


def t_can(x, y):
    k = (abs(x) / 0.80) ** 2
    return ZP(y - 0.06 * k * (1.0 - smooth01((y + 0.2) / 0.4))) - 0.06 * x * x


# ------------------------------------------------------------------ the shell
UR_GATE = 0.580                 # where the tailgate's sides come over the tail's edge (from the centre line)
SETBACK = Pchip([0.0, 0.70, uy(-1.70), uy(-0.90), uy(-0.60), uy(-0.20), uy(1.20), uy(1.60), U - 0.60, U],
                [0.012, 0.014, 0.020, 0.022, 0.018, 0.022, 0.022, 0.020, 0.012, 0.012])
ZROWS = [0.24, 0.32, 0.37, 0.50, 0.56, 0.62, 0.68, 0.835, 0.99, 1.05, 1.11, 1.17, 1.23, 1.29]
sh = sk.Shell(side, t_low, t_can, sk.stations(G, 0.07, 0.03, at=(UN, U - UT)), SETBACK, k=3, cuts=[(U - UR_GATE, 0.008)], zrows=ZROWS, top_w=0.9,
              crease_x=(X_HUMP, ()))
Y_COWL = sh.feet[0]                     # the windscreen's foot on the centre line


def zt(y):
    return sh.z_top(uy(y))


def SV(pts):
    """Side view (y, z) -> the side patch's (u, z)."""
    return [(uy(p[0]), p[1]) for p in pts]


def pane(y0, y1, lo, m, rake=None, r=0.03, step=0.04):
    """A side window: from 'lo' over the belt to 'm' under the roof rail / pillar edge; rake: y where a hind edge
    raked like the tailgate meets the belt."""
    ys = list(np.arange(y0, y1 - 1e-6, step)) + [y1]
    n = len(ys)

    def top(y):
        z = zt(y) - m
        return min(z, BELT(y) + lo + (rake - y) * TAN) if rake is not None else z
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


def tr(a0, z0, a1, z1, r=0.012):
    """A rounded rectangle on the tail, by distance from the tail's centre line."""
    return sk.rrect(U - a1, z0, U - a0, z1, r)


def belt_run(y):
    """The doors' upper edge: under the belt, and under the wing's edge where the bonnet's corner comes down to it."""
    return min(BELT(y) - 0.012, zt(y) - 0.016)


def side_regions(left):
    R, L = [], []
    us, zf = sh.us, side.zf
    for k in (4, 5):                        # the bumpers' upper edge, round the corners to the wheel arches
        for sel in (lambda u: u <= uy(-1.62), lambda u: u >= uy(1.62)):
            L.append(Line([(u, zf[k](u)) for u in us if sel(u)], sharp=True, step=0.3))
    for k in (6, 7):                        # the wings' upper edge (not along the doors, where it has faded)
        for sel in (lambda u: UN <= u <= uy(-0.80), lambda u: uy(0.80) <= u <= U - UT):
            L.append(Line([(u, zf[k](u)) for u in us if sel(u)], sharp=True, step=0.3))
    L.append(Line([(u, zf[9](u)) for u in us if uy(-0.70) <= u <= uy(1.75) and sh.z_top(u) > zf[9](u) + 0.03], sharp=True, step=0.3))    # belt
    for uc in (uy(-AX), uy(AX)):
        R.append(Region(sk.ring((uc, WR), RA + 0.014, 44, -40, 220), inner=sk.ring((uc, WR), RA, 44, -40, 220), level=-0.030, hole=True, step=0.2, name="arch"))
    R.append(Region(SV(sk.rrect(-0.69, 0.485, 0.85, 0.515, 0.006)), level=0.004, ramp=0.004, mat="Trim"))                  # rubbing strip
    R.append(Region(SV(sk.rrect(-0.845, 0.700, -0.775, 0.728, 0.008)), level=0.002, ramp=0.003, mat="LensAmber", ramp_mat="Trim"))
    # ---- nose: two round lamps a side in dark panels, the mesh grille with its red line between them
    ZL = 0.583
    R.append(Region(sk.rrect(0.400, 0.497, 0.738, 0.669, 0.020), level=-0.003, ramp=0.003, mat="Trim"))
    for uc, r in ((0.655, 0.070), (0.497, 0.060)):
        R.append(Region(sk.ring((uc, ZL), r + 0.008, 22), inner=sk.ring((uc, ZL), r, 22), level=0.004, mat="LensClear", ramp_mat="Chrome",
                        name="Lens", step=0.2))
        R.append(Region(sk.ring((uc, ZL), r - 0.008, 18), inner=sk.ring((uc, ZL), r * 0.4, 12), level=0.014, mat="LensClear", sharp=(False, False),
                        name="Headlight", step=0.2))
    R.append(Region(sk.rrect(-0.3, 0.505, 0.385, 0.665, 0.012), level=0.004, ramp=0.004, mat="Chrome"))
    R.append(Region(sk.rrect(-0.3, 0.512, 0.378, 0.658, 0.010), level=0.002, ramp=0.002, mat="GrilleRed"))
    R.append(Region(sk.rrect(-0.3, 0.519, 0.371, 0.651, 0.008), level=-0.014, ramp=0.006, mat="GrilleDark", ramp_mat="Trim", name="grille"))
    # ---- the bumper: two mouths in the middle, a duct, a turn lamp and a driving lamp each side
    R.append(Region(sk.rrect(-0.3, 0.335, 0.390, 0.437, 0.012), level=-0.030, ramp=0.010, mat="GrilleDark"))
    R.append(Region(sk.rrect(-0.3, 0.212, 0.390, 0.297, 0.012), level=-0.030, ramp=0.010, mat="GrilleDark"))
    R.append(Region(sk.rrect(0.425, 0.355, 0.600, 0.432, 0.012), level=-0.030, ramp=0.010, mat="GrilleDark"))
    R.append(Region(sk.rrect(0.622, 0.355, 0.746, 0.431, 0.008), level=0.004, ramp=0.004, mat="LensAmber", ramp_mat="Trim", name="TurnFront"))
    R.append(Region(sk.rrect(0.470, 0.222, 0.600, 0.292, 0.008), level=0.003, ramp=0.004, mat="LensClear", ramp_mat="Trim"))
    # ---- tail: the tall lamp clusters (red, amber, white, red), a dark strip low in the bumper
    R.append(Region(tr(0.598, 0.563, 0.748, 0.827, 0.010), level=0.003, ramp=0.003, mat="Trim"))
    for z0, z1, m, nm in ((0.745, 0.820, "LensRed", "Brake"), (0.675, 0.745, "LensAmber", "TurnRear"), (0.625, 0.675, "LensWhite", "Reverse"),
                          (0.570, 0.625, "LensRed", "Brake")):
        R.append(Region(tr(0.605, z0 + 0.003, 0.741, z1 - 0.003, 0.005), level=0.007, ramp=0.003, mat=m, name=nm))
    R.append(Region(tr(-0.3, 0.232, 0.70, 0.292, 0.010), level=-0.004, ramp=0.004, mat="Trim"))
    # ---- windows: one dark band along the flank; door, door and quarter light in it
    yA = scan(lambda y: zt(y) - 0.020 - BELT(y) > 0.012, -0.80, 0.0)
    R.append(Region(SV(pane(yA, 1.335, 0.0, 0.020, 1.36, r=0.0)), level=-0.003, ramp=0.003, mat="Trim", name="dlo"))
    y0 = scan(lambda y: zt(y) - 0.046 - BELT(y) - 0.022 > 0.09, -0.80, 0.0)
    for nm, a, b, rake in (("glass_a", y0, 0.27, None), ("glass_b", 0.34, 0.90, None), ("glass_c", 0.95, 1.255, 1.31)):
        R.append(Region(SV(pane(a, b, 0.022, 0.046, rake)), level=-0.006, ramp=0.003, mat="Glass", ramp_mat="Rubber", name=nm))
    # ---- flush handles: a dark recess, a flap in the body's colour
    for a, b in ((0.065, 0.195), (0.985, 1.115)):
        R.append(Region(SV(sk.rrect(a, 0.826, b, 0.862, 0.008)), level=-0.014, ramp=0.006, mat="Trim", ramp_mat="Trim"))
        R.append(Region(SV(sk.rrect(a + 0.012, 0.838, b - 0.012, 0.857, 0.004)), level=-0.004, ramp=0.006, mat="CarPaint", ramp_mat="Trim"))
    # ---- shut lines, over the rest: the doors (the rear one's hind edge round the wheel arch), the filler flap (right),
    # the tailgate (up over the tail's edge)
    GR, GL = [], []
    RD = RA + 0.045
    arc = [(AX + RD * math.cos(math.radians(a)), WR + RD * math.sin(math.radians(a))) for a in np.arange(177.0, 104.0, -3.0)]
    top = [(y, belt_run(y)) for y in np.linspace(1.20, -0.70, 22)]
    C = sk.round_poly([(-0.70, 0.305), (AX - RD, 0.305)] + arc + [(1.20, arc[-1][1] + 0.04)] + top,
                      [0.04, 0.03] + [0] * len(arc) + [0.05, 0.03] + [0] * 20 + [0.03], 3)
    paths = [(SV(C), True), (SV([(0.28, 0.305), (0.28, belt_run(0.28))]), False)]
    if not left:
        paths.append((SV(sk.rrect(1.665, 0.590, 1.775, 0.690, 0.02)), True))
    for path, closed in paths:
        rg, ln = sk.groove(path, closed=closed)
        GR += rg
        GL += ln
    (a0, a1), _ = sh.cut_ends(0)
    um = 0.5 * (a0[0] + a1[0])
    rg, ln = sk.groove(sk.round_poly([(um, 0.5 * (a0[1] + a1[1])), (um, 0.570), (U + 0.2, 0.570)], [0, 0.04, 0], 3, closed=False), start=(a0, a1))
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
    B, iA = sh.B, sh.us.index(sh.kinks[0])
    for c in sh.creases:
        L.append(Line(c, sharp=True, step=0.2))
    # ---- bonnet: its shut line, the hump's flanks, the louvres, the dark scuttle panel
    hood = [tuple(p) for p in sk.offset_line(B[:iA + 1], -0.035) if p[1] < sh.ycr(0, p[0]) - 0.13]
    k = len(hood)
    hood += [(x, sh.ycr(0, x) - 0.095) for x in np.linspace(hood[-1][0], 0.0, 8)]
    hood = sym([(p.x, p.y) for p in sk.round_poly(hood, [0.0] * k + [0.05] + [0.0] * 7, 4, closed=False)])
    rg, ln = sk.gap(hood, [hood])
    R += rg
    L += ln
    for x in X_HUMP:
        for s in (1, -1):
            L.append(Line([(s * x, y) for y in np.arange(-1.74, sh.ycr(0, x) - 0.125, 0.07)], step=0.2))
    for y in lin(-1.28, -1.08, 5):
        R.append(Region(sk.rrect(0.06, y - 0.007, 0.26, y + 0.007, 0.005), level=-0.008, ramp=0.004, mat="GrilleDark"))
    for y in lin(-1.38, -1.26, 4):
        R.append(Region(sk.rrect(0.47, y - 0.007, 0.64, y + 0.007, 0.005), level=-0.008, ramp=0.004, mat="GrilleDark"))
    xc = B[iA][0] - 0.06
    R.append(Region(sym([(x, sh.ycr(0, x) - 0.080) for x in np.linspace(0, xc, 8)] + [(x, sh.ycr(0, x) - 0.008) for x in np.linspace(xc, 0, 8)]),
                    level=-0.003, ramp=0.003, mat="Trim"))
    # ---- screens in rubber: the windscreen; the tailgate's glass
    for nm, g in (("glass_front", screen(lambda x: sh.ycr(0, x) + 0.030, lambda x: -0.290 + 0.06 * (x / 0.8) ** 2, lambda y: sh.xB(y) - 0.045)),
                  ("glass_rear", sym([(p.x, p.y) for p in sk.round_poly([(0.0, 1.275), (0.48, 1.275), (0.535, 1.745), (0.0, 1.745)], [0, 0.05, 0.05, 0], 4, closed=False)]))):
        R.append(Region(sk.offset_poly(g, 0.016), mat="Rubber"))
        R.append(Region(g, level=-0.004, ramp=0.003, mat="Glass", ramp_mat="Rubber", name=nm))
    # ---- the tailgate's shut line: up beside its glass, across the roof's end
    _, (b0, b1) = sh.cut_ends(0)
    path = sk.round_poly([(0.5 * (b0[0] + b1[0]), 0.5 * (b0[1] + b1[1])), (0.555, 1.24), (0.53, 1.13), (0.0, 1.13), (-0.3, 1.13)], [0, 0, 0.05, 0, 0], 4, closed=False)
    rg, ln = sk.groove(path, start=(b0, b1))
    return R + rg, L + ln


root = cp.empty(NAME)
skin, T = sh.build(side_regions, top_regions)
lamps = {}
for s in "LR":
    for nm in ("Headlight", "TurnFront", "Brake", "TurnRear", "Reverse"):
        lamps[nm + "_" + s] = sh.tagged(s, nm, nm + "~", "Lens") if nm == "Headlight" else sh.tagged(s, nm)
rig = cp.lamp_rig(root, lamps)
it = Geo()
sh.lining(it, BELT, Y_COWL - 0.1, YR + 0.1)
body, panes = sh.finish(root, [("glass_front", "LR", "body_glass_front"), ("glass_rear", "LR", "body_glass_rear"), ("glass_a", "L", "body_glass_L1"),
                               ("glass_b", "L", "body_glass_L2"), ("glass_c", "L", "body_glass_L3"), ("glass_a", "R", "body_glass_R1"),
                               ("glass_b", "R", "body_glass_R2"), ("glass_c", "R", "body_glass_R3")])
SG = cp.Surf(body, *panes)


def mx(p, sx):
    return Vector((sx * p.x, p.y, p.z))


def across(pts):
    """A path across the car from its mirror image to itself (pts: the left half, from the centre line outward)."""
    return [Vector((-p.x, p.y, p.z)) for p in reversed(pts[1:])] + list(pts)


# ------------------------------------------------------------------ details
d = Geo()
# the grille's mesh; bars in the bumper's mouths
FINE = [(-0.004, -0.0025), (0.004, -0.0025), (0.004, 0.0025), (-0.004, 0.0025)]
for z in np.linspace(0.537, 0.633, 5):
    d.sweep(across([side.P(u, z, -0.006) for u in (0.0, 0.18, 0.365)]), FINE, "ChromeDark", up=(0, 0, 1))
for x in np.linspace(-0.33, 0.33, 11):
    d.bar(mx(side.P(abs(x), 0.523, -0.006), 1 if x >= 0 else -1), mx(side.P(abs(x), 0.647, -0.006), 1 if x >= 0 else -1), 0.004, 0.006, "ChromeDark", (0, -1, 0))
for zs in ((0.361, 0.386, 0.411), (0.240, 0.269)):
    for z in zs:
        d.sweep(across([side.P(u, z, -0.016) for u in (0.0, 0.19, 0.38)]), FINE, "ChromeDark", up=(0, 0, 1))
# the spoiler: a lip that carries the roof's line on over the tailgate's glass (section: forward, up)
zr = SG.z(0.0, 1.10)
lip = [(1.145, -0.002), (1.21, 0.010), (1.335, 0.012), (1.347, 0.004), (1.337, -0.008), (1.215, SG.z(0.0, 1.215) - zr - 0.006)]
d.sweep([Vector((x, 0.0, SG.z(x, 1.10))) for x in lin(-0.53, 0.53, 9)], [(-y, v) for y, v in lip], "CarPaint", up=(0, 0, 1))
cp.exhaust_tip(d, (-0.595, Y_PIPE, 0.215), r=0.036, length=0.20)
# door mirrors in the body's colour
Lg = Geo()
mg = Geo()
x0, x1, y0, y1, z0, z1 = X_MIRROR - 0.150, X_MIRROR, -0.590, -0.495, 0.935, 1.035
mg.rbox((x0, y0, z0), (x1, y1, z1), "CarPaint", 0.030, 3)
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
Lg.poly([(x0 + dx + 0.020, y1 + 0.0012, z0 + 0.018), (x1 - 0.018, y1 + 0.0012, z0 + 0.018), (x1 - 0.018, y1 + 0.0012, z1 - 0.018), (x0 + dx + 0.020, y1 + 0.0012, z1 - 0.018)],
        "Mirror", (0, 1, 0))
foot = side.P(uy(-0.545), BELT(-0.545) + 0.028)
Lg.bar(foot + Vector((-0.015, 0, 0)), Vector((x0 + dx + 0.04, -0.545, z0 + 0.03)), 0.065, 0.040, "Trim", (0, 0, 1), 0.012)
d.both(Lg)
Lg.bm.free()
# wipers (two in front, one on the tailgate), the aerial on the roof
cp.wiper(d, SG, (0.52, Y_COWL + 0.045), (0.18, Y_COWL + 0.085), blade=0.42)
cp.wiper(d, SG, (-0.10, Y_COWL + 0.045), (-0.44, Y_COWL + 0.085), blade=0.42)
cp.wiper(d, SG, (0.0, 1.725), (-0.26, 1.705), blade=0.34)
cp.antenna(d, (0.0, -0.16, SG.z(0.0, -0.16)), h=0.416, lean=(0.0, 0.9))
d.to_object("body_details", body)

# ------------------------------------------------------------------ cabin
ys = list(np.arange(-0.66, 1.72, 0.2)) + [1.72]
wall = [(side.P(uy(y), BELT(y)).x - 0.035, y, BELT(y) + 0.004) for y in ys]
ZFL = 0.30
for sx in (1, -1):
    it.grid([[(sx * w[0], w[1], ZFL) for w in wall], [(sx * w[0], w[1], w[2]) for w in wall]], "Interior", (-sx, 0, 0))
it.grid([[(-w[0], w[1], ZFL) for w in wall], [(w[0], w[1], ZFL) for w in wall]], "Interior", (0, 0, 1))
w0, w1 = wall[0], wall[-1]
it.poly([(-w0[0], w0[1], ZFL), (w0[0], w0[1], ZFL), (w0[0], w0[1], w0[2]), (-w0[0], w0[1], w0[2])], "Interior", (0, 1, 0))
it.poly([(-w1[0], w1[1], ZFL), (w1[0], w1[1], ZFL), (w1[0], w1[1], w1[2]), (-w1[0], w1[1], w1[2])], "Interior", (0, -1, 0))
it.rbox((-0.70, 1.30, ZFL), (0.70, 1.72, 0.70), "Interior", 0.02)                              # the boot's floor
cp.dashboard(it, -0.65, -0.37, 0.90, 0.69, 0.52, cluster_x=0.36)
cp.steering_wheel(it, (0.36, -0.17, 0.875), tilt=20.0, r=0.175, spokes=3, column=0.22)
for sx in (1, -1):
    cp.seat(it, sx * 0.36, -0.03, 0.50, w=0.50, cushion=0.46, back_h=0.62, recline=14.0, bolster=0.045)
cp.seat(it, 0.0, 0.70, 0.52, w=1.16, cushion=0.42, back_h=0.50, recline=18.0, bench=True)
it.rbox((-0.08, -0.40, 0.29), (0.08, 0.45, 0.46), "Dash", 0.03)
cp.gear_lever(it, 0.0, -0.08, 0.46, h=0.14)
cp.rearview_mirror(it, (0.0, -0.325, 1.315))
it.to_object("body_interior", body)

# ------------------------------------------------------------------ underside: transverse engine, drive to all four
ul = Geo()
wells = []
for yc in (-AX, AX):
    rim = [side.P(uy(yc) + RA * math.cos(math.radians(a)), WR + RA * math.sin(math.radians(a)), -0.030) for a in lin(-20.0, 200.0, 41)]
    wells.append((rim, (yc, WR)))
sh.underside(ul, wells, 0.48, 0.19)
u_ = Geo()
u_.both(ul)
ul.bm.free()
u_.rbox((-0.36, -1.45, 0.105), (0.30, -1.05, 0.175), "Chassis", 0.03)                                  # sump / gearbox
u_.cyl((0.0, -1.05, 0.14), (0.0, 1.12, 0.145), 0.028, "Chassis", 10)                                   # prop shaft
u_.ball((0.0, AX, 0.175), 0.075, "Chassis", 12, 6)                                                     # rear differential
for sx in (1, -1):
    u_.cyl((sx * 0.08, AX, 0.18), (sx * 0.66, AX, WR), 0.020, "Chassis", 8)
    u_.cyl((sx * 0.47, AX - 0.15, 0.19), (sx * 0.65, AX, WR - 0.09), 0.024, "Chassis", 8)
    u_.cyl((sx * 0.25, -AX, 0.17), (sx * 0.66, -AX, WR), 0.020, "Chassis", 8)
    u_.cyl((sx * 0.47, -AX + 0.14, 0.19), (sx * 0.65, -AX, WR - 0.09), 0.024, "Chassis", 8)
u_.tube([(-0.20, -1.05, 0.135), (-0.26, -0.3, 0.130), (-0.26, 0.55, 0.130)], 0.026, "Exhaust", 8)
u_.rbox((-0.40, 0.55, 0.10), (-0.18, 1.02, 0.165), "Exhaust", 0.03)
u_.tube([(-0.30, 1.02, 0.13), (-0.48, 1.45, 0.20), (-0.595, 1.70, 0.215), (-0.595, Y_PIPE - 0.13, 0.215)], 0.026, "Exhaust", 8)
u_.rbox((0.04, 1.36, 0.10), (0.56, 1.80, 0.165), "Chassis", 0.04)                                      # tank
u_.to_object("body_under", body)

# ------------------------------------------------------------------ wheels: alloys with a ring of twelve holes
W = 0.20
RIM = 0.19
af = cw.flange_a(W)
wheel = dict(R=WR, W=W, rim_R=RIM, N=40, tyre=dict(grooves=3, bulge=0.009), disc=dict(r=0.128, a=af - 0.060),
             face=[dict(kind="disc", prof=[(af - 0.022, 0.0), (af - 0.022, 0.060), (af - 0.010, 0.095), (af - 0.006, RIM - 0.014)],
                        th=0.014, mat="Rim", wall="RimShade", holes=dict(n=12, shape="round", r=0.128, d=0.046, seg=10)),
                   dict(kind="cap", r=0.034, a=af - 0.022, h=0.008, mat="Rim", shape="flat"),
                   dict(kind="lugs", n=4, r=0.054, a=af - 0.024, mat="RimShade", size=0.010, h=0.012, phase=45.0)])
cw.add_wheels(root, wheel, wheel, TRACK, TRACK, -AX, AX)

# ------------------------------------------------------------------ z-fighting, checks, report, save
cp.finish(root, rig, NAME, OUT)
