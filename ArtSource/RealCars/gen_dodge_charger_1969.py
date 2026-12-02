"""
Dodge Charger 1969: the long "Coke bottle" hardtop - a full-width dark grille with its lamps hidden behind it, a
slim chrome bumper, flat-topped wings with a sharp edge, the flank's mid crease kicking up over the rear wheel, a
roof whose sail panels run on past the tunnelled rear window, a short high tail with one long lamp a side. Built for
Unity (ARABA_MODELI_TEKNIK.md) from designed surfaces (carskin.py), with the details and wheels of carparts.py /
carwheels.py. Same wheelbase, track, tyre size and bounding box as the model before it:

  blender -b --python gen_dodge_charger_1969.py -- <out .blend>

Blender: Z up, front -Y, car's left +X, metres, ground Z=0.
"""
import bpy, bmesh, math, sys, os
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import carparts as cp
import carwheels as cw
import carskin as sk
import cartaillamps_classic as tc
from carparts import Geo, lerp, clamp, smooth01
from carskin import Pchip, Region, Line
from mathutils import Vector

NAME = "dodge-charger-1969"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None

cp.reset()
cp.materials(Seat=((0.30, 0.19, 0.10), 0.0, 0.65),               # saddle vinyl
             BadgeRed=((0.55, 0.02, 0.02), 0.3, 0.4))

# ------------------------------------------------------------------ the measures the game takes (kept as they were)
AXF, AXR = -1.646, 1.355        # axles
TRACK = 0.925                   # half track
WR = 0.343                      # tyre radius
RA = 0.40                       # wheel opening radius
YF, YR = -2.690, 2.666          # the bumpers' faces (the body's bounding box)
X_MIRROR = 1.153                # the mirror tips (the bounding box's width)
HW = 1.085                      # the body's half width at its widest (the rear hips): the tyres stand flush under it

# ------------------------------------------------------------------ top view: the Coke bottle - wide wings, a waist at
# the doors, the hips over the rear wheels; square corners, the ends bowed a little
WID = Pchip([-2.69, -2.25, -1.646, -1.0, -0.3, 0.5, 1.2, 1.6, 2.2, 2.666],
            [0.985, 1.040, 1.062, 1.050, 1.035, 1.045, 1.085, 1.085, 1.050, 1.000])


def outline(x, y):
    k = x / HW
    y2 = y + 0.022 * k * k * smooth01((-2.25 - y) / 0.25) - 0.016 * k * k * smooth01((y - 2.25) / 0.25)
    return x * WID(clamp(y, YF, YR)) / HW, y2


G = sk.Guide([outline(p.x, p.y) for p in sk.arc_path([(0, YF), (HW, YF), (HW, YR), (0, YR)], [0.11, 0.12], 0.004)])
G.T[0], G.T[-1] = (1.0, 0.0), (-1.0, 0.0)
assert np.all(np.diff(G.P[:, 1]) > -1e-9), "outline folds back"
U = G.U
uy = G.u_of_y

# ------------------------------------------------------------------ sections: (z, inward offset), bottom to top.
# rows: 0 lower edge; 4 the flank's mid crease (the widest line); 6 the top edge of door and hip; 7 the foot of the
# glass (6-7: the ledge the glass stands on); 8-10 the glass leaning in, on past the roof. On nose and tail: 3 the
# bumper's height (the chrome blade stands 55 mm off it, on the outline), 5 the brow over the grille.
NOSE = [(0.340, 0.110), (0.420, 0.072), (0.500, 0.058), (0.600, 0.050), (0.785, 0.026), (0.820, 0.022), (0.860, 0.045), (0.90, 0.09), (1.05, 0.26), (1.25, 0.50), (1.50, 0.80)]
WING_F = [(0.260, 0.092), (0.310, 0.068), (0.420, 0.044), (0.580, 0.018), (0.800, 0.000), (0.870, 0.006), (0.940, 0.020), (0.975, 0.030), (1.16, 0.10), (1.38, 0.24), (1.60, 0.38)]
COWL = [(0.250, 0.090), (0.300, 0.066), (0.420, 0.042), (0.580, 0.018), (0.795, 0.000), (0.875, 0.014), (0.953, 0.036), (0.977, 0.070), (1.17, 0.170), (1.38, 0.275), (1.60, 0.385)]
DOOR = [(0.250, 0.090), (0.300, 0.066), (0.420, 0.042), (0.580, 0.018), (0.790, 0.000), (0.875, 0.022), (0.955, 0.060), (0.978, 0.105), (1.17, 0.195), (1.38, 0.290), (1.60, 0.390)]
DOOR_R = [(0.250, 0.090), (0.300, 0.066), (0.420, 0.042), (0.590, 0.018), (0.805, 0.000), (0.890, 0.020), (0.965, 0.056), (0.990, 0.110), (1.18, 0.200), (1.38, 0.295), (1.60, 0.395)]
HIP = [(0.250, 0.090), (0.300, 0.066), (0.420, 0.042), (0.620, 0.016), (0.870, 0.000), (0.950, 0.012), (1.015, 0.035), (1.045, 0.125), (1.20, 0.215), (1.38, 0.325), (1.60, 0.450)]
HIP_R = [(0.270, 0.090), (0.320, 0.066), (0.440, 0.042), (0.630, 0.016), (0.870, 0.000), (0.950, 0.010), (1.016, 0.028), (1.046, 0.080), (1.20, 0.200), (1.38, 0.340), (1.60, 0.480)]
QUART = [(0.300, 0.090), (0.350, 0.066), (0.460, 0.042), (0.640, 0.016), (0.855, 0.000), (0.935, 0.008), (1.010, 0.020), (1.045, 0.030), (1.20, 0.120), (1.38, 0.280), (1.60, 0.440)]
TAIL = [(0.420, 0.110), (0.480, 0.078), (0.540, 0.060), (0.625, 0.055), (0.790, 0.044), (0.880, 0.036), (0.940, 0.028), (0.975, 0.030), (1.05, 0.10), (1.25, 0.35), (1.50, 0.70)]
side = sk.Side(G, [(0.0, NOSE), (0.55, NOSE), (uy(-2.25), WING_F), (uy(AXF), WING_F), (uy(-1.05), COWL), (uy(-0.30), DOOR), (uy(0.50), DOOR_R),
                   (uy(1.25), HIP), (uy(1.80), HIP_R), (uy(2.25), QUART), (U - 0.55, TAIL), (U, TAIL)],
               kinks={4: [(0.0, 0.0), (0.55, 0.0), (uy(-2.25), 0.8), (uy(AXF), 1.0), (uy(2.25), 1.0), (U - 0.55, 0.0), (U, 0.0)],
                      6: [(0.0, 0.0), (uy(AXF), 0.0), (uy(-1.05), 1.0), (uy(1.80), 1.0), (uy(2.25), 0.0), (U, 0.0)],
                      7: [(0.0, 0.0), (uy(AXF), 0.0), (uy(-1.05), 1.0), (uy(1.80), 1.0), (uy(2.25), 0.0), (U, 0.0)]})

# ------------------------------------------------------------------ the lower deck: bonnet between the wing tops, boot lid
ZE = Pchip([-2.80, -2.69, -2.45, -2.00, -1.646, -1.20, -1.00, -0.60, 0.00, 0.80, 1.30, 1.70, 1.95, 2.30, 2.55, 2.666, 2.80],
           [0.800, 0.820, 0.868, 0.905, 0.925, 0.943, 0.946, 0.930, 0.920, 0.930, 0.975, 0.990, 1.006, 1.000, 0.992, 0.998, 0.998])     # at the edges
ZC = Pchip([-2.80, -2.69, -2.45, -2.00, -1.646, -1.20, -1.00, -0.60, 0.80, 1.40, 1.70, 2.00, 2.40, 2.58, 2.666, 2.80],
           [0.812, 0.835, 0.885, 0.925, 0.948, 0.972, 0.980, 0.965, 0.965, 1.000, 1.020, 1.026, 1.028, 1.038, 1.040, 1.040])            # on the centre line
WE = 1.0


def t_low(x, y):
    return ZE(y) + (ZC(y) - ZE(y)) * (1.0 - (abs(x) / WE) ** 2.3)


# ------------------------------------------------------------------ the canopy: windscreen, roof, the sail panels running
# down to the tail; between them the rear window stands steeper, in a tunnel
ZP = sk.profile([(-1.70, 0.520), (-0.47, 1.400), (0.20, 1.418), (1.00, 1.395), (2.60, 0.704)], [0.35, 3.0, 0.9])
Y_HEAD = 0.99                   # where the rear window leaves the roof
XW, WW = 0.69, 0.03             # the tunnel's half width, its walls' width
Z_HEAD = ZP(Y_HEAD)


def tunnel(y):
    """How deep the rear window lies under the sail panels' line."""
    return max(0.0, ZP(y) - (Z_HEAD - 0.70 * (y - Y_HEAD))) if y > Y_HEAD else 0.0


def t_can(x, y):
    ax = abs(x)
    k = (ax / 0.80) ** 2
    wf = 1.0 - smooth01((y + 0.35) / 0.50)
    z = ZP(y - 0.09 * k * wf) - 0.06 * x * x
    d = tunnel(y)
    if d > 0.0:
        z -= d * (1.0 - smooth01((ax - (XW - WW)) / WW))
    return z


top = sk.Top(t_low, t_can)

# ------------------------------------------------------------------ stations along the car, the (tight) rounded edge
us, u = [], 0.0
while u < U - 0.03:
    us.append(u)
    e = 0.01
    t0, t1 = G.at(max(0.0, u - e)), G.at(min(U, u + e))
    kap = math.hypot(t1[2] - t0[2], t1[3] - t0[3]) / (2 * e)
    u += 0.030 if kap > 0.8 else 0.075
us.append(U)
SETBACK = Pchip([0.0, 0.90, uy(-2.20), uy(-1.20), uy(-0.85), uy(-0.30), uy(0.90), uy(1.60), uy(1.85), uy(2.40), U - 0.60, U],
                [0.014, 0.016, 0.018, 0.018, 0.022, 0.028, 0.030, 0.028, 0.018, 0.018, 0.014, 0.012])
UR_LID = 0.80                   # where the boot lid's shut line comes over the tail's edge (from the centre line)
seam = sk.Seam(side, top, us, SETBACK, k=3, cuts=[(U - UR_LID, 0.008)])
us = seam.us
ZA = seam.zA
LID0, LID1 = seam.cut_pairs[0]
print("STATIONS", len(us), "kinks at y", [round(G.at(k)[1], 3) for k in seam.kinks])


def z_top(u):
    return float(np.interp(u, us, ZA))


# ------------------------------------------------------------------ the side patch: border, grid
ZROWS = [0.29, 0.33, 0.38, 0.44, 0.50, 0.56, 0.62, 0.68, 0.74, 0.835, 0.875, 0.915, 1.03, 1.08, 1.13, 1.18, 1.23, 1.28, 1.33, 1.38]


def edge_rows(zb_, zt_):
    return [z for z in ZROWS if zb_ + 0.02 < z < zt_ - 0.02]


bnd_side = [(u, side.zbot(u)) for u in us]
bnd_side += [(U, z) for z in edge_rows(side.zbot(U), ZA[-1])]
bnd_side += [(u, z) for u, z in zip(reversed(us), reversed(ZA))]
bnd_side += [(0.0, z) for z in reversed(edge_rows(side.zbot(0.0), ZA[0]))]
N_BOTTOM = len(us)
grid_side = [(u, z) for i, u in enumerate(us) if 0 < i < len(us) - 1 and i not in (LID0, LID1) for z in ZROWS]

uAF, uAR = uy(AXF), uy(AXR)
TANR = math.tan(math.radians(52.0))
Y_DLO = 1.00                    # where the quarter window's raked hind edge meets the belt
YD0, YD1 = -0.98, 0.20          # the door


def zrow(k, y):
    return side.zf[k](uy(y))


def zt(y):
    return z_top(uy(y))


def zg(y):
    """The foot of the side glass."""
    return zrow(7, y)


def SV(pts):
    """Side view (y, z) -> the side patch's (u, z)."""
    return [(uy(p[0]), p[1]) for p in pts]


def dtop(y, m, off):
    """Upper edge of the side windows: under the roof rail / screen pillar, and before the sail panel's raked edge."""
    return min(zt(y) - m, zg(y) + (Y_DLO + off - y) * TANR)


def band(y0, y1, lo, m, off, step=0.04, r=0.0):
    ys = list(np.arange(y0, y1 - 1e-6, step)) + [y1]
    n = len(ys)
    pts = [(y, zg(y) + lo) for y in ys] + [(y, dtop(y, m, off)) for y in reversed(ys)]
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


# ------------------------------------------------------------------ tail lamps (cartaillamps_classic.py): one long lamp a
# side in the deep black tail panel, split by its bright bar into an inboard and an outboard cell - each a solid pressed
# red lens with level ribs, standing forward of its seat, in its own opening; the chrome gaskets make the lamp's bright
# surround and the bar between the cells. No amber: the game blinks the brake lamps. The reversing lamp: a single
# fluted white cell in a chrome ring under the bumper. (The boot lid's shut line runs across at z 0.896, above the panel.)
PANEL_LVL = -0.028              # the recessed tail panel the cells sit in
TAILS = tc.cluster(side, [(tr(0.215, 0.732, 0.536, 0.842, 0.012), "LensRed", "Brake"),
                          (tr(0.548, 0.732, 0.870, 0.842, 0.012), "LensRed", "Brake")],
                   gap=0.006, gap_mat="Chrome", base=PANEL_LVL, seat=0.003, crown=0.007, margin=0.009, depth=0.060, name=NAME + "_tail")
TAILS += tc.cluster(side, [(tr(0.345, 0.497, 0.455, 0.543, 0.008), "LensWhite", "Reverse")],
                    gap=0.005, gap_mat="Chrome", base=-0.002, seat=0.003, crown=0.002, margin=0.006, depth=0.030, name=NAME + "_reverse")


def side_regions(left):
    """Everything drawn on the car's flank, nose and tail (left: the car's left side)."""
    R, L = [], []
    # ---- creases: the flank's mid line; along the cabin and the hip the top edge and the foot of the glass
    L.append(Line([(u, side.zf[4](u)) for u in us if uy(-2.30) <= u <= uy(2.30)], sharp=True, step=0.3))
    belt = [u for u in us if uy(-1.2) < u < uy(1.9) and z_top(u) > side.zf[7](u) + 0.03]
    L.append(Line([(u, side.zf[6](u)) for u in belt], sharp=True, step=0.3))
    L.append(Line([(u, side.zf[7](u)) for u in belt], sharp=True, step=0.3))
    # ---- wheel openings with a bright lip, the sill moulding
    for uc in (uAF, uAR):
        R.append(Region(sk.ring((uc, WR), RA + 0.014, 44, -40, 220), inner=sk.ring((uc, WR), RA, 44, -40, 220), level=-0.030,
                        hole=True, ramp_mat="Chrome", step=0.2, name="arch"))
    R.append(Region(SV(sk.rrect(AXF + RA + 0.05, 0.262, AXR - RA - 0.05, 0.298, 0.006)), level=0.004, ramp=0.004, mat="Chrome"))
    # ---- nose: the grille across the car in a bright surround, split by a bar in the body's colour; the bumper blade
    R.append(Region(sk.rrect(-0.2, 0.605, 0.877, 0.799, 0.020), level=0.003, ramp=0.003, mat="Chrome"))
    R.append(Region(sk.rrect(-0.2, 0.612, 0.870, 0.792, 0.016), level=0.0, ramp=0.003, mat="CarPaint"))
    R.append(Region(sk.rrect(0.036, 0.615, 0.867, 0.789, 0.014), level=-0.055, ramp=0.020, mat="GrilleDark", ramp_mat="Trim", name="grille"))
    u_be = uy(-2.42)
    R.append(Region(sk.round_poly([(-0.2, 0.497), (u_be, 0.497), (u_be, 0.575), (-0.2, 0.575)], [0, 0.03, 0.03, 0], 4),
                    level=0.053, ramp=0.014, mat="Chrome", ramp_mat="Chrome", name="bumper"))
    R.append(Region(sk.rrect(0.62, 0.392, 0.80, 0.448, 0.018), level=-0.004, ramp=0.005, mat="LensAmber", ramp_mat="Chrome", name="TurnFront"))
    R.append(Region(SV(sk.rrect(-2.47, 0.640, -2.37, 0.672, 0.008)), level=0.002, ramp=0.003, mat="LensAmber", ramp_mat="Chrome"))
    # ---- tail: the dark panel in a bright surround, one long lamp a side with a bright bar across it; the bumper blade
    panel = tr(-0.2, 0.708, 0.905, 0.866, 0.020)
    R.append(Region(sk.offset_poly(panel, 0.006), level=0.003, ramp=0.003, mat="Chrome"))
    R.append(Region(panel, level=-0.028, ramp=0.016, mat="Trim", ramp_mat="CarPaint", name="tailpanel"))
    for un in TAILS[:2]:
        R += un.regions()
    u_bb = uy(2.40)
    R.append(Region(sk.round_poly([(U + 0.2, 0.588), (U + 0.2, 0.668), (u_bb, 0.668), (u_bb, 0.588)], [0, 0, 0.03, 0.03], 4),
                    level=0.051, ramp=0.014, mat="Chrome", ramp_mat="Chrome", name="bumper"))
    R.append(Region(tr(0.33, 0.482, 0.47, 0.558, 0.014), level=-0.002, ramp=0.003, mat="Chrome", ramp_mat="Chrome", name="reverse_ring"))
    R += TAILS[2].regions()
    R.append(Region(SV(sk.rrect(2.38, 0.700, 2.48, 0.732, 0.008)), level=0.002, ramp=0.003, mat="LensRed", ramp_mat="Chrome"))
    # ---- the windows of a pillarless hardtop: a bright surround, door glass and quarter glass with a bright strip between
    yA = scan(lambda y: dtop(y, 0.022, 0.02) - zg(y) > 0.016, -1.10, 0.0)
    yE = Y_DLO + 0.02 - 0.016 / TANR
    R.append(Region(SV(band(yA, yE, 0.004, 0.022, 0.02)), mat="Chrome", name="dlo"))
    yg0 = scan(lambda y: dtop(y, 0.036, 0.0) - zg(y) - 0.018 > 0.085, -1.10, 0.0)
    yg1 = Y_DLO - 0.103 / TANR
    R.append(Region(SV(band(yg0, YD1 - 0.006, 0.018, 0.036, 0.0, r=0.03)), level=-0.004, ramp=0.003, mat="Glass", ramp_mat="Rubber", name="glass_f"))
    R.append(Region(SV(band(YD1 + 0.006, yg1, 0.018, 0.036, 0.0, r=0.03)), level=-0.004, ramp=0.003, mat="Glass", ramp_mat="Rubber", name="glass_r"))
    R.append(Region(sk.strip([(uy(y), zt(y) - 0.012) for y in np.linspace(-0.72, 1.45, 32)], 0.012), level=0.003, ramp=0.002, mat="Chrome"))     # drip rail
    # ---- the door: two scallops pressed into its front
    for z0, z1 in ((0.836, 0.860), (0.888, 0.912)):
        R.append(Region(SV(sk.capsule((-0.790, z0), 0.022, (-0.38, z1), 0.011)), level=-0.008, ramp=0.008, sharp=(True, False), step=0.05))
    # ---- shut lines, laid over the rest: the door; the boot lid's lip over the tail panel
    GR, GL = [], []
    ys = list(np.linspace(YD1, YD0, 16))
    C = sk.round_poly([(YD0, 0.305), (YD1, 0.305)] + [(y, min(zrow(6, y) - 0.012, zt(y) - 0.016)) for y in ys],
                      [0.03, 0.03, 0.03] + [0] * 14 + [0.03], 3)
    rg, ln = sk.groove(SV(C), closed=True)
    GR += rg
    GL += ln
    a0, a1 = (us[LID0], ZA[LID0]), (us[LID1], ZA[LID1])
    um = 0.5 * (a0[0] + a1[0])
    rg, ln = sk.groove(sk.round_poly([(um, 0.5 * (a0[1] + a1[1])), (um, 0.896), (U + 0.2, 0.896)], [0, 0.03, 0], 3, closed=False), start=(a0, a1))
    GR += rg
    GL += ln
    for r in R:     # nothing may reach the rounded edge above (its vertices are shared with the blend strip)
        for p in r.out:
            if 0.0 < p[0] < U and p[1] > z_top(p[0]) - 0.004:
                print("WARN region %s touches the upper border at u %.3f z %.3f" % (r.name, p[0], p[1]))
                break
    return R + GR, L + GL


# ------------------------------------------------------------------ the top patch: border, creases, grid
B = seam.B
iA, iC = [us.index(k) for k in sorted(seam.kinks)]
creases = []
for i, extra in ((iA, ()), (iC, (XW + 0.006, XW, XW - WW / 3, XW - 2 * WW / 3, XW - WW, XW - WW - 0.006))):
    bx, by = B[i]
    xs = sorted({bx * (1 - j / 12) for j in range(1, 13)} | {x for x in extra if x < bx - 0.01}, reverse=True)
    pts = [(bx, by)]
    for x in xs:
        lo, hi = by - 0.7, by + 0.7
        s0 = t_can(x, lo) - t_low(x, lo)
        for _ in range(50):
            mid = 0.5 * (lo + hi)
            if (t_can(x, mid) - t_low(x, mid)) * s0 > 0:
                lo = mid
            else:
                hi = mid
        pts.append((x, 0.5 * (lo + hi)))
    creases.append(pts)
Y_COWL, Y_FOOT = creases[0][-1][1], creases[1][-1][1]       # where the screens stand on the centre line
print("SCREEN FEET y", round(Y_COWL, 3), round(Y_FOOT, 3), "sail ends y", round(creases[1][1][1], 3))
cl = [y for y in np.arange(B[0][1] + 0.07, B[-1][1] - 0.05, 0.075) if abs(y - Y_COWL) > 0.03 and abs(y - Y_FOOT) > 0.03]
cl = sorted(cl + [Y_COWL, Y_FOOT])
bnd_top = list(B) + [(0.0, y) for y in reversed(cl)]
grid_top = [(x, y) for x in np.arange(0.075, 1.12, 0.075) for y in np.arange(YF, YR, 0.075)]
Bx, By = np.array([b[0] for b in B]), np.array([b[1] for b in B])


def xB(y):
    return float(np.interp(y, By, Bx))


def ycr_f(x):
    c = creases[0]
    return float(np.interp(abs(x), [p[0] for p in reversed(c)], [p[1] for p in reversed(c)]))


def ycr_r(x):
    c = creases[1]
    return float(np.interp(abs(x), [p[0] for p in reversed(c)], [p[1] for p in reversed(c)]))


def sym(half):
    half = [(max(0.0, float(p[0])), float(p[1])) for p in half]
    half[0], half[-1] = (0.0, half[0][1]), (0.0, half[-1][1])
    return half + [(-x, y) for x, y in reversed(half) if x > 1e-6]


def screen(e1, e2, xs_of, r=0.05):
    """A screen's outline between two edges y = e(x) and its sides x = xs_of(y)."""
    x1 = x2 = 0.6
    for _ in range(10):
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
    for c in creases:
        L.append(Line(c, sharp=True, step=0.2))
    # the tunnel's walls beside the rear window
    L.append(Line([(XW, y) for y in np.linspace(Y_HEAD + 0.05, ycr_r(XW), 10)], sharp=True, step=0.3))
    L.append(Line([(XW - WW, y) for y in np.linspace(Y_HEAD + 0.05, ycr_r(XW - WW), 8)], sharp=True, step=0.3))
    # ---- bonnet between the wing tops: its shut line, two long scallops with a dark slot, the louvred scuttle
    front = [tuple(p) for p in sk.offset_line(B[:iA + 1], -0.07) if p[0] < 0.74]
    k = len(front)
    rear = [(x, ycr_f(x) - 0.115) for x in np.linspace(0.82, 0.0, 9)]
    hood = sym([(p.x, p.y) for p in sk.round_poly(front + [(0.785, front[-1][1] + 0.03)] + rear, [0.0] * k + [0.06, 0.05] + [0.0] * 8, 4, closed=False)])
    rg, ln = sk.gap(hood, [hood])
    R += rg
    L += ln
    R.append(Region(sk.capsule((0.40, -1.525), 0.075, (0.40, -2.25), 0.032, 8), level=-0.012, ramp=0.022, sharp=(False, False)))
    R.append(Region(sk.rrect(0.345, -1.585, 0.455, -1.535, 0.010), level=-0.018, ramp=0.004, mat="Trim"))
    R.append(Region([(x, ycr_f(x) - 0.098) for x in np.linspace(0.10, 0.66, 8)] + [(x, ycr_f(x) - 0.024) for x in np.linspace(0.66, 0.10, 8)],
                    level=-0.003, ramp=0.003, mat="Trim"))
    # ---- screens in a bright surround: the windscreen; the rear window down in its tunnel
    g = screen(lambda x: ycr_f(x) + 0.030, lambda x: -0.500 + 0.09 * (x / 0.8) ** 2, lambda y: xB(y) - 0.040)
    R.append(Region(sk.offset_poly(g, 0.012), mat="Chrome"))
    R.append(Region(g, level=-0.004, ramp=0.003, mat="Glass", ramp_mat="Rubber", name="glass_front"))
    g = screen(lambda x: Y_HEAD + 0.035, lambda x: ycr_r(min(abs(x), XW - WW - 0.01)) - 0.030, lambda y: XW - WW - 0.022)
    R.append(Region(sk.offset_poly(g, 0.010), mat="Chrome"))
    R.append(Region(g, level=-0.004, ramp=0.003, mat="Glass", ramp_mat="Rubber", name="glass_rear"))
    # ---- boot lid: its shut line runs across behind the sail panels and back along the hips to the deck's edge
    b0, b1 = B[LID0], B[LID1]
    path = sk.round_poly([(0.5 * (b0[0] + b1[0]), 0.5 * (b0[1] + b1[1])), (0.86, 1.97), (0.0, 1.97), (-0.3, 1.97)], [0, 0.05, 0, 0], 4, closed=False)
    rg, ln = sk.groove(path, start=(b0, b1))
    return R + rg, L + ln


# ------------------------------------------------------------------ the skin
def build_half(left):
    g = Geo()
    tags = {}
    R, L = side_regions(left)
    ps = sk.mesh_patch(bnd_side, lambda p, q, l: side.P(p, q, l), R, L, grid_side, name="side",
                       snap=lambda p, q: (0.0 if abs(p) < 1e-4 else U if abs(p - U) < 1e-4 else p, q))
    tags.update(sk.emit(g, ps))
    seam.emit(g)
    R, L = top_regions()
    pt = sk.mesh_patch(bnd_top, lambda p, q, l: top.P(p, q, l), R, L, grid_top, name="top", snap=lambda p, q: (0.0 if abs(p) < 1e-4 else p, q))
    for k, v in sk.emit(g, pt).items():
        tags.setdefault(k, []).extend(v)
    sk.weld(g)
    return g, tags, ps


root = cp.empty(NAME)
skin = Geo()
T = {}                                              # {"L:name" / "R:name": faces}
for left in (True, False):
    g, tags, ps = build_half(left)
    order = {f: i for i, f in enumerate(g.bm.faces)}
    new = skin.stamp(g, mirror=not left)
    for name, fs in tags.items():
        T[("L:" if left else "R:") + name] = [new[order[f]] for f in fs if f.is_valid]
    if left:
        floor_pts = [ps.co[ps.bnd[i]].copy() if i in ps.bnd else None for i in range(N_BOTTOM)]
    g.bm.free()
sk.weld(skin)


def tagged(side_, *names):
    return [f for n in names for f in T.get(side_ + ":" + n, []) if f.is_valid]


def mx(p, sx):
    return Vector((sx * p.x, p.y, p.z))


# lamps: the head lamps are hidden behind the grille (two round shells a side glow through it), the rest are lenses
HL = [(0.600, 0.702), (0.765, 0.702)]
hl = Geo()
lamps = {}
for sx, s in ((1, "L"), (-1, "R")):
    lamps["Headlight_" + s] = [f for uc, z in HL for f in hl.disc(mx(side.P(uc, z, -0.028), sx), mx(side.nrm(uc, z), sx), 0.066, "LensClear", 18)]
    lamps["TurnFront_" + s] = tagged(s, "TurnFront")
rig = cp.lamp_rig(root, lamps)
hl.bm.free()
TAIL_OBJS = tc.build(TAILS, rig)        # the tail lamps and their LampRig shells (Brake, Reverse)

# the cabin's inside: the shell above the belt, turned round
it = Geo()
skin.bm.normal_update()
gi = skin.slots.index("Glass")
inner = []
for f in skin.bm.faces:
    if f.material_index == gi:
        continue
    c = f.calc_center_median()
    if Y_COWL - 0.2 < c.y < Y_FOOT + 0.45 and c.z > zg(c.y) + 0.004 and t_can(c.x, c.y) > t_low(c.x, c.y) + 0.004:
        inner.append(f)
sk.lining(skin, inner, it, 0.022)

objs = []
for name, sides_, out in (("glass_front", "LR", "body_glass_front"), ("glass_rear", "LR", "body_glass_rear"), ("glass_f", "L", "body_glass_L1"),
                          ("glass_r", "L", "body_glass_L2"), ("glass_f", "R", "body_glass_R1"), ("glass_r", "R", "body_glass_R2")):
    objs.append(sk.split_off(skin, [f for s in sides_ for f in tagged(s, name)], out, None))
bmesh.ops.delete(skin.bm, geom=[v for v in skin.bm.verts if not v.link_faces], context='VERTS')
body = skin.to_object("body", root)
objs = [o for o in objs if o]
for o in objs:
    o.parent = body
tc.attach(TAIL_OBJS, body)
print("SKIN tris", sum(len(p.vertices) - 2 for p in body.data.polygons), "panes", [o.name for o in objs])
SG = cp.Surf(body, *objs)

# ------------------------------------------------------------------ details
d = Geo()
# the grille's fine bars (the lamps' doors carry them too); no lettering or badges on the car
ZG0, ZG1, LG = 0.624, 0.780, -0.043
for sx in (1, -1):
    for z in np.linspace(ZG0 + 0.012, ZG1 - 0.012, 6):
        d.sweep([mx(side.P(u, z, LG), sx) for u in np.linspace(0.052, 0.850, 9)][::sx], [(-0.004, -0.0035), (0.004, -0.0035), (0.004, 0.0035), (-0.004, 0.0035)],
                "ChromeDark", up=(0, 0, 1))
    for u in np.linspace(0.10, 0.80, 15):
        d.bar(mx(side.P(u, ZG0, LG), sx), mx(side.P(u, ZG1, LG), sx), 0.004, 0.006, "ChromeDark", (0, -1, 0))
# door handles, racing mirrors (a bright bullet on an arm at the door's shoulder), tailpipes
Lg = Geo()
cp.door_handle(Lg, SG, 0.07, 0.905, 1, 0.15, "bar")
hc = Vector((X_MIRROR - 0.053, -0.700, 1.040))
foot = side.P(uy(-0.745), zrow(6, -0.745) + 0.006)
Lg.tube([foot - Vector((0.01, 0, 0.012)), foot + Vector((0.035, 0.0, 0.030)), hc + Vector((-0.020, -0.045, -0.030))], 0.011, "Chrome", 8)
Lg.lathe([(-0.125, 0.0), (-0.105, 0.026), (-0.060, 0.047), (0.0, 0.054), (0.006, 0.050), (0.004, 0.046)], "Chrome", hc, (0, 1, 0), 14)
Lg.disc(hc + Vector((0, 0.0045, 0)), (0, 1, 0), 0.046, "Mirror", 14)
d.both(Lg)
Lg.bm.free()
for sx in (1, -1):
    cp.exhaust_tip(d, (sx * 0.62, YR - 0.045, 0.385), r=0.036, length=0.22)
# the bright quick-fill cap on the left hip, wipers, the aerial on the right wing
gx, gy = 1.000, 1.45
gz = SG.z(gx, gy)
d.lathe([(-0.02, 0.052), (0.004, 0.052), (0.008, 0.045), (0.012, 0.043), (0.019, 0.030), (0.021, 0.0)],
        ["Trim", "Trim", "Chrome", "Chrome", "Chrome"], (gx, gy, gz), (0.15, 0, 1), 18)
cp.wiper(d, SG, (0.62, ycr_f(0.62) - 0.035), (0.27, ycr_f(0.27) + 0.085), blade=0.46)
cp.wiper(d, SG, (0.03, ycr_f(0.03) - 0.035), (-0.32, ycr_f(0.32) + 0.085), blade=0.46)
cp.antenna(d, (-0.93, -1.30, SG.z(-0.93, -1.30)), h=0.60)
d.to_object("body_details", body)

# ------------------------------------------------------------------ cabin: the tub's inside, dash, two buckets, a bench
ys = list(np.arange(-0.95, 1.06, 0.2)) + [1.06]
wall = [(side.P(uy(y), zg(y)).x - 0.035, y, zg(y) + 0.004) for y in ys]
ZFL = 0.36
for sx in (1, -1):
    it.grid([[(sx * w[0], w[1], ZFL) for w in wall], [(sx * w[0], w[1], w[2]) for w in wall]], "Interior", (-sx, 0, 0))
it.grid([[(-w[0], w[1], ZFL) for w in wall], [(w[0], w[1], ZFL) for w in wall]], "Interior", (0, 0, 1))
w0, w1 = wall[0], wall[-1]
it.poly([(-w0[0], w0[1], ZFL), (w0[0], w0[1], ZFL), (w0[0], w0[1], w0[2]), (-w0[0], w0[1], w0[2])], "Interior", (0, 1, 0))
it.poly([(-w1[0], w1[1], ZFL), (w1[0], w1[1], ZFL), (w1[0], w1[1], w1[2]), (-w1[0], w1[1], w1[2])], "Interior", (0, -1, 0))
it.poly([(-w1[0], w1[1], w1[2] - 0.03), (w1[0], w1[1], w1[2] - 0.03), (XW - WW - 0.03, Y_FOOT - 0.03, 0.985), (-XW + WW + 0.03, Y_FOOT - 0.03, 0.985)], "Interior", (0, 0, 1))
cp.dashboard(it, Y_COWL + 0.04, Y_COWL + 0.40, 0.955, 0.84, 0.58, cluster_x=0.42)
cp.steering_wheel(it, (0.42, Y_COWL + 0.62, 0.935), tilt=22.0, r=0.19, spokes=3, column=0.26)
for sx in (1, -1):
    cp.seat(it, sx * 0.42, Y_COWL + 0.80, 0.60, w=0.56, cushion=0.50, back_h=0.60, recline=18.0)
cp.seat(it, 0.0, Y_COWL + 1.56, 0.58, w=1.20, cushion=0.48, back_h=0.50, recline=22.0, headrest=False, bench=True)
it.rbox((-0.10, Y_COWL + 0.44, ZFL), (0.10, Y_COWL + 1.44, 0.56), "Dash", 0.03)
cp.gear_lever(it, 0.0, Y_COWL + 0.78, 0.56, h=0.16)
cp.rearview_mirror(it, (0.0, -0.455, 1.335))
it.to_object("body_interior", body)

# ------------------------------------------------------------------ underside: wheel wells, floor, twin exhausts, driveline
ul = Geo()
for uc, yc in ((uAF, AXF), (uAR, AXR)):
    rim, back = [], []
    for k in range(45):
        th = math.radians(lerp(-40.0, 220.0, k / 44))
        p = side.P(uc + RA * math.cos(th), WR + RA * math.sin(th), -0.030)
        rim.append(p)
        back.append((0.56, p.y, p.z))
    ul.grid([rim, back], "Underbody", lambda c, yc=yc: Vector((0.0, yc - c.y, WR - c.z)))
    ul.poly(back, "Underbody", (1, 0, 0), smooth=False)
for i in range(N_BOTTOM - 1):
    a, b = floor_pts[i], floor_pts[i + 1]
    ya, yb_ = G.at(us[i])[1], G.at(us[i + 1])[1]
    a = a if a is not None else Vector((0.56, ya, 0.27))
    b = b if b is not None else Vector((0.56, yb_, 0.27))
    if abs(b.y - a.y) < 1e-4:
        continue
    ul.poly([a, b, (0.0, b.y, b.z), (0.0, a.y, a.z)], "Underbody", (0, 0, -1))
u_ = Geo()
u_.both(ul)
ul.bm.free()


def Y(s):
    return -2.640 + s


for sx in (1, -1):
    u_.tube([(sx * 0.22, Y(1.15), 0.215), (sx * 0.28, Y(1.9), 0.205), (sx * 0.30, Y(3.0), 0.205)], 0.030, "Exhaust", 8)
    u_.rbox((sx * 0.20, Y(3.0), 0.150), (sx * 0.42, Y(3.62), 0.245), "Exhaust", 0.04)                 # silencer
    u_.tube([(sx * 0.32, Y(3.62), 0.20), (sx * 0.50, Y(4.25), 0.30), (sx * 0.62, Y(4.75), 0.385), (sx * 0.62, YR - 0.20, 0.385)], 0.028, "Exhaust", 8)
    u_.rbox((sx * 0.52, Y(3.35), 0.225), (sx * 0.58, Y(4.62), 0.255), "Chassis", 0.008)               # leaf spring
    u_.cyl((sx * 0.57, AXR, 0.30), (sx * 0.80, AXR, WR), 0.035, "Chassis", 8)                         # axle end in the well
    u_.cyl((sx * 0.57, AXF, 0.33), (sx * 0.78, AXF, WR), 0.022, "Chassis", 8)                         # steering arm
    u_.cyl((sx * 0.57, AXF + 0.10, 0.25), (sx * 0.76, AXF, WR - 0.09), 0.020, "Chassis", 8)           # lower arm
u_.cyl((0.0, Y(2.05), 0.215), (0.0, AXR - 0.10, 0.225), 0.034, "Chassis", 10)                         # prop shaft
u_.ball((0.0, AXR, 0.235), 0.115, "Chassis", 12, 6)                                                   # differential
u_.cyl((-0.57, AXR, 0.235), (0.57, AXR, 0.235), 0.045, "Chassis", 10)                                 # axle tube
u_.rbox((-0.62, Y(0.94), 0.185), (0.62, Y(1.06), 0.255), "Chassis", 0.02)                             # K-member
u_.rbox((-0.16, Y(1.08), 0.165), (0.16, Y(1.52), 0.255), "Chassis", 0.03)                             # sump
u_.rbox((-0.13, Y(1.52), 0.180), (0.13, Y(2.08), 0.255), "Chassis", 0.04)                             # gearbox
u_.rbox((-0.46, Y(4.32), 0.255), (0.46, Y(4.90), 0.345), "Chassis", 0.03)                             # tank
u_.to_object("body_under", body)

# ------------------------------------------------------------------ wheels: Magnum 500 (five bright spokes on a dark
# dish) in fat tyres with a red line
W = 0.26
RIM = 0.200
af = cw.flange_a(W)
wheel = dict(R=WR, W=W, rim_R=RIM, rim_mat="Chrome", N=40, tyre=dict(grooves=3, bulge=0.012),
             face=[dict(kind="disc", prof=[(af - 0.050, 0.0), (af - 0.050, 0.066), (af - 0.062, 0.096), (af - 0.050, RIM - 0.016)],
                        th=0.012, mat="RimDark", wall="RimDark", holes=dict(n=5, shape="round", r=0.140, d=0.032, phase=54.0)),
                   dict(kind="spokes", n=5, r0=0.042, r1=RIM - 0.008, a0=af - 0.020, a1=af - 0.030, w0=0.066, w1=0.052, th=0.034, mat="Chrome",
                        side_mat="ChromeDark", curve=1.6),
                   dict(kind="cap", r=0.042, a=af - 0.016, h=0.016, mat="Chrome", shape="flat", badge=("BadgeRed", 0.020)),
                   dict(kind="lugs", n=5, r=0.060, a=af - 0.022, mat="Chrome", phase=54.0),
                   dict(kind="ring", prof=[(W / 2 + 0.0125, 0.274), (W / 2 + 0.0125, 0.264)], mat="BadgeRed", N=40)])
cw.add_wheels(root, wheel, wheel, TRACK, TRACK, AXF, AXR)

# ------------------------------------------------------------------ z-fighting, checks, report, save
cp.finish(root, rig, NAME, OUT)
