"""
Mitsubishi L300 (Delica, 1980s) high-roof minibus, built procedurally for Unity (ARABA_MODELI_TEKNIK.md) with the
shared parts of carparts.py / carwheels.py:

  blender -b --python gen_mitsubishi_l300.py -- <out .blend>

Blender: Z up, front -Y, car's left +X, metres, ground Z=0. Root empty "mitsubishi-l300" -> body (the lower shell up
to the window sills: painted over grey cladding, hollowed, wheel wells, shut lines), body_cabin (windscreen pillars,
window band, the raised roof), body_glass_*, body_details, body_interior, body_under, 4 wheel-*, LampRig.
Export with export_realcar.py.
"""
import bpy, bmesh, math, sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import carparts as cp
import carwheels as cw
from carparts import Geo, lerp, lin, tab, clamp
from mathutils import Vector

NAME = "mitsubishi-l300"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None

cp.reset()
cp.materials(CarPaint=((0.45, 0.58, 0.76), 0.35, 0.30),
             Cladding=((0.060, 0.064, 0.072), 0.0, 0.70),
             Seat=((0.16, 0.17, 0.20), 0.0, 0.75))               # grey cloth

# ------------------------------------------------------------------ dimensions
WB = 1.21               # wheelbase 2.42, axles at y = -1.21 / +1.21
TRACK = 0.70
WR = 0.35
ARCH = 0.46
YF, YR = -2.165, 2.03   # vertical front / rear faces (lamp zone)
SILL = 1.26             # where the lower shell ends and the window band begins

# half width of the body as a function of height (tumblehome above the beltline)
WZ = [(0.38, 0.80), (0.55, 0.845), (1.15, 0.845), (1.87, 0.71), (2.10, 0.63)]
# side silhouette: height of the body's upper edge along y (front slope, windscreen, roof, tailgate)
FRONT = [(-2.165, 0.95), (-2.10, 1.15), (-1.84, 1.275), (-1.60, 1.5725), (-1.36, 1.87), (-1.20, 1.97), (-1.02, 2.05), (-0.84, 2.10)]
REAR = [(1.72, 2.10), (1.82, 2.05), (1.87, 1.87), (1.94, 1.50), (2.03, 1.275)]


def wz(z):
    return tab(WZ, z)


def top_of(y):
    return tab(FRONT, y) if y < 0 else tab(REAR, y)


# ------------------------------------------------------------------ lower shell
TUB_Y = [-2.165, -2.10, -2.00, -1.871, -1.40, -0.70, 0.0, 0.70, 1.40, 1.90, 2.03]


def tub_half(y):
    zt = min(SILL, top_of(y))
    h = zt - 0.62
    wt = wz(zt)
    pts = [(0.0, 0.40), (0.70, 0.40), (0.795, 0.42), (0.838, 0.50), (0.845, 0.62), (0.845, 0.62 + 0.45 * h), (0.843, 0.62 + 0.80 * h),
           (wt + 0.004, zt - 0.03), (wt - 0.03, zt), (0.45, zt), (0.0, zt)]
    return [(x, y, z) for x, z in pts]


def tub_mat(j, k):
    return "Underbody" if j == 0 else ("Cladding" if j <= 3 else "CarPaint")


root = cp.empty(NAME)
tub = cp.loft([tub_half(y) for y in TUB_Y], tub_mat, lambda j, e: tub_mat(j, 0),
              crease=lambda j, k: {4: 0.7, 8: 0.6, 2: 0.4}.get(j, 0.0),
              ring_crease=lambda j, k: 0.85 if k in (0, len(TUB_Y) - 1) and j >= 1 else 0.0)
body = tub.to_object("body", root)
cp.subsurf(body, 2)
cp.boolean(body, cp.arch_cutter([(-WB, WR, ARCH), (WB, WR, ARCH)], 0.50, 1.10))
S0 = cp.Surf(body)

# the cab sits over the front axle; a low floor between the axles, the load floor between the rear wheel wells
cp.cockpit(body, [(-1.82, 0.76, 0.84), (-0.74, 0.78, 0.84), (-0.72, 0.78, 0.56), (0.72, 0.78, 0.56), (0.74, 0.47, 0.56),
                  (1.68, 0.47, 0.56), (1.70, 0.76, 0.56), (1.93, 0.74, 0.56)])
# shut lines: cab doors, the sliding door, tailgate, the service flap in the nose, filler flap
cp.cut_grooves(body, S0, [('side', [(-1.80, 0.64), (-1.80, 1.20)], (1, -1)), ('side', [(-0.68, 0.64), (-0.68, 1.25)], (1, -1)),
                          ('side', cp.fillet([(-0.56, 1.25), (-0.56, 0.64), (0.62, 0.64), (0.62, 1.25)], 0.04, 3), (1, -1)),
                          ('rear', cp.fillet([(0.70, 1.25), (0.70, 0.80), (-0.70, 0.80), (-0.70, 1.25)], 0.05, 3), (1,)),
                          ('front', cp.fillet([(-0.55, 0.99), (0.55, 0.99), (0.55, 1.215), (-0.55, 1.215)], 0.04, 3, closed=True), (1,), True),
                          ('side', cp.fillet([(1.72, 0.86), (1.86, 0.86), (1.86, 0.99), (1.72, 0.99)], 0.02, 3, closed=True), (1,), True)], batch=6)
cp.tidy(body, 38)
print("body polys", len(body.data.polygons), [m.name for m in body.data.materials])

# ------------------------------------------------------------------ window band and raised roof
CY = [-1.87, -1.83, -1.72, -1.60, -1.48, -1.36, -1.20, -1.02, -0.84, -0.725, -0.49, 0.04, 0.565, 0.675, 1.22, 1.72, 1.765, 1.82,
      1.87, 1.895, 1.94, 1.99, 2.022, 2.03]


def cab_half(y):
    """Half ring: 0-1 base in the lower shell, 2 sill, 3-4 the window, 5 the seam of the raised roof, 6 its
    flank, 7 the corner, 8-10 the roof (the windscreen and the tailgate glass where the ring is low)."""
    zt = max(top_of(y), SILL + 0.004)
    zb = SILL
    xb = wz(zb)
    k = clamp((zt - zb) / 0.30, 0.04, 1.0)
    zw0 = min(1.31, zb + 0.05 * k)
    zw1 = max(zw0 + 0.002, min(1.79, zt - 0.19 * k))
    zs = max(zw1 + 0.002, min(1.87, zt - 0.115 * k))
    zc = zt - 0.045 * k
    xt = wz(zt) - 0.03
    pts = [(0.0, zb - 0.13), (xb - 0.02, zb - 0.13), (xb, zb), (wz(zw0), zw0), (wz(zw1), zw1), (wz(zs), zs), (wz(zc) - 0.004, zc),
           (xt, zt - 0.012 * k), (0.62 * xt, zt - 0.004 * k), (0.30 * xt, zt), (0.0, zt + 0.012)]
    return [(x, y, z) for x, z in pts]


def cab_mat(j, k):
    ym = 0.5 * (CY[k] + CY[k + 1])
    if j in (7, 8, 9) and (-1.83 < ym < -1.36 or 1.895 < ym < 2.022):       # windscreen, tailgate glass
        return "Glass"
    if j == 3 and (-1.60 < ym < -0.725 or -0.49 < ym < 0.565 or 0.675 < ym < 1.765):    # cab door, sliding door, rear
        return "Glass"
    return "CarPaint"


cabin, panes = cp.greenhouse(body, [cab_half(y) for y in CY], cab_mat, S0, crease=lambda j, k: {2: 0.5, 3: 0.8, 4: 0.8, 5: 0.5, 7: 0.4}.get(j, 0.0),
                             frames=(("Rubber", 0.020, -0.004),))
print("panes", [p.name for p in panes])
SC = cp.Surf(cabin)
SG = cp.Surf(body, cabin, *panes)

# ------------------------------------------------------------------ details
d = Geo()
lamps = {}


def lamp_faces(name, faces):
    lamps.setdefault(name, []).extend(faces)


# bumpers: big grey mouldings with black inserts
d.sweep(cp.bumper_path(0.80, YF - 0.065, 0.20, 0.07, -1, 0.54), cp.rounded_rect(0.13, 0.32, 0.04, 3), "Cladding", up=(0, 0, 1))
for z0, z1 in ((0.42, 0.50), (0.56, 0.64)):
    d.box((-0.58, YF - 0.1345, z0), (0.58, YF - 0.115, z1), "Trim")
for m in (False, True):
    cp.rect_lamp(d, (0.675, YF - 0.130, 0.60), 0.13, 0.06, (0, -1, 0), parts=(("LensAmber", 1),), frame="Trim", frame_w=0.006, proud=0.004,
                 depth=0.01, bulge=0.003, mirror=m)
d.sweep(cp.bumper_path(0.80, YR + 0.005, 0.14, 0.06, 1, 0.52), cp.rounded_rect(0.13, 0.28, 0.04, 3), "Cladding", up=(0, 0, 1))
d.box((-0.60, YR + 0.062, 0.47), (0.60, YR + 0.0745, 0.55), "Trim")

# --- front: lamp units either side of the slim grille, the bright strip under them
cp.framed_grille(d, (0.0, YF, 0.84), 0.92, 0.15, -1, frame="Trim", frame_w=0.012, depth=0.03, proud=0.020, r=0.012, n_h=4, n_v=0,
                 bar=0.008, bar_mat="ChromeDark")
d.prism(cp.rounded_rect(0.10, 0.045, 0.01, 2), "Chrome", (0.0, YF - 0.012, 0.84), (1, 0, 0), (0, 0, 1), 0.012, bevel=0.003)
d.box((-0.57, YF - 0.008, 0.713), (0.57, YF + 0.004, 0.727), "Chrome")
for m in (False, True):
    side = "R" if m else "L"
    res = cp.rect_lamp(d, (0.612, YF, 0.855), 0.185, 0.15, (0, -1, 0), parts=(("LensClear", 1),) * 4, frame="Trim", frame_w=0.010,
                       proud=0.010, depth=0.02, bulge=0.004, gap=0.004, mirror=m, bed="LensDeep")
    lamp_faces("Headlight_" + side, res["LensClear"])
    res = cp.rect_lamp(d, (0.772, YF, 0.855), 0.088, 0.15, (0, -1, 0), parts=(("LensAmber", 1),), rows=[(None, 1)] * 3, frame="Trim",
                       frame_w=0.008, proud=0.010, depth=0.027, bulge=0.004, mirror=m)
    lamp_faces("TurnFront_" + side, res["LensAmber"])

# --- rear: tall lamp clusters, handle, badges
ROWS = [("LensAmber", 0.33), ("LensWhite", 0.28), ("LensRed", 0.39)]
for m in (False, True):
    side = "R" if m else "L"
    res = cp.rect_lamp(d, (0.7675, YR, 0.995), 0.105, 0.39, (0, 1, 0), parts=(("LensRed", 1),), rows=ROWS, frame="Trim", frame_w=0.010,
                       proud=0.012, depth=0.012, bulge=0.004, mirror=m)
    lamp_faces("Brake_" + side, res["LensRed"])
    lamp_faces("TurnRear_" + side, res["LensAmber"])
    lamp_faces("Reverse_" + side, res["LensWhite"])
d.rbox((-0.085, YR - 0.004, 1.035), (0.085, YR + 0.024, 1.075), "Trim", 0.008)
cp.badge(d, "MITSUBISHI", (0.40, YR, 1.165), (0, 1, 0), height=0.030, mat_name="Chrome")
cp.badge(d, "L300", (-0.50, YR, 1.165), (0, 1, 0), height=0.040, mat_name="Chrome")
cp.exhaust_tip(d, (-0.52, YR + 0.03, 0.335), r=0.026, length=0.22)

# --- flanks (built for the car's left, mirrored)
L = Geo()
cp.side_strip(L, S0, [(-2.09, 1.005), (1.98, 1.005)], cp.rounded_rect(0.008, 0.016, 0.003), "Trim", lift=0.002, step=0.25)
cp.door_handle(L, S0, -0.825, 1.15, 1, 0.16, "grip", mat_name="Trim")
xs = S0.x(-0.42, 1.10)
L.rbox((xs - 0.012, -0.455, 1.03), (xs + 0.026, -0.385, 1.18), "Trim", 0.01, 2)                # the sliding door's upright grip
cp.side_strip(L, S0, [(0.66, 1.035), (1.62, 1.035)], cp.rounded_rect(0.020, 0.050, 0.006), "Trim", lift=0.006, step=0.3)   # its rail
cp.side_strip(L, S0, [(0.66, 1.035), (1.62, 1.035)], cp.rounded_rect(0.008, 0.010, 0.002), "Chrome", lift=0.016, step=0.3)
L.rbox((0.765, -0.71, 0.29), (0.868, 0.71, 0.37), "Trim", 0.02, 2)                             # the step under the doors
FLARE = [(-0.005, -0.050), (-0.005, 0.020), (0.008, 0.0265), (0.040, 0.024), (0.050, 0.004), (0.050, -0.008)]
cp.arch_lip(L, S0, -WB, WR, ARCH, FLARE, "Cladding", sides=(1,))
cp.arch_lip(L, S0, WB, WR, ARCH, FLARE, "Cladding", sides=(1,))
cp.side_mirror(L, (0.80, -1.64, 1.33), 1, w=0.12, h=0.23, d=0.07, arm=0.06, mat_name="Trim", r=0.016)
L.rbox((0.57, 1.695, 0.24), (0.82, 1.72, 0.62), "Rubber", 0.006, 1)                           # mud flap
# the seam of the raised roof, the dividers of the sliding-door and rear glass
seam = [(SC.x(y, 1.872) + 0.002, y, 1.872) for y in lin(-1.28, 1.80, 9)]
L.sweep(seam, cp.rounded_rect(0.012, 0.040, 0.004), "CarPaint", up=(0, 0, 1))
for yy in (0.04, 1.21):
    L.sweep([(SG.x(yy, z) + 0.002, yy, z) for z in lin(1.335, 1.765, 4)], cp.rounded_rect(0.006, 0.022, 0.002), "Rubber", up=(0, 1, 0))
d.both(L)
L.bm.free()

# three ribs along the raised roof, wipers, aerial
for x in (-0.30, 0.0, 0.30):
    cp.top_strip(d, SC, [(x, -0.62), (x, 1.58)], cp.rounded_rect(0.11, 0.022, 0.008), "CarPaint", lift=0.002, step=0.3)
cp.wiper(d, SG, (0.56, -1.812), (0.22, -1.77), blade=0.42)
cp.wiper(d, SG, (-0.06, -1.812), (-0.40, -1.77), blade=0.42)
cp.wiper(d, SG, (0.0, 2.008), (-0.28, 1.992), blade=0.36)
cp.antenna(d, (-0.74, -1.72, 1.42), h=0.70, lean=(0.0, 0.55))

rig = cp.lamp_rig(root, lamps)
d.to_object("body_details", body)

# ------------------------------------------------------------------ cabin: cab over the engine, two benches behind
it = Geo()
cp.dashboard(it, -1.81, -1.54, 1.20, 0.75, 0.90, cluster_x=0.42)
cp.steering_wheel(it, (0.42, -1.37, 1.23), tilt=48.0, r=0.21, spokes=2, column=0.26)
for sx in (1, -1):
    cp.seat(it, sx * 0.44, -1.33, 1.10, w=0.50, cushion=0.44, back_h=0.60, recline=10.0)
it.rbox((-0.17, -1.52, 0.84), (0.17, -0.80, 1.04), "Interior", 0.04)                           # engine cover
cp.gear_lever(it, 0.10, -1.30, 1.04, h=0.22)
cp.seat(it, 0.0, -0.36, 0.82, w=1.36, cushion=0.42, back_h=0.56, recline=10.0, bench=True)
cp.seat(it, 0.0, 0.50, 0.82, w=0.90, cushion=0.42, back_h=0.56, recline=10.0, bench=True)
cp.rearview_mirror(it, (0.0, -1.43, 1.80))
it.to_object("body_interior", body)

# ------------------------------------------------------------------ underside: engine under the cab, live rear axle
u = Geo()
u.rbox((-0.20, -1.25, 0.26), (0.20, -0.70, 0.40), "Chassis", 0.04)                                    # sump and gearbox
u.rbox((-0.13, -0.70, 0.28), (0.13, -0.25, 0.40), "Chassis", 0.04)
u.cyl((0.0, -0.25, 0.33), (0.0, WB - 0.12, 0.33), 0.032, "Chassis", 10)                               # prop shaft
u.ball((0.0, WB, 0.33), 0.12, "Chassis", 12, 6)
u.cyl((-0.48, WB, 0.33), (0.48, WB, 0.33), 0.045, "Chassis", 10)
for sx in (1, -1):
    u.cyl((sx * 0.47, WB, 0.34), (sx * 0.62, WB, WR), 0.04, "Chassis", 8)
    u.cyl((sx * 0.47, -WB, 0.38), (sx * 0.62, -WB, WR), 0.022, "Chassis", 8)
    u.cyl((sx * 0.47, -WB + 0.15, 0.36), (sx * 0.61, -WB, WR - 0.10), 0.024, "Chassis", 8)
    u.rbox((sx * 0.36, -2.0, 0.33), (sx * 0.44, 1.95, 0.395), "Chassis", 0.012)                       # chassis rail
    u.rbox((sx * 0.44, 0.72, 0.30), (sx * 0.49, 1.70, 0.33), "Chassis", 0.008)                        # leaf spring
u.tube([(-0.22, -0.95, 0.30), (-0.28, -0.2, 0.30), (-0.28, 0.25, 0.30)], 0.028, "Exhaust", 8)
u.rbox((-0.40, 0.25, 0.235), (-0.18, 0.75, 0.335), "Exhaust", 0.04)
u.tube([(-0.30, 0.75, 0.30), (-0.30, 1.0, 0.36), (-0.52, 1.45, 0.335), (-0.52, YR - 0.10, 0.335)], 0.025, "Exhaust", 8)
u.rbox((0.05, 0.10, 0.27), (0.42, 0.68, 0.388), "Chassis", 0.04)                                      # tank
u.to_object("body_under", body)

# ------------------------------------------------------------------ wheels: steel wheels with five slots and a small cap
W = 0.21
RIM = 0.19
af = cw.flange_a(W)
wheel = dict(R=WR, W=W, rim_R=RIM, N=40, tyre=dict(grooves=4, groove_w=0.009, bulge=0.012),
             face=[dict(kind="disc", prof=[(af - 0.010, 0.040), (af - 0.010, 0.075), (af - 0.030, 0.098), (af - 0.030, 0.140), (af - 0.012, RIM - 0.014)],
                        th=0.006, mat="Rim", wall="RimDark", holes=dict(n=5, shape="trap", r0=0.103, r1=0.140, w0=0.022, w1=0.032, fillet=0.007)),
                   dict(kind="cap", r=0.046, a=af - 0.010, h=0.020, mat="Chrome"),
                   dict(kind="lugs", n=5, r=0.060, a=af - 0.012, mat="RimShade", phase=54.0)])
cw.add_wheels(root, wheel, wheel, TRACK, TRACK, -WB, WB)

# ------------------------------------------------------------------ z-fighting, checks, report, save
cp.finish(root, rig, NAME, OUT)
