"""
The sports saloon ("Spor Sedan"): a low three-box touring car of the early nineties - long bonnet over an inline
six, the cabin set back, a short high boot; box arches, bumpers and sills as one band round the car, a splitter and
a boot wing. Built for Unity (ARABA_MODELI_TEKNIK.md) from designed surfaces (carskin.py), with the details and
wheels of carparts.py / carwheels.py. Same size, wheelbase, track and bounding box as the model before it:

  blender -b --python gen_sedan_sports.py -- <out .blend>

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
from carparts import Geo, lerp, clamp, smooth01
from carskin import Pchip, Region, Line
from mathutils import Vector

NAME = "sedan-sports"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None
STAGE = int(os.environ.get("CAR_STAGE", "9"))

cp.reset()
cp.materials(CarPaint=((0.80, 0.80, 0.80), 0.60, 0.20),
             Seat=((0.055, 0.055, 0.060), 0.0, 0.70),
             TrimGrey=((0.045, 0.047, 0.050), 0.0, 0.65))

# ------------------------------------------------------------------ the measures the game takes (kept as they were)
AXF, AXR = -1.36, 1.34          # axles
TRACK = 0.76                    # half track
WR = 0.33                       # tyre radius
RA = 0.375                      # wheel opening radius
YF, YR, HW = -2.185, 2.200, 0.870       # bumper line at nose and tail, half width
KIT = 0.026                     # how far the arches, sills and bumpers stand out of the body
X_MIRROR, Y_SPLIT, Y_PIPE = 1.04, -2.245, 2.25      # the body's bounding box: mirror tips, splitter edge, tailpipes


# ------------------------------------------------------------------ top view: a rounded box, bowed ends, drawn-in corners
def outline(x, y):
    f = smooth01((-1.25 - y) / 0.85)
    r = smooth01((y - 1.30) / 0.85)
    k = x / HW
    y2 = y + 0.050 * k * k * smooth01((-1.90 - y) / 0.25) - 0.035 * k * k * smooth01((y - 1.96) / 0.22)
    return x * (1 - 0.030 * f * f - 0.024 * r * r), y2


G = sk.Guide([outline(p.x, p.y) for p in sk.arc_path([(0, YF), (HW, YF), (HW, YR), (0, YR)], [0.26, 0.20], 0.004)])
G.T[0], G.T[-1] = (1.0, 0.0), (-1.0, 0.0)
assert np.all(np.diff(G.P[:, 1]) > -1e-9), "outline folds back"
U = G.U
uy = G.u_of_y

# ------------------------------------------------------------------ sections: (z, inward offset), bottom to top.
# rows: 0 lower edge, 3 the widest line (bumper line), 5 the shoulder crease, 6 the belt (foot of the glass), 7-9 the
# glass leaning in (beyond the roof, so the roof can cut it)
NOSE = [(0.155, 0.052), (0.21, 0.040), (0.33, 0.014), (0.46, 0.000), (0.57, 0.007), (0.655, 0.030), (0.74, 0.072), (0.90, 0.19), (1.10, 0.36), (1.50, 0.70)]
WING_F = [(0.165, 0.062), (0.215, 0.032), (0.33, 0.009), (0.50, 0.000), (0.68, 0.004), (0.785, 0.011), (0.895, 0.045), (1.10, 0.135), (1.30, 0.230), (1.50, 0.335)]
COWL = [(0.165, 0.062), (0.215, 0.032), (0.33, 0.009), (0.52, 0.000), (0.70, 0.004), (0.795, 0.011), (0.905, 0.046), (1.10, 0.130), (1.30, 0.225), (1.50, 0.330)]
DOOR = [(0.165, 0.062), (0.215, 0.032), (0.33, 0.009), (0.52, 0.000), (0.70, 0.004), (0.800, 0.011), (0.915, 0.047), (1.10, 0.127), (1.30, 0.222), (1.50, 0.327)]
DOOR_R = [(0.165, 0.062), (0.215, 0.032), (0.33, 0.009), (0.52, 0.000), (0.70, 0.004), (0.810, 0.012), (0.925, 0.060), (1.10, 0.138), (1.30, 0.232), (1.50, 0.335)]
PILLAR = [(0.165, 0.062), (0.215, 0.032), (0.33, 0.009), (0.52, 0.000), (0.70, 0.004), (0.815, 0.012), (0.935, 0.082), (1.10, 0.150), (1.30, 0.240), (1.50, 0.340)]
QUARTER = [(0.175, 0.062), (0.225, 0.034), (0.34, 0.010), (0.52, 0.000), (0.70, 0.004), (0.815, 0.011), (0.945, 0.040), (1.10, 0.130), (1.30, 0.240), (1.50, 0.350)]
TAIL = [(0.185, 0.060), (0.245, 0.040), (0.36, 0.016), (0.47, 0.000), (0.62, 0.005), (0.815, 0.012), (0.955, 0.034), (1.10, 0.130), (1.30, 0.260), (1.50, 0.390)]
side = sk.Side(G, [(0.0, NOSE), (0.45, NOSE), (uy(-1.78), WING_F), (uy(AXF), WING_F), (uy(-0.74), COWL), (uy(0.25), DOOR),
                   (uy(1.05), DOOR_R), (uy(1.42), PILLAR), (uy(1.80), QUARTER), (U - 0.42, TAIL), (U, TAIL)],
               kinks={5: [(0.0, 0.0), (0.45, 0.0), (uy(-1.78), 0.7), (uy(AXF), 1.0), (uy(1.80), 1.0), (U - 0.42, 0.0), (U, 0.0)],
                      6: [(0.0, 0.0), (uy(AXF), 0.0), (uy(-0.74), 1.0), (uy(1.05), 1.0), (uy(1.42), 0.35), (uy(1.80), 0.0), (U, 0.0)]})
z_belt = side.zf[6]
z_crease = side.zf[5]

# ------------------------------------------------------------------ the lower deck: bonnet, scuttle, boot lid
ZE = Pchip([-2.25, -2.15, -1.95, -1.36, -0.90, -0.60, 0.40, 1.20, 1.60, 2.00, 2.25],
           [0.684, 0.708, 0.765, 0.848, 0.892, 0.900, 0.912, 0.936, 0.953, 0.968, 0.972])       # at the edges
ZC = Pchip([-2.25, -2.15, -1.95, -1.36, -0.90, -0.60, 0.40, 1.20, 1.60, 2.00, 2.17, 2.25],
           [0.696, 0.728, 0.790, 0.878, 0.927, 0.936, 0.946, 0.966, 0.984, 0.996, 1.004, 1.000])  # on the centre line
DOME = Pchip([-2.25, -2.10, -1.80, -1.00, -0.80, -0.60], [0.0, 0.003, 0.011, 0.012, 0.008, 0.0])   # the bonnet's raised middle
WE = 0.84


def t_low(x, y):
    ax = abs(x)
    z = ZE(y) + (ZC(y) - ZE(y)) * (1.0 - (ax / WE) ** 2.3)
    if y < -0.6:
        hw = lerp(0.19, 0.30, smooth01((y + 2.1) / 1.2))
        z += max(0.0, DOME(y)) * (1.0 - smooth01((ax - hw) / 0.085))
    return z


# ------------------------------------------------------------------ the canopy: windscreen, roof, rear window
ZP = sk.profile([(-1.40, 0.632), (-0.20, 1.335), (0.32, 1.364), (0.98, 1.338), (1.90, 0.818)], [0.55, 2.5, 0.50])


def t_can(x, y):
    k = (x / 0.80) ** 2
    wf = 1.0 - smooth01((y + 0.05) / 0.60)
    wr = smooth01((y - 0.55) / 0.55)
    return ZP(y - 0.105 * k * wf + 0.075 * k * wr) - 0.072 * x * x


top = sk.Top(t_low, t_can)

# ------------------------------------------------------------------ stations along the car, the rounded edge
us, u = [], 0.0
while u < U - 0.03:
    us.append(u)
    e = 0.01
    t0, t1 = G.at(max(0.0, u - e)), G.at(min(U, u + e))
    kap = math.hypot(t1[2] - t0[2], t1[3] - t0[3]) / (2 * e)
    u += 0.036 if kap > 0.8 else 0.072
us.append(U)
SETBACK = Pchip([0.0, 0.55, uy(-1.80), uy(-1.00), uy(-0.80), uy(-0.55), uy(-0.15), uy(0.30), uy(1.00), uy(1.35), uy(1.55), uy(1.90), U - 0.45, U],
                [0.028, 0.030, 0.045, 0.050, 0.040, 0.026, 0.030, 0.036, 0.036, 0.038, 0.045, 0.050, 0.032, 0.030])
UR_LID = 0.70                   # where the boot lid's shut line comes over the tail's edge (from the centre line)
seam = sk.Seam(side, top, us, SETBACK, k=4, cuts=[(U - UR_LID, 0.008)])
us = seam.us
ZA = seam.zA
LID0, LID1 = seam.cut_pairs[0]
print("STATIONS", len(us), "kinks at y", [round(G.at(k)[1], 3) for k in seam.kinks])


def z_top(u):
    return float(np.interp(u, us, ZA))


# ------------------------------------------------------------------ the side patch: border, grid
ZROWS = [0.19, 0.225, 0.265, 0.31, 0.36, 0.42, 0.48, 0.54, 0.60, 0.66, 0.715, 0.76, 0.845, 0.885, 0.96, 1.01, 1.07, 1.13, 1.19, 1.25]


def edge_rows(u, zb, zt):
    return [z for z in ZROWS if zb + 0.02 < z < zt - 0.02]


bnd_side = [(u, side.zbot(u)) for u in us]
bnd_side += [(U, z) for z in edge_rows(U, side.zbot(U), ZA[-1])]
bnd_side += [(u, z) for u, z in zip(reversed(us), reversed(ZA))]
bnd_side += [(0.0, z) for z in reversed(edge_rows(0.0, side.zbot(0.0), ZA[0]))]
N_BOTTOM = len(us)
grid_side = [(u, z) for i, u in enumerate(us) if 0 < i < len(us) - 1 and i not in (LID0, LID1) for z in ZROWS]

uAF, uAR = uy(AXF), uy(AXR)
FL = RA + 0.095                 # the flares reach this far fore and aft of the axle
uf1, uf2, ur1, ur2 = uy(AXF - FL), uy(AXF + FL), uy(AXR - FL), uy(AXR + FL)
ZF_TOP, ZR_TOP, Z_SILL, ZB0, ZB1 = 0.745, 0.775, 0.285, 0.385, 0.530
YB = 0.27                       # the centre pillar
DOOR_Z0 = 0.31
TAN = math.tan(math.radians(56.0))


def zt(y):
    return z_top(uy(y))


def zb(y):
    return z_belt(uy(y))


def SV(pts):
    """Side view (y, z) -> the side patch's (u, z)."""
    return [(uy(p[0]), p[1]) for p in pts]


def dtop(y, m, off):
    """Upper edge of the side windows: under the roof rail / screen pillar, and under the rear pillar's raked edge."""
    return min(zt(y) - m, zb(y) + (1.10 + off - y) * TAN)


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


def belt_run(y1, y0):
    return [(y, zb(y) - 0.012) for y in np.linspace(y1, y0, max(2, int((y1 - y0) / 0.08) + 1))]


# ------------------------------------------------------------------ head lamps (carheadlamps.py): big smoked units from
# beside the grille round the corners - the upper edge under the bonnet's, the lower one on the bumper and then swept
# up along the arch flare to a point in the wing; the inner edge leans with the grille's side. In each, in a dark
# housing: two projectors in bright rings, a round reflector on the corner, a light strip along the foot, and the
# turn lamp as an amber wedge filling the tail.
HL_U0, HL_U1, HL_LEAN, HL_Z0 = 0.285, 1.140, 0.40, 0.548


def hl_top(u):
    return z_top(u) - 0.024


def hl_bot(u):
    return HL_Z0 + 0.170 * clamp((u - 0.78) / 0.36, 0.0, 1.0) ** 1.4


def hl_edge(z):
    """u of the units' leaning inner edge at height z."""
    return HL_U0 + HL_LEAN * (hl_top(HL_U0) - z)


def hl_outline(n=28):
    pts = [(u + HL_LEAN * (hl_top(HL_U0) - z) * (1.0 - smooth01((u - HL_U0) / 0.16)), z) for u, z in hl.band(HL_U0, HL_U1, hl_bot, hl_top, n)]
    rr = [0.0] * (2 * n)
    rr[0], rr[n - 1], rr[n], rr[2 * n - 1] = 0.008, 0.005, 0.005, 0.005
    return sk.round_poly(pts, rr, 3)


HL = hl.Unit(side, hl_outline(), depth=lambda u, z: lerp(0.078, 0.022, smooth01((u - 0.80) / 0.32)), name=NAME)
for uc, r in ((0.440, 0.030), (0.566, 0.033)):                                          # the rings light up with the lenses
    fs = HL.projector(uc, 0.627, r=r, ring=0.011, ring_mat="LampGuide")
    HL.tags["Headlight"] += [f for f in fs if f.is_valid and f.material_index == HL.g.mi("LampGuide")]
HL.reflector(0.706, 0.619, w=0.064, flange=0.005, depth=0.034)
HL.guide([(u, hl_bot(u) + 0.016) for u in np.linspace(0.378, 0.775, 9)], width=0.014)
HL.pad(sk.round_poly(hl.band(0.805, 1.065, lambda u: hl_bot(u) + 0.018, lambda u: hl_top(u) - 0.018, 10), [0.012] + [0.0] * 18 + [0.012], 3),
       depth=0.018, crown=0.003)

# ------------------------------------------------------------------ tail lamps (cartaillamps.py): one unit a side in the
# dark band across the tail, on the wing beside the boot lid's shut line (which comes down between the lamp and the
# reflector panel), round the corner into the flank. Along its foot the brake: a red light guide with a ribbed red
# field over it; above, the white reverse lamp inside and the amber turn lamp out to the corner.
def tp(pts):
    """Points given on the tail (distance from its centre line, z) -> the side patch's (u, z)."""
    return [(U - a, z) for a, z in pts]


def tl_box(a0, z0, a1, z1, r):
    """A rounded rectangle on the tail by distance from the centre line, r: (inner foot, outer foot, outer top, inner top)."""
    pts = tp([(a0, z0), (a1, z0), (a1, z1), (a0, z1)])
    return [(p.x, p.y) for p in sk.round_poly(pts, list(r), 3)]


TL_A0, TL_A1, TL_Z0, TL_Z1 = 0.343, 0.865, 0.679, 0.795        # >= 12 mm (+ the gap) clear of the shut line at a 0.325
TLU = tl.Unit(side, tl_box(TL_A0, TL_Z0, TL_A1, TL_Z1, (0.006, 0.010, 0.010, 0.006)),
              depth=lambda u, z: lerp(0.048, 0.028, smooth01((U - u - 0.66) / 0.20)), name=NAME)
TLU.bar(tp([(a, 0.698) for a in np.linspace(TL_A0 + 0.016, TL_A1 - 0.018, 14)]), width=0.012)
TLU.louvres(tl_box(TL_A0 + 0.014, 0.710, TL_A1 - 0.014, 0.737, (0.003,) * 4), pitch=0.009)
TLU.block(tl_box(TL_A0 + 0.014, 0.747, 0.553, 0.783, (0.004,) * 4), mat="LensWhite", tag="Reverse")
TLU.block(tl_box(0.567, 0.747, TL_A1 - 0.014, 0.783, (0.004, 0.006, 0.006, 0.004)), mat="LensAmber", tag="TurnRear")
TAIL_UNITS = [TLU]


def side_regions(left):
    """Everything drawn on the car's flank, nose and tail (left: the car's left side - a few parts are on one side)."""
    R, L = [], []
    L.append(Line([(u, z_crease(u)) for u in us if uy(-1.05) <= u <= uy(1.95)], sharp=True, step=0.3))
    # ---- the band round the car: bumper, arch flare, sill, arch flare, bumper
    kit = sk.round_poly([(-0.2, ZB0), (uf1, ZB0), (uf1, 0.04), (ur2, 0.04), (ur2, ZB0 + 0.005), (U + 0.2, ZB0 + 0.005),
                         (U + 0.2, ZB1 + 0.005), (ur2, ZB1 + 0.005), (ur2, ZR_TOP), (ur1, ZR_TOP), (ur1, Z_SILL), (uf2, Z_SILL),
                         (uf2, ZF_TOP), (uy(AXF - 0.25), ZF_TOP), (uf1, 0.625), (uf1, ZB1), (-0.2, ZB1)],
                        [0, 0.02, 0, 0, 0.02, 0, 0, 0.03, 0.055, 0.055, 0.05, 0.05, 0.055, 0.10, 0.05, 0.03, 0], 4)
    R.append(Region(kit, level=KIT, ramp=0.026, name="kit"))
    for uc in (uAF, uAR):
        R.append(Region(sk.ring((uc, WR), RA + 0.007, 44, -40, 220), inner=sk.ring((uc, WR), RA, 44, -40, 220), level=KIT - 0.032,
                        hole=True, step=0.2, name="arch"))
    R.append(Region(sk.rrect(-0.2, 0.446, uf1 - 0.04, 0.478, 0.008), level=KIT + 0.004, ramp=0.004, mat="Trim"))
    R.append(Region(sk.rrect(ur2 + 0.04, 0.450, U + 0.2, 0.482, 0.008), level=KIT + 0.004, ramp=0.004, mat="Trim"))
    # ---- nose: a dark band between the head lamps (their openings: carheadlamps) holding the grille, whose sides
    # lean with the lamps' inner edges; the air dam's mouths
    R.append(Region([(-0.20, 0.556), (hl_edge(0.556) - 0.004, 0.556), (hl_edge(0.683) - 0.004, 0.683), (-0.20, 0.683)], level=-0.004, ramp=0.004,
                    mat="Trim", ramp_mat="Trim", name="band"))
    R += HL.regions()
    R.append(Region(sk.round_poly([(-0.30, 0.570), (hl_edge(0.570) - 0.050, 0.570), (hl_edge(0.670) - 0.050, 0.670), (-0.30, 0.670)],
                                  [0.0, 0.012, 0.012, 0.0], 3), level=-0.028, ramp=0.010, mat="GrilleDark", ramp_mat="Trim", name="grille"))
    R.append(Region(sk.rrect(-0.42, 0.205, 0.42, 0.335, 0.03), level=-0.040, ramp=0.020, mat="GrilleDark"))
    R.append(Region(sk.rrect(0.52, 0.215, 0.82, 0.332, 0.03), level=-0.035, ramp=0.016, mat="GrilleDark"))
    R.append(Region(sk.ring((0.60, 0.273), 0.043, 16), level=-0.024, ramp=0.007, mat="LensWhite", ramp_mat="Chrome", step=0.2))
    # ---- tail: the lamp band with a reflector panel between the lamps, the dark valance
    R.append(Region(tr(-0.2, 0.664, 0.895, 0.810, 0.020), level=-0.004, ramp=0.004, mat="Trim"))
    R.append(Region(tr(-0.2, 0.679, 0.311, 0.795), level=-0.002, ramp=0.002, mat="LensRedDeep"))
    for un in TAIL_UNITS:                   # the lamps' openings (cartaillamps)
        R += un.regions()
    R.append(Region(tr(-0.2, 0.04, 0.62, 0.325, 0.03), level=-0.004, ramp=0.004, mat="TrimGrey"))
    if left:        # the tailpipes' cut-out
        R.append(Region(tr(0.29, 0.04, 0.57, 0.300, 0.03), level=-0.020, ramp=0.006, hole=True, ramp_mat="TrimGrey"))
    # ---- the windows: one dark frame along the flank, a pane in each door
    yA = scan(lambda y: dtop(y, 0.022, 0.03) - zb(y) > 0.010, -0.80, 0.0)
    yE = 1.13 - 0.010 / TAN
    R.append(Region(SV(band(yA, yE, 0.0, 0.022, 0.03)), level=-0.003, ramp=0.003, mat="Trim", name="dlo"))
    yg0 = scan(lambda y: dtop(y, 0.048, 0.0) - zb(y) - 0.022 > 0.085, -0.80, 0.0)
    yg1 = 1.10 - 0.107 / TAN
    R.append(Region(SV(band(yg0, YB - 0.035, 0.022, 0.048, 0.0, r=0.03)), level=-0.006, ramp=0.003, mat="Glass", ramp_mat="Rubber", name="glass_f"))
    R.append(Region(SV(band(YB + 0.035, yg1, 0.022, 0.048, 0.0, r=0.03)), level=-0.006, ramp=0.003, mat="Glass", ramp_mat="Rubber", name="glass_r"))
    # ---- the doors' shut lines: the rear door's hind edge follows the wheel arch, across the flare
    GR, GL = [], []
    RD = RA + 0.040
    arc = [(AXR + RD * math.cos(math.radians(a)), WR + RD * math.sin(math.radians(a))) for a in np.arange(177.0, 134.0, -3.0)]
    zc = arc[-1][1] + (1.10 - arc[-1][0])            # the arc leaves at 45 degrees and meets the upright at y 1.10
    br = belt_run(1.10, -0.66)
    C = sk.round_poly([(-0.66, DOOR_Z0), (AXR - RD, DOOR_Z0)] + arc + [(1.10, zc)] + br,
                      [0.03, 0.03] + [0] * len(arc) + [0.09, 0.03] + [0] * (len(br) - 2) + [0.03], 3)
    for path, closed in ((SV(C), True), (SV([(YB, DOOR_Z0), (YB, zb(YB) - 0.012)]), False)):
        rg, ln = sk.groove(path, closed=closed)
        GR += rg
        GL += ln
    # ---- the boot lid's shut line: over the tail's edge, in above the lamps, down between them to the sill
    a0, a1 = (us[LID0], ZA[LID0]), (us[LID1], ZA[LID1])
    um = 0.5 * (a0[0] + a1[0])
    path = sk.round_poly([(um, 0.5 * (a0[1] + a1[1])), (um, 0.828), (U - 0.325, 0.828), (U - 0.325, 0.575), (U + 0.2, 0.575)],
                         [0, 0.03, 0.03, 0.03, 0], 3, closed=False)
    rg, ln = sk.groove(path, start=(a0, a1))
    GR += rg
    GL += ln
    for y0, y1 in ((0.085, 0.215), (0.665, 0.795)):       # flush handles: a dark recess, a flap in the body's colour
        R.append(Region(SV(sk.rrect(y0, 0.838, y1, 0.874, 0.008)), level=-0.014, ramp=0.006, mat="Trim", ramp_mat="Trim"))
        R.append(Region(SV(sk.rrect(y0 + 0.012, 0.850, y1 - 0.012, 0.869, 0.004)), level=-0.004, ramp=0.006, mat="CarPaint", ramp_mat="Trim"))
    R.append(Region(SV(sk.rrect(-0.855, 0.615, -0.785, 0.640, 0.008)), level=0.002, ramp=0.003, mat="LensAmber", ramp_mat="Trim"))
    if not left:    # the filler flap
        flap = sk.rrect(1.60, 0.830, 1.74, 0.892, 0.018)
        rg, ln = sk.gap(SV(flap), [SV(flap)], width=0.006, depth=0.004)
        R += rg
        L += ln
    R_check = list(R)
    R += GR                 # the gaps last: they lie over whatever they cross
    L += GL
    for r in R_check:     # nothing may reach the rounded edge above (its vertices are shared with the blend strip)
        for p in r.out:
            if 0.0 < p[0] < U and p[1] > z_top(p[0]) - 0.004:
                print("WARN region %s touches the upper border at u %.3f z %.3f" % (r.name, p[0], p[1]))
                break
    return R, L


# ------------------------------------------------------------------ the top patch: border, creases, grid
B = seam.B
creases = []
for uk in sorted(seam.kinks):
    i = us.index(uk)
    bx, by = B[i]
    pts = [(bx, by)]
    n = max(3, int(bx / 0.09))
    for j in range(1, n + 1):
        x = bx * (1 - j / n)
        lo, hi = by - 0.6, by + 0.6
        s0 = t_can(x, lo) - t_low(x, lo)
        for _ in range(50):
            mid = 0.5 * (lo + hi)
            if (t_can(x, mid) - t_low(x, mid)) * s0 > 0:
                lo = mid
            else:
                hi = mid
        pts.append((x, 0.5 * (lo + hi)))
    creases.append(pts)
iA, iC = [us.index(k) for k in sorted(seam.kinks)]
Y_COWL, Y_BACK = creases[0][-1][1], creases[1][-1][1]       # where the screens stand on the centre line
print("SCREEN FEET y", round(Y_COWL, 3), round(Y_BACK, 3))
cl = [y for y in np.arange(B[0][1] + 0.07, B[-1][1] - 0.05, 0.075) if abs(y - Y_COWL) > 0.03 and abs(y - Y_BACK) > 0.03]
cl = sorted(cl + [Y_COWL, Y_BACK])
bnd_top = list(B) + [(0.0, y) for y in reversed(cl)]
grid_top = [(x, y) for x in np.arange(0.075, 0.9, 0.075) for y in np.arange(YF, YR, 0.075)]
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


def screen(e1, e2, m, r=0.05):
    """A screen's outline between two edges y = e(x) and the pillars (m inside the border)."""
    x1 = x2 = 0.6
    for _ in range(10):
        x1 = xB(e1(x1)) - m
        x2 = xB(e2(x2)) - m
    pts = [(x, e1(x)) for x in np.linspace(0.0, x1, 7)]
    pts += [(xB(y) - m, y) for y in np.linspace(e1(x1), e2(x2), 7)[1:-1]]
    pts += [(x, e2(x)) for x in np.linspace(x2, 0.0, 6)]
    rr = [0.0] * len(pts)
    rr[6] = rr[12] = r
    return sym([(p.x, p.y) for p in sk.round_poly(pts, rr, 4, closed=False)])


def top_regions():
    R, L = [], []
    for c in creases:
        L.append(Line(c, sharp=True, step=0.2))
    # ---- bonnet: its shut line, the dark scuttle panel before the screen
    hood = [tuple(p) for p in sk.offset_line(B[:iA + 1], -0.035) if p[1] < ycr_f(p[0]) - 0.13]
    k = len(hood)
    hood += [(x, ycr_f(x) - 0.100) for x in np.linspace(hood[-1][0], 0.0, 8)]
    hood = sym([(p.x, p.y) for p in sk.round_poly(hood, [0.0] * k + [0.05] + [0.0] * 7, 4, closed=False)])
    rg, ln = sk.gap(hood, [hood])
    R += rg
    L += ln
    xc = B[iA][0] - 0.06
    R.append(Region(sym([(x, ycr_f(x) - 0.085) for x in np.linspace(0, xc, 8)] + [(x, ycr_f(x) - 0.008) for x in np.linspace(xc, 0, 8)]),
                    level=-0.003, ramp=0.003, mat="Trim"))
    # ---- screens: a rubber surround, the pane
    for name, e1, e2, m in (("glass_front", lambda x: ycr_f(x) + 0.030, lambda x: -0.235 + 0.105 * (x / 0.8) ** 2, 0.045),
                            ("glass_rear", lambda x: ycr_r(x) - 0.030, lambda x: 1.045 - 0.075 * (x / 0.8) ** 2, 0.050)):
        g = screen(e1, e2, m)
        R.append(Region(sk.offset_poly(g, 0.012), mat="Rubber"))
        R.append(Region(g, level=-0.004, ramp=0.003, mat="Glass", ramp_mat="Rubber", name=name))
    # ---- roof: the drip mouldings, the sunroof
    R.append(Region(sk.strip([(xB(y) - 0.05, y) for y in np.linspace(-0.10, 0.90, 12)], 0.014), level=-0.002, ramp=0.002, mat="Trim"))
    sun = sk.rrect(-0.37, -0.02, 0.37, 0.50, 0.07, 4)
    rg, ln = sk.gap(sun, [sun], width=0.007, depth=0.005)
    R += rg
    L += ln
    # ---- boot lid: its shut line runs behind the rear window and back along the wings to the deck's edge
    b0, b1 = B[LID0], B[LID1]
    xf = 0.6
    for _ in range(8):
        xf = xB(ycr_r(xf) + 0.075) - 0.045
    front = [(x, ycr_r(x) + 0.075) for x in np.linspace(xf, 0.0, 8)]
    path = sk.round_poly([(0.5 * (b0[0] + b1[0]), 0.5 * (b0[1] + b1[1]))] + front + [(-front[-2][0], front[-2][1])],     # mirrored: square across the centre line
                         [0, 0.06] + [0] * len(front), 4, closed=False)
    rg, ln = sk.groove(path, start=(b0, b1))
    R += rg
    L += ln
    return R, L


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


rig = cp.lamp_rig(root, {})
HL.build(rig)                           # the head lamp units and their LampRig shells (Headlight, TurnFront)
TL_OBJS = tl.build(TAIL_UNITS, rig)     # ... the tail lamps' (Brake, TurnRear, Reverse)

# the cabin's inside: the shell above the belt, turned round
it = Geo()
skin.bm.normal_update()
gi = skin.slots.index("Glass")
inner = []
for f in skin.bm.faces:
    if f.material_index == gi:
        continue
    c = f.calc_center_median()
    if Y_COWL - 0.15 < c.y < Y_BACK + 0.1 and c.z > zb(c.y) + 0.004 and t_can(c.x, c.y) > t_low(c.x, c.y) + 0.004:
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
HL.attach(body)
tl.attach(TL_OBJS, body)
print("SKIN tris", sum(len(p.vertices) - 2 for p in body.data.polygons), "panes", [o.name for o in objs])
SG = cp.Surf(body, *objs)


def nose(u, z, lift=0.0):
    return side.P(u, z, lift)


# ------------------------------------------------------------------ details
d = Geo()
# grille slats, slats in the air dam's mouth
for z, u1, lift, m, w in ((0.595, 0.236, -0.014, "ChromeDark", 0.007), (0.620, 0.236, -0.014, "ChromeDark", 0.007), (0.645, 0.236, -0.014, "ChromeDark", 0.007),
                          (0.248, 0.40, -0.024, "TrimGrey", 0.010), (0.292, 0.40, -0.024, "TrimGrey", 0.010)):
    half = [nose(u, z, lift) for u in np.linspace(0.0, u1, 7)]
    path = [Vector((-p.x, p.y, p.z)) for p in reversed(half[1:])] + half
    d.sweep(path, [(-0.006, -w / 2), (0.006, -w / 2), (0.006, w / 2), (-0.006, w / 2)], m, up=(0, 0, 1))
# the splitter: a blade under the air dam, round the corners to the arches
half = []
for u in np.linspace(0.0, uf1 - 0.03, 26):
    x, y, tx, ty = G.at(u)
    half.append(Vector((x, y, 0.150)))
path = [Vector((-p.x, p.y, p.z)) for p in reversed(half[1:])] + half
fs = d.sweep(path, [(-0.050, -0.007), (0.060, -0.004), (0.060, 0.003), (-0.050, 0.006)], "Trim", up=(0, 0, 1))
d.shade(40, fs)
# boot wing: a profiled blade on two posts, end plates
prof = [(0.0, 0.0), (0.02, 0.015), (0.08, 0.025), (0.16, 0.023), (0.25, 0.008), (0.25, 0.001), (0.16, -0.007), (0.06, -0.011), (0.015, -0.008)]
ca, sa = math.cos(math.radians(-8.0)), math.sin(math.radians(-8.0))
ZW = 1.135
wing = [(2.170 + (c - 0.25) * ca - h * sa, ZW + (c - 0.25) * sa + h * ca) for c, h in prof]
d.prism(wing, "CarPaint", (-0.69, 0.0, 0.0), (0, 1, 0), (0, 0, 1), 1.38, angle=50.0)
plate = [(p.x, p.y) for p in sk.round_poly([(1.895, ZW - 0.070), (2.195, ZW - 0.050), (2.195, ZW + 0.050), (1.915, ZW + 0.012)], [0.02, 0.03, 0.03, 0.015], 3)]
for m in (False, True):
    d.prism(plate, "Trim", (0.690, 0.0, 0.0), (0, 1, 0), (0, 0, 1), 0.014, bevel=0.003, mirror=m)
    d.prism([(1.995, 0.955), (2.135, 0.965), (2.120, ZW - 0.012), (2.020, ZW - 0.030)], "Trim", (0.372, 0.0, 0.0), (0, 1, 0), (0, 0, 1), 0.018, bevel=0.004, mirror=m)
# tailpipes (the car's left)
for a in (0.37, 0.49):
    cp.exhaust_tip(d, (G.at(U - a)[0], Y_PIPE, 0.252), r=0.037, length=0.22)
# door mirrors: a rounded shell, drawn in toward its front, on a short foot at the screen pillar
Lg = Geo()
mg = Geo()
x0, x1, y0, y1, z0, z1 = X_MIRROR - 0.185, X_MIRROR, -0.665, -0.550, 0.930, 1.045
mg.rbox((x0, y0, z0), (x1, y1, z1), "CarPaint", 0.040, 3)
cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
for v in mg.bm.verts:
    t = clamp((v.co.y - y0) / (y1 - y0), 0.0, 1.0)
    sc = lerp(0.66, 1.0, t ** 0.5)
    v.co.x = cx + (v.co.x - cx) * sc
    v.co.z = cz + (v.co.z - cz) * sc - (1 - sc) * 0.012
dx = X_MIRROR - max(v.co.x for v in mg.bm.verts)
for v in mg.bm.verts:
    v.co.x += dx
mg.shade(50)
Lg.stamp(mg)
mg.bm.free()
gx0, gx1 = x0 + dx + 0.026, x1 - 0.022
Lg.poly([(p.x, y1 + 0.0012, p.y) for p in sk.round_poly([(gx0, z0 + 0.022), (gx1, z0 + 0.022), (gx1, z1 - 0.022), (gx0, z1 - 0.022)], 0.02, 3)],
        "Mirror", (0, 1, 0))
sail = side.P(uy(-0.600), zb(-0.600) + 0.030)
Lg.bar(sail + Vector((-0.015, 0, 0)), Vector((x0 + dx + 0.05, -0.605, z0 + 0.035)), 0.075, 0.045, "Trim", (0, 0, 1), 0.014)
d.both(Lg)
Lg.bm.free()
# wipers, parked on the scuttle
cp.wiper(d, SG, (0.50, Y_COWL + 0.10), (0.16, Y_COWL + 0.085), blade=0.50)
cp.wiper(d, SG, (-0.08, Y_COWL + 0.03), (-0.42, Y_COWL + 0.075), blade=0.46)
d.to_object("body_details", body)

# ------------------------------------------------------------------ cabin: the tub's inside, two buckets, a bench
ys = list(np.arange(-0.82, 1.33, 0.2)) + [1.33]
wall = [(side.P(uy(y), zb(y)).x - 0.05, y, zb(y) + 0.004) for y in ys]
ZFL = 0.22
for sx in (1, -1):
    it.grid([[(sx * w[0], w[1], ZFL) for w in wall], [(sx * w[0], w[1], w[2]) for w in wall]], "Interior", (-sx, 0, 0))
it.grid([[(-w[0], w[1], ZFL) for w in wall], [(w[0], w[1], ZFL) for w in wall]], "Interior", (0, 0, 1))
w0, w1 = wall[0], wall[-1]
it.poly([(-w0[0], w0[1], ZFL), (w0[0], w0[1], ZFL), (w0[0], w0[1], w0[2]), (-w0[0], w0[1], w0[2])], "Interior", (0, 1, 0))
it.poly([(-w1[0], w1[1], ZFL), (w1[0], w1[1], ZFL), (w1[0], w1[1], w1[2]), (-w1[0], w1[1], w1[2])], "Interior", (0, -1, 0))
it.poly([(-w1[0], w1[1], w1[2]), (w1[0], w1[1], w1[2]), (w1[0] - 0.03, Y_BACK + 0.06, w1[2] + 0.02), (-w1[0] + 0.03, Y_BACK + 0.06, w1[2] + 0.02)], "Interior", (0, 0, 1))
cp.dashboard(it, -0.88, -0.52, 0.875, 0.72, 0.50, cluster_x=0.36)
cp.steering_wheel(it, (0.36, -0.33, 0.855), tilt=20.0, r=0.175, spokes=3, column=0.22)
for sx in (1, -1):
    cp.seat(it, sx * 0.36, -0.14, 0.45, w=0.48, cushion=0.46, back_h=0.60, recline=15.0, bolster=0.05)
cp.seat(it, 0.0, 0.70, 0.47, w=1.18, cushion=0.42, back_h=0.50, recline=20.0, bench=True)
it.rbox((-0.08, -0.56, ZFL), (0.08, 0.40, 0.43), "Dash", 0.03)
cp.gear_lever(it, 0.0, -0.22, 0.43, h=0.13)
cp.rearview_mirror(it, (0.0, -0.33, 1.262))
it.to_object("body_interior", body)

# ------------------------------------------------------------------ underside: wheel wells, floor, the running gear
ul = Geo()
for uc, yc in ((uAF, AXF), (uAR, AXR)):
    rim, back = [], []
    for k in range(45):
        th = math.radians(lerp(-40.0, 220.0, k / 44))
        p = side.P(uc + RA * math.cos(th), WR + RA * math.sin(th), KIT - 0.032)
        rim.append(p)
        back.append((0.40, p.y, p.z))
    ul.grid([rim, back], "Underbody", lambda c, yc=yc: Vector((0.0, yc - c.y, WR - c.z)))
    ul.poly(back, "Underbody", (1, 0, 0), smooth=False)
for i in range(N_BOTTOM - 1):
    a, b = floor_pts[i], floor_pts[i + 1]
    ya, yb_ = G.at(us[i])[1], G.at(us[i + 1])[1]
    a = a if a is not None else Vector((0.40, ya, 0.20))
    b = b if b is not None else Vector((0.40, yb_, 0.20))
    if abs(b.y - a.y) < 1e-4:
        continue
    ul.poly([a, b, (0.0, b.y, b.z), (0.0, a.y, a.z)], "Underbody", (0, 0, -1))
u_ = Geo()
u_.both(ul)
ul.bm.free()
u_.rbox((-0.16, -1.30, 0.10), (0.16, -0.90, 0.165), "Chassis", 0.03)
u_.rbox((-0.12, -0.90, 0.105), (0.12, -0.45, 0.165), "Chassis", 0.03)
u_.cyl((0.0, -0.45, 0.13), (0.0, 1.24, 0.135), 0.030, "Chassis", 10)
u_.ball((0.0, AXR, 0.17), 0.07, "Chassis", 12, 6)
for sx in (1, -1):
    u_.cyl((sx * 0.08, AXR, 0.17), (sx * 0.66, AXR, WR), 0.022, "Chassis", 8)
    u_.cyl((sx * 0.47, AXR - 0.16, 0.19), (sx * 0.65, AXR, WR - 0.10), 0.024, "Chassis", 8)
    u_.cyl((sx * 0.47, AXF, 0.28), (sx * 0.66, AXF, WR), 0.020, "Chassis", 8)
    u_.cyl((sx * 0.47, AXF + 0.14, 0.19), (sx * 0.65, AXF, WR - 0.10), 0.024, "Chassis", 8)
u_.tube([(0.20, -0.95, 0.125), (0.27, 0.0, 0.120), (0.27, 0.95, 0.120)], 0.030, "Exhaust", 8)
u_.rbox((0.17, 0.95, 0.10), (0.56, 1.50, 0.158), "Exhaust", 0.025)
for a in (0.37, 0.49):
    x = G.at(U - a)[0]
    u_.tube([(x, 1.50, 0.13), (x, 1.85, 0.252), (x, Y_PIPE - 0.20, 0.252)], 0.030, "Exhaust", 8)
u_.to_object("body_under", body)

# ------------------------------------------------------------------ wheels: silver twin-spoke alloys, red calipers
W = 0.225
RIM = 0.226
af = cw.flange_a(W)
wheel = dict(R=WR, W=W, rim_R=RIM, N=40, rim_mat="Rim", barrel_mat="RimShade", tyre=dict(grooves=4, groove_w=0.010, bulge=0.007),
             disc=dict(r=0.158, a=af - 0.078, th=0.024), caliper=dict(mat="Caliper"),
             face=[dict(kind="spokes", n=5, r0=0.045, r1=RIM - 0.006, a0=af - 0.052, a1=af - 0.010, w0=0.034, w1=0.024, th=0.028, mat="Rim",
                        side_mat="RimShade", twin=0.060, curve=0.7),
                   dict(kind="ring", prof=[(af - 0.074, 0.0), (af - 0.074, 0.068), (af - 0.046, 0.068), (af - 0.046, 0.0)], mat="Rim", N=20),
                   dict(kind="cap", r=0.033, a=af - 0.046, h=0.008, mat="RimShade", shape="flat"),
                   dict(kind="lugs", n=5, r=0.050, a=af - 0.048, mat="RimDark", size=0.008, h=0.010, phase=54.0)])
cw.add_wheels(root, wheel, wheel, TRACK, TRACK, AXF, AXR)

# ------------------------------------------------------------------ z-fighting, checks, report, save
cp.finish(root, rig, NAME, OUT)
