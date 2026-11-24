"""
The formula car ("Formula", in the slot of the Kenney kit's race): an open-wheel single-seater of today's kind - a
slim nose resting on a wing as wide as the car, a tub with the cockpit under a halo (a helmet in it), side pods
standing clear of the floor on an undercut, the air box behind the driver's head running down the engine cover with
its fin, a wide floor ending in a diffuser, a rear wing between tall end plates over a beam wing, wishbones out to
slick tyres on covered wheels.
Built for Unity (ARABA_MODELI_TEKNIK.md): the upper body from designed surfaces (carskin.py), wings, suspension,
floor and wheels from carparts.py / carwheels.py. No lettering, no emblems, no plates, no numbers.

  blender -b --python gen_race.py -- <out .blend>

Blender: Z up, front -Y, car's left +X, metres, ground Z=0.
"""
import bpy, bmesh, math, sys, os
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import carparts as cp
import carwheels as cw
import carskin as sk
from carparts import Geo, lerp, lin, clamp, smooth01
from carskin import Pchip, Region, Line
from mathutils import Vector

NAME = "race"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None

cp.reset()
cp.materials(CarPaint=((0.72, 0.08, 0.06), 0.35, 0.30),
             Helmet=((0.82, 0.82, 0.80), 0.0, 0.35),
             TyreBand=((0.86, 0.66, 0.06), 0.0, 0.60),                    # the tyres' marking: a plain yellow line
             RimCover=((0.060, 0.062, 0.068), 0.3, 0.50))

# ------------------------------------------------------------------ the measures the game takes
AXF, AXR = -1.42, 1.34          # axles
TF, TR = 0.800, 0.760           # half tracks
WR = 0.32                       # tyre radius (front and rear)
WF_, WRR = 0.290, 0.370         # tyre widths
YF, YR = -2.16, 1.84            # the nose's tip, the tail's end (the upper body)
X_FW, X_RW = 0.930, 0.487       # the end plates' inner faces: front wing, rear wing
Y_FW, Y_RW = -2.27, 1.92        # the front wing's leading edge, the rear end plates' trailing edge
FLOOR = (0.085, 0.110)          # the floor's underside and top

# ------------------------------------------------------------------ top view of the upper body: nose, tub, the pods
# standing out behind their swept inlets, the waist drawn in before the rear wheels, the gearbox, the tail
PTS = [(0.0, YF), (0.060, YF), (0.150, AXF), (0.255, -0.80), (0.265, -0.44), (0.700, -0.22), (0.715, 0.30), (0.400, 1.08), (0.250, 1.50),
       (0.130, YR), (0.0, YR)]
RAD = [0.045, 0.6, 0.5, 0.05, 0.07, 0.5, 0.6, 0.5, 0.04]


def outline(x, y):
    return x, (y + 0.004 * min(x / 0.06, 1.0) ** 2 * smooth01((YF + 0.06 - y) / 0.06)
               - 0.004 * min(x / 0.13, 1.0) ** 2 * smooth01((y - YR + 0.06) / 0.06))


G = sk.Guide([outline(p.x, p.y) for p in sk.arc_path(PTS, RAD, 0.004)])
G.T[0], G.T[-1] = (1.0, 0.0), (-1.0, 0.0)
assert np.all(np.diff(G.P[:, 1]) > -1e-9), "outline folds back"
U = G.U
uy = G.u_of_y

# ------------------------------------------------------------------ the upper surfaces, one height over (x, y): along
# the centre line the nose, the tub's rim, the head rest, the air box and the engine cover's spine (ZCEN); beside it,
# from X0 on, a flank FLW wide down to the deck (EZ: the pods' tops, the gearbox's shoulders)
ZCEN = Pchip([-2.30, -2.16, -2.00, -1.70, -1.42, -1.10, -0.80, -0.68, -0.30, 0.06, 0.18, 0.34, 0.50, 0.70, 0.90, 1.10, 1.34, 1.60, 1.84, 2.00],
             [0.200, 0.235, 0.290, 0.380, 0.455, 0.525, 0.590, 0.605, 0.620, 0.640, 0.670, 0.930, 0.955, 0.900, 0.780, 0.660, 0.550, 0.460, 0.385, 0.340])
EZ = Pchip([-0.60, -0.44, -0.22, 0.00, 0.40, 0.80, 1.08, 1.50, 1.84, 2.00], [0.500, 0.500, 0.505, 0.500, 0.470, 0.385, 0.320, 0.325, 0.335, 0.335])
X0 = Pchip([-2.20, -0.60, -0.44, 0.05, 0.20, 0.34, 0.60, 1.10, 1.34, 1.84], [0.400, 0.400, 0.262, 0.262, 0.200, 0.085, 0.080, 0.060, 0.050, 0.040])
FLW = Pchip([-0.60, 0.05, 0.20, 0.34, 0.60, 1.10, 1.34, 1.84], [0.060, 0.055, 0.100, 0.200, 0.200, 0.190, 0.160, 0.085])
ZB = Pchip([-2.30, -2.16, -1.95, -1.50, -1.15, -0.95, -0.50, -0.44, -0.22, 1.08, 1.50, 1.84, 2.00],
           [0.122, 0.122, 0.200, 0.265, 0.230, 0.135, 0.130, 0.135, 0.245, 0.235, 0.215, 0.235, 0.235])                  # the body's lower edge


def t_top(x, y):
    ax = abs(x)
    c = ZCEN(y) - 0.30 * min(ax, 0.30) ** 2
    x0 = X0(y)
    if ax <= x0:
        return c
    e = EZ(y) - 0.045 * clamp((ax - 0.30) / 0.42, 0.0, 1.2) ** 2
    return e + (c - e) * (1.0 - smooth01((ax - x0) / FLW(y)))


def section(u):
    """(z, inward offset) rows, bottom to top, at the guide's point u: a rounded lower edge, the upright side, the
    top edge (row 5: where the upper surface is met) and on past it."""
    x, y, tx, ty = G.at(u)
    zb = ZB(y)
    ze = t_top(x - ty * 0.016, y + tx * 0.016)
    h = ze - zb
    hc = min(h, 0.12)
    return [(zb, 0.25 * hc), (zb + 0.18 * hc, 0.075 * hc), (zb + 0.45 * hc, 0.0), (zb + 0.5 * h, 0.0), (ze - 0.35 * hc, 0.03 * hc), (ze, 0.13 * hc),
            (ze + 0.05, 0.13 * hc + 0.05), (ze + 0.15, 0.13 * hc + 0.15), (ze + 0.30, 0.13 * hc + 0.30)]


US = sorted({0.0, 0.02, U - 0.10, U} | {round(float(u), 4) for u in np.arange(0.07, U - 0.12, 0.06)})
side = sk.Side(G, [(u, section(u)) for u in US])

# ------------------------------------------------------------------ the shell
SETBACK = Pchip([0.0, uy(-1.80), uy(-0.80), uy(-0.44), uy(-0.20), uy(0.50), uy(1.08), uy(1.50), U],
                [0.012, 0.016, 0.022, 0.020, 0.028, 0.030, 0.018, 0.016, 0.012])
ZROWS = [0.16, 0.19, 0.22, 0.25, 0.28, 0.31, 0.34, 0.37, 0.40, 0.43, 0.46, 0.49, 0.52, 0.55, 0.58]
sh = sk.Shell(side, lambda x, y: -1.0, t_top, sk.stations(G, 0.06, 0.02, at=[uy(-0.44), uy(-0.22)]), SETBACK, k=3, zrows=ZROWS,
              top_step=0.06, top_w=0.78)


def tr(a0, z0, a1, z1, r=0.008):
    """A rounded rectangle on the tail, by distance from the tail's centre line."""
    return sk.rrect(U - a1, z0, U - a0, z1, r)


def side_regions(left):
    R, L = [], []
    # ---- the pod's inlet in its swept front face
    u0, u1 = uy(-0.435), uy(-0.225)
    R.append(Region(sk.rrect(u0 + 0.045, 0.280, u1 - 0.030, 0.420, 0.04), level=-0.070, ramp=0.030, mat="GrilleDark", name="inlet"))
    # ---- the tail: the rain light in a dark surround
    R.append(Region(tr(-0.20, 0.262, 0.062, 0.338), level=-0.002, ramp=0.002, mat="Trim", name="tail"))
    R.append(Region(tr(-0.20, 0.272, 0.050, 0.328, 0.006), level=0.002, ramp=0.002, mat="LensRed", name="Brake"))
    return R, L


def sym(half):
    half = [(max(0.0, float(p[0])), float(p[1])) for p in half]
    half[0], half[-1] = (0.0, half[0][1]), (0.0, half[-1][1])
    return half + [(-x, y) for x, y in reversed(half) if x > 1e-6]


# the cockpit's opening
COCKPIT = sym([(p.x, p.y) for p in sk.round_poly([(0.0, -0.70), (0.13, -0.70), (0.185, -0.56), (0.195, -0.06), (0.15, 0.07), (0.0, 0.08)],
                                                 [0, 0.05, 0.05, 0.06, 0.05, 0], 4, closed=False)])


def top_regions():
    R, L = [], []
    # ---- the flanks' edges, for the mesh to follow: the tub's wall over the pod, the air box, the engine cover
    ys = np.linspace(-0.42, 1.76, 37)
    for f in (0.0, 0.5, 1.0):
        pts = [(X0(y) + f * FLW(y), y) for y in ys if X0(y) + f * FLW(y) < sh.xB(y) - 0.025]
        if len(pts) > 1:
            L.append(Line(pts, step=0.2))
    # ---- the head rest's padding, the cockpit's opening with its raised rim, the air box's mouth
    R.append(Region(sym([(p.x, p.y) for p in sk.round_poly([(0.0, -0.02), (0.238, -0.14), (0.246, 0.10), (0.16, 0.195), (0.0, 0.200)],
                                                           [0, 0.04, 0.05, 0.05, 0], 3, closed=False)]), level=None, mat="Trim", name="pad"))
    R.append(Region(sk.offset_poly(COCKPIT, 0.028), inner=COCKPIT, level=0.014, hole=True, ramp_mat="Trim", name="cockpit"))
    R.append(Region(sym([(p.x, p.y) for p in sk.round_poly([(0.0, 0.212), (0.060, 0.212), (0.070, 0.300), (0.0, 0.305)], [0, 0.02, 0.02, 0], 3,
                                                           closed=False)]), level=-0.030, ramp=0.012, mat="GrilleDark", name="airbox"))
    # ---- cooling gills in the pods' shoulders
    for i in range(6):
        y0 = 0.14 + i * 0.056
        R.append(Region(sk.rrect(0.37, y0, 0.61, y0 + 0.026, 0.008), level=-0.010, ramp=0.005, mat="GrilleDark", name="gill"))
    return R, L


root = cp.empty(NAME)
skin, T = sh.build(side_regions, top_regions)

# ------------------------------------------------------------------ lamps (the game wants them): a slim unit on each
# of the front wing's end plates (white, amber over it), the rain light in the tail, a red strip with an amber end
# down each rear end plate
d = Geo()
lamps = {}
for sx, s in ((1, "L"), (-1, "R")):
    d.rbox((sx * (X_FW - 0.010), Y_FW - 0.002, 0.100), (sx * (X_FW + 0.024), Y_FW + 0.034, 0.262), "Trim", 0.006, 1)
    lamps["Headlight_" + s] = d.rbox((sx * (X_FW - 0.007), Y_FW - 0.010, 0.110), (sx * (X_FW + 0.021), Y_FW + 0.010, 0.204), "LensClear", 0.004, 1)
    lamps["TurnFront_" + s] = d.rbox((sx * (X_FW - 0.007), Y_FW - 0.010, 0.212), (sx * (X_FW + 0.021), Y_FW + 0.010, 0.252), "LensAmber", 0.004, 1)
    lamps["Brake_" + s] = sh.tagged(s, "Brake") + d.rbox((sx * (X_RW - 0.003), Y_RW - 0.010, 0.300), (sx * (X_RW + 0.017), Y_RW + 0.005, 0.500),
                                                         "LensRed", 0.003, 1)
    lamps["TurnRear_" + s] = d.rbox((sx * (X_RW - 0.003), Y_RW - 0.010, 0.508), (sx * (X_RW + 0.017), Y_RW + 0.005, 0.568), "LensAmber", 0.003, 1)
rig = cp.lamp_rig(root, lamps)
body, panes = sh.finish(root, [])
SG = cp.Surf(body)


# ------------------------------------------------------------------ wings
def foil(c, t, ang, camber=0.05, n=8):
    """An upside-down wing section [(u, v)] (u forward, v up): chord c, thickness t, its belly down, its trailing
    edge raised 'ang' degrees."""
    top, bot = [], []
    for i in range(n + 1):
        s = (1.0 - math.cos(math.pi * i / n)) / 2.0
        yt = 5.0 * t * (0.2969 * math.sqrt(s) - 0.1260 * s - 0.3516 * s * s + 0.2843 * s ** 3 - 0.1036 * s ** 4)
        zc = -camber * c * 4.0 * s * (1.0 - s)
        top.append((c / 2 - s * c, zc + yt))
        bot.append((c / 2 - s * c, zc - yt))
    a = math.radians(-ang)
    return [(u * math.cos(a) - v * math.sin(a), u * math.sin(a) + v * math.cos(a)) for u, v in top + bot[-2:0:-1]]


def span(x0, x1, y, z0, z1, n=2):
    """A wing's path across the car (always toward +x, so the section's nose looks forward)."""
    return [Vector((lerp(x0, x1, i / n), y, lerp(z0, z1, smooth01(i / n)))) for i in range(n + 1)]


def plate(outline, x0, x1, mat="CarPaint", r=0.02):
    """An upright plate between x0 and x1 from its outline in the side view [(y, z)], on both sides of the car."""
    pts = [(p[0], p[1]) for p in cp.fillet(outline, r, 3, closed=True)] if r > 0 else outline
    for sx in (1, -1):
        d.prism(pts, mat, (min(sx * x0, sx * x1), 0.0, 0.0), (0, 1, 0), (0, 0, 1), abs(x1 - x0))


# front: the main plane right across under the nose, two flaps a side, the end plates
d.sweep([Vector((x, -2.14, 0.118 + 0.006 * abs(x) / X_FW)) for x in (-X_FW, -0.45, 0.0, 0.45, X_FW)], foil(0.26, 0.022, 4.0), "Trim", up=(0, 0, 1))
for sx in (1, -1):
    a, b = (0.105, X_FW) if sx > 0 else (-X_FW, -0.105)
    d.sweep(span(a, b, -1.9575, 0.160 if sx > 0 else 0.150, 0.150 if sx > 0 else 0.160), foil(0.17, 0.016, 14.0), "CarPaint", up=(0, 0, 1))
    a, b = (0.130, 0.600) if sx > 0 else (-0.600, -0.130)
    d.sweep(span(a, b, -1.855, 0.226 if sx > 0 else 0.206, 0.206 if sx > 0 else 0.226), foil(0.11, 0.013, 26.0), "CarPaint", up=(0, 0, 1))
plate([(Y_FW, 0.095), (-1.86, 0.095), (-1.86, 0.250), (-1.95, 0.290), (-2.20, 0.290), (Y_FW, 0.262)], X_FW, X_FW + 0.014)
# rear: main plane and flap between the end plates, the beam wing low between them, the pylon on the tail
d.sweep(span(-X_RW, X_RW, 1.66, 0.800, 0.800), foil(0.30, 0.030, 10.0), "Trim", up=(0, 0, 1))
d.sweep(span(-X_RW, X_RW, 1.852, 0.873, 0.873), foil(0.14, 0.016, 32.0), "CarPaint", up=(0, 0, 1))
d.sweep(span(-X_RW, X_RW, 1.80, 0.400, 0.400), foil(0.13, 0.014, 14.0), "Trim", up=(0, 0, 1))
plate([(1.50, 0.50), (1.60, 0.27), (Y_RW, 0.27), (Y_RW, 0.92), (1.52, 0.92)], X_RW, X_RW + 0.014, r=0.03)
d.prism([(1.46, 0.495), (1.60, 0.445), (1.74, 0.770), (1.58, 0.780)], "Trim", (-0.008, 0.0, 0.0), (0, 1, 0), (0, 0, 1), 0.016)
# the engine cover's fin
d.prism([(0.72, 0.895), (1.50, 0.630), (1.50, ZCEN(1.50) - 0.012)] + [(y, ZCEN(y) - 0.012) for y in (1.34, 1.10, 0.90, 0.72)], "CarPaint",
        (-0.006, 0.0, 0.0), (0, 1, 0), (0, 0, 1), 0.012)

# ------------------------------------------------------------------ the halo: a hoop from the pillar before the driver
# round to the tub's shoulders behind
HOOP = [(0.0, -0.615, 0.866), (0.075, -0.598, 0.868), (0.145, -0.535, 0.868), (0.205, -0.415, 0.862), (0.246, -0.250, 0.846), (0.268, -0.050, 0.803),
        (0.274, 0.100, 0.735), (0.270, 0.190, 0.640)]
HOOP[-1] = (HOOP[-1][0], HOOP[-1][1], SG.z(HOOP[-1][0], HOOP[-1][1]) - 0.015)
d.sweep([Vector((-x, y, z)) for x, y, z in reversed(HOOP[1:])] + [Vector(p) for p in HOOP], cp.rounded_rect(0.058, 0.034, 0.015, 3), "Trim", up=(0, 0, 1))
d.sweep([Vector((0.0, -0.770, SG.z(0.0, -0.770) - 0.015)), Vector((0.0, -0.700, 0.760)), Vector((0.0, -0.630, 0.852))], cp.rounded_rect(0.046, 0.030, 0.012, 3),
        "Trim", up=(1, 0, 0))

# ------------------------------------------------------------------ suspension: wishbones, push and pull rods, track
# rods, drive shafts - flat carbon blades from the body to where the uprights sit inside the wheels
XO_F, XO_R = TF - 0.11, TR - 0.13


def blade(p0, p1, w=0.045):
    for sx in (1, -1):
        d.bar((sx * p0[0], p0[1], p0[2]), (sx * p1[0], p1[1], p1[2]), w, 0.012, "Trim", (0, 0, 1), 0.004)


for inner in ((0.110, -1.66, 0.365), (0.185, -1.14, 0.480)):
    blade(inner, (XO_F, AXF, 0.435))
for inner in ((0.110, -1.66, 0.275), (0.185, -1.14, 0.255)):
    blade(inner, (XO_F, AXF, 0.205))
blade((0.140, -1.38, 0.445), (XO_F - 0.03, AXF, 0.225), 0.030)
blade((0.130, -1.56, 0.360), (XO_F - 0.02, -1.53, 0.330), 0.030)
for inner in ((0.190, 1.08, 0.400), (0.150, 1.60, 0.335)):
    blade(inner, (XO_R, AXR, 0.435))
for inner in ((0.380, 1.08, 0.260), (0.200, 1.60, 0.235)):
    blade(inner, (XO_R, AXR, 0.200))
blade((0.240, 1.22, 0.250), (XO_R - 0.03, AXR, 0.420), 0.030)
blade((0.190, 1.52, 0.290), (XO_R, 1.44, 0.310), 0.030)
for sx in (1, -1):
    d.cyl((sx * 0.22, AXR, 0.300), (sx * XO_R, AXR, WR), 0.020, "Chassis", 8)

# ------------------------------------------------------------------ mirrors, the camera on the air box, the aerial,
# the tail pipe
for sx in (1, -1):
    cp.side_mirror(d, (0.262, -0.50, 0.612), sx, w=0.10, h=0.055, d=0.05, arm=0.13, mat_name="Trim", stalk_drop=0.02, r=0.012)
d.rbox((-0.045, 0.44, 0.957), (0.045, 0.49, 0.974), "Trim", 0.006, 1)
d.rbox((-0.012, 0.45, 0.940), (0.012, 0.48, 0.960), "Trim", 0.003, 1)
cp.antenna(d, (0.0, -1.05, SG.z(0.0, -1.05)), h=0.09, lean=(0.0, 0.0), r=0.003)
cp.exhaust_tip(d, (0.0, YR + 0.004, 0.460), r=0.042, length=0.24, mat_name="Exhaust", N=14)
d.to_object("body_details", body)

# ------------------------------------------------------------------ the cockpit: a dark tub under the opening, the
# driver's shoulders and helmet, the wheel
it = Geo()
rim = [sh.top.P(p[0], p[1], 0.006) for p in sk.offset_poly(COCKPIT, 0.010)]
low = [Vector((p.x * 0.90, p.y, 0.24)) for p in rim]
it.grid([rim, low], "Interior", lambda c: Vector((-c.x, -0.30 - c.y, 0.0)), closed=True)
it.poly(low, "Interior", (0, 0, 1))
it.rbox((-0.165, -0.27, 0.28), (0.165, 0.03, 0.605), "Interior", 0.05, 2)                      # shoulders
HC, HR = Vector((0.0, -0.105, 0.715)), 0.135
it.ball(HC, HR, "Helmet", 16, 8)
it.lathe([(-0.016, HR * 0.985), (-0.012, HR * 1.012), (0.052, HR * 1.012), (0.048, HR * 0.985)], "Trim", HC, (0, 0, 1), 12,
         arc=(math.radians(-90 - 78), math.radians(-90 + 78)))                                 # the visor
a = math.radians(28.0)
ax = Vector((0.0, math.cos(a), math.sin(a)))
vu = Vector((0.0, -math.sin(a), math.cos(a)))
C = Vector((0.0, -0.50, 0.545))
for s in (1, -1):
    it.bar(C + Vector((s * 0.115, 0, 0)) - vu * 0.045, C + Vector((s * 0.115, 0, 0)) + vu * 0.045, 0.030, 0.026, "Dash", ax, 0.009)
it.bar(C - Vector((0.115, 0, 0)), C + Vector((0.115, 0, 0)), 0.075, 0.020, "Dash", ax, 0.008)
it.cyl(C - ax * 0.22, C - ax * 0.01, 0.018, "Dash", 8)
it.to_object("body_interior", body)

# ------------------------------------------------------------------ underside: the bodies' own floors, the keel under
# the pods, the wide floor with its plank and fences, the diffuser
ul = Geo()
sh.underside(ul, [], 0.20, 0.24)
u_ = Geo()
u_.both(ul)
ul.bm.free()
FZ0, FZ1 = FLOOR


def slab(half, z0, z1, mat, r=0.0):
    """A level plate from the left half of its outline in the top view [(x, y)]."""
    pts = [(p[0], p[1]) for p in cp.fillet(half, r, 3)] if r > 0 else list(half)
    u_.prism(sym(pts), mat, (0.0, 0.0, z0), (1, 0, 0), (0, 1, 0), z1 - z0)


slab([(0.0, -1.02), (0.20, -1.02), (0.25, -0.60), (0.27, 0.90), (0.20, 1.45), (0.0, 1.45)], FZ1 - 0.010, 0.270, "CarPaint")       # the keel
slab([(0.0, -1.00), (0.28, -1.00), (0.36, -0.72), (0.74, -0.56), (0.76, 0.70), (0.56, 0.98), (0.53, 1.30), (0.0, 1.30)], FZ0, FZ1, "Trim", 0.03)
slab([(0.0, -0.98), (0.15, -0.98), (0.15, 1.28), (0.0, 1.28)], FZ0 - 0.012, FZ0 + 0.002, "Underbody")                             # the plank
DIFF = [(1.28, FZ0 + 0.012), (1.42, 0.125), (1.57, 0.170), (1.72, 0.225)]                                                         # the diffuser's roof
u_.sweep([Vector((0.0, y, z)) for y, z in DIFF], [(-0.53, -0.006), (0.53, -0.006), (0.53, 0.006), (-0.53, 0.006)], "Trim", up=(0, 0, 1))
for x in (0.17, 0.35, 0.524):
    for sx in (1, -1):
        u_.prism([(1.30, FZ0), (1.72, FZ0 + 0.010), (1.72, 0.222), (1.30, FZ0 + 0.012)], "Trim", (sx * x - 0.005, 0.0, 0.0), (0, 1, 0), (0, 0, 1), 0.010)
for x in (0.40, 0.53, 0.66):                                                                    # the fences at the floor's mouth
    for sx in (1, -1):
        u_.prism([(-0.70 + 0.4 * (x - 0.40), FZ1 - 0.004), (-0.40, FZ1 - 0.004), (-0.40, 0.200), (-0.60 + 0.4 * (x - 0.40), 0.235)], "Trim",
                 (sx * x - 0.004, 0.0, 0.0), (0, 1, 0), (0, 0, 1), 0.008)
u_.to_object("body_under", body)

# ------------------------------------------------------------------ wheels: slicks on covered wheels, a centre nut;
# the rears wider
RIM = 0.205


def wheel(Wd):
    af = cw.flange_a(Wd)
    hw, H, b = Wd / 2, WR - RIM, 0.012
    return dict(R=WR, W=Wd, rim_R=RIM, N=44, tyre=dict(grooves=0, bulge=b, crown=0.006),
                face=[dict(kind="disc", prof=[(af - 0.028, 0.0), (af - 0.028, 0.040), (af - 0.010, 0.065), (af - 0.004, 0.170), (af - 0.012, RIM - 0.010)],
                           th=0.008, mat="RimCover", N=44),
                      dict(kind="cap", r=0.036, a=af - 0.028, h=0.022, mat="ChromeDark", shape="flat"),
                      dict(kind="ring", prof=[(hw + 0.88 * b + 0.0012, RIM + 0.5125 * H), (hw + 0.48 * b + 0.0012, RIM + 0.3875 * H)], mat="TyreBand", N=44)])


cw.add_wheels(root, wheel(WF_), wheel(WRR), TF, TR, AXF, AXR)

# ------------------------------------------------------------------ the onboard camera's place: over the air box, where
# such cars carry theirs (the game takes a node of this name for its hood view; the car has no bonnet to measure one on)
cp.empty("HoodCamera", root).location = (0.0, 0.40, 1.04)

# ------------------------------------------------------------------ z-fighting, checks, report, save
cp.finish(root, rig, NAME, OUT)
