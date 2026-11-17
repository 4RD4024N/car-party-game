"""
Lancia Delta HF Integrale (Evoluzione), built procedurally for Unity (ARABA_MODELI_TEKNIK.md) with the shared parts
of carparts.py / carwheels.py:

  blender -b --python gen_lancia_delta_integrale.py -- <out .blend>

Blender: Z up, front -Y, car's left +X, metres, ground Z=0. Root empty "lancia-delta-integrale" -> body (painted
shell with the bumpers and the blistered wings, hollowed cabin, wheel wells, intakes and bonnet louvres cut in, shut
lines), body_cabin, body_glass_*, body_details, body_interior, body_under, 4 wheel-*, LampRig.
Export with export_realcar.py.
"""
import bpy, bmesh, math, sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import carparts as cp
import carwheels as cw
from carparts import Geo, lerp, lin, tab, clamp
from mathutils import Vector

NAME = "lancia-delta-integrale"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None

cp.reset()
cp.materials(CarPaint=((0.21, 0.33, 0.48), 0.35, 0.30),
             Seat=((0.15, 0.19, 0.17), 0.0, 0.80),                # grey-green alcantara
             GrilleRed=((0.55, 0.02, 0.03), 0.0, 0.40),
             Badge=((0.03, 0.07, 0.20), 0.3, 0.40),               # the blue shield
             BadgeGold=((0.90, 0.62, 0.05), 0.5, 0.30))           # HF

# ------------------------------------------------------------------ dimensions
WB = 1.245              # wheelbase 2.49
TRACK = 0.750
WR = 0.305              # 205/50 R15
ARCH = 0.375
ZB = 0.17
YF, YB, YR, YB2 = -1.860, -1.950, 1.870, 1.950     # front face / front bumper face / rear face / rear bumper face
BELT = 0.925

# ------------------------------------------------------------------ lower body: y, top z, half width, crown
TUB = [
    (-1.950, 0.460, 0.850, 0.000),
    (-1.905, 0.470, 0.885, 0.000),
    (-1.865, 0.470, 0.890, 0.000),
    (-1.852, 0.655, 0.885, 0.004),
    (-1.700, 0.692, 0.890, 0.010),
    (-1.400, 0.765, 0.890, 0.018),
    (-1.100, 0.838, 0.885, 0.022),
    (-0.880, 0.892, 0.870, 0.020),
    (-0.730, 0.925, 0.835, 0.010),
    (-0.300, 0.925, 0.832, 0.000),
    (0.300, 0.925, 0.832, 0.000),
    (0.730, 0.925, 0.835, 0.000),
    (0.880, 0.930, 0.870, 0.000),
    (1.100, 0.940, 0.885, 0.000),
    (1.500, 0.940, 0.890, 0.006),
    (1.800, 0.950, 0.890, 0.008),
    (1.865, 0.945, 0.885, 0.006),
    (1.875, 0.545, 0.885, 0.003),
    (1.915, 0.530, 0.870, 0.000),
    (1.950, 0.520, 0.835, 0.000),
]
STEP = (2, 3, 16, 17)       # the stations either side of the bumpers' shelves


def tub_half(y, zt, W, c):
    h = zt - ZB
    return [(0.0, y, ZB), (0.80 * W, y, ZB), (0.955 * W, y, ZB + 0.06 * h), (0.995 * W, y, ZB + 0.20 * h), (W, y, ZB + 0.36 * h),
            (W, y, ZB + 0.72 * h), (0.985 * W, y, zt - 0.06 * min(1.0, h / 0.5)), (0.955 * W, y, zt - 0.015), (0.90 * W, y, zt),
            (0.50 * W, y, zt + 0.5 * c), (0.0, y, zt + c)]


root = cp.empty(NAME)
tub = cp.loft([tub_half(*t) for t in TUB],
              lambda j, k: "Underbody" if j == 0 else "CarPaint",
              lambda j, e: "CarPaint",
              crease=lambda j, k: {2: 0.4, 6: 0.45, 8: 0.6}.get(j, 0.0),
              ring_crease=lambda j, k: (0.85 if k in (0, len(TUB) - 1) else 0.7 if k in STEP else 0.0) if j >= 1 else 0.0)
body = tub.to_object("body", root)
cp.subsurf(body, 2)
cp.boolean(body, cp.arch_cutter([(-WB, WR, ARCH), (WB, WR, ARCH)], 0.50, 1.10))
S0 = cp.Surf(body)

cp.cockpit(body, [(-0.66, 0.705, 0.30), (0.84, 0.705, 0.30), (0.86, 0.47, 0.30), (1.28, 0.47, 0.30), (1.30, 0.70, 0.70), (1.74, 0.69, 0.70)])
# the bumper's intakes and brake ducts
rc = Geo()
rc.box((-0.39, YB - 0.3, 0.31), (0.39, YB + 0.055, 0.43), "GrilleDark")
rc.box((-0.39, YB - 0.3, 0.185), (0.39, YB + 0.055, 0.285), "GrilleDark")
for sx in (1, -1):
    rc.box((sx * 0.43, YB - 0.3, 0.35), (sx * 0.645, YB + 0.05, 0.43), "GrilleDark")
cp.boolean(body, rc.to_object("cutter"))
# bonnet louvres (cut through as slots)
slots = []
for y in lin(-1.50, -1.32, 5):
    slots.append(('top', [(0.06, y), (0.36, y)], (1, -1)))
for y in lin(-1.60, -1.52, 3):
    slots.append(('top', [(0.535, y), (0.665, y)], (1, -1)))
cp.cut_grooves(body, S0, slots, width=0.016, depth=0.014, batch=len(slots))
# shut lines: doors, bonnet, tailgate, filler flap
cp.cut_grooves(body, S0, [('side', cp.fillet([(-0.73, 0.905), (-0.73, 0.305), (0.86, 0.305)], 0.04, 3), (1, -1)),
                          ('top', cp.fillet([(0.72, -1.845), (0.72, -0.765), (-0.72, -0.765), (-0.72, -1.845)], 0.05, 3), (1,)),
                          ('rear', cp.fillet([(0.615, 0.93), (0.615, 0.565), (-0.615, 0.565), (-0.615, 0.93)], 0.04, 3), (1,)),
                          ('side', cp.fillet([(1.63, 0.76), (1.75, 0.76), (1.75, 0.87), (1.63, 0.87)], 0.02, 3, closed=True), (-1,), True)], batch=4)
cp.cut_grooves(body, S0, [('side', [(0.28, 0.905), (0.28, 0.31)], (1, -1)), ('side', [(1.23, 0.905), (1.23, 0.66)], (1, -1))], batch=2)
cp.tidy(body, 38)
print("body polys", len(body.data.polygons), [m.name for m in body.data.materials])

# ------------------------------------------------------------------ greenhouse: y, roof z, half width at belt, at roof
CAB = [
    (-0.730, 0.940, 0.748, 0.725),
    (-0.620, 1.052, 0.748, 0.690),
    (-0.500, 1.175, 0.748, 0.655),
    (-0.400, 1.277, 0.748, 0.625),
    (-0.310, 1.352, 0.748, 0.605),
    (-0.220, 1.375, 0.748, 0.600),
    (0.270, 1.382, 0.748, 0.598),
    (0.340, 1.382, 0.748, 0.597),
    (0.900, 1.381, 0.748, 0.592),
    (0.950, 1.380, 0.748, 0.590),
    (1.100, 1.377, 0.748, 0.588),
    (1.220, 1.362, 0.748, 0.585),
    (1.350, 1.272, 0.748, 0.600),
    (1.550, 1.150, 0.748, 0.640),
    (1.750, 1.030, 0.748, 0.690),
    (1.800, 0.995, 0.748, 0.710),
]
CY = [-0.73, -0.62, -0.50, -0.40, -0.31, -0.22, 0.02, 0.27, 0.34, 0.62, 0.90, 0.95, 1.22, 1.35, 1.55, 1.75, 1.80]


def cab_mat(j, k):
    ym = 0.5 * (CY[k] + CY[k + 1])
    if j in (6, 7, 8) and (ym < -0.31 or ym > 1.22):           # windscreen, tailgate glass
        return "Glass"
    if j in (2, 3):
        if -0.50 < ym < 0.27 or 0.34 < ym < 0.90 or 0.95 < ym < 1.22:      # front door, rear door, quarter light
            return "Glass"
        if 0.27 < ym < 0.34 or 0.90 < ym < 0.95:               # the black pillars between them
            return "Trim"
    return "CarPaint"


def cab_station(y):
    zr, hb, hr = cp.row(CAB, y)
    return cp.cab_ring(y, BELT, zr, hb, hr, crown=0.022)


cabin, panes = cp.greenhouse(body, [cab_station(y) for y in CY], cab_mat, S0, frames=(("Trim", 0.018, -0.004),))
print("panes", [p.name for p in panes])
SC = cp.Surf(cabin)
SG = cp.Surf(body, cabin, *panes)

# ------------------------------------------------------------------ details
d = Geo()
lamps = {}


def lamp_faces(name, faces):
    lamps.setdefault(name, []).extend(faces)


# --- front: the grille with its red line and the shield, four round lamps in black panels
cp.framed_grille(d, (0.0, YF, 0.565), 0.78, 0.15, -1, frame="Chrome", frame_w=0.014, depth=0.03, proud=0.016, r=0.012, n_h=5, n_v=11,
                 bar=0.005, bar_mat="ChromeDark")
d.sweep([(u, YF - 0.012, 0.565 + v) for u, v in cp.rounded_rect(0.742, 0.112, 0.008, 2)], cp.rounded_rect(0.006, 0.010, 0.002, 1), "GrilleRed",
        up=(0, -1, 0), closed=True)
d.prism([(-0.034, 0.03), (0.034, 0.03), (0.034, -0.012), (0.0, -0.042), (-0.034, -0.012)], "Badge", (0.0, YF - 0.012, 0.572), (1, 0, 0), (0, 0, 1),
        0.012, bevel=0.003)
cp.badge(d, "HF", (-0.26, YF - 0.010, 0.565), (0, -1, 0), height=0.045, mat_name="BadgeGold", depth=0.006)
for m in (False, True):
    side = "R" if m else "L"
    d.prism(cp.rounded_rect(0.335, 0.176, 0.02, 3), "Trim", (0.575, YF + 0.004, 0.566), (1, 0, 0), (0, 0, 1), 0.010, matrix=None, mirror=m)
    lamp_faces("Headlight_" + side, cp.round_lamp(d, (0.662, YF - 0.010, 0.568), 0.074, (0, -1, 0), bezel_w=0.009, proud=0.008, back=0.012, mirror=m))
    lamp_faces("Headlight_" + side, cp.round_lamp(d, (0.497, YF - 0.010, 0.568), 0.062, (0, -1, 0), bezel_w=0.009, proud=0.008, back=0.012, mirror=m))
    res = cp.rect_lamp(d, (0.73, YB, 0.39), 0.135, 0.075, (0, -1, 0), parts=(("LensAmber", 1),), frame="Trim", frame_w=0.006, proud=0.004,
                       depth=0.02, bulge=0.003, mirror=m)
    lamp_faces("TurnFront_" + side, res["LensAmber"])
    cp.rect_lamp(d, (0.615, YB, 0.25), 0.12, 0.072, (0, -1, 0), parts=(("LensClear", 1),) * 3, frame="Trim", frame_w=0.008, proud=0.004,
                 depth=0.02, bulge=0.003, mirror=m, bed="LensDeep")
# mesh in the intakes
cp.grille_bars(d, (-0.385, 0.315), (0.385, 0.425), (YB + 0.03, -1), n_h=3, n_v=13, bar=0.004, mat_name="ChromeDark", depth=0.02)
cp.grille_bars(d, (-0.385, 0.19), (0.385, 0.28), (YB + 0.03, -1), n_h=2, n_v=13, bar=0.004, mat_name="ChromeDark", depth=0.02)

# --- rear: lamp clusters, lettering, the tail pipe on the right
ROWS = [("LensRed", 0.29), ("LensAmber", 0.27), ("LensWhite", 0.19), ("LensRed", 0.25)]
for m in (False, True):
    side = "R" if m else "L"
    res = cp.rect_lamp(d, (0.7075, YR, 0.69), 0.135, 0.26, (0, 1, 0), parts=(("LensRed", 1),), rows=ROWS, frame="Trim", frame_w=0.008,
                       proud=0.010, depth=0.012, bulge=0.004, mirror=m)
    lamp_faces("Brake_" + side, res["LensRed"])
    lamp_faces("TurnRear_" + side, res["LensAmber"])
    lamp_faces("Reverse_" + side, res["LensWhite"])
cp.badge(d, "DELTA", (0.36, YR, 0.865), (0, 1, 0), height=0.032, mat_name="Chrome")
cp.badge(d, "HF", (-0.24, YR, 0.865), (0, 1, 0), height=0.036, mat_name="BadgeGold")
cp.badge(d, "integrale", (-0.42, YR, 0.865), (0, 1, 0), height=0.030, mat_name="Chrome")
d.box((-0.80, YB2 - 0.004, 0.185), (0.80, YB2 + 0.0045, 0.262), "Trim")
cp.exhaust_tip(d, (-0.595, YB2 + 0.012, 0.215), r=0.036, length=0.20)
# roof spoiler over the tailgate
d.prism([(1.16, 1.362), (1.30, 1.368), (1.50, 1.380), (1.62, 1.388), (1.62, 1.402), (1.52, 1.408), (1.30, 1.398), (1.16, 1.375)], "CarPaint",
        (-0.52, 0.0, 0.0), (0, 1, 0), (0, 0, 1), 1.04)
for m in (False, True):
    d.rbox((0.50, 1.15, 1.300), (0.53, 1.63, 1.412), "CarPaint", 0.008, 1, mirror=m)

# --- flanks (built for the car's left, mirrored)
L = Geo()
cp.side_strip(L, S0, [(-0.72, 0.50), (0.84, 0.50)], cp.rounded_rect(0.010, 0.030, 0.003), "Trim", lift=0.003)
cp.door_handle(L, S0, 0.13, 0.815, 1, 0.16, "flap", mat_name="ChromeDark")
cp.door_handle(L, S0, 1.10, 0.815, 1, 0.16, "flap", mat_name="ChromeDark")
LIP = [(-0.004, -0.035), (-0.004, 0.003), (0.003, 0.0045), (0.016, 0.004), (0.020, 0.0), (0.020, -0.008)]
cp.arch_lip(L, S0, -WB, WR, ARCH, LIP, "CarPaint", a0=5.0, a1=175.0, n=22, sides=(1,))
cp.arch_lip(L, S0, WB, WR, ARCH, LIP, "CarPaint", a0=5.0, a1=175.0, n=22, sides=(1,))
cp.side_mirror(L, (0.745, -0.51, 0.965), 1, w=0.125, h=0.10, d=0.085, arm=0.035, mat_name="CarPaint", r=0.022)
cp.rect_lamp(L, (S0.x(-0.86, 0.78) + 0.001, -0.86, 0.78), 0.07, 0.03, (1, 0, 0), parts=(("LensAmber", 1),), frame="Trim", frame_w=0.004,
             proud=0.004, depth=0.02, bulge=0.003)
d.both(L)
L.bm.free()

cp.wiper(d, SG, (0.52, -0.685), (0.18, -0.645), blade=0.42)
cp.wiper(d, SG, (-0.10, -0.685), (-0.44, -0.645), blade=0.42)
cp.wiper(d, SG, (0.0, 1.725), (-0.26, 1.705), blade=0.34)
cp.antenna(d, (0.0, -0.16, SC.z(0.0, -0.16)), h=0.42, lean=(0.0, 0.9))

rig = cp.lamp_rig(root, lamps)
d.to_object("body_details", body)

# ------------------------------------------------------------------ cabin
it = Geo()
cp.dashboard(it, -0.65, -0.37, 0.90, 0.69, 0.52, cluster_x=0.36)
cp.steering_wheel(it, (0.36, -0.17, 0.875), tilt=20.0, r=0.175, spokes=3, column=0.22)
for sx in (1, -1):
    cp.seat(it, sx * 0.36, -0.03, 0.50, w=0.50, cushion=0.46, back_h=0.62, recline=14.0, bolster=0.045)
cp.seat(it, 0.0, 0.70, 0.52, w=0.92, cushion=0.42, back_h=0.50, recline=18.0, bench=True)
it.rbox((-0.08, -0.40, 0.29), (0.08, 0.45, 0.46), "Dash", 0.03)
cp.gear_lever(it, 0.0, -0.08, 0.46, h=0.14)
cp.rearview_mirror(it, (0.0, -0.325, 1.315))
it.to_object("body_interior", body)

# ------------------------------------------------------------------ underside: transverse engine, drive to all four
u = Geo()
u.rbox((-0.36, -1.45, 0.105), (0.30, -1.05, 0.175), "Chassis", 0.03)                                  # sump / gearbox
u.cyl((0.0, -1.05, 0.14), (0.0, 1.12, 0.145), 0.028, "Chassis", 10)                                   # prop shaft
u.ball((0.0, WB, 0.175), 0.075, "Chassis", 12, 6)                                                     # rear differential
for sx in (1, -1):
    u.cyl((sx * 0.08, WB, 0.18), (sx * 0.66, WB, WR), 0.020, "Chassis", 8)
    u.cyl((sx * 0.47, WB - 0.15, 0.19), (sx * 0.65, WB, WR - 0.09), 0.024, "Chassis", 8)
    u.cyl((sx * 0.25, -WB, 0.17), (sx * 0.66, -WB, WR), 0.020, "Chassis", 8)
    u.cyl((sx * 0.47, -WB + 0.14, 0.19), (sx * 0.65, -WB, WR - 0.09), 0.024, "Chassis", 8)
u.tube([(-0.20, -1.05, 0.135), (-0.26, -0.3, 0.130), (-0.26, 0.55, 0.130)], 0.026, "Exhaust", 8)
u.rbox((-0.40, 0.55, 0.10), (-0.18, 1.02, 0.165), "Exhaust", 0.03)
u.tube([(-0.30, 1.02, 0.13), (-0.48, 1.45, 0.20), (-0.595, 1.70, 0.215), (-0.595, YB2 - 0.12, 0.215)], 0.026, "Exhaust", 8)
u.rbox((0.04, 1.36, 0.10), (0.56, 1.80, 0.165), "Chassis", 0.04)                                      # tank
u.to_object("body_under", body)

# ------------------------------------------------------------------ wheels: alloys with a ring of twelve holes
W = 0.20
RIM = 0.19
af = cw.flange_a(W)
wheel = dict(R=WR, W=W, rim_R=RIM, N=40, tyre=dict(grooves=3, bulge=0.009), disc=dict(r=0.128, a=af - 0.060),
             face=[dict(kind="disc", prof=[(af - 0.022, 0.0), (af - 0.022, 0.060), (af - 0.010, 0.095), (af - 0.006, RIM - 0.014)],
                        th=0.014, mat="Rim", wall="RimShade", holes=dict(n=12, shape="round", r=0.128, d=0.046, seg=10)),
                   dict(kind="cap", r=0.034, a=af - 0.022, h=0.008, mat="Rim", shape="flat", badge=("Badge", 0.022)),
                   dict(kind="lugs", n=4, r=0.054, a=af - 0.024, mat="RimShade", size=0.010, h=0.012, phase=45.0)])
cw.add_wheels(root, wheel, wheel, TRACK, TRACK, -WB, WB)

# ------------------------------------------------------------------ z-fighting, checks, report, save
cp.finish(root, rig, NAME, OUT)
