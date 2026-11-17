"""
Lada Niva 3-door (VAZ-2121 / 21213, reference: a/b/c/d.jpeg), built procedurally for Unity (ARABA_MODELI_TEKNIK.md)
with the shared parts of carparts.py / carwheels.py:

  blender -b --python gen_lada_niva.py -- <out .blend>

Blender: Z up, front -Y, car's left +X, metres, ground Z=0. Root empty "lada-niva" -> body (painted shell, hollowed
cabin, wheel wells, shut lines), body_cabin, body_glass_*, body_details, body_interior, body_under, 4 wheel-*,
LampRig (Headlight, Brake, TurnFront, TurnRear, Reverse). Export with export_realcar.py.
"""
import bpy, bmesh, math, sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import carparts as cp
import carwheels as cw
from carparts import Geo, lerp, lin, tab, clamp
from mathutils import Vector

NAME = "lada-niva"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None

cp.reset()
cp.materials(CarPaint=((0.50, 0.62, 0.78), 0.35, 0.30),
             Seat=((0.26, 0.17, 0.10), 0.0, 0.70))               # brown vinyl

# ------------------------------------------------------------------ dimensions (Niva: 3.74 x 1.68 x 1.64, wheelbase 2.20)
WB = 1.10
TRACK = 0.715
WR = 0.345
ARCH = 0.40
YF, YR = -1.76, 1.77        # vertical front / rear body faces
BELT = 1.10
BASE_W = 0.745
SLOPE = 0.279               # tumblehome: x shrinks 0.279 per metre of height

ZT = [(-1.76, 0.90), (-1.74, 0.95), (-0.70, 1.10), (1.74, 1.10), (1.77, 1.06)]                 # body top (centre)
CR = [(-1.76, 0.0), (-1.74, 0.02), (-1.20, 0.035), (-0.72, 0.02), (-0.70, 0.0), (1.77, 0.0)]  # bonnet crown
HW = [(-1.76, 0.76), (-1.74, 0.80), (-1.70, 0.83), (-1.60, 0.84), (1.60, 0.84), (1.70, 0.83), (1.75, 0.80), (1.77, 0.76)]
ZB = [(-1.76, 0.50), (-1.55, 0.50), (-1.30, 0.40), (-1.00, 0.33), (1.30, 0.33), (1.55, 0.46), (1.77, 0.46)]
BODY_Y = [-1.76, -1.74, -1.66, -1.50, -1.30, -1.05, -0.70, -0.35, 0.05, 0.45, 0.85, 1.20, 1.45, 1.62, 1.72, 1.75, 1.77]


def body_ring(y):
    """Half ring: floor, sill, the slab flank with its pressed line, the shoulder rolling onto bonnet / belt."""
    hw, zt, cr, zb = tab(HW, y), tab(ZT, y), tab(CR, y), tab(ZB, y)
    hwt = hw - 0.09
    h = zt - zb
    return [(0.0, y, zb), (hw - 0.12, y, zb), (hw - 0.03, y, zb + 0.02), (hw - 0.004, y, zb + 0.10), (hw, y, zb + 0.30 * h),
            (hw, y, zt - 0.14), (hw - 0.006, y, zt - 0.05), (hw - 0.035, y, zt - 0.008), (hwt, y, zt), (hwt * 0.5, y, zt + cr),
            (0.0, y, zt + cr)]


root = cp.empty(NAME)
tub = cp.loft([body_ring(y) for y in BODY_Y],
              lambda j, k: "Underbody" if j <= 1 else "CarPaint",
              lambda j, e: "CarPaint",
              crease=lambda j, k: {2: 0.5, 5: 0.45, 8: 0.6}.get(j, 0.0),
              ring_crease=lambda j, k: 0.85 if k in (0, len(BODY_Y) - 1) and j >= 2 else 0.0)
body = tub.to_object("body", root)
cp.subsurf(body, 2)
cp.boolean(body, cp.arch_cutter([(-WB, WR, ARCH), (WB, WR, ARCH)], 0.52, 1.10))
S0 = cp.Surf(body)

# cabin: footwells between the axles, the rear floor raised over the wheel wells
cp.cockpit(body, [(-0.655, 0.70, 0.45), (0.64, 0.70, 0.45), (0.66, 0.70, 0.78), (1.66, 0.69, 0.78)])
# shut lines: doors, the clamshell bonnet (along the wings and across the scuttle), tailgate, filler flap
cp.cut_grooves(body, S0, [('side', cp.fillet([(-0.58, 1.085), (-0.58, 0.435), (0.42, 0.435), (0.42, 1.085)], 0.04, 3), (1, -1)),
                          ('top', [(-0.74, -0.715), (0.74, -0.715)], (1,)),
                          ('rear', cp.fillet([(0.585, 1.085), (0.585, 0.585), (-0.585, 0.585), (-0.585, 1.085)], 0.04, 3), (1,)),
                          ('side', [(1.50 + 0.062 * math.cos(a), 0.93 + 0.062 * math.sin(a)) for a in lin(0, 2 * math.pi, 17)[:-1]], (-1,), True)], batch=4)
cp.cut_grooves(body, S0, [('side', [(-1.745, 0.868), (-0.725, 1.022)], (1, -1))])
cp.tidy(body, 38)
print("body polys", len(body.data.polygons), [m.name for m in body.data.materials])

# ------------------------------------------------------------------ greenhouse
CAB_ZT = [(-0.70, 1.112), (-0.60, 1.21), (-0.50, 1.31), (-0.40, 1.42), (-0.34, 1.50), (-0.28, 1.56), (-0.22, 1.60),
          (-0.10, 1.616), (1.30, 1.616), (1.36, 1.60), (1.42, 1.575), (1.50, 1.46), (1.58, 1.34), (1.66, 1.22),
          (1.72, 1.14), (1.74, 1.112)]
CY = [-0.70, -0.60, -0.48, -0.36, -0.26, -0.12, 0.10, 0.36, 0.44, 0.66, 0.90, 1.22, 1.32, 1.42, 1.52, 1.62, 1.72, 1.74]


def cab_station(y):
    zt = tab(CAB_ZT, y)
    bw = min(BASE_W, tab(HW, y) - 0.095)
    xt = bw - SLOPE * (zt - 0.085 * clamp((zt - BELT) / 0.30, 0.04, 1.0) - BELT) - 0.024
    return cp.cab_ring(y, BELT, zt, bw, xt, crown=0.012, mid=0.0)


def cab_mat(j, k):
    ym = 0.5 * (CY[k] + CY[k + 1])
    if j in (6, 7, 8) and (ym < -0.26 or ym > 1.42):           # windscreen, tailgate glass
        return "Glass"
    if j in (2, 3) and (-0.26 < ym < 0.36 or 0.44 < ym < 1.22):  # door glass, rear side window
        return "Glass"
    return "CarPaint"


cabin, panes = cp.greenhouse(body, [cab_station(y) for y in CY], cab_mat, S0, frames=(("Rubber", 0.020, -0.004),))
print("panes", [p.name for p in panes])
SC = cp.Surf(cabin)
SG = cp.Surf(body, cabin, *panes)

# ------------------------------------------------------------------ details
d = Geo()
lamps = {}


def lamp_faces(name, faces):
    lamps.setdefault(name, []).extend(faces)


# bumpers: bright bars with black corner caps, a rubber strip and two overriders
for sign, yc in ((-1, YF - 0.060), (1, YR + 0.055)):
    d.sweep(cp.bumper_path(0.795, yc, 0.15, 0.05, sign, 0.485), cp.rounded_rect(0.09, 0.15, 0.022, 3), "Chrome", up=(0, 0, 1))
    y0, y1 = sorted((yc + sign * 0.049, yc - sign * 0.16))
    for m in (False, True):
        d.rbox((0.735, y0, 0.403), (0.868, y1, 0.567), "Trim", 0.03, mirror=m)
        d.rbox((0.295, yc + sign * 0.03, 0.40), (0.355, yc + sign * 0.0495, 0.575), "Rubber", 0.012, mirror=m)
    ys = sorted((yc + sign * 0.040, yc + sign * 0.0485))
    for x0, x1 in ((0.36, 0.72), (-0.29, 0.29), (-0.72, -0.36)):
        d.box((x0, ys[0], 0.470), (x1, ys[1], 0.500), "Rubber")

# --- front: the dark panel with the grille and the round lamps, the eyebrow lamps over them
d.prism(cp.rounded_rect(1.50, 0.235, 0.03, 3), "Trim", (0.0, YF + 0.004, 0.705), (1, 0, 0), (0, 0, 1), 0.016)
d.sweep([(u, YF - 0.010, 0.705 + v) for u, v in cp.rounded_rect(1.50, 0.235, 0.03, 3)], cp.rounded_rect(0.014, 0.020, 0.004, 1), "Chrome",
        up=(0, -1, 0), closed=True)
for i in range(6):
    z = 0.622 + i * 0.033
    d.box((-0.44, YF - 0.0195, z - 0.0045), (0.44, YF - 0.008, z + 0.0045), "ChromeDark")
for x in (-0.30, -0.15, 0.0, 0.15, 0.30):
    d.box((x - 0.004, YF - 0.0165, 0.615), (x + 0.004, YF - 0.0045, 0.795), "ChromeDark")
d.prism(cp.circle(0.052, 14), "Chrome", (0.0, YF - 0.012, 0.7045), (1, 0, 0), (0, 0, 1), 0.012, bevel=0.003)
for m in (False, True):
    side = "R" if m else "L"
    lamp_faces("Headlight_" + side, cp.round_lamp(d, (0.60, YF - 0.016, 0.705), 0.078, (0, -1, 0), bezel_w=0.014, back=0.012, mirror=m))
    res = cp.rect_lamp(d, (0.60, YF, 0.89), 0.27, 0.070, (0, -1, 0), parts=(("LensClear", 0.46), ("LensAmber", 0.54)), frame="Trim",
                       frame_w=0.010, proud=0.012, depth=0.012, bulge=0.004, mirror=m)
    lamp_faces("TurnFront_" + side, res["LensAmber"])

# --- rear: the tall lamp clusters, badges, lock
ROWS = [("LensRed", 0.27), ("LensAmber", 0.24), ("LensWhite", 0.225), ("LensRed", 0.265)]
for m in (False, True):
    side = "R" if m else "L"
    res = cp.rect_lamp(d, (0.66, YR, 0.79), 0.11, 0.31, (0, 1, 0), parts=(("LensRed", 1),), rows=ROWS, frame="Trim", frame_w=0.010,
                       proud=0.012, depth=0.012, bulge=0.004, mirror=m)
    lamp_faces("Brake_" + side, res["LensRed"])
    lamp_faces("TurnRear_" + side, res["LensAmber"])
    lamp_faces("Reverse_" + side, res["LensWhite"])
cp.badge(d, "LADA", (0.36, YR, 0.955), (0, 1, 0), height=0.038, mat_name="Chrome")
cp.badge(d, "NIVA", (-0.37, YR, 0.955), (0, 1, 0), height=0.038, mat_name="Chrome")
d.rbox((-0.07, YR - 0.004, 0.985), (0.07, YR + 0.022, 1.025), "Trim", 0.008)
cp.exhaust_tip(d, (-0.45, YR + 0.07, 0.36), r=0.026, length=0.25)
cp.badge(d, "NIVA", (S0.x(-1.32, 0.80) + 0.001, -1.32, 0.80), (1, 0, 0), height=0.034, mat_name="Chrome")
cp.badge(d, "NIVA", (-S0.x(-1.32, 0.80) - 0.001, -1.32, 0.80), (-1, 0, 0), height=0.034, mat_name="Chrome")

# --- flanks (built for the car's left, mirrored)
L = Geo()
cp.side_strip(L, S0, [(-0.62, 0.38), (0.62, 0.38)], cp.rounded_rect(0.016, 0.085, 0.006), "Trim", lift=0.004)
cp.door_handle(L, S0, 0.28, 0.985, 1, 0.16, "bar")
FLARE = [(-0.005, -0.040), (-0.005, 0.010), (0.006, 0.0135), (0.034, 0.012), (0.042, 0.0), (0.042, -0.008)]
cp.arch_lip(L, S0, -WB, WR, ARCH, FLARE, "CarPaint", sides=(1,))
cp.arch_lip(L, S0, WB, WR, ARCH, FLARE, "CarPaint", sides=(1,))
cp.side_mirror(L, (0.76, -0.41, 1.13), 1, w=0.125, h=0.15, d=0.07, arm=0.025, mat_name="Trim", r=0.016)
L.rbox((0.64, -0.745, 0.18), (0.84, -0.725, 0.44), "Rubber", 0.006, 1)                 # mud flaps
L.rbox((0.60, 1.50, 0.18), (0.84, 1.52, 0.46), "Rubber", 0.006, 1)
cp.rect_lamp(L, (S0.x(-1.59, 0.89) + 0.001, -1.59, 0.89), 0.06, 0.035, (1, 0, 0), parts=(("LensAmber", 1),), frame="Trim", frame_w=0.005,
             proud=0.004, depth=0.02, bulge=0.003)
# rain gutter along the roof, the air outlets on the rear pillar, the dividers of the door and side glass
gut = []
for y in lin(-0.20, 1.36, 12):
    z = tab(CAB_ZT, y) - 0.050
    gut.append((SC.x(y, z) + 0.004, y, z))
L.sweep(gut, cp.rounded_rect(0.014, 0.012, 0.004), "Chrome", up=(0, 0, 1))
for z in (1.385, 1.430, 1.475):
    xx = SC.x(1.30, z)
    L.rbox((xx - 0.004, 1.255, z - 0.007), (xx + 0.007, 1.345, z + 0.007), "Trim", 0.003, 1)
L.sweep([(SG.x(-0.10, z) + 0.002, -0.10 - (z - 1.13) * 0.20, z) for z in lin(1.13, 1.49, 4)], cp.rounded_rect(0.006, 0.016, 0.002), "Rubber", up=(0, 1, 0))
L.sweep([(SG.x(0.83, z) + 0.002, 0.83, z) for z in lin(1.13, 1.50, 4)], cp.rounded_rect(0.006, 0.018, 0.002), "Rubber", up=(0, 1, 0))
d.both(L)
L.bm.free()

# scuttle louvres, wipers (two in front, one on the tailgate), aerial
for sx in (1, -1):
    rows = [[(sx * x, y, S0.z(sx * x, y) + 0.003) for x in lin(0.05, 0.62, 9)] for y in lin(-0.86, -0.765, 4)]
    d.grid(rows, "GrilleDark", (0, 0, 1), smooth=False)
    for yy in (-0.845, -0.812, -0.779):
        d.bar((sx * 0.06, yy, S0.z(sx * 0.06, yy) + 0.0065), (sx * 0.61, yy, S0.z(sx * 0.61, yy) + 0.0065), 0.014, 0.004, "CarPaint")
cp.wiper(d, SG, (0.50, -0.655), (0.17, -0.615), blade=0.40)
cp.wiper(d, SG, (-0.08, -0.655), (-0.41, -0.615), blade=0.40)
cp.wiper(d, SG, (0.0, 1.665), (-0.26, 1.64), blade=0.36)
cp.antenna(d, (-0.70, -0.78, S0.z(-0.70, -0.78)), h=0.55, lean=(0.0, 0.2))

rig = cp.lamp_rig(root, lamps)
d.to_object("body_details", body)

# ------------------------------------------------------------------ cabin: plain dash, thin wheel, three levers
it = Geo()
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

# ------------------------------------------------------------------ underside: four-wheel drive
u = Geo()
u.rbox((-0.16, -0.30, 0.215), (0.16, 0.08, 0.325), "Chassis", 0.04)                                   # transfer case
u.cyl((0.0, -0.30, 0.265), (0.0, -0.98, 0.255), 0.028, "Chassis", 8)                                  # front prop shaft
u.cyl((0.0, 0.08, 0.265), (0.0, 0.98, 0.265), 0.030, "Chassis", 8)                                    # rear prop shaft
u.ball((0.06, -WB, 0.265), 0.105, "Chassis", 12, 6)                                                   # front differential
u.ball((0.0, WB, 0.270), 0.115, "Chassis", 12, 6)                                                     # rear axle
u.cyl((-0.50, WB, 0.270), (0.50, WB, 0.270), 0.042, "Chassis", 10)
for sx in (1, -1):
    u.cyl((sx * 0.49, WB, 0.30), (sx * 0.64, WB, WR), 0.040, "Chassis", 8)
    u.cyl((sx * 0.15, -WB, 0.27), (sx * 0.64, -WB, WR), 0.022, "Chassis", 8)                          # half shaft
    u.cyl((sx * 0.49, -WB + 0.14, 0.33), (sx * 0.63, -WB, WR - 0.10), 0.024, "Chassis", 8)            # lower arm
    u.rbox((sx * 0.40, -1.60, 0.36), (sx * 0.46, 1.62, 0.42), "Chassis", 0.01)                        # chassis rail
u.rbox((-0.16, -1.02, 0.235), (0.16, -0.62, 0.34), "Chassis", 0.03)                                   # sump
u.tube([(-0.26, -0.80, 0.30), (-0.30, 0.0, 0.265), (-0.30, 0.70, 0.265)], 0.026, "Exhaust", 8)
u.rbox((-0.42, 0.70, 0.205), (-0.20, 1.18, 0.300), "Exhaust", 0.04)
u.tube([(-0.32, 1.18, 0.27), (-0.45, 1.50, 0.36), (-0.45, YR - 0.10, 0.36)], 0.024, "Exhaust", 8)
u.rbox((0.06, 1.25, 0.30), (0.50, 1.70, 0.44), "Chassis", 0.04)                                       # tank
u.to_object("body_under", body)

# ------------------------------------------------------------------ wheels: steel wheels, block tyres
W = 0.185
RIM = 0.2032
af = cw.flange_a(W)
wheel = dict(R=WR, W=W, rim_R=RIM, N=48, tyre=dict(grooves=2, groove_w=0.016, groove_d=0.009, blocks=0.007, bulge=0.012),
             face=[dict(kind="disc", prof=[(af - 0.012, 0.045), (af - 0.012, 0.082), (af - 0.034, 0.105), (af - 0.034, 0.150), (af - 0.014, RIM - 0.014)],
                        th=0.006, mat="Rim", wall="RimDark", holes=dict(n=8, shape="trap", r0=0.110, r1=0.147, w0=0.015, w1=0.022, fillet=0.006)),
                   dict(kind="cap", r=0.050, a=af - 0.012, h=0.030, mat="Chrome"),
                   dict(kind="lugs", n=5, r=0.066, a=af - 0.014, mat="RimShade")])
cw.add_wheels(root, wheel, wheel, TRACK, TRACK, -WB, WB)

# ------------------------------------------------------------------ z-fighting, checks, report, save
cp.finish(root, rig, NAME, OUT)
