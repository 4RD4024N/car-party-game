"""
Mercedes-Benz W124 saloon, built procedurally for Unity (ARABA_MODELI_TEKNIK.md) with the shared parts of
carparts.py / carwheels.py:

  blender -b --python gen_mercedes_w124.py -- <out .blend>

Blender: Z up, front -Y, car's left +X, metres, ground Z=0. Root empty "mercedes-w124" -> body (painted shell with
the grey lower cladding, hollowed cabin, wheel wells, shut lines), body_cabin, body_glass_*, body_details,
body_interior, body_under, 4 wheel-*, LampRig. Export with export_realcar.py.
"""
import bpy, bmesh, math, sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import carparts as cp
import carwheels as cw
from carparts import Geo, lerp, lin, tab, clamp
from mathutils import Vector

NAME = "mercedes-w124"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None

cp.reset()
cp.materials(CarPaint=((0.26, 0.35, 0.49), 0.35, 0.30),
             Cladding=((0.055, 0.058, 0.064), 0.0, 0.70),         # the grey lower panels and bumpers
             Seat=((0.36, 0.31, 0.24), 0.0, 0.70))                # mushroom cloth

# ------------------------------------------------------------------ dimensions (4.74 x 1.74 x 1.43 m, wheelbase 2.80)
WB = 1.40               # axles at y = -1.40 / +1.40
TRACK = 0.754            # where the first model's wheels stood (the middle of their bounds)
WR = 0.316
ARCH = 0.362
YF, YR = -2.20, 2.44    # the body's front / rear faces (the bumpers stand before them)
BELT = 0.965

# ------------------------------------------------------------------ lower body: y, top z, plan scale, crown
TUB = [
    (-2.20, 0.800, 0.90, 0.008),
    (-2.17, 0.812, 0.96, 0.010),
    (-2.06, 0.830, 0.99, 0.014),
    (-1.93, 0.855, 1.00, 0.018),
    (-1.55, 0.895, 1.00, 0.024),
    (-1.15, 0.935, 1.00, 0.024),
    (-0.82, 0.965, 1.00, 0.018),
    (-0.30, 0.965, 1.00, 0.000),
    (0.24, 0.965, 1.00, 0.000),
    (0.80, 0.965, 1.00, 0.000),
    (1.28, 0.970, 1.00, 0.000),
    (1.70, 0.990, 1.00, 0.010),
    (2.10, 1.000, 1.00, 0.014),
    (2.30, 0.995, 0.995, 0.012),
    (2.38, 0.985, 0.975, 0.010),
    (2.44, 0.960, 0.93, 0.008),
]


def tub_half(y, zt, s, c):
    """Half ring: floor, the grey cladding up to its edge at 0.52, the flank, the shoulder, bonnet / boot."""
    z6 = 0.52 + 0.30 * (zt - 0.05 - 0.52)
    pts = [(0.0, 0.20), (0.74, 0.20), (0.835, 0.225), (0.866, 0.30), (0.872, 0.50), (0.860, 0.525), (0.868, z6),
           (0.850, zt - 0.05), (0.795, zt), (0.60, zt + 0.35 * c), (0.32, zt + 0.80 * c), (0.0, zt + c)]
    return [(x * s, y, z) for x, z in pts]


root = cp.empty(NAME)
tub = cp.loft([tub_half(*t) for t in TUB],
              lambda j, k: "Underbody" if j == 0 else ("Cladding" if j <= 4 else "CarPaint"),
              lambda j, e: "Underbody" if j == 0 else ("Cladding" if j <= 4 else "CarPaint"),
              crease=lambda j, k: {2: 0.4, 4: 0.8, 5: 0.8, 8: 0.5}.get(j, 0.0),
              ring_crease=lambda j, k: 0.8 if k in (0, len(TUB) - 1) and j >= 1 else 0.0)
body = tub.to_object("body", root)
cp.subsurf(body, 2)
cp.boolean(body, cp.arch_cutter([(-WB, WR, ARCH), (WB, WR, ARCH)], 0.50, 1.10))
S0 = cp.Surf(body)

cp.cockpit(body, [(-0.83, 0.74, 0.34), (1.00, 0.755, 0.34), (1.02, 0.46, 0.34), (1.26, 0.46, 0.34), (1.28, 0.70, 0.90), (1.70, 0.68, 0.90)])
# shut lines: doors (front edge, sill, pillar, the rear door's edge down to the wheel arch), bonnet, boot lid, filler flap
cp.cut_grooves(body, S0, [('side', cp.fillet([(-0.82, 0.955), (-0.82, 0.245), (1.03, 0.245)], 0.04, 3), (1, -1)),
                          ('top', cp.fillet([(0.745, -2.13), (0.745, -0.90), (-0.745, -0.90), (-0.745, -2.13)], 0.05, 3), (1,)),
                          ('top', cp.fillet([(0.72, 2.40), (0.72, 1.86), (-0.72, 1.86), (-0.72, 2.40)], 0.05, 3), (1,))], batch=3)
cp.cut_grooves(body, S0, [('side', [(0.20, 0.955), (0.20, 0.25)], (1, -1)), ('side', [(1.26, 0.955), (1.26, 0.70)], (1, -1)),
                          ('rear', cp.fillet([(0.435, 0.985), (0.435, 0.585), (-0.435, 0.585), (-0.435, 0.985)], 0.04, 3), (1,)),
                          ('side', cp.fillet([(1.80, 0.72), (1.94, 0.72), (1.94, 0.86), (1.80, 0.86)], 0.025, 3, closed=True), (-1,), True)], batch=4)
cp.tidy(body, 38)
print("body polys", len(body.data.polygons), [m.name for m in body.data.materials])

# ------------------------------------------------------------------ greenhouse: y, roof z, half width at belt, at roof
CAB = [
    (-0.85, 0.985, 0.765, 0.745),
    (-0.70, 1.085, 0.780, 0.700),
    (-0.55, 1.180, 0.790, 0.660),
    (-0.42, 1.285, 0.795, 0.625),
    (-0.32, 1.370, 0.797, 0.595),
    (-0.20, 1.398, 0.800, 0.590),
    (0.04, 1.405, 0.800, 0.588),
    (0.30, 1.405, 0.800, 0.586),
    (0.57, 1.403, 0.800, 0.582),
    (0.84, 1.398, 0.800, 0.575),
    (1.00, 1.390, 0.795, 0.565),
    (1.15, 1.360, 0.790, 0.550),
    (1.35, 1.246, 0.780, 0.580),
    (1.55, 1.132, 0.770, 0.640),
    (1.75, 1.018, 0.755, 0.700),
    (1.79, 0.995, 0.750, 0.720),
]
CY = [-0.85, -0.70, -0.58, -0.44, -0.32, -0.20, 0.00, 0.14, 0.26, 0.57, 0.84, 1.02, 1.15, 1.35, 1.55, 1.75, 1.79]


def cab_mat(j, k):
    ym = 0.5 * (CY[k] + CY[k + 1])
    if j in (6, 7, 8) and (ym < -0.32 or ym > 1.15):          # windscreen, rear window
        return "Glass"
    if j in (2, 3):
        if -0.58 < ym < 0.14 or 0.26 < ym < 1.02:              # front and rear door glass
            return "Glass"
        if 0.14 < ym < 0.26:                                   # the black centre pillar
            return "Trim"
    return "CarPaint"


def cab_station(y):
    zr, hb, hr = cp.row(CAB, y)
    return cp.cab_ring(y, BELT, zr, hb, hr, crown=0.022)


cabin, panes = cp.greenhouse(body, [cab_station(y) for y in CY], cab_mat, S0)
print("panes", [p.name for p in panes])
SG = cp.Surf(body, cabin, *panes)

# ------------------------------------------------------------------ details
d = Geo()
lamps = {}


def lamp_faces(name, faces):
    lamps.setdefault(name, []).extend(faces)


BUMP = cp.rounded_rect(0.085, 0.22, 0.03, 3)
for sign, yface, tag in ((-1, YF - 0.016, "front"), (1, YR + 0.008, "rear")):
    d.sweep(cp.bumper_path(0.835, yface, 0.40, 0.09, sign, 0.41), BUMP, "Cladding", up=(0, 0, 1))
    d.sweep(cp.bumper_path(0.8755, yface + sign * 0.0405, 0.40, 0.125, sign, 0.465), cp.rounded_rect(0.016, 0.050, 0.005), "Trim", up=(0, 0, 1))
    d.sweep(cp.bumper_path(0.8835, yface + sign * 0.0485, 0.39, 0.13, sign, 0.465), cp.rounded_rect(0.008, 0.010, 0.002), "Chrome", up=(0, 0, 1))
# aprons under the bumpers; the front one with its intake
d.rbox((-0.80, YF - 0.030, 0.212), (0.80, YF + 0.08, 0.312), "Cladding", 0.03)
d.poly([(-0.52, YF - 0.0335, 0.228), (0.52, YF - 0.0335, 0.228), (0.52, YF - 0.0335, 0.288), (-0.52, YF - 0.0335, 0.288)], "GrilleDark", (0, -1, 0))
for z in (0.248, 0.268):
    d.box((-0.52, YF - 0.039, z - 0.004), (0.52, YF - 0.025, z + 0.004), "Cladding")
d.rbox((-0.80, YR - 0.08, 0.212), (0.80, YR + 0.03, 0.312), "Cladding", 0.03)

# --- front: the radiator shell with the star standing on it, lamp units, turn lamps round the corners
cp.framed_grille(d, (0.0, YF, 0.697), 0.56, 0.225, -1, frame="Chrome", frame_w=0.026, depth=0.04, proud=0.034, r=0.03, n_h=5, n_v=1, bar=0.007)
zs = S0.z(0.0, YF + 0.05)
d.cyl((0.0, YF + 0.03, zs - 0.01), (0.0, YF + 0.03, zs + 0.022), 0.009, "Chrome", 8)
sc = Vector((0.0, YF + 0.03, zs + 0.060))
d.torus(sc, (0, 1, 0), 0.038, 0.0032, "Chrome", 20, 6)
for a in (90, 210, 330):
    t = math.radians(a)
    d.bar(sc, sc + Vector((math.cos(t), 0, math.sin(t))) * 0.037, 0.007, 0.004, "Chrome", (0, 1, 0))
for m in (False, True):
    side = "R" if m else "L"
    res = cp.rect_lamp(d, (0.478, YF, 0.685), 0.285, 0.165, (0, -1, 0), parts=(("LensClear", 0.16), ("LensClear", 0.16)) + (("LensClear", 0.136),) * 5,
                       frame="Chrome", frame_w=0.006, proud=0.008, depth=0.02, bulge=0.004, gap=0.004, mirror=m, bed="LensDeep")
    lamp_faces("Headlight_" + side, res["LensClear"])
    res = cp.rect_lamp(d, (0.688, YF, 0.685), 0.112, 0.165, (0, -1, 0), parts=(("LensAmber", 1),), rows=[(None, 1)] * 4, frame="Chrome",
                       frame_w=0.006, proud=0.008, depth=0.026, bulge=0.004, mirror=m)
    lamp_faces("TurnFront_" + side, res["LensAmber"])
    cp.rect_lamp(d, (S0.x(YF + 0.075, 0.685) + 0.001, YF + 0.075, 0.685), 0.095, 0.150, (1, 0, 0), parts=(("LensAmber", 1),), frame="Chrome",
                 frame_w=0.005, proud=0.004, depth=0.02, bulge=0.003, mirror=m)

# --- rear: ribbed lamps (amber over red, the reversing lamp inboard), badges, tail pipes
ROWS = [("LensAmber", 0.2), ("LensAmber", 0.2), ("LensRed", 0.15), ("LensRed", 0.15), (None, 0.15), (None, 0.15)]
for m in (False, True):
    side = "R" if m else "L"
    res = cp.rect_lamp(d, (0.61, YR, 0.70), 0.33, 0.165, (0, 1, 0), parts=(("LensRed", 0.62), ("LensWhite", 0.38)), rows=ROWS, frame="Chrome",
                       frame_w=0.005, proud=0.010, depth=0.015, bulge=0.003, gap=0.003, mirror=m)
    lamp_faces("Brake_" + side, res["LensRed"])
    lamp_faces("TurnRear_" + side, res["LensAmber"])
    lamp_faces("Reverse_" + side, res["LensWhite"])
cp.badge(d, "230 E", (0.27, YR, 0.865), (0, 1, 0), height=0.032, mat_name="Chrome")
bc = Vector((0.0, YR + 0.004, 0.875))
d.torus(bc, (0, 1, 0), 0.036, 0.0032, "Chrome", 20, 6)
for a in (90, 210, 330):
    t = math.radians(a)
    d.bar(bc, bc + Vector((math.cos(t), 0, math.sin(t))) * 0.035, 0.007, 0.004, "Chrome", (0, 1, 0))
for x in (0.50, 0.575):
    cp.exhaust_tip(d, (x, YR + 0.045, 0.262), r=0.024, length=0.18)

# --- flanks (built for the car's left, mirrored)
L = Geo()
cp.side_strip(L, S0, [(-1.00, 0.465), (1.00, 0.465)], cp.rounded_rect(0.014, 0.050, 0.004), "Trim", lift=0.004)
cp.side_strip(L, S0, [(-1.00, 0.465), (1.00, 0.465)], cp.rounded_rect(0.008, 0.010, 0.002), "Chrome", lift=0.012)
cp.door_handle(L, S0, 0.085, 0.80, 1, 0.19, "grip")
cp.door_handle(L, S0, 1.12, 0.80, 1, 0.19, "grip")
LIP = [(-0.004, -0.035), (-0.004, 0.004), (0.003, 0.006), (0.014, 0.005), (0.018, 0.0), (0.018, -0.008)]
cp.arch_lip(L, S0, -WB, WR, ARCH, LIP, "CarPaint", a0=18.0, a1=162.0, n=20, sides=(1,))
cp.arch_lip(L, S0, WB, WR, ARCH, LIP, "CarPaint", a0=18.0, a1=162.0, n=20, sides=(1,))
cp.side_mirror(L, (0.795, -0.60, 0.985), 1, w=0.148, h=0.11, d=0.10, arm=0.005, mat_name="CarPaint", r=0.03)
d.both(L)
L.bm.free()

cp.wiper(d, SG, (0.0, -0.800), (-0.34, -0.745), blade=0.60)
cp.antenna(d, (0.70, 2.12, S0.z(0.70, 2.12)), h=0.50, lean=(0.0, 0.30))

rig = cp.lamp_rig(root, lamps)
d.to_object("body_details", body)

# ------------------------------------------------------------------ cabin
it = Geo()
cp.dashboard(it, -0.82, -0.50, 0.93, 0.725, 0.56, cluster_x=0.36)
cp.steering_wheel(it, (0.36, -0.29, 0.915), tilt=22.0, r=0.195, spokes=4, column=0.24)
for sx in (1, -1):
    cp.seat(it, sx * 0.36, -0.15, 0.56, w=0.50, cushion=0.48, back_h=0.60, recline=15.0)
cp.seat(it, 0.0, 0.66, 0.56, w=0.90, cushion=0.46, back_h=0.52, recline=20.0, bench=True)
it.rbox((-0.09, -0.52, 0.33), (0.09, 0.42, 0.52), "Dash", 0.03)
cp.gear_lever(it, 0.0, -0.20, 0.52, h=0.13)
it.rbox((-0.66, 1.30, 0.895), (0.66, 1.68, 0.925), "Interior", 0.01)
cp.rearview_mirror(it, (0.0, -0.335, 1.335))
it.to_object("body_interior", body)

# ------------------------------------------------------------------ underside
u = Geo()
u.tube([(0.24, -1.10, 0.165), (0.26, -0.2, 0.160), (0.26, 0.75, 0.160)], 0.028, "Exhaust", 8)
u.rbox((0.16, 0.75, 0.105), (0.38, 1.20, 0.195), "Exhaust", 0.04)
u.tube([(0.30, 1.20, 0.160), (0.42, 1.75, 0.180), (0.52, 1.95, 0.20)], 0.026, "Exhaust", 8)
u.rbox((0.30, 1.92, 0.150), (0.74, 2.30, 0.250), "Exhaust", 0.05)                                    # rear silencer
u.cyl((0.0, -0.55, 0.165), (0.0, 1.30, 0.175), 0.032, "Chassis", 10)                                 # prop shaft
u.ball((0.0, WB, 0.20), 0.095, "Chassis", 12, 6)                                                     # differential
for sx in (1, -1):
    u.cyl((sx * 0.08, WB, 0.21), (sx * 0.68, WB, WR), 0.022, "Chassis", 8)                           # half shaft
    u.cyl((sx * 0.47, WB - 0.16, 0.22), (sx * 0.66, WB, WR - 0.08), 0.025, "Chassis", 8)             # trailing link
    u.cyl((sx * 0.47, -WB, 0.30), (sx * 0.66, -WB, WR), 0.020, "Chassis", 8)                         # track rod
    u.cyl((sx * 0.47, -WB + 0.12, 0.22), (sx * 0.66, -WB, WR - 0.09), 0.024, "Chassis", 8)           # lower arm
u.rbox((-0.52, -1.46, 0.135), (0.52, -1.34, 0.205), "Chassis", 0.02)                                 # front subframe
u.rbox((-0.15, -1.30, 0.115), (0.15, -0.90, 0.205), "Chassis", 0.03)                                 # sump
u.rbox((-0.12, -0.90, 0.130), (0.12, -0.50, 0.205), "Chassis", 0.04)                                 # gearbox
u.rbox((-0.34, 1.70, 0.130), (0.26, 2.28, 0.205), "Chassis", 0.05)                                   # spare wheel well
u.to_object("body_under", body)

# ------------------------------------------------------------------ wheels: fifteen-hole alloys
W = 0.196
RIM = 0.19
af = cw.flange_a(W)
wheel = dict(R=WR, W=W, rim_R=RIM, N=40, tyre=dict(grooves=3, bulge=0.010), disc=dict(r=0.125, a=af - 0.062),
             face=[dict(kind="disc", prof=[(af - 0.020, 0.0), (af - 0.020, 0.058), (af - 0.008, 0.10), (af - 0.005, RIM - 0.014)],
                        th=0.014, mat="Rim", wall="RimShade", holes=dict(n=15, shape="slot", r=0.150, len=0.034, wid=0.017)),
                   dict(kind="cap", r=0.036, a=af - 0.020, h=0.007, mat="Rim", shape="flat", badge=("Chrome", 0.022)),
                   dict(kind="lugs", n=5, r=0.056, a=af - 0.022, mat="RimShade", size=0.009, h=0.010)])
cw.add_wheels(root, wheel, wheel, TRACK, TRACK, -WB, WB)

# ------------------------------------------------------------------ z-fighting, checks, report, save
cp.finish(root, rig, NAME, OUT)
