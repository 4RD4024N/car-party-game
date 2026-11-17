"""
The sports saloon ("Spor Sedan": the touring-car look - box flares, air dam and splitter, bonnet scoop, high rear
wing, black twin-spoke wheels over red calipers), built procedurally for Unity (ARABA_MODELI_TEKNIK.md) with the
shared parts of carparts.py / carwheels.py. Same size, wheelbase, track and lamp places as the first model:

  blender -b --python gen_sedan_sports.py -- <out .blend>

Blender: Z up, front -Y, car's left +X, metres, ground Z=0. Root empty "sedan-sports" -> body, body_cabin,
body_glass_*, body_details, body_interior, body_under, 4 wheel-* (each with its caliper), LampRig.
Export with export_realcar.py.
"""
import bpy, bmesh, math, sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import carparts as cp
import carwheels as cw
from carparts import Geo, lerp, lin, tab, clamp
from mathutils import Vector

NAME = "sedan-sports"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None

cp.reset()
cp.materials(CarPaint=((0.80, 0.80, 0.80), 0.60, 0.20),
             Carbon=((0.030, 0.030, 0.035), 0.3, 0.40),          # splitter, wing, diffuser
             RimBlack=((0.045, 0.045, 0.050), 0.9, 0.45),
             Seat=((0.30, 0.035, 0.035), 0.0, 0.65))             # red buckets

# ------------------------------------------------------------------ dimensions (4.40 x 1.74 x 1.30 m, wheelbase 2.70)
AXF, AXR = -1.36, 1.34
TRACK = 0.76
WR = 0.33
ARCH = 0.375
YF, YR = -2.20, 2.20
BELT = 0.93

# ------------------------------------------------------------------ lower body: y, bottom z, top z, half width, crown
TUB = [
    (-2.200, 0.20, 0.660, 0.800, 0.000),
    (-2.170, 0.17, 0.690, 0.840, 0.004),
    (-2.050, 0.16, 0.715, 0.865, 0.010),
    (-1.700, 0.16, 0.780, 0.870, 0.018),
    (-1.200, 0.16, 0.865, 0.870, 0.020),
    (-0.950, 0.16, 0.915, 0.870, 0.016),
    (-0.600, 0.16, 0.930, 0.870, 0.000),
    (0.400, 0.16, 0.930, 0.870, 0.000),
    (1.300, 0.16, 0.930, 0.870, 0.000),
    (1.650, 0.16, 0.935, 0.870, 0.006),
    (2.000, 0.17, 0.930, 0.865, 0.008),
    (2.150, 0.19, 0.910, 0.840, 0.006),
    (2.200, 0.22, 0.880, 0.800, 0.004),
]


def tub_half(y, zb, zt, W, c):
    h = zt - zb
    return [(0.0, y, zb), (0.80 * W, y, zb), (0.955 * W, y, zb + 0.06 * h), (0.995 * W, y, zb + 0.20 * h), (W, y, zb + 0.36 * h),
            (W, y, zb + 0.72 * h), (0.985 * W, y, zt - 0.06), (0.955 * W, y, zt - 0.015), (0.90 * W, y, zt), (0.50 * W, y, zt + 0.5 * c),
            (0.0, y, zt + c)]


root = cp.empty(NAME)
tub = cp.loft([tub_half(*t) for t in TUB],
              lambda j, k: "Underbody" if j == 0 else "CarPaint",
              lambda j, e: "CarPaint",
              crease=lambda j, k: {2: 0.4, 6: 0.5, 8: 0.6}.get(j, 0.0),
              ring_crease=lambda j, k: 0.85 if k in (0, len(TUB) - 1) and j >= 1 else 0.0)
body = tub.to_object("body", root)
cp.subsurf(body, 2)
cp.flare_arches(body, [(AXF, WR, ARCH, 0.028, 0.11), (AXR, WR, ARCH, 0.028, 0.11)], x_min=0.70)      # the box flares
cp.boolean(body, cp.arch_cutter([(AXF, WR, ARCH), (AXR, WR, ARCH)], 0.50, 1.15))
S0 = cp.Surf(body)

cp.cockpit(body, [(-0.86, 0.70, 0.28), (0.94, 0.70, 0.28), (0.96, 0.47, 0.28), (1.26, 0.47, 0.28), (1.28, 0.66, 0.85), (1.60, 0.64, 0.85)])
# the air dam's intake and brake ducts, the outlet behind each front wheel
rc = Geo()
rc.box((-0.50, YF - 0.3, 0.225), (0.50, YF + 0.06, 0.365), "GrilleDark")
for sx in (1, -1):
    rc.box((sx * 0.57, YF - 0.3, 0.235), (sx * 0.755, YF + 0.055, 0.345), "GrilleDark")
cp.boolean(body, rc.to_object("cutter"))
cp.cut_grooves(body, S0, [('side', [(-0.90, z - 0.03), (-0.86, z + 0.03)], (1, -1)) for z in (0.50, 0.60, 0.70)], width=0.02, depth=0.014, batch=3)
# shut lines: doors, bonnet, boot lid, filler flap
cp.cut_grooves(body, S0, [('side', cp.fillet([(-0.80, 0.915), (-0.80, 0.27), (0.95, 0.27)], 0.04, 3), (1, -1)),
                          ('top', cp.fillet([(0.74, -2.14), (0.74, -0.98), (-0.74, -0.98), (-0.74, -2.14)], 0.05, 3), (1,)),
                          ('top', cp.fillet([(0.72, 2.16), (0.72, 1.68), (-0.72, 1.68), (-0.72, 2.16)], 0.05, 3), (1,)),
                          ('side', cp.fillet([(1.72, 0.72), (1.86, 0.72), (1.86, 0.85), (1.72, 0.85)], 0.025, 3, closed=True), (-1,), True)], batch=4)
cp.cut_grooves(body, S0, [('side', [(0.26, 0.915), (0.26, 0.275)], (1, -1)), ('side', [(1.20, 0.915), (1.20, 0.69)], (1, -1)),
                          ('rear', cp.fillet([(0.36, 0.90), (0.36, 0.57), (-0.36, 0.57), (-0.36, 0.90)], 0.04, 3), (1,))], batch=3)
cp.tidy(body, 38)
print("body polys", len(body.data.polygons), [m.name for m in body.data.materials])

# ------------------------------------------------------------------ greenhouse: y, roof z, half width at belt, at roof
CAB = [
    (-0.95, 0.950, 0.720, 0.700),
    (-0.75, 1.100, 0.735, 0.660),
    (-0.55, 1.220, 0.740, 0.620),
    (-0.40, 1.285, 0.740, 0.600),
    (-0.25, 1.300, 0.740, 0.590),
    (0.90, 1.300, 0.740, 0.585),
    (1.05, 1.280, 0.740, 0.585),
    (1.30, 1.120, 0.735, 0.620),
    (1.55, 0.990, 0.720, 0.670),
    (1.65, 0.945, 0.710, 0.690),
]
CY = [-0.95, -0.80, -0.65, -0.52, -0.40, -0.25, 0.00, 0.22, 0.30, 0.64, 0.98, 1.05, 1.20, 1.38, 1.55, 1.65]


def cab_mat(j, k):
    ym = 0.5 * (CY[k] + CY[k + 1])
    if j in (6, 7, 8) and (ym < -0.25 or ym > 1.05):           # windscreen, rear window
        return "Glass"
    if j in (2, 3):
        if -0.52 < ym < 0.22 or 0.30 < ym < 0.98:              # front and rear door glass
            return "Glass"
        if 0.22 < ym < 0.30:                                   # the black centre pillar
            return "Trim"
    return "CarPaint"


def cab_station(y):
    zr, hb, hr = cp.row(CAB, y)
    return cp.cab_ring(y, BELT, zr, hb, hr, crown=0.018)


cabin, panes = cp.greenhouse(body, [cab_station(y) for y in CY], cab_mat, S0, frames=(("Trim", 0.018, -0.004),))
print("panes", [p.name for p in panes])
SC = cp.Surf(cabin)
SG = cp.Surf(body, cabin, *panes)

# ------------------------------------------------------------------ details
d = Geo()
lamps = {}


def lamp_faces(name, faces):
    lamps.setdefault(name, []).extend(faces)


# --- front: wide lamp units either side of a slot grille, mesh in the air dam, the splitter
cp.framed_grille(d, (0.0, YF, 0.585), 0.62, 0.105, -1, frame="Trim", frame_w=0.012, depth=0.03, proud=0.012, r=0.01, n_h=3, n_v=9,
                 bar=0.005, bar_mat="ChromeDark", inset=0.008)
d.prism(cp.circle(0.03, 12), "Chrome", (0.0, YF - 0.006, 0.585), (1, 0, 0), (0, 0, 1), 0.012, bevel=0.003)
for m in (False, True):
    side = "R" if m else "L"
    res = cp.rect_lamp(d, (0.565, YF, 0.585), 0.39, 0.105, (0, -1, 0), parts=(("LensClear", 1),) * 6, frame="Trim", frame_w=0.010,
                       proud=0.008, depth=0.02, bulge=0.004, gap=0.004, mirror=m, bed="LensDeep")
    lamp_faces("Headlight_" + side, res["LensClear"])
    res = cp.rect_lamp(d, (0.625, S0.yf(0.625, 0.41) + 0.002, 0.41), 0.115, 0.055, (0, -1, 0), parts=(("LensAmber", 1),), frame="Trim",
                       frame_w=0.005, proud=0.006, depth=0.02, bulge=0.003, mirror=m)
    lamp_faces("TurnFront_" + side, res["LensAmber"])
cp.grille_bars(d, (-0.495, 0.23), (0.495, 0.36), (YF + 0.035, -1), n_h=3, n_v=15, bar=0.004, mat_name="ChromeDark", depth=0.02)
for x0, x1 in ((0.575, 0.75), (-0.75, -0.575)):
    cp.grille_bars(d, (x0, 0.24), (x1, 0.34), (YF + 0.035, -1), n_h=2, n_v=5, bar=0.004, mat_name="ChromeDark", depth=0.015)
d.rbox((-0.86, YF - 0.045, 0.136), (0.86, YF + 0.12, 0.158), "Carbon", 0.008, 1)

# --- bonnet: the scoop, two pins
def bump(x_of, hw_of, y_of, h_of, na, nb, mouth=False, lift=0.0032):
    rows = []
    for i in range(na + 1):
        a = i / na
        y, hw, h = y_of(a), hw_of(a), h_of(a)
        r = []
        for j in range(nb + 1):
            uu = -1.0 + 2.0 * j / nb
            x = x_of(a) + uu * hw
            prof = math.cos(uu * math.pi / 2) ** 0.6 if abs(uu) < 0.999 else 0.0
            r.append((x, y, S0.z(x, y) + lift + h * prof))
        rows.append(r)
    d.grid(rows, "CarPaint", (0, 0, 1))
    if mouth:
        base = [(p[0], p[1] + 0.0005, S0.z(p[0], p[1]) + lift) for p in rows[0]]
        d.grid([base, rows[0]], "GrilleDark", (0, -1, 0), smooth=False)


bump(lambda a: 0.0, lambda a: 0.20 + 0.10 * a, lambda a: -1.82 + 0.80 * a, lambda a: 0.050 * (1 - a) ** 0.8, 14, 10, mouth=True)
for sx in (1, -1):
    z = S0.z(sx * 0.55, -1.98)
    d.cyl((sx * 0.55, -1.98, z - 0.004), (sx * 0.55, -1.98, z + 0.012), 0.016, "Chrome", 10)

# --- rear: ribbed lamps, diffuser with fins, two pipes, the wing on its end plates
ROWS = [(None, 1), (None, 1), (None, 1)]
for m in (False, True):
    side = "R" if m else "L"
    res = cp.rect_lamp(d, (0.60, YR, 0.675), 0.40, 0.15, (0, 1, 0), parts=(("LensAmber", 0.25), ("LensRed", 0.75)), rows=ROWS, frame="Trim",
                       frame_w=0.008, proud=0.010, depth=0.015, bulge=0.003, gap=0.003, mirror=m)
    lamp_faces("Brake_" + side, res["LensRed"])
    lamp_faces("TurnRear_" + side, res["LensAmber"])
    yb = S0.yr(0.30, 0.40)
    res = cp.rect_lamp(d, (0.30, yb - 0.002, 0.40), 0.10, 0.04, (0, 1, 0), parts=(("LensWhite", 1),), frame="Trim", frame_w=0.005, proud=0.006,
                       depth=0.02, bulge=0.003, mirror=m)
    lamp_faces("Reverse_" + side, res["LensWhite"])
cp.badge(d, "GT 400", (-0.26, YR, 0.845), (0, 1, 0), height=0.034, mat_name="Chrome", shear=0.2)
d.rbox((-0.62, YR - 0.16, 0.138), (0.62, YR + 0.012, 0.245), "Carbon", 0.012, 1)
for x in (-0.42, -0.21, 0.0, 0.21, 0.42):
    d.box((x - 0.006, YR - 0.15, 0.115), (x + 0.006, YR + 0.018, 0.2415), "Carbon")
for sx in (1, -1):
    cp.exhaust_tip(d, (sx * 0.315, YR + 0.05, 0.20), r=0.038, length=0.18)
WING = [(1.84, 1.030), (1.94, 1.022), (2.10, 1.030), (2.17, 1.046), (2.17, 1.058), (2.08, 1.064), (1.94, 1.060), (1.84, 1.044)]
d.prism(WING, "Carbon", (-0.80, 0.0, 0.0), (0, 1, 0), (0, 0, 1), 1.60)
for m in (False, True):
    d.rbox((0.80, 1.80, 0.90), (0.822, 2.19, 1.075), "Carbon", 0.006, 1, mirror=m)

# --- flanks (built for the car's left, mirrored)
L = Geo()
xs = S0.x(0.0, 0.22)
L.rbox((xs - 0.05, -0.93, 0.130), (xs + 0.026, 0.92, 0.235), "CarPaint", 0.03, 2)             # side skirt
cp.door_handle(L, S0, 0.12, 0.80, 1, 0.16, "flap", mat_name="ChromeDark")
cp.door_handle(L, S0, 1.06, 0.80, 1, 0.16, "flap", mat_name="ChromeDark")
LIP = [(-0.004, -0.035), (-0.004, 0.003), (0.003, 0.0045), (0.016, 0.004), (0.020, 0.0), (0.020, -0.008)]
cp.arch_lip(L, S0, AXF, WR, ARCH, LIP, "CarPaint", a0=5.0, a1=175.0, n=22, sides=(1,))
cp.arch_lip(L, S0, AXR, WR, ARCH, LIP, "CarPaint", a0=5.0, a1=175.0, n=22, sides=(1,))
cp.side_mirror(L, (0.745, -0.60, 0.975), 1, w=0.16, h=0.10, d=0.09, arm=0.135, mat_name="CarPaint", r=0.024)
cp.rect_lamp(L, (S0.x(-1.85, 0.62) + 0.001, -1.85, 0.62), 0.07, 0.028, (1, 0, 0), parts=(("LensAmber", 1),), frame="Trim", frame_w=0.004,
             proud=0.004, depth=0.02, bulge=0.003)
d.both(L)
L.bm.free()

cp.wiper(d, SG, (0.52, -0.905), (0.18, -0.865), blade=0.44)
cp.wiper(d, SG, (-0.10, -0.905), (-0.44, -0.865), blade=0.44)
cp.antenna(d, (0.0, 0.95, SC.z(0.0, 0.95)), h=0.22, lean=(0.0, 1.2), r=0.005)

rig = cp.lamp_rig(root, lamps)
d.to_object("body_details", body)

# ------------------------------------------------------------------ cabin: two buckets, a bench, a small sports wheel
it = Geo()
cp.dashboard(it, -0.85, -0.56, 0.90, 0.69, 0.50, cluster_x=0.36)
cp.steering_wheel(it, (0.36, -0.36, 0.875), tilt=20.0, r=0.170, spokes=3, column=0.22)
for sx in (1, -1):
    cp.seat(it, sx * 0.36, -0.22, 0.48, w=0.48, cushion=0.46, back_h=0.64, recline=14.0, bolster=0.05)
cp.seat(it, 0.0, 0.64, 0.50, w=0.92, cushion=0.42, back_h=0.50, recline=18.0, bench=True)
it.rbox((-0.08, -0.58, 0.27), (0.08, 0.42, 0.45), "Dash", 0.03)
cp.gear_lever(it, 0.0, -0.26, 0.45, h=0.13)
it.rbox((-0.60, 1.30, 0.845), (0.60, 1.58, 0.875), "Interior", 0.01)
cp.rearview_mirror(it, (0.0, -0.375, 1.235))
it.to_object("body_interior", body)

# ------------------------------------------------------------------ underside
u = Geo()
u.rbox((-0.16, -1.30, 0.10), (0.16, -0.90, 0.165), "Chassis", 0.03)
u.rbox((-0.12, -0.90, 0.105), (0.12, -0.45, 0.165), "Chassis", 0.03)
u.cyl((0.0, -0.45, 0.13), (0.0, 1.24, 0.135), 0.030, "Chassis", 10)
u.ball((0.0, AXR, 0.17), 0.07, "Chassis", 12, 6)
for sx in (1, -1):
    u.cyl((sx * 0.08, AXR, 0.17), (sx * 0.66, AXR, WR), 0.022, "Chassis", 8)
    u.cyl((sx * 0.47, AXR - 0.16, 0.19), (sx * 0.65, AXR, WR - 0.10), 0.024, "Chassis", 8)
    u.cyl((sx * 0.47, AXF, 0.28), (sx * 0.66, AXF, WR), 0.020, "Chassis", 8)
    u.cyl((sx * 0.47, AXF + 0.14, 0.19), (sx * 0.65, AXF, WR - 0.10), 0.024, "Chassis", 8)
    u.tube([(sx * 0.20, -0.95, 0.125), (sx * 0.27, 0.0, 0.120), (sx * 0.27, 0.95, 0.120)], 0.028, "Exhaust", 8)
    u.rbox((sx * 0.17, 0.95, 0.10), (sx * 0.40, 1.50, 0.158), "Exhaust", 0.025)
    u.tube([(sx * 0.30, 1.50, 0.12), (sx * 0.315, 1.85, 0.20), (sx * 0.315, YR - 0.07, 0.20)], 0.028, "Exhaust", 8)
u.to_object("body_under", body)

# ------------------------------------------------------------------ wheels: black twin-spoke alloys, red calipers
W = 0.22
RIM = 0.215
af = cw.flange_a(W)
wheel = dict(R=WR, W=W, rim_R=RIM, N=40, rim_mat="Rim", barrel_mat="RimBlack", tyre=dict(grooves=4, groove_w=0.010, bulge=0.008),
             disc=dict(r=0.150, a=af - 0.075, th=0.024), caliper=dict(mat="Caliper"),
             face=[dict(kind="spokes", n=5, r0=0.040, r1=RIM - 0.008, a0=af - 0.040, a1=af - 0.012, w0=0.030, w1=0.022, th=0.026, mat="RimBlack",
                        twin=0.052, curve=0.8),
                   dict(kind="ring", prof=[(af - 0.066, 0.0), (af - 0.066, 0.062), (af - 0.036, 0.062), (af - 0.036, 0.0)], mat="RimBlack", N=20),
                   dict(kind="cap", r=0.030, a=af - 0.036, h=0.008, mat="RimBlack", shape="flat", badge=("Chrome", 0.016)),
                   dict(kind="lugs", n=5, r=0.047, a=af - 0.038, mat="Chrome", size=0.008, h=0.010, phase=54.0)])
cw.add_wheels(root, wheel, wheel, TRACK, TRACK, AXF, AXR)

# ------------------------------------------------------------------ z-fighting, checks, report, save
cp.finish(root, rig, NAME, OUT)
