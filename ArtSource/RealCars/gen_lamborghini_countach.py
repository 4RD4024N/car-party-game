"""
Lamborghini Countach (5000 QV look, with rear wing), built procedurally for Unity (ARABA_MODELI_TEKNIK.md) with
the shared parts of carparts.py / carwheels.py:

  blender -b --python gen_lamborghini_countach.py -- <out .blend>

Blender: Z up, front -Y, car's left +X, metres, ground Z=0. Root empty "lamborghini-countach" -> body (the wedge with
its flares, hollowed cockpit, wheel wells - the rear one the angular Countach arch -, intakes, door scoops and shut
lines cut in), body_cabin, body_glass_*, body_details, body_interior, body_under, 4 wheel-*, LampRig.
Export with export_realcar.py.
"""
import bpy, bmesh, math, sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import carparts as cp
import carwheels as cw
from carparts import Geo, lerp, lin, tab, clamp
from mathutils import Vector

NAME = "lamborghini-countach"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None

cp.reset()
cp.materials(CarPaint=((0.50, 0.58, 0.70), 0.45, 0.28),
             Seat=((0.42, 0.30, 0.17), 0.0, 0.60),               # tan leather
             Badge=((0.80, 0.58, 0.10), 0.9, 0.30))

# ------------------------------------------------------------------ dimensions (real car: L 4.14, W 2.00, H 1.07, WB 2.45)
YF_AX, YR_AX = -1.10, 1.35       # axles
TF, TR = 0.745, 0.800            # half tracks
WR = 0.31                        # wheel radius (front and rear)
WF, WRR = 0.224, 0.340           # tyre widths (225 / 345)
ARCH_F = 0.358

# ------------------------------------------------------------------ lower body ("tub")
TUB = [  # y,     sill z, top z, max half width, top-edge half width, crown
    (-2.100, 0.175, 0.215, 0.700, 0.620, 0.000),   # chin spoiler front
    (-2.074, 0.170, 0.255, 0.760, 0.700, 0.000),   # spoiler top shelf
    (-2.066, 0.180, 0.405, 0.780, 0.720, 0.000),   # bumper face top = bonnet front edge
    (-2.000, 0.180, 0.424, 0.810, 0.750, 0.004),
    (-1.800, 0.180, 0.484, 0.850, 0.790, 0.008),
    (-1.570, 0.180, 0.555, 0.870, 0.815, 0.010),   # front flare begins
    (-1.520, 0.180, 0.570, 0.950, 0.825, 0.010),
    (-1.100, 0.180, 0.690, 0.958, 0.850, 0.010),   # front axle
    (-0.850, 0.175, 0.770, 0.952, 0.845, 0.006),   # cowl
    (-0.700, 0.175, 0.760, 0.948, 0.830, 0.000),
    (-0.640, 0.175, 0.758, 0.900, 0.815, 0.000),   # front flare ends
    (-0.300, 0.170, 0.745, 0.900, 0.800, 0.000),
    (0.400, 0.170, 0.750, 0.905, 0.800, 0.000),
    (0.780, 0.170, 0.780, 0.910, 0.810, 0.000),    # rear flare begins
    (0.840, 0.175, 0.805, 0.990, 0.840, 0.000),
    (1.200, 0.190, 0.958, 1.000, 0.870, 0.000),
    (1.350, 0.200, 0.962, 1.000, 0.875, 0.000),    # rear axle
    (1.800, 0.230, 0.925, 0.990, 0.870, 0.006),
    (2.000, 0.260, 0.895, 0.965, 0.860, 0.006),
    (2.070, 0.280, 0.880, 0.940, 0.840, 0.004),    # tail face
]
FLARE_EDGE = (1, 2, 5, 6, 9, 10, 13, 14)           # stations where the section steps (spoiler shelf, the flares' ends)


def tub_half(y, zb, zt, w, wt, c):
    h = zt - zb
    zl = zb + min(0.10, 0.25 * h)
    zm = zb + 0.58 * h
    zs = zt - min(0.05, 0.2 * h)
    return [(0.0, y, zb), (w - 0.10, y, zb), (w - 0.018, y, zl), (w, y, zm), (wt + 0.25 * (w - wt), y, zs), (wt, y, zt),
            (0.5 * wt, y, zt + 0.6 * c), (0.0, y, zt + c)]


def top_edge(y):
    """(top z, top-edge half width) of the tub at y."""
    r = cp.row(TUB, y)
    return r[1], r[3]


root = cp.empty(NAME)
tub = cp.loft([tub_half(*t) for t in TUB],
              lambda j, k: "Underbody" if j == 0 else "CarPaint",
              lambda j, e: "CarPaint",
              crease=lambda j, k: {2: 0.5, 3: 0.65, 5: 0.85}.get(j, 0.0),
              ring_crease=lambda j, k: (0.9 if k in (0, len(TUB) - 1) else 0.6 if k in FLARE_EDGE else 0.0) if j >= 1 else 0.0)
body = tub.to_object("body", root)
cp.subsurf(body, 2)
# wheel wells: round in front, the slanted flat-topped Countach arch behind (outline counter-clockwise from the left)
REAR_ARCH = [tuple(p) for p in cp.resample(cp.fillet([(0.40, -0.40), (0.40, 0.10), (0.33, 0.30), (0.14, 0.385), (-0.20, 0.385),
                                                      (-0.36, 0.26), (-0.415, 0.05), (-0.415, -0.40)], 0.07, 4, closed=True), 0.06, closed=True)]
cp.boolean(body, cp.arch_cutter([(YF_AX, WR, ARCH_F), (YR_AX, WR, REAR_ARCH)], 0.52, 1.20))
S0 = cp.Surf(body)

cp.cockpit(body, [(-0.56, 0.72, 0.26), (0.66, 0.74, 0.26)])
# cut into the body: nose intakes, the scoops in the doors (deepening rearward), the brake ducts before the rear wheels
rc = Geo()
YN = S0.yf(0.0, 0.30)
rc.box((-0.30, YN - 0.3, 0.262), (0.30, YN + 0.05, 0.322), "GrilleDark")
for sx in (1, -1):
    rc.box((sx * 0.48, YN - 0.3, 0.262), (sx * 0.74, YN + 0.05, 0.322), "GrilleDark")
    xs = S0.x(0.40, 0.65)
    rc.hexa([(sx * (xs + 0.004), 0.16, 0.630), (sx * 1.3, 0.16, 0.630), (sx * 1.3, 0.575, 0.580), (sx * (xs - 0.085), 0.575, 0.580),
             (sx * (xs + 0.004), 0.40, 0.722), (sx * 1.3, 0.40, 0.722), (sx * 1.3, 0.575, 0.722), (sx * (xs - 0.085), 0.575, 0.722)], "GrilleDark")
    rc.box((sx * (S0.x(0.77, 0.34) - 0.06), 0.70, 0.225), (sx * 1.3, 0.835, 0.46), "GrilleDark")
cp.boolean(body, rc.to_object("cutter"))
# shut lines: doors (raked front edge), front lid, the pop-up lamp pods
cp.cut_grooves(body, S0, [('side', cp.fillet([(-0.64, 0.735), (-0.40, 0.265), (0.61, 0.262), (0.60, 0.742)], 0.03, 3), (1, -1)),
                          ('top', cp.fillet([(0.47, -2.02), (0.34, -0.90), (-0.34, -0.90), (-0.47, -2.02)], 0.04, 3, closed=True), (1,), True),
                          ('top', cp.fillet([(0.50, -1.66), (0.80, -1.66), (0.80, -1.36), (0.50, -1.36)], 0.03, 3, closed=True), (1, -1), True)], batch=3)
cp.tidy(body, 36)
print("body polys", len(body.data.polygons), [m.name for m in body.data.materials])

# ------------------------------------------------------------------ greenhouse (windscreen almost in line with the bonnet)
CAB = [  # y, roof z, half width at belt, half width at roof
    (-0.850, 0.786, 0.700, 0.660),
    (-0.600, 0.852, 0.750, 0.620),
    (-0.300, 0.930, 0.785, 0.575),
    (0.000, 1.002, 0.795, 0.535),
    (0.250, 1.060, 0.795, 0.505),
    (0.400, 1.080, 0.795, 0.490),
    (0.620, 1.084, 0.800, 0.485),
    (0.820, 1.076, 0.810, 0.490),
    (0.950, 1.042, 0.820, 0.530),
    (1.080, 0.996, 0.830, 0.600),
    (1.160, 0.975, 0.835, 0.700),
]
CY = [-0.85, -0.72, -0.60, -0.45, -0.30, -0.15, 0.0, 0.13, 0.25, 0.40, 0.62, 0.82, 0.95, 1.08, 1.16]


def cab_station(y):
    zr, hb, hr = cp.row(CAB, y)
    zt, wt = top_edge(y)
    return cp.cab_ring(y, zt - 0.006, zr, min(hb, wt - 0.004), hr, crown=0.016, base=0.10, rail=0.07)


def cab_mat(j, k):
    ym = 0.5 * (CY[k] + CY[k + 1])
    if j in (6, 7, 8) and (ym < 0.40 or 0.82 < ym < 1.08):     # the long windscreen, the small rear window
        return "Glass"
    if j in (2, 3) and -0.60 < ym < 0.82:                      # side glass
        return "Glass"
    return "CarPaint"


cabin, panes = cp.greenhouse(body, [cab_station(y) for y in CY], cab_mat, S0, frames=(("Trim", 0.014, -0.004),))
print("panes", [p.name for p in panes])
SC = cp.Surf(cabin)
SG = cp.Surf(body, cabin, *panes)

# ------------------------------------------------------------------ details
d = Geo()
lamps = {}


def lamp_faces(name, faces):
    lamps.setdefault(name, []).extend(faces)


# --- nose: slats in the intakes, lamp units in the bumper face, the bull on the lid
for x0, x1 in ((-0.30, 0.30), (0.48, 0.74), (-0.74, -0.48)):
    for z in (0.282, 0.304):
        d.box((x0, YN + 0.004, z - 0.003), (x1, YN + 0.03, z + 0.003), "CarPaint")
for m in (False, True):
    side = "R" if m else "L"
    yl = S0.yf(0.605, 0.37)
    res = cp.rect_lamp(d, (0.605, yl + 0.002, 0.37), 0.26, 0.05, (0, -1, 0), parts=(("LensClear", 0.48), ("LensAmber", 0.52)), frame="Trim",
                       frame_w=0.006, proud=0.008, depth=0.02, bulge=0.003, mirror=m)
    lamp_faces("Headlight_" + side, res["LensClear"])
    lamp_faces("TurnFront_" + side, res["LensAmber"])
    yl = S0.yf(0.39, 0.293)
    res = cp.rect_lamp(d, (0.39, yl + 0.002, 0.293), 0.125, 0.048, (0, -1, 0), parts=(("LensClear", 1),) * 3, frame="Trim", frame_w=0.006,
                       proud=0.008, depth=0.03, bulge=0.003, mirror=m, bed="LensDeep")
    lamp_faces("Headlight_" + side, res["LensClear"])
zb = S0.z(0.0, -1.975)
d.prism([(-0.03, 0.028), (0.03, 0.028), (0.03, -0.008), (0.0, -0.034), (-0.03, -0.008)], "Badge", (0.0, -1.975, zb - 0.004), (1, 0, 0), (0, -1, 0),
        0.010, bevel=0.003)

# --- rear: lamp clusters in black surrounds, grilles, four pipes, lettering
YT = S0.yr(0.0, 0.60)
for m in (False, True):
    side = "R" if m else "L"
    yl = S0.yr(0.665, 0.61)
    res = cp.rect_lamp(d, (0.665, yl - 0.002, 0.61), 0.42, 0.13, (0, 1, 0), parts=(("LensAmber", 0.28), ("LensRed", 0.20), ("LensRed", 0.20), ("LensWhite", 0.28)),
                       frame="Trim", frame_w=0.022, proud=0.010, depth=0.02, bulge=0.004, r=0.01, mirror=m)
    lamp_faces("Brake_" + side, res["LensRed"])
    lamp_faces("TurnRear_" + side, res["LensAmber"])
    lamp_faces("Reverse_" + side, res["LensWhite"])
yg = S0.yr(0.0, 0.785)
cp.grille_bars(d, (-0.36, 0.722), (0.36, 0.848), (yg + 0.0035, 1), n_h=5, n_v=0, bar=0.010, mat_name="CarPaint", proud=0.010, flat=True)
for x0, x1 in ((0.48, 0.86), (-0.86, -0.48)):
    yg2 = S0.yr(0.5 * (x0 + x1), 0.415)
    cp.grille_bars(d, (x0, 0.362), (x1, 0.468), (yg2 + 0.0035, 1), n_h=4, n_v=0, bar=0.008, mat_name="ChromeDark", proud=0.008, flat=True)
cp.badge(d, "Countach", (-0.62, S0.yr(-0.62, 0.80), 0.80), (0, 1, 0), height=0.034, mat_name="Chrome", shear=0.25)
cp.badge(d, "Lamborghini", (0.62, S0.yr(0.62, 0.80), 0.80), (0, 1, 0), height=0.028, mat_name="Chrome", shear=0.25)
d.rbox((-0.59, 1.78, 0.172), (0.59, YT - 0.004, 0.30), "Underbody", 0.02)                   # the valance under the tail
for x in (-0.37, -0.285, 0.285, 0.37):
    cp.exhaust_tip(d, (x, YT + 0.017, 0.25), r=0.034, length=0.14)

# --- rear wing on two struts
WING = [(1.70, 1.098), (1.78, 1.100), (1.95, 1.112), (2.06, 1.126), (2.06, 1.140), (1.95, 1.134), (1.78, 1.124), (1.70, 1.104)]
d.prism(WING, "CarPaint", (-0.955, 0.0, 0.0), (0, 1, 0), (0, 0, 1), 1.91)
for m in (False, True):
    d.rbox((0.955, 1.68, 1.070), (0.975, 2.075, 1.152), "CarPaint", 0.006, 1, mirror=m)
    zs = S0.z(0.42, 1.86) - 0.02
    g = Geo()
    g.hexa([(0.400, 1.800, zs), (0.445, 1.800, zs), (0.445, 1.930, zs), (0.400, 1.930, zs),
            (0.400, 1.860, 1.106), (0.445, 1.860, 1.106), (0.445, 1.960, 1.110), (0.400, 1.960, 1.110)], "Trim")
    d.stamp(g, mirror=m)
    g.bm.free()

# --- engine cover: a dark well with nine louvres
rows = [[(x, y, S0.z(x, y) + 0.003) for x in lin(-0.40, 0.40, 7)] for y in lin(1.24, 1.96, 9)]
d.grid(rows, "GrilleDark", (0, 0, 1), smooth=False)
for i in range(9):
    y = 1.27 + i * 0.08
    z = S0.z(0.0, y + 0.011)
    d.slab((0.0, y + 0.011, z + 0.012), (1, 0, 0), (0, math.cos(0.35), math.sin(0.35)), (0.39, 0.018, 0.005), "CarPaint", 0.002, 1)

# --- flanks (built for the car's left, mirrored)
L = Geo()
# air boxes behind the side windows: tapered, a louvred mouth facing forward
def ab_x(z, inset=0.0):
    t = (z - 0.760) / 0.270
    return 0.600 + 0.060 * t + inset, 0.875 - 0.075 * t - inset


a0, b0 = ab_x(0.760)
a1, b1 = ab_x(1.030)
a2, b2 = ab_x(0.975)
box = Geo()
box.hexa([(a0, 0.800, 0.760), (b0, 0.800, 0.760), (b0, 1.520, 0.760), (a0, 1.520, 0.760),
          (a1, 0.800, 1.030), (b1, 0.800, 1.030), (b2, 1.520, 0.975), (a2, 1.520, 0.975)], "CarPaint")
bmesh.ops.bevel(box.bm, geom=list(box.bm.edges), offset=0.012, offset_type='OFFSET', segments=2, profile=0.5, affect='EDGES', clamp_overlap=True)
box.shade(40)
L.stamp(box)
box.bm.free()
p0, q0 = ab_x(0.885, 0.016)
p1, q1 = ab_x(1.010, 0.016)
L.poly([(p0, 0.7965, 0.885), (q0, 0.7965, 0.885), (q1, 0.7965, 1.010), (p1, 0.7965, 1.010)], "GrilleDark", (0, -1, 0))
for zc in (0.915, 0.948, 0.981):
    pa, qa = ab_x(zc, 0.016)
    L.box((pa, 0.789, zc - 0.0045), (qa, 0.7935, zc + 0.0045), "CarPaint")
# black lips on the wheel openings
LIP = [(-0.005, -0.040), (-0.005, 0.004), (0.004, 0.006), (0.022, 0.005), (0.028, 0.0), (0.028, -0.008)]
cp.arch_lip(L, S0, YF_AX, WR, ARCH_F, LIP, "Trim", sides=(1,))
cp.arch_lip(L, S0, YR_AX, WR, 0.0, LIP, "Trim", sides=(1,), outline=REAR_ARCH)
# the bar that splits the side glass, mirror on its stalk, side marker
bar = []
for y in lin(-0.50, 0.78, 8):
    zr = cp.row(CAB, y)[0]
    zt = top_edge(y)[0]
    z = zt + (zr - zt) * 0.47
    bar.append((SG.x(y, z) + 0.002, y, z))
L.sweep(bar, cp.rounded_rect(0.006, 0.020, 0.002), "Trim", up=(0, 0, 1))
L.rbox((0.70, -0.555, 0.790), (0.84, -0.515, 0.815), "Trim", 0.008, 1)
L.rbox((0.830, -0.585, 0.785), (0.955, -0.495, 0.862), "Trim", 0.018, 2)
L.poly([(0.842, -0.4915, 0.797), (0.943, -0.4915, 0.797), (0.943, -0.4915, 0.850), (0.842, -0.4915, 0.850)], "Mirror", (0, 1, 0))
cp.rect_lamp(L, (S0.x(-1.93, 0.378) + 0.001, -1.93, 0.378), 0.06, 0.03, (1, 0, 0), parts=(("LensAmber", 1),), frame="Trim", frame_w=0.004,
             proud=0.004, depth=0.02, bulge=0.003)
d.both(L)
L.bm.free()

cp.wiper(d, SG, (0.10, -0.775), (-0.30, -0.70), blade=0.56)

rig = cp.lamp_rig(root, lamps)
d.to_object("body_details", body)

# ------------------------------------------------------------------ cockpit: two low seats either side of the tunnel
it = Geo()
cp.dashboard(it, -0.55, -0.31, 0.72, 0.71, 0.44, cluster_x=0.37, console=False)
cp.steering_wheel(it, (0.37, -0.13, 0.69), tilt=18.0, r=0.165, spokes=3, column=0.20)
for sx in (1, -1):
    cp.seat(it, sx * 0.38, -0.02, 0.40, w=0.46, cushion=0.44, back_h=0.56, recline=30.0, bolster=0.05)
it.rbox((-0.13, -0.50, 0.25), (0.13, 0.64, 0.46), "Dash", 0.03)                               # the wide tunnel
cp.gear_lever(it, 0.0, 0.02, 0.46, h=0.11)
cp.rearview_mirror(it, (0.0, 0.33, 1.03), w=0.16, h=0.04)
it.to_object("body_interior", body)

# ------------------------------------------------------------------ underside
u = Geo()
u.rbox((-0.30, 0.86, 0.11), (0.30, 1.62, 0.20), "Chassis", 0.04)                                      # V12 sump
u.rbox((-0.52, 1.74, 0.20), (0.52, 2.00, 0.33), "Exhaust", 0.06)                                      # silencer across the tail
for sx in (1, -1):
    u.cyl((sx * 0.28, YR_AX, 0.20), (sx * 0.62, YR_AX, WR), 0.026, "Chassis", 8)                      # half shaft
    u.cyl((sx * 0.50, YR_AX - 0.20, 0.22), (sx * 0.60, YR_AX, WR - 0.10), 0.024, "Chassis", 8)
    u.cyl((sx * 0.50, YF_AX, 0.30), (sx * 0.62, YF_AX, WR), 0.020, "Chassis", 8)
    u.cyl((sx * 0.50, YF_AX + 0.14, 0.22), (sx * 0.61, YF_AX, WR - 0.10), 0.022, "Chassis", 8)
    u.tube([(sx * 0.20, 1.50, 0.16), (sx * 0.30, 1.74, 0.22)], 0.028, "Exhaust", 8)
u.to_object("body_under", body)

# ------------------------------------------------------------------ wheels: "telephone dial" rims, the rears far wider
RIM = 0.19


def dial(Wd, dish):
    af = cw.flange_a(Wd)
    return dict(R=WR, W=Wd, rim_R=RIM, N=40, tyre=dict(grooves=3 if Wd < 0.3 else 4, bulge=0.010, groove_w=0.012),
                disc=dict(r=0.135, a=af - dish - 0.055),
                face=[dict(kind="disc", prof=[(af - dish - 0.004, 0.0), (af - dish - 0.004, 0.05), (af - dish, 0.10), (af - dish + 0.012, 0.160),
                                              (af - 0.018, RIM - 0.014)],
                           th=0.016, mat="Rim", wall="RimShade", holes=dict(n=5, shape="round", r=0.112, d=0.084, seg=14, phase=90.0)),
                      dict(kind="cap", r=0.030, a=af - dish - 0.004, h=0.008, mat="Rim", shape="flat", badge=("Badge", 0.020)),
                      dict(kind="lugs", n=5, r=0.052, a=af - dish - 0.006, mat="RimShade", size=0.009, h=0.012, phase=54.0)])


cw.add_wheels(root, dial(WF, 0.020), dial(WRR, 0.075), TF, TR, YF_AX, YR_AX)

# ------------------------------------------------------------------ z-fighting, checks, report, save
cp.finish(root, rig, NAME, OUT)
