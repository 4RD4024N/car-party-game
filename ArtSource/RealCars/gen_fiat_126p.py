"""
Fiat 126p ("Serçe Mavi"), built procedurally for Unity (ARABA_MODELI_TEKNIK.md) with the shared parts of carparts.py /
carwheels.py, after the drawn views that came with the first model (rectangular lamps in black bezels with the amber
lamps under them, the triangular quarter light, the louvres on the rear wings and the engine lid, the amber-red-white
tail lamps, the dark panel between them):

  blender -b --python gen_fiat_126p.py -- <out .blend>

Blender: Z up, front -Y, car's left +X, metres, ground Z=0. Root empty "fiat-126p-mavi" -> body, body_cabin,
body_glass_*, body_details, body_interior, body_under, 4 wheel-*, LampRig. Export with export_realcar.py.
"""
import bpy, bmesh, math, sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import carparts as cp
import carwheels as cw
from carparts import Geo, lerp, lin, tab, clamp
from mathutils import Vector

NAME = "fiat-126p-mavi"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None

cp.reset()
cp.materials(CarPaint=((0.36, 0.52, 0.74), 0.20, 0.35),
             Seat=((0.34, 0.27, 0.19), 0.0, 0.70),               # beige vinyl
             BadgeRed=((0.55, 0.02, 0.02), 0.3, 0.4))

# ------------------------------------------------------------------ dimensions (as the first model: wheelbase 1.84)
WB = 0.92
TRACK = 0.61
WR = 0.255
ARCH = 0.30
BELT = 0.88

# ------------------------------------------------------------------ lower body: y, bottom z, top z, half width, crown
TUB = [
    (-1.350, 0.30, 0.700, 0.630, 0.000),
    (-1.330, 0.26, 0.735, 0.665, 0.004),
    (-1.220, 0.21, 0.765, 0.695, 0.010),
    (-0.950, 0.19, 0.815, 0.700, 0.014),
    (-0.740, 0.19, 0.865, 0.700, 0.010),
    (-0.450, 0.19, 0.880, 0.700, 0.000),
    (0.300, 0.19, 0.880, 0.700, 0.000),
    (0.950, 0.19, 0.885, 0.700, 0.000),
    (1.220, 0.20, 0.880, 0.695, 0.006),
    (1.360, 0.24, 0.790, 0.665, 0.006),
    (1.400, 0.27, 0.760, 0.645, 0.004),
    (1.420, 0.30, 0.740, 0.630, 0.002),
]


def tub_half(y, zb, zt, W, c):
    h = zt - zb
    return [(0.0, y, zb), (0.78 * W, y, zb), (0.95 * W, y, zb + 0.05 * h), (0.995 * W, y, zb + 0.18 * h), (W, y, zb + 0.42 * h),
            (W, y, zb + 0.70 * h), (0.99 * W, y, zt - 0.07), (0.955 * W, y, zt - 0.018), (0.90 * W, y, zt), (0.50 * W, y, zt + 0.5 * c),
            (0.0, y, zt + c)]


root = cp.empty(NAME)
tub = cp.loft([tub_half(*t) for t in TUB],
              lambda j, k: "Underbody" if j == 0 else "CarPaint",
              lambda j, e: "CarPaint",
              crease=lambda j, k: {2: 0.4, 5: 0.4, 8: 0.6}.get(j, 0.0),
              ring_crease=lambda j, k: 0.85 if k in (0, len(TUB) - 1) and j >= 1 else 0.0)
body = tub.to_object("body", root)
cp.subsurf(body, 2)
cp.boolean(body, cp.arch_cutter([(-WB, WR, ARCH), (WB, WR, ARCH)], 0.40, 0.90))
S0 = cp.Surf(body)
YF, YR = S0.yf(0.0, 0.50), S0.yr(0.0, 0.55)
print("nose y", round(YF, 4), "tail y", round(YR, 4))

# cabin: footwells between the front wheel wells, the back seat between the rear ones, the shelf over the engine
cp.cockpit(body, [(-0.72, 0.37, 0.30), (-0.61, 0.37, 0.30), (-0.60, 0.575, 0.30), (0.60, 0.575, 0.30), (0.62, 0.37, 0.30),
                  (0.90, 0.37, 0.30), (0.92, 0.55, 0.78), (1.18, 0.53, 0.78)])
# shut lines: doors, front lid, engine lid; the louvres on the rear wings and on the engine lid
cp.cut_grooves(body, S0, [('side', cp.fillet([(-0.52, 0.865), (-0.52, 0.27), (0.33, 0.27), (0.36, 0.865)], 0.03, 3), (1, -1)),
                          ('top', cp.fillet([(0.60, -1.30), (0.60, -0.80), (-0.60, -0.80), (-0.60, -1.30)], 0.04, 3, closed=True), (1,), True),
                          ('rear', cp.fillet([(0.39, 0.865), (0.39, 0.475), (-0.39, 0.475), (-0.39, 0.865)], 0.03, 3), (1,))], batch=3)
slots = [('side', [(1.02, z - 0.012), (1.19, z + 0.012)], (1, -1)) for z in lin(0.795, 0.862, 4)]
slots += [('rear', [(0.08, z), (0.36, z)], (1, -1)) for z in lin(0.772, 0.842, 5)]
cp.cut_grooves(body, S0, slots, width=0.011, depth=0.010, batch=len(slots))
cp.tidy(body, 38)
print("body polys", len(body.data.polygons), [m.name for m in body.data.materials])

# ------------------------------------------------------------------ greenhouse: y, roof z, half width at belt, at roof
CAB = [
    (-0.74, 0.90, 0.600, 0.585),
    (-0.62, 1.03, 0.610, 0.560),
    (-0.48, 1.17, 0.615, 0.530),
    (-0.36, 1.29, 0.620, 0.500),
    (-0.28, 1.34, 0.620, 0.490),
    (-0.15, 1.36, 0.620, 0.485),
    (0.75, 1.36, 0.620, 0.485),
    (0.90, 1.33, 0.615, 0.485),
    (1.00, 1.24, 0.610, 0.500),
    (1.12, 1.07, 0.600, 0.530),
    (1.22, 0.93, 0.590, 0.560),
    (1.25, 0.90, 0.585, 0.570),
]
CY = [-0.74, -0.62, -0.50, -0.40, -0.30, -0.15, 0.10, 0.31, 0.37, 0.62, 0.90, 0.98, 1.08, 1.18, 1.25]


def cab_mat(j, k):
    ym = 0.5 * (CY[k] + CY[k + 1])
    if j in (6, 7, 8) and (ym < -0.30 or ym > 0.90):           # windscreen, rear window
        return "Glass"
    if j in (2, 3) and (-0.50 < ym < 0.31 or 0.37 < ym < 0.90):  # quarter light and door glass, rear side window
        return "Glass"
    return "CarPaint"


def cab_station(y):
    zr, hb, hr = cp.row(CAB, y)
    return cp.cab_ring(y, BELT, zr, hb, hr, crown=0.016)


cabin, panes = cp.greenhouse(body, [cab_station(y) for y in CY], cab_mat, S0, frames=(("Rubber", 0.016, -0.004),))
print("panes", [p.name for p in panes])
SC = cp.Surf(cabin)
SG = cp.Surf(body, cabin, *panes)

# ------------------------------------------------------------------ details
d = Geo()
lamps = {}


def lamp_faces(name, faces):
    lamps.setdefault(name, []).extend(faces)


# bumpers: black bars round the corners
BUMP = cp.rounded_rect(0.07, 0.12, 0.022, 3)
d.sweep(cp.bumper_path(0.645, YF + 0.013, 0.14, 0.05, -1, 0.40), BUMP, "Trim", up=(0, 0, 1))
d.sweep(cp.bumper_path(0.645, YR + 0.005, 0.16, 0.05, 1, 0.395), BUMP, "Trim", up=(0, 0, 1))

# --- front: lamps in black bezels, the amber lamps under them, the badge
for m in (False, True):
    side = "R" if m else "L"
    res = cp.rect_lamp(d, (0.49, YF, 0.59), 0.19, 0.135, (0, -1, 0), parts=(("LensClear", 1),) * 4, frame="Trim", frame_w=0.013,
                       proud=0.010, depth=0.02, bulge=0.004, gap=0.004, mirror=m, bed="LensDeep")
    lamp_faces("Headlight_" + side, res["LensClear"])
    res = cp.rect_lamp(d, (0.49, YF, 0.478), 0.15, 0.048, (0, -1, 0), parts=(("LensAmber", 1),), frame="Trim", frame_w=0.006, proud=0.006,
                       depth=0.02, bulge=0.003, mirror=m)
    lamp_faces("TurnFront_" + side, res["LensAmber"])
d.prism(cp.circle(0.036, 14), "Chrome", (0.0, YF + 0.004, 0.61), (1, 0, 0), (0, 0, 1), 0.012, bevel=0.003)
d.prism(cp.circle(0.026, 12), "BadgeRed", (0.0, YF + 0.004, 0.61), (1, 0, 0), (0, 0, 1), 0.0155, back=False)

# --- rear: amber over red over white, the dark panel between the lamps with the lock above, lettering
ROWS = [("LensAmber", 0.30), ("LensRed", 0.40), ("LensWhite", 0.30)]
for m in (False, True):
    side = "R" if m else "L"
    yl = S0.yr(0.56, 0.58)
    res = cp.rect_lamp(d, (0.56, yl - 0.002, 0.58), 0.105, 0.25, (0, 1, 0), parts=(("LensRed", 1),), rows=ROWS, frame="Trim", frame_w=0.009,
                       proud=0.010, depth=0.02, bulge=0.004, mirror=m)
    lamp_faces("Brake_" + side, res["LensRed"])
    lamp_faces("TurnRear_" + side, res["LensAmber"])
    lamp_faces("Reverse_" + side, res["LensWhite"])
yp = S0.yr(0.0, 0.555)
d.prism(cp.rounded_rect(0.54, 0.138, 0.02, 3), "Trim", (0.0, yp - 0.006, 0.556), (-1, 0, 0), (0, 0, 1), 0.0095, bevel=0.003)
yl = S0.yr(0.0, 0.665)
d.rbox((-0.055, yl - 0.004, 0.652), (0.055, yl + 0.016, 0.676), "Trim", 0.006, 1)
d.prism(cp.circle(0.014, 10), "Chrome", (0.0, yl - 0.002, 0.70), (-1, 0, 0), (0, 0, 1), 0.008, bevel=0.002)
cp.badge(d, "126p", (-0.27, S0.yr(-0.27, 0.70), 0.70), (0, 1, 0), height=0.034, mat_name="Chrome")
cp.exhaust_tip(d, (-0.33, YR + 0.03, 0.235), r=0.020, length=0.18)

# --- flanks (built for the car's left, mirrored)
L = Geo()
cp.door_handle(L, S0, 0.245, 0.775, 1, 0.13, "flap", mat_name="ChromeDark")
xs = S0.x(0.30, 0.715)
L.prism(cp.circle(0.011, 10), "Chrome", (xs - 0.002, 0.30, 0.715), (0, 1, 0), (0, 0, 1), 0.007, bevel=0.002)      # door lock
cp.side_strip(L, S0, [(-0.60, 0.235), (0.60, 0.235)], cp.rounded_rect(0.008, 0.022, 0.003), "Trim", lift=0.002)
cp.side_mirror(L, (0.62, -0.49, 0.90), 1, w=0.12, h=0.085, d=0.06, arm=0.03, mat_name="Trim", r=0.014)
# rain gutter, the post of the quarter light
gut = []
for y in lin(-0.26, 0.90, 9):
    z = cp.row(CAB, y)[0] - 0.050
    gut.append((SC.x(y, z) + 0.004, y, z))
L.sweep(gut, cp.rounded_rect(0.012, 0.011, 0.003), "Trim", up=(0, 0, 1))
L.sweep([(SG.x(-0.30, z) + 0.002, -0.30, z) for z in lin(0.915, 1.235, 4)], cp.rounded_rect(0.006, 0.020, 0.002), "Rubber", up=(0, 1, 0))
d.both(L)
L.bm.free()

cp.wiper(d, SG, (0.40, -0.705), (0.10, -0.672), blade=0.34)
cp.wiper(d, SG, (-0.10, -0.705), (-0.40, -0.672), blade=0.34)

rig = cp.lamp_rig(root, lamps)
d.to_object("body_details", body)

# ------------------------------------------------------------------ cabin: two thin seats, a small bench, a plain dash
it = Geo()
cp.dashboard(it, -0.715, -0.50, 0.85, 0.56, 0.585, cluster_x=0.28, vents=False, console=False)
cp.steering_wheel(it, (0.28, -0.33, 0.83), tilt=28.0, r=0.175, spokes=2, column=0.20)
for sx in (1, -1):
    cp.seat(it, sx * 0.28, -0.24, 0.50, w=0.42, cushion=0.42, back_h=0.50, recline=14.0, thick=0.09, bolster=0.0)
cp.seat(it, 0.0, 0.50, 0.50, w=0.72, cushion=0.36, back_h=0.42, recline=14.0, thick=0.09, headrest=False, bench=True)
cp.gear_lever(it, 0.0, -0.20, 0.30, h=0.22)
cp.rearview_mirror(it, (0.0, -0.29, 1.30), w=0.16, h=0.045)
it.to_object("body_interior", body)

# ------------------------------------------------------------------ underside: the engine in the tail
u = Geo()
u.rbox((-0.26, 0.98, 0.115), (0.26, 1.36, 0.215), "Chassis", 0.04)                                    # engine and gearbox
u.rbox((-0.36, 1.20, 0.13), (-0.02, 1.38, 0.20), "Exhaust", 0.04)                                     # silencer
for sx in (1, -1):
    u.cyl((sx * 0.20, WB, 0.19), (sx * 0.50, WB, WR), 0.018, "Chassis", 8)                            # half shaft
    u.cyl((sx * 0.37, WB - 0.20, 0.21), (sx * 0.50, WB, WR - 0.07), 0.020, "Chassis", 8)              # trailing arm
    u.cyl((sx * 0.37, -WB, 0.24), (sx * 0.50, -WB, WR), 0.016, "Chassis", 8)                          # track rod
u.rbox((-0.52, -WB - 0.03, 0.150), (0.52, -WB + 0.03, 0.185), "Chassis", 0.01)                        # the transverse leaf spring
u.rbox((-0.30, -1.20, 0.17), (0.30, -1.02, 0.215), "Chassis", 0.03)                                   # spare wheel pan
u.to_object("body_under", body)

# ------------------------------------------------------------------ wheels: little steel wheels with bright caps
W = 0.15
RIM = 0.1524
af = cw.flange_a(W)
wheel = dict(R=WR, W=W, rim_R=RIM, N=36, lip=0.011, barrel_drop=0.022, tyre=dict(grooves=3, groove_w=0.008, groove_d=0.006, bulge=0.010),
             face=[dict(kind="disc", prof=[(af - 0.010, 0.034), (af - 0.010, 0.066), (af - 0.026, 0.082), (af - 0.026, 0.112), (af - 0.012, RIM - 0.012)],
                        th=0.005, mat="Rim", wall="RimDark", holes=dict(n=8, shape="trap", r0=0.086, r1=0.108, w0=0.012, w1=0.016, fillet=0.004)),
                   dict(kind="cap", r=0.040, a=af - 0.010, h=0.018, mat="Chrome"),
                   dict(kind="lugs", n=4, r=0.052, a=af - 0.012, mat="RimShade", size=0.008, h=0.010, phase=45.0)])
cw.add_wheels(root, wheel, wheel, TRACK, TRACK, -WB, WB)

# ------------------------------------------------------------------ z-fighting, checks, report, save
cp.finish(root, rig, NAME, OUT)
