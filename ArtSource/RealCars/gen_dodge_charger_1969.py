"""
Dodge Charger 1969, built procedurally for Unity (ARABA_MODELI_TEKNIK.md) from the measurements of the reference
renders, with the shared parts of carparts.py / carwheels.py:

  blender -b --python gen_dodge_charger_1969.py -- <out .blend>

Blender: Z up, front -Y, car's left +X, metres, ground Z=0. Root empty "dodge-charger-1969" -> body (the painted
shell, with the cabin hollowed out, wheel wells, recessed grille and tail panel, shut lines cut in), body_cabin
(roof and pillars, with an inside), body_glass_* (one object per pane), body_details, body_interior, body_under,
4 wheel-*, LampRig. Export with export_realcar.py.
"""
import bpy, bmesh, math, sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import carparts as cp
import carwheels as cw
from carparts import Geo, lerp, lin, tab, clamp
from mathutils import Vector

NAME = "dodge-charger-1969"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None

cp.reset()
cp.materials(CarPaint=((0.20, 0.30, 0.43), 0.35, 0.30),
             Seat=((0.30, 0.19, 0.10), 0.0, 0.65),               # saddle vinyl
             BadgeRed=((0.55, 0.02, 0.02), 0.3, 0.4))

# ------------------------------------------------------------------ dimensions measured from the reference renders
# side view: 5.28 m = 1487 px -> 281.6 px/m. Front/back views: width/height = 1.51 -> body half width 1.147 m (roof 1.52 m).
YF0 = -2.640
HW = 1.147
WB_F, WB_R = YF0 + 0.994, YF0 + 3.995      # axle y from the wheel centres in the side view
TRACK = 0.925
WR = 0.343
ARCH = 0.40
TOP = [0.628, 0.916, 0.941, 0.966, 0.984, 1.001, 1.016, 1.026, 1.037, 1.044, 1.051, 1.058, 1.062, 1.065, 1.069, 1.069,
       1.069, 1.126, 1.172, 1.253, 1.332, 1.406, 1.477, 1.491, 1.502, 1.509, 1.516, 1.52, 1.52, 1.52, 1.516, 1.513,
       1.506, 1.498, 1.484, 1.466, 1.442, 1.406, 1.363, 1.321, 1.275, 1.232, 1.19, 1.143, 1.101, 1.094, 1.069, 1.058,
       1.044, 1.033, 1.019, 1.008, 0.991]       # side silhouette height every 0.1 m from the nose


def top_z(s):
    i = min(max(s / 0.1, 0.0), 51.999)
    i0 = int(i)
    t = i - i0
    return TOP[i0] * (1 - t) + TOP[i0 + 1] * t


def Y(s):
    """Blender y of a station s metres behind the nose."""
    return YF0 + s


# ------------------------------------------------------------------ lower body: s, bottom z, top z (centre line), width factor, crown
TUB = [
    (0.00, 0.50, 0.880, 0.880, 0.040),
    (0.10, 0.46, 0.916, 0.950, 0.060),
    (0.25, 0.38, 0.955, 0.980, 0.075),
    (0.50, 0.30, 1.001, 0.995, 0.090),
    (0.90, 0.25, 1.044, 1.000, 0.090),
    (1.40, 0.25, 1.069, 1.000, 0.085),
    (1.70, 0.25, 1.069, 0.990, 0.060),
    (2.10, 0.25, 1.052, 0.975, 0.030),
    (2.60, 0.25, 1.045, 0.968, 0.025),
    (3.10, 0.25, 1.045, 0.966, 0.025),
    (3.60, 0.25, 1.060, 0.985, 0.025),
    (4.10, 0.25, 1.085, 1.000, 0.025),
    (4.50, 0.30, 1.094, 0.975, 0.035),
    (4.70, 0.376, 1.060, 0.950, 0.035),
    (4.95, 0.395, 1.030, 0.930, 0.035),
    (5.15, 0.44, 1.000, 0.915, 0.035),
    (5.255, 0.55, 0.985, 0.885, 0.030),
    (5.28, 0.58, 0.985, 0.880, 0.030),
]


def tub_half(s, z0, z1, pf, c):
    """Half ring: floor, tucked-under sill, the flank bowed a little, the shoulder crease, the wing's top edge."""
    y = Y(s)
    xs = HW * pf
    h = z1 - z0
    zc = z1 - c
    return [(0.0, y, z0), (xs - 0.24, y, z0), (xs - 0.07, y, z0 + 0.010), (xs - 0.012, y, z0 + 0.09 * h),
            (xs - 0.002, y, z0 + 0.27 * h), (xs, y, z0 + 0.52 * h), (xs - 0.002, y, zc - 0.19 * h), (xs - 0.020, y, zc - 0.07 * h),
            (xs - 0.075, y, zc), (0.80 * xs, y, zc + 0.40 * c), (0.45 * xs, y, z1 - 0.15 * c), (0.0, y, z1)]


root = cp.empty(NAME)
tub = cp.loft([tub_half(*t) for t in TUB],
              lambda j, k: "Underbody" if j <= 1 else "CarPaint",
              lambda j, e: "CarPaint",
              crease=lambda j, k: {2: 0.5, 6: 0.7, 8: 0.5}.get(j, 0.0),
              ring_crease=lambda j, k: 0.85 if k in (0, len(TUB) - 1) and j >= 2 else 0.0)
body = tub.to_object("body", root)
cp.subsurf(body, 2)
ys = [v.co.y for v in body.data.vertices]
YFn, YBn = min(ys), max(ys)
print("nose y", round(YFn, 4), "tail y", round(YBn, 4))
cp.boolean(body, cp.arch_cutter([(WB_F, WR, ARCH), (WB_R, WR, ARCH)], 0.60, 1.40))
S0 = cp.Surf(body)                 # the outer skin (with the wheel openings), before anything else is cut into it

# the cabin hollowed out: footwells, the rear seat between the wheel wells, the parcel shelf
COCK = [(1.80, 0.895, 0.40), (3.52, 0.895, 0.40), (3.54, 0.57, 0.40), (3.86, 0.57, 0.40), (3.88, 0.84, 0.93), (4.27, 0.82, 0.93)]
cp.cockpit(body, [(Y(s), w, zf) for s, w, zf in COCK])
# the grille's and the tail panel's recesses
YGB, YTB = YFn + 0.075, YBn - 0.05
rc = Geo()
rc.box((-0.95, YFn - 0.3, 0.585), (0.95, YGB, 0.80), "GrilleDark")
rc.box((-0.93, YTB, 0.69), (0.93, YBn + 0.3, 0.87), "GrilleDark")
cp.boolean(body, rc.to_object("cutter"))
# shut lines: doors, bonnet, boot lid; the two scallops pressed into each door
door = cp.fillet([(Y(1.74), 1.00), (Y(1.74), 0.345), (Y(3.06), 0.345), (Y(3.06), 1.00)], 0.05, 3)
hood = cp.fillet([(0.73, Y(0.10)), (0.73, Y(1.545)), (-0.73, Y(1.545)), (-0.73, Y(0.10))], 0.06, 3, closed=True)
boot = cp.fillet([(0.78, Y(4.56)), (0.78, Y(5.17)), (-0.78, Y(5.17)), (-0.78, Y(4.56))], 0.05, 3, closed=True)
cp.cut_grooves(body, S0, [('side', door, (1, -1)), ('top', hood, (1,), True), ('top', boot, (1,), True)])
cp.cut_grooves(body, S0, [('side', [(Y(1.90), 0.800), (Y(2.30), 0.858)], (1, -1)),
                          ('side', [(Y(1.90), 0.700), (Y(2.30), 0.758)], (1, -1))], width=0.015, depth=0.008, batch=2)
cp.tidy(body, 38)
print("body polys", len(body.data.polygons), [m.name for m in body.data.materials])

# ------------------------------------------------------------------ greenhouse: roof line = measured silhouette
CS = [1.62, 1.70, 1.80, 1.95, 2.10, 2.20, 2.32, 2.50, 2.80, 3.05, 3.30, 3.50, 3.68, 3.85, 4.08, 4.31, 4.45]


def cab_row(s):
    zt = top_z(s) + (0.015 if s >= 1.70 else 0.006)
    zb = 1.050 if s < 3.4 else 1.050 + (s - 3.4) * 0.043
    xbf = 0.82 if s <= 3.0 else 0.82 - (s - 3.0) * 0.04
    xtf = clamp(0.58 + 0.75 * (1.52 - zt), 0.58, 0.82)
    if s >= 4.4:
        zt = zb + 0.006
    return s, zb, zt, HW * xbf, HW * xtf


def cab_half(s, zb, zt, xb, xt):
    """Half ring: base inside the body, belt, side glass, roof rail (two strips round the corner), roof."""
    y = Y(s)
    k = clamp((zt - zb) / 0.30, 0.04, 1.0)
    return [(0.0, y, 0.92), (xb - 0.02, y, 0.92), (xb, y, zb), ((xb + xt) / 2 + 0.012, y, (zb + zt) / 2 - 0.02 * k),
            (xt + 0.024, y, zt - 0.085 * k), (xt + 0.004, y, zt - 0.032 * k), (xt - 0.05, y, zt - 0.012 * k),
            (xt * 0.62, y, zt - 0.005 * k), (xt * 0.30, y, zt - 0.001 * k), (0.0, y, zt)]


def cab_mat(j, k):
    sm = 0.5 * (CS[k] + CS[k + 1])
    if j in (6, 7, 8) and (1.62 <= sm < 2.20 or 3.85 <= sm < 4.31):   # windscreen, rear window
        return "Glass"
    if j in (2, 3) and 1.95 <= sm < 3.68:                             # door and quarter glass (a pillarless hardtop)
        return "Glass"
    return "CarPaint"


cabin, panes = cp.greenhouse(body, [cab_half(*cab_row(s)) for s in CS], cab_mat, S0)
print("panes", [p.name for p in panes])
SC = cp.Surf(cabin)
SG = cp.Surf(body, cabin, *panes)

# ------------------------------------------------------------------ details
d = Geo()
lamps = {}


def lamp_faces(name, faces):
    lamps.setdefault(name, []).extend(faces)


# --- front: recessed grille, four round lamps, split by the painted centre bar
YBAR = YGB - 0.036
for x0, x1 in ((0.045, 0.600), (-0.600, -0.045)):
    cp.grille_bars(d, (x0, 0.598), (x1, 0.787), (YBAR, -1), n_h=7, n_v=13, bar=0.005, mat_name="ChromeDark", depth=0.030)
d.rbox((-0.033, YFn - 0.004, 0.586), (0.033, YGB + 0.01, 0.799), "CarPaint", 0.012)
for x in (0.685, 0.855):
    lamp_faces("Headlight_L", cp.round_lamp(d, (x, YBAR - 0.004, 0.692), 0.066, (0, -1, 0), bezel_w=0.011, back=0.04))
    lamp_faces("Headlight_R", cp.round_lamp(d, (x, YBAR - 0.004, 0.692), 0.066, (0, -1, 0), bezel_w=0.011, back=0.04, mirror=True))
cp.badge(d, "R/T", (0.33, YBAR - 0.002, 0.69), (0, -1, 0), height=0.055, mat_name="BadgeRed", depth=0.006)
for z in (0.813,):                  # the bright lip above the grille
    d.sweep([(x, S0.yf(x, z) - 0.003, z) for x in lin(-0.95, 0.95, 25)], cp.rounded_rect(0.012, 0.014, 0.004), "Chrome", up=(0, 0, 1))
# bumper: a slim blade round the corners, two guards
d.sweep(cp.bumper_path(1.085, YFn + 0.012, 0.34, 0.10, -1, 0.525), cp.rounded_rect(0.075, 0.110, 0.028, 3), "Chrome", up=(0, 0, 1))
for m in (False, True):
    d.rbox((0.262, YFn - 0.050, 0.43), (0.318, YFn + 0.01, 0.605), "Chrome", 0.016, mirror=m)
# valance under the bumper with the parking / turn lamps
YV = YFn + 0.030
d.rbox((-0.97, YV, 0.335), (0.97, YV + 0.09, 0.49), "CarPaint", 0.03)
lamp_faces("TurnFront_L", cp.round_lamp(d, (0.79, YV - 0.002, 0.412), 0.047, (0, -1, 0), lens="LensAmber", inner="LensAmber", bezel_w=0.009, back=0.03))
lamp_faces("TurnFront_R", cp.round_lamp(d, (0.79, YV - 0.002, 0.412), 0.047, (0, -1, 0), lens="LensAmber", inner="LensAmber", bezel_w=0.009, back=0.03, mirror=True))

# --- rear: the recessed tail panel with two long lamps a side, the name between them
for m in (False, True):
    res = cp.rect_lamp(d, (0.565, YTB, 0.78), 0.70, 0.115, (0, 1, 0), parts=(("LensRed", 1), ("LensRed", 1)), frame="Chrome",
                       frame_w=0.008, proud=0.014, depth=0.012, bulge=0.004, mirror=m)
    lamp_faces("Brake_R" if m else "Brake_L", res["LensRed"])
cp.badge(d, "CHARGER", (0.0, YTB, 0.78), (0, 1, 0), height=0.040, mat_name="Chrome")
d.sweep(cp.bumper_path(1.045, YBn - 0.012, 0.34, 0.10, 1, 0.64), cp.rounded_rect(0.075, 0.115, 0.028, 3), "Chrome", up=(0, 0, 1))
YRV = YBn - 0.02
d.rbox((-0.95, YRV - 0.09, 0.44), (0.95, YRV, 0.60), "CarPaint", 0.03)
for m in (False, True):
    res = cp.rect_lamp(d, (0.40, YRV, 0.515), 0.10, 0.045, (0, 1, 0), parts=(("LensWhite", 1),), frame="Chrome", frame_w=0.006,
                       proud=0.006, depth=0.02, bulge=0.003, mirror=m)
    lamp_faces("Reverse_R" if m else "Reverse_L", res["LensWhite"])
for sx in (1, -1):
    cp.exhaust_tip(d, (sx * 0.62, YBn - 0.005, 0.385), r=0.036, length=0.22)

# --- flanks (built for the car's left, mirrored)
L = Geo()
cp.door_handle(L, S0, Y(2.93), 0.905, 1, 0.17, "bar")
L.sweep([(S0.x(y, 0.335) + 0.006, y, 0.335) for y in lin(Y(1.46), Y(3.54), 16)], cp.rounded_rect(0.012, 0.034, 0.004), "Chrome", up=(0, 0, 1))
LIP = [(-0.005, -0.040), (-0.005, 0.005), (0.003, 0.0075), (0.016, 0.006), (0.021, 0.0), (0.021, -0.008)]
cp.arch_lip(L, S0, WB_F, WR, ARCH, LIP, "Chrome", sides=(1,))
cp.arch_lip(L, S0, WB_R, WR, ARCH, LIP, "Chrome", sides=(1,))
cp.rect_lamp(L, (S0.x(Y(0.40), 0.59) + 0.001, Y(0.40), 0.59), 0.10, 0.034, (1, 0, 0), parts=(("LensAmber", 1),), frame="Chrome",
             frame_w=0.005, proud=0.004, depth=0.02, bulge=0.003)
cp.rect_lamp(L, (S0.x(Y(5.10), 0.66) + 0.001, Y(5.10), 0.66), 0.10, 0.034, (1, 0, 0), parts=(("LensRed", 1),), frame="Chrome",
             frame_w=0.005, proud=0.004, depth=0.02, bulge=0.003)
# drip rail along the roof's edge, the bright strip where door glass meets quarter glass
rail = []
for s in lin(1.86, 3.95, 15):
    zt = cab_row(s)[2]
    z = zt - 0.060
    rail.append((SC.x(Y(s), z) + 0.004, Y(s), z))
L.sweep(rail, cp.rounded_rect(0.012, 0.012, 0.004), "Chrome", up=(0, 0, 1))
zt = cab_row(3.05)[2]
L.sweep([(SG.x(Y(3.05), z) + 0.002, Y(3.05), z) for z in lin(1.078, zt - 0.125, 5)], cp.rounded_rect(0.006, 0.020, 0.002), "Chrome", up=(0, 1, 0))
# racing mirror: a bullet on a pedestal on the door's shoulder
mx_, my_ = 0.985, Y(2.02)
mz_ = S0.z(mx_, my_)
L.cyl((mx_, my_, mz_ - 0.01), (mx_, my_ + 0.012, mz_ + 0.062), 0.014, "Chrome", 8)
hc = Vector((mx_, my_ + 0.045, mz_ + 0.092))
L.lathe([(-0.125, 0.0), (-0.105, 0.026), (-0.060, 0.047), (0.0, 0.054), (0.006, 0.050), (0.004, 0.046)], "Chrome", hc, (0, 1, 0), 14)
L.disc(hc + Vector((0, 0.0045, 0)), (0, 1, 0), 0.046, "Mirror", 14)
d.both(L)
L.bm.free()

# --- bonnet: two forward-facing blisters with dark mouths and the centre crease (seen in the top-down photo)
def bump(x_of, hw_of, s_of, h_of, na, nb, mouth=False, lift=0.0032):
    rows = []
    for i in range(na + 1):
        a = i / na
        y, hw, h = Y(s_of(a)), hw_of(a), h_of(a)
        r = []
        for j in range(nb + 1):
            u = -1.0 + 2.0 * j / nb
            x = x_of(a) + u * hw
            prof = math.cos(u * math.pi / 2) ** 0.6 if abs(u) < 0.999 else 0.0
            r.append((x, y, S0.z(x, y) + lift + h * prof))
        rows.append(r)
    d.grid(rows, "CarPaint", (0, 0, 1))
    if mouth:
        base = [(p[0], p[1] + 0.0005, S0.z(p[0], p[1]) + lift) for p in rows[0]]
        d.grid([base, rows[0]], "GrilleDark", (0, -1, 0), smooth=False)


for sx in (1, -1):
    bump(lambda a, sx=sx: sx * 0.46, lambda a: 0.17 + 0.05 * a, lambda a: 0.62 + 0.72 * a, lambda a: 0.042 * (1 - a) ** 0.9, 16, 10, mouth=True)
bump(lambda a: 0.0, lambda a: 0.03, lambda a: 0.17 + 1.02 * a, lambda a: 0.011 * math.sin(math.pi * a) ** 0.6, 24, 6)
# cowl: two louvred panels before the windscreen
for sx in (1, -1):
    rows = [[(sx * x, Y(s), S0.z(sx * x, Y(s)) + 0.003) for x in lin(0.09, 0.57, 9)] for s in lin(1.515, 1.60, 4)]
    d.grid(rows, "GrilleDark", (0, 0, 1), smooth=False)
    for xl in lin(0.15, 0.51, 7):
        d.bar((sx * xl, Y(1.517), S0.z(sx * xl, Y(1.517)) + 0.0062), (sx * xl, Y(1.598), S0.z(sx * xl, Y(1.598)) + 0.0062), 0.012, 0.004, "Trim")
# fuel filler: the bright quick-fill cap on the left rear wing
gx, gy = 0.86, Y(4.54)
gz = max(S0.z(gx + dx, gy + dy) for dx, dy in ((0.05, 0), (-0.05, 0), (0, 0.05), (0, -0.05), (0, 0)))
d.lathe([(-0.02, 0.058), (0.004, 0.058), (0.008, 0.050), (0.012, 0.048), (0.019, 0.034), (0.021, 0.0)],
        ["Trim", "Trim", "Chrome", "Chrome", "Chrome"], (gx, gy, gz), (0, 0, 1), 18)
d.bar((gx - 0.03, gy, gz + 0.024), (gx + 0.03, gy, gz + 0.024), 0.012, 0.006, "Chrome")
# wipers, aerial
cp.wiper(d, SG, (0.64, Y(1.668)), (0.28, Y(1.715)), blade=0.44)
cp.wiper(d, SG, (0.05, Y(1.668)), (-0.31, Y(1.715)), blade=0.44)
cp.antenna(d, (-0.99, Y(1.50), S0.z(-0.99, Y(1.50))), h=0.60)

rig = cp.lamp_rig(root, lamps)        # before the mesh of the details is frozen
d.to_object("body_details", body)

# ------------------------------------------------------------------ cabin: dash, wheel, two buckets, a bench, console
it = Geo()
cp.dashboard(it, Y(1.81), Y(2.14), 1.005, 0.885, 0.62, cluster_x=0.42)
cp.steering_wheel(it, (0.42, Y(2.37), 0.985), tilt=22.0, r=0.19, spokes=3, column=0.26)
for sx in (1, -1):
    cp.seat(it, sx * 0.42, Y(2.52), 0.64, w=0.56, cushion=0.50, back_h=0.60, recline=18.0)
cp.seat(it, 0.0, Y(3.24), 0.62, w=1.10, cushion=0.48, back_h=0.50, recline=22.0, headrest=False, bench=True)
it.rbox((-0.10, Y(2.20), 0.39), (0.10, Y(3.12), 0.60), "Dash", 0.03)
cp.gear_lever(it, 0.0, Y(2.50), 0.60, h=0.16)
it.rbox((-0.80, Y(3.90), 0.925), (0.80, Y(4.25), 0.955), "Interior", 0.01)      # parcel shelf trim
cp.rearview_mirror(it, (0.0, Y(2.22), 1.445))
it.to_object("body_interior", body)

# ------------------------------------------------------------------ underside: twin exhausts, driveline, axle, tank
u = Geo()
for sx in (1, -1):
    u.tube([(sx * 0.22, Y(1.15), 0.215), (sx * 0.28, Y(1.9), 0.205), (sx * 0.30, Y(3.0), 0.205)], 0.030, "Exhaust", 8)
    u.rbox((sx * 0.20, Y(3.0), 0.150), (sx * 0.42, Y(3.62), 0.245), "Exhaust", 0.04)                 # silencer
    u.tube([(sx * 0.32, Y(3.62), 0.20), (sx * 0.50, Y(4.25), 0.30), (sx * 0.62, Y(4.75), 0.385), (sx * 0.62, YBn - 0.20, 0.385)], 0.028, "Exhaust", 8)
    u.rbox((sx * 0.52, Y(3.35), 0.225), (sx * 0.58, Y(4.62), 0.255), "Chassis", 0.008)               # leaf spring
    u.cyl((sx * 0.57, WB_R, 0.30), (sx * 0.86, WB_R, WR), 0.035, "Chassis", 8)                       # axle end in the well
    u.cyl((sx * 0.57, WB_F, 0.33), (sx * 0.84, WB_F, WR), 0.022, "Chassis", 8)                       # steering arm
    u.cyl((sx * 0.57, WB_F + 0.10, 0.25), (sx * 0.82, WB_F, WR - 0.09), 0.020, "Chassis", 8)         # lower arm
u.cyl((0.0, Y(2.05), 0.215), (0.0, WB_R - 0.10, 0.225), 0.034, "Chassis", 10)                        # prop shaft
u.ball((0.0, WB_R, 0.235), 0.115, "Chassis", 12, 6)                                                  # differential
u.cyl((-0.57, WB_R, 0.235), (0.57, WB_R, 0.235), 0.045, "Chassis", 10)                               # axle tube
u.rbox((-0.62, Y(0.94), 0.185), (0.62, Y(1.06), 0.255), "Chassis", 0.02)                             # K-member
u.rbox((-0.16, Y(1.08), 0.165), (0.16, Y(1.52), 0.255), "Chassis", 0.03)                             # sump
u.rbox((-0.13, Y(1.52), 0.180), (0.13, Y(2.08), 0.255), "Chassis", 0.04)                             # gearbox
u.rbox((-0.46, Y(4.32), 0.255), (0.46, Y(4.90), 0.345), "Chassis", 0.03)                             # tank
u.to_object("body_under", body)

# ------------------------------------------------------------------ wheels: Magnum 500 (five bright spokes on a dark dish)
W = 0.27
RIM = 0.225
af = cw.flange_a(W)
wheel = dict(R=WR, W=W, rim_R=RIM, rim_mat="Chrome", N=40, tyre=dict(grooves=3, bulge=0.012),
             face=[dict(kind="disc", prof=[(af - 0.050, 0.0), (af - 0.050, 0.075), (af - 0.062, 0.11), (af - 0.050, RIM - 0.016)],
                        th=0.012, mat="RimDark", wall="RimDark", holes=dict(n=5, shape="round", r=0.158, d=0.036, phase=54.0)),
                   dict(kind="spokes", n=5, r0=0.045, r1=RIM - 0.008, a0=af - 0.020, a1=af - 0.030, w0=0.074, w1=0.058, th=0.034, mat="Chrome",
                        side_mat="ChromeDark", curve=1.6),
                   dict(kind="cap", r=0.046, a=af - 0.016, h=0.016, mat="Chrome", shape="flat", badge=("BadgeRed", 0.022)),
                   dict(kind="lugs", n=5, r=0.066, a=af - 0.022, mat="Chrome", phase=54.0)])
cw.add_wheels(root, wheel, wheel, TRACK, TRACK, WB_F, WB_R)

# ------------------------------------------------------------------ z-fighting, checks, report, save
print("SILHOUETTE ERR", cp.silhouette(cp.Surf(body, cabin, *panes), Y, TOP))
cp.finish(root, rig, NAME, OUT)
