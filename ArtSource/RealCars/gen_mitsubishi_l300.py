"""
The high-roof minibus ("L300"): cab over the front axle, raised roof with three ribs, sliding door on the right.
No lettering. Built for Unity (ARABA_MODELI_TEKNIK.md) from carskin.py surfaces plus carparts.py / carwheels.py. Same wheelbase,
track, tyre size and bounding box as the model before it.

  blender -b --python gen_mitsubishi_l300.py -- <out .blend>

Blender: Z up, front -Y, car's left +X, metres, ground Z=0.
"""
import bpy, bmesh, math, sys, os
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import carparts as cp
import carwheels as cw
import carskin as sk
import carheadlamps_classic as cl
import cartaillamps_classic as tc
from carparts import Geo, lerp, lin, clamp, smooth01
from carskin import Pchip, Region, Line
from mathutils import Vector

NAME = "mitsubishi-l300"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None

cp.reset()
cp.materials(CarPaint=((0.45, 0.58, 0.76), 0.35, 0.30),
             Cladding=((0.060, 0.064, 0.072), 0.0, 0.70),
             Seat=((0.16, 0.17, 0.20), 0.0, 0.75))

AX = 1.21
TRACK = 0.70
WR = 0.35
RA = 0.44
YF, YR, HW = -2.165, 2.03, 0.845
Y_BF, Y_BR = -2.305, 2.105  # bounding box ends
X_MIRROR = 0.98  # bounding box width
Z_SILL, Z_SEAM = 1.15, 1.87  # flank starts leaning in; raised roof seam
ZW0, ZW1 = 1.31, 1.79


def outline(x, y):
    k = x / HW
    y2 = y + 0.015 * k * k * smooth01((-1.95 - y) / 0.2) - 0.010 * k * k * smooth01((y - 1.70) / 0.3)
    return x, y2


G = sk.Guide([outline(p.x, p.y) for p in sk.arc_path([(0, YF), (HW, YF), (HW, YR), (0, YR)], [0.12, 0.26], 0.004)])
G.T[0], G.T[-1] = (1.0, 0.0), (-1.0, 0.0)
assert np.all(np.diff(G.P[:, 1]) > -1e-9), "outline folds back"
U = G.U
uy = G.u_of_y

# section rows: 4 where the wall starts to lean, 7 the raised roof's seam
VAN = [(0.40, 0.045), (0.47, 0.012), (0.55, 0.000), (0.85, 0.000), (Z_SILL, 0.000), (1.26, 0.017), (1.56, 0.063), (Z_SEAM, 0.110), (1.97, 0.136),
       (2.06, 0.160), (2.20, 0.22), (2.40, 0.34)]
NOSE = [(0.42, 0.045), (0.48, 0.012), (0.55, 0.000), (0.75, 0.000), (0.95, 0.000), (1.08, 0.004), (1.14, 0.012), (1.20, 0.05), (1.30, 0.20),
        (1.50, 0.50), (1.80, 0.90), (2.10, 1.30)]
TAIL = [(0.42, 0.045), (0.48, 0.012), (0.55, 0.000), (0.85, 0.000), (1.275, 0.000), (1.50, 0.049), (1.70, 0.093), (Z_SEAM, 0.130), (1.97, 0.156),
        (2.06, 0.180), (2.20, 0.26), (2.40, 0.42)]
side = sk.Side(G, [(0.0, NOSE), (0.60, NOSE), (uy(-1.90), VAN), (uy(1.55), VAN), (U - 0.50, TAIL), (U, TAIL)],
               kinks={4: [(0.0, 0.0), (0.60, 0.0), (uy(-1.90), 0.6), (uy(1.55), 0.6), (U - 0.50, 1.0), (U, 1.0)],
                      7: [(0.0, 0.0), (0.60, 0.0), (uy(-1.90), 1.0), (U, 1.0)]})

ZP = sk.profile([(-2.50, 0.457), (-1.36, 1.870), (-0.84, 2.100), (1.75, 2.100), (2.35, 1.500)], [0.22, 0.45, 0.25])


def t_low(x, y):
    z = min(1.275 + (y + 1.84) * 0.477, 1.60)
    return z + 0.012 * (1.0 - min(abs(x) / 0.7, 1.2) ** 2)


def t_can(x, y):
    k = (abs(x) / 0.80) ** 2
    return ZP(y - 0.06 * k * (1.0 - smooth01((y + 1.3) / 0.4))) + 0.012 - 0.035 * x * x


SETBACK = Pchip([0.0, 0.75, uy(-1.95), uy(-1.75), uy(-1.30), uy(1.60), U - 0.60, U],
                [0.020, 0.022, 0.025, 0.022, 0.035, 0.035, 0.035, 0.035])
ZROWS = [0.48, 0.52, 0.58, 0.64, 0.70, 0.76, 0.82, 0.88, 0.94, 1.00, 1.06, 1.21, 1.33, 1.41, 1.49, 1.57, 1.65, 1.73, 1.81, 1.92, 2.00]
sh = sk.Shell(side, t_low, t_can, sk.stations(G, 0.075, 0.035), SETBACK, k=3, zrows=ZROWS, top_w=0.9)
Y_COWL = sh.feet[0]


def zt(y):
    return sh.z_top(uy(y))


def SV(pts):
    """Side view (y, z) -> the side patch's (u, z)."""
    return [(uy(p[0]), p[1]) for p in pts]


def pane(y0, y1, m=0.06, r=0.04, step=0.05):
    """A window of the band between y0 and y1; under the screen pillar its top follows the pillar (m below it)."""
    ys = list(np.arange(y0, y1 - 1e-6, step)) + [y1]
    n = len(ys)
    pts = [(y, ZW0) for y in ys] + [(y, min(ZW1, zt(y) - m)) for y in reversed(ys)]
    rr = [0.0] * (2 * n)
    for k in (0, n - 1, n, 2 * n - 1):
        rr[k] = r
    return [(p.x, p.y) for p in sk.round_poly(pts, rr, 3)]


def scan(f, a, b, step=0.004):
    y = a
    while y < b and not f(y):
        y += step
    return y


def tr(a0, z0, a1, z1, r=0.012):
    """A rounded rectangle on the tail, by distance from the tail's centre line."""
    return sk.rrect(U - a1, z0, U - a0, z1, r)


BAND_LVL = -0.003
HL = cl.Unit(side, sk.rrect(0.492, 0.786, 0.710, 0.924, 0.012), depth=0.080, base=BAND_LVL, seat=0.003, crown=0.002, margin=0.010,
             flutes=dict(dir="v", pitch=0.016, amp=0.0022), gap=0.004, gasket=0.006, wall="LampSilver", name=NAME + " head",
             panel="body_panel_headlamp_{s}")
HL.bezel(0.007, 0.0045)
HL.reflector(0.601, 0.855, w=0.192, h=0.114, depth=0.054, bulb=0.012)
TURN = cl.Unit(side, sk.rrect(0.724, 0.786, 0.814, 0.924, 0.012), depth=0.026, base=BAND_LVL, seat=0.003, crown=0.002, margin=0.008,
               flutes=dict(dir="h", pitch=0.016, amp=0.0024), gap=0.004, lens="LensAmber", lens_tag="TurnFront", step=0.018, edge=0.014,
               name=NAME + " turn")

TAIL_LVL = 0.003
TAILS = tc.cluster(side, [(tr(0.715, 1.065, 0.820, 1.187, 0.005), "LensAmber", "TurnRear"),
                          (tr(0.715, 0.957, 0.820, 1.057, 0.005), "LensWhite", "Reverse"),
                          (tr(0.715, 0.803, 0.820, 0.949, 0.005), "LensRed", "Brake")],
                   gap=0.003, gap_mat="Trim", base=TAIL_LVL, seat=0.003, crown=0.001, margin=0.005, name=NAME + "_tail")


Y_D0, Y_D1, Z_CLAD = -1.80, -0.68, 0.625      # the cab door's shut lines; the cladding's upper edge


def door_outline():
    """The cab door: between its shut lines, from the cladding up to the crease where the wall leans in (zf[4]); the
    window frame above stays on the cab."""
    u0 = uy(Y_D0)               # the front shut line stops under the crease
    us = list(np.linspace(uy(Y_D1), u0, 8))
    return [(u0, Z_CLAD), (uy(Y_D1), Z_CLAD)] + [(u, side.zf[4](u)) for u in us]


def slide_path():
    """The sliding side door (the car's right only), glass and all."""
    return SV(sk.rrect(-0.56, 0.64, 0.62, 1.855, 0.04))


def gate_path(grow=0.0):
    """The tailgate's shut line on the tail (its left half, from the centre line); grow: drawn that far outward."""
    return sk.round_poly([(U + 0.2, 0.80 - grow), (U - 0.66 - grow, 0.80 - grow), (U - 0.66 - grow, 1.855 + grow), (U + 0.2, 1.855 + grow)],
                         [0, 0.05 + grow, 0.05 + grow, 0], 3, closed=False)


def side_regions(left):
    R, L = [], []
    us = sh.us
    L.append(Line([(u, side.zf[4](u)) for u in us if u >= uy(-1.90)], sharp=True, step=0.3))
    L.append(Line([(u, side.zf[7](u)) for u in us if sh.z_top(u) > side.zf[7](u) + 0.03], sharp=True, step=0.3))
    R.append(Region([(-0.3, 0.30), (U + 0.3, 0.30), (U + 0.3, 0.625), (-0.3, 0.625)], level=0.006, ramp=0.006, mat="Cladding", step=0.15, name="cladding"))
    for uc in (uy(-AX), uy(AX)):
        R.append(Region(sk.ring((uc, WR), RA + 0.060, 44, -40, 220), inner=sk.ring((uc, WR), RA + 0.016, 44, -40, 220), level=0.030, mat="Cladding",
                        ramp_mat="Cladding", step=0.2))
        R.append(Region(sk.ring((uc, WR), RA + 0.010, 44, -40, 220), inner=sk.ring((uc, WR), RA, 44, -40, 220), level=-0.005, hole=True, ramp_mat="Cladding",
                        step=0.2, name="arch"))
    R.append(Region(sk.strip([(u, 1.005) for u in np.linspace(0.80, U - 0.75, 40)], 0.016), level=None, mat="Trim"))
    R.append(Region(sk.rrect(-0.2, 0.770, 0.824, 0.940, 0.012), level=BAND_LVL, ramp=0.003, mat="Trim"))
    R += HL.regions() + TURN.regions()
    R.append(Region(sk.rrect(-0.2, 0.790, 0.460, 0.920, 0.010), level=-0.022, ramp=0.008, mat="GrilleDark", ramp_mat="Trim", name="grille"))
    R.append(Region(sk.rrect(-0.2, 0.713, 0.570, 0.727, 0.004), level=0.004, ramp=0.003, mat="Chrome"))
    flap = sk.rrect(-0.55, 0.965, 0.55, 1.080, 0.03)
    rg, ln = sk.gap(flap, [flap], width=0.006, depth=0.004)
    R += rg
    L += ln
    R.append(Region(tr(0.708, 0.793, 0.827, 1.197, 0.010), level=TAIL_LVL, ramp=0.003, mat="Trim"))
    for un in TAILS:
        R += un.regions()
    g = tr(-0.2, 1.36, 0.60, 1.80, 0.05)
    R.append(Region(sk.offset_poly(g, 0.020), mat="Rubber"))
    R.append(Region(g, level=-0.004, ramp=0.003, mat="Glass", ramp_mat="Rubber", name="glass_rear"))
    R.append(Region(tr(-0.2, 1.035, 0.085, 1.075, 0.008), level=0.006, ramp=0.004, mat="Trim"))
    y0 = scan(lambda y: min(ZW1, zt(y) - 0.06) - ZW0 > 0.12, -1.85, -1.0)
    for nm, a, b in (("glass_a", y0, -0.725), ("glass_b", -0.49, 0.565), ("glass_c", 0.675, 1.765)):
        g = pane(a, b)
        R.append(Region(SV(sk.offset_poly(g, 0.020)), mat="Rubber"))
        R.append(Region(SV(g), level=-0.004, ramp=0.003, mat="Glass", ramp_mat="Rubber", name=nm))
    GR, GL = [], []
    paths = [(SV([(Y_D0, 0.64), (Y_D0, 1.235)]), False), (SV([(Y_D1, 0.64), (Y_D1, 1.855)]), False), (gate_path(), False)]
    if not left:
        paths.append((slide_path(), True))
        R.append(Region(SV(sk.rrect(0.66, 1.012, 1.62, 1.058, 0.010)), level=0.006, ramp=0.006, mat="Trim"))
    else:
        flap = SV(sk.rrect(1.72, 0.86, 1.86, 0.99, 0.02))
        rg, ln = sk.gap(flap, [flap], width=0.006, depth=0.004)
        R += rg
        L += ln
    for path, closed in paths:
        rg, ln = sk.groove(path, closed=closed)
        GR += rg
        GL += ln
    return R + GR, L + GL


def sym(half):
    half = [(max(0.0, float(p[0])), float(p[1])) for p in half]
    half[0], half[-1] = (0.0, half[0][1]), (0.0, half[-1][1])
    return half + [(-x, y) for x, y in reversed(half) if x > 1e-6]


def screen(e1, e2, xs_of, r=0.06):
    """A screen's outline between two edges y = e(x) and its sides x = xs_of(y)."""
    x1 = x2 = 0.5
    for _ in range(12):
        x1 = xs_of(e1(x1))
        x2 = xs_of(e2(x2))
    pts = [(x, e1(x)) for x in np.linspace(0.0, x1, 7)]
    pts += [(xs_of(y), y) for y in np.linspace(e1(x1), e2(x2), 7)[1:-1]]
    pts += [(x, e2(x)) for x in np.linspace(x2, 0.0, 6)]
    rr = [0.0] * len(pts)
    rr[6] = rr[12] = r
    return sym([(p.x, p.y) for p in sk.round_poly(pts, rr, 4, closed=False)])


def top_regions():
    R, L = [], []
    for c in sh.creases:
        L.append(Line(c, sharp=True, step=0.2))
    g = screen(lambda x: sh.ycr(0, x) + 0.030, lambda x: -1.405 + 0.06 * (x / 0.8) ** 2, lambda y: sh.xB(y) - 0.050)
    R.append(Region(sk.offset_poly(g, 0.018), mat="Rubber"))
    R.append(Region(g, level=-0.004, ramp=0.003, mat="Glass", ramp_mat="Rubber", name="glass_front"))
    for x in (0.0, 0.30):
        R.append(Region(sk.rrect(x - 0.055, -0.62, x + 0.055, 1.58, 0.03), level=0.012, ramp=0.020, sharp=(False, False)))
    return R, L


_gp = gate_path()
PANELS = [
    sk.Panel("grille", tags=("grille",), cavity=0.03),
    sk.Panel("door", side=door_outline(), per_side=True, cavity=sk.Doorway()),
    sk.Panel("rdoor", side=slide_path(), per_side=True, sides="R", cavity=None),     # the sliding door (right only); behind it: the cabin
    sk.Panel("boot", side=[(p.x, p.y) for p in _gp], cavity=None),
]
root = cp.empty(NAME)
skin, T = sh.build(side_regions, top_regions, PANELS)
HL.cavity(skin)
rig = cp.lamp_rig(root, {})
LAMPS = cl.build([HL, TURN], rig)
TAIL_OBJS = tc.build(TAILS, rig)
it = Geo()
sh.lining(it, lambda y: 1.26, Y_COWL - 0.1, YR + 0.1)
X_GATE = side.P(U - 0.66, 1.2).x
gl = Geo()          # the tailgate's inner skin goes with it
mine = [f for f in it.bm.faces if f.calc_center_median().y > 1.85 and abs(f.calc_center_median().x) < X_GATE and f.calc_center_median().z < 1.855]
vm = {}
for f in mine:
    vs = [vm.setdefault(v, gl.bm.verts.new(v.co)) for v in f.verts]
    gl._face(vs, it.slots[f.material_index], f.smooth)
bmesh.ops.delete(it.bm, geom=mine, context='FACES')
body, panes = sh.finish(root, [("glass_front", "LR", "body_glass_front"), ("glass_rear", "LR", "body_panel_boot_glass"), ("glass_a", "L", "body_panel_door_L_glass"),
                               ("glass_b", "L", "body_glass_L2"), ("glass_c", "L", "body_glass_L3"), ("glass_a", "R", "body_panel_door_R_glass"),
                               ("glass_b", "R", "body_panel_rdoor_R_glass"), ("glass_c", "R", "body_glass_R3")])
cl.attach(LAMPS, body)
tc.attach(TAIL_OBJS, body)
PO = sh.panel_objs


SG = cp.Surf(body, *panes, *PO.values())
cp.merge_into(PO["body_panel_boot"], gl)
gl.bm.free()


def mx(p, sx):
    return Vector((sx * p.x, p.y, p.z))


def across(pts):
    """A path across the car from its mirror image to itself (pts: the left half, from the centre line outward)."""
    return [Vector((-p.x, p.y, p.z)) for p in reversed(pts[1:])] + list(pts)


d = Geo()
for front in (True, False):
    bg = Geo()
    usb = np.linspace(0.0, 0.71 + 0.19 + 0.20, 26) if front else np.linspace(U, U - 0.60 - 0.38 - 0.14, 26)
    half = []
    for u in usb:
        x, y, tx, ty = G.at(float(u))
        o = (0.0165 + 0.055 * abs(tx)) if front else 0.0070
        half.append(Vector((x + ty * o, y - tx * o, 0.54 if front else 0.52)))
    bg.sweep(across(half) if front else across(half)[::-1], cp.rounded_rect(0.13, 0.32 if front else 0.28, 0.04, 3), "Cladding", up=(0, 0, 1))
    face = [p + Vector((0, -0.0655 if front else 0.0655, 0)) for p in half[:13]]
    for dz in ((-0.08, 0.06) if front else (-0.01,)):
        bg.sweep([p + Vector((0, 0, dz)) for p in across(face)][::(1 if front else -1)], cp.rounded_rect(0.004, 0.08, 0.001, 1), "Trim", up=(0, 0, 1))
    if front:
        for sx in (1, -1):
            bg.rbox((sx * 0.61, Y_BF + 0.0005, 0.57), (sx * 0.74, Y_BF + 0.012, 0.63), "LensAmber", 0.004, 1)
    bg.to_object("body_panel_bumper_" + ("front" if front else "rear"), body)
gb = Geo()
for z in np.linspace(0.812, 0.898, 4):
    gb.sweep(across([side.P(u, z, -0.010) for u in (0.0, 0.22, 0.445)]), [(-0.005, -0.004), (0.006, -0.004), (0.006, 0.004), (-0.005, 0.004)], "ChromeDark", up=(0, 0, 1))
cp.merge_into(PO["body_panel_grille"], gb)
gb.bm.free()
hg = Geo()
cp.door_handle(hg, SG, -0.825, 1.15, 1, 0.16, "grip", mat_name="Trim")
cp.merge_into(PO["body_panel_door_L"], hg)
cp.merge_into(PO["body_panel_door_R"], hg, mirror=True)
hg.bm.free()
Mg = Geo()
cp.side_mirror(Mg, (X_MIRROR - 0.18, -1.64, 1.33), 1, w=0.12, h=0.23, d=0.07, arm=0.06, mat_name="Trim", r=0.016)
cp.side_pair(Mg, "body_panel_mirror", body)
Lg = Geo()
Lg.rbox((0.765, -0.71, 0.29), (0.868, 0.71, 0.37), "Trim", 0.02, 2)
Lg.rbox((0.57, 1.695, 0.24), (0.82, 1.72, 0.62), "Rubber", 0.006, 1)
d.both(Lg)
Lg.bm.free()
xs = SG.x(-0.42, 1.10, -1)
hg = Geo()
hg.rbox((-xs - 0.026, -0.455, 1.03), (-xs + 0.012, -0.385, 1.18), "Trim", 0.01, 2)
cp.merge_into(PO["body_panel_rdoor_R"], hg)
hg.bm.free()
cp.wiper(d, SG, (0.56, Y_COWL + 0.035), (0.22, Y_COWL + 0.075), blade=0.42)
cp.wiper(d, SG, (-0.06, Y_COWL + 0.035), (-0.40, Y_COWL + 0.075), blade=0.42)
wg = Geo()
p0, p1 = side.P(U, 1.385, 0.012), side.P(U - 0.28, 1.43, 0.016)
wg.bar(p0, p1, 0.014, 0.007, "Trim", (0, 1, 0.27), 0.002)
wg.bar(side.P(U - 0.10, 1.40, 0.022), side.P(U - 0.46, 1.46, 0.022), 0.016, 0.010, "Rubber", (0, 1, 0.27), 0.002)
cp.merge_into(PO["body_panel_boot"], wg)
wg.bm.free()
# where the tailgate was: its jambs round the opening and the sill down to the load floor
ZFL = 0.56
jg = Geo()
rp = [(p.x, p.y) for p in gate_path(0.002)]
rp = [(U, rp[0][1])] + [q for q in rp if q[0] < U - 1e-6] + [(U, rp[-1][1])]
outs = [side.P(u, z, -0.006) for u, z in rp]
ins = [p - side.nrm(u, z) * 0.030 for p, (u, z) in zip(outs, rp)]
C3 = side.P(U - 0.33, 1.33)
jg.grid([outs, ins], "CarPaint", lambda c: Vector((C3.x - c.x, C3.y - c.y, C3.z - c.z)))
yin, zin = ins[0].y, ins[0].z
jg.grid([[(x, yin, zin) for x in (0.0, X_GATE)], [(x, yin, ZFL) for x in (0.0, X_GATE)]], "Interior", (0, 1, 0))
jg.grid([[(x, 1.80, ZFL) for x in (0.0, X_GATE)], [(x, yin, ZFL) for x in (0.0, X_GATE)]], "Interior", (0, 0, 1))
d.both(jg)
jg.bm.free()
print("TAILGATE opening half width %.3f, jamb inner y %.3f at the sill z %.3f" % (X_GATE, yin, zin))
cp.antenna(d, (-0.74, -1.74, SG.z(-0.74, -1.74)), h=0.70, lean=(0.0, 0.55))
cp.exhaust_tip(d, (-0.52, YR + 0.03, 0.335), r=0.026, length=0.22)
d.to_object("body_details", body)

ys = list(np.arange(-1.80, 1.80, 0.3)) + [1.80]
wall = [(side.P(uy(y), 1.26).x - 0.03, y, 1.264) for y in ys]
for sx in (1, -1):
    it.grid([[(sx * w[0], w[1], ZFL) for w in wall], [(sx * w[0], w[1], w[2]) for w in wall]], "Interior", (-sx, 0, 0))
it.grid([[(-w[0], w[1], ZFL) for w in wall], [(w[0], w[1], ZFL) for w in wall]], "Interior", (0, 0, 1))
w0, w1 = wall[0], wall[-1]
it.poly([(-w0[0], w0[1], ZFL), (w0[0], w0[1], ZFL), (w0[0], w0[1], w0[2]), (-w0[0], w0[1], w0[2])], "Interior", (0, 1, 0))
it.poly([(-w1[0], w1[1], ZFL), (w1[0], w1[1], ZFL), (w1[0], w1[1], w1[2]), (-w1[0], w1[1], w1[2])], "Interior", (0, -1, 0))
it.rbox((-0.78, -1.80, ZFL), (0.78, -0.74, 0.84), "Interior", 0.02)
cp.dashboard(it, -1.81, -1.54, 1.20, 0.75, 0.90, cluster_x=0.42)
cp.steering_wheel(it, (0.42, -1.37, 1.23), tilt=48.0, r=0.21, spokes=2, column=0.26)
for sx in (1, -1):
    cp.seat(it, sx * 0.44, -1.33, 1.10, w=0.50, cushion=0.44, back_h=0.60, recline=10.0)
it.rbox((-0.17, -1.52, 0.84), (0.17, -0.80, 1.04), "Interior", 0.04)
cp.gear_lever(it, 0.10, -1.30, 1.04, h=0.22)
cp.seat(it, 0.0, -0.36, 0.82, w=1.36, cushion=0.42, back_h=0.56, recline=10.0, bench=True)
cp.seat(it, 0.0, 0.50, 0.82, w=0.90, cushion=0.42, back_h=0.56, recline=10.0, bench=True)
cp.rearview_mirror(it, (0.0, -1.43, 1.80))
sk.open_sides(it)
it.to_object("body_interior", body)

ul = Geo()
wells = []
for yc in (-AX, AX):
    rim = [side.P(uy(yc) + RA * math.cos(math.radians(a)), WR + RA * math.sin(math.radians(a)), -0.005) for a in lin(-25.0, 205.0, 41)]
    wells.append((rim, (yc, WR)))
sh.underside(ul, wells, 0.48, 0.42)

u_ = Geo()
u_.both(ul)
ul.bm.free()
u_.rbox((-0.20, -1.25, 0.26), (0.20, -0.70, 0.40), "Chassis", 0.04)
u_.rbox((-0.13, -0.70, 0.28), (0.13, -0.25, 0.40), "Chassis", 0.04)
u_.cyl((0.0, -0.25, 0.33), (0.0, AX - 0.12, 0.33), 0.032, "Chassis", 10)
u_.ball((0.0, AX, 0.33), 0.12, "Chassis", 12, 6)
u_.cyl((-0.48, AX, 0.33), (0.48, AX, 0.33), 0.045, "Chassis", 10)
for sx in (1, -1):
    u_.cyl((sx * 0.47, AX, 0.34), (sx * 0.62, AX, WR), 0.04, "Chassis", 8)
    u_.cyl((sx * 0.47, -AX, 0.38), (sx * 0.62, -AX, WR), 0.022, "Chassis", 8)
    u_.cyl((sx * 0.47, -AX + 0.15, 0.36), (sx * 0.61, -AX, WR - 0.10), 0.024, "Chassis", 8)
    u_.rbox((sx * 0.36, -2.0, 0.33), (sx * 0.44, 1.95, 0.395), "Chassis", 0.012)
    u_.rbox((sx * 0.44, 0.72, 0.30), (sx * 0.49, 1.70, 0.33), "Chassis", 0.008)
u_.tube([(-0.22, -0.95, 0.30), (-0.28, -0.2, 0.30), (-0.28, 0.25, 0.30)], 0.028, "Exhaust", 8)
u_.rbox((-0.40, 0.25, 0.235), (-0.18, 0.75, 0.335), "Exhaust", 0.04)
u_.tube([(-0.30, 0.75, 0.30), (-0.30, 1.0, 0.36), (-0.52, 1.45, 0.335), (-0.52, YR - 0.10, 0.335)], 0.025, "Exhaust", 8)
u_.rbox((0.05, 0.10, 0.27), (0.42, 0.68, 0.388), "Chassis", 0.04)
u_.to_object("body_under", body)

W = 0.21
RIM = 0.19
af = cw.flange_a(W)
wheel = dict(R=WR, W=W, rim_R=RIM, N=40, tyre=dict(grooves=4, groove_w=0.009, bulge=0.012),
             face=[dict(kind="disc", prof=[(af - 0.010, 0.040), (af - 0.010, 0.075), (af - 0.030, 0.098), (af - 0.030, 0.140), (af - 0.012, RIM - 0.014)],
                        th=0.006, mat="Rim", wall="RimDark", holes=dict(n=5, shape="trap", r0=0.103, r1=0.140, w0=0.022, w1=0.032, fillet=0.007)),
                   dict(kind="cap", r=0.046, a=af - 0.010, h=0.020, mat="Chrome"),
                   dict(kind="lugs", n=5, r=0.060, a=af - 0.012, mat="RimShade", phase=54.0)])
cw.add_wheels(root, wheel, wheel, TRACK, TRACK, -AX, AX)

# under the cab: a longitudinal four-cylinder diesel in the seats' box, cut at the cab floor (z 0.56), the rest below it
eg = Geo()
cp.engine(eg, (-0.26, -1.42, 0.565), (0.26, -0.84, 0.80), layout="inline", n=4, along_y=True, slant=-15.0, front=-1, diesel=True,
          cover="black", radiator=False, fill=False, sump=0.27, show=0.20)
eg.to_object("body_engine", body)

cp.finish(root, rig, NAME, OUT, panels=[p for p in cp.PANELS if p != "bonnet"] + ["rdoor_R"])
