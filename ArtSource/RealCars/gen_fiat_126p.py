"""The tiny rear-engined two-door ("Serçe Mavi", after the 126p): a short upright box on small wheels.

Built for Unity (ARABA_MODELI_TEKNIK.md) from carskin surfaces plus carparts / carwheels. Same wheelbase, track,
tyre size and bounding box as the model before it. No lettering, no emblems.

  blender -b --python gen_fiat_126p.py -- <out .blend>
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

NAME = "fiat-126p-mavi"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None

cp.reset()
cp.materials(CarPaint=((0.36, 0.52, 0.74), 0.20, 0.35),
             Seat=((0.34, 0.27, 0.19), 0.0, 0.70))

AX = 0.92
TRACK = 0.61
WR = 0.255
RA = 0.30
YF, YR, HW = -1.350, 1.420, 0.700
Y_BF, Y_BR = -1.372, 1.460      # bumper faces (bounding box ends)
X_MIRROR = 0.77                 # mirror tips (bounding box width)
RC = 0.09
UN = UT = 0.58
BELT, ZPRESS = 0.88, 0.615
Y_KNEE = 1.27
TAN = 1.39


def outline(x, y):
    k = x / HW
    f = smooth01((-1.05 - y) / 0.30)
    r = smooth01((y - 1.10) / 0.32)
    y2 = y + 0.010 * k * k * smooth01((-1.20 - y) / 0.15) - 0.008 * k * k * smooth01((y - 1.27) / 0.15)
    return x * (1 - 0.04 * f * f - 0.04 * r * r), y2


G = sk.Guide([outline(p.x, p.y) for p in sk.arc_path([(0, YF), (HW, YF), (HW, YR), (0, YR)], [RC, RC], 0.004)])
G.T[0], G.T[-1] = (1.0, 0.0), (-1.0, 0.0)
assert np.all(np.diff(G.P[:, 1]) > -1e-9), "outline folds back"
U = G.U
uy = G.u_of_y

ZBOT = Pchip([-1.40, -1.35, -1.22, -0.95, 0.95, 1.22, 1.42, 1.50], [0.28, 0.28, 0.215, 0.19, 0.19, 0.20, 0.28, 0.28])
ZE = Pchip([-1.45, -1.35, -1.22, -0.95, -0.74, -0.45, 0.95, Y_KNEE, 1.42, 1.60], [0.672, 0.712, 0.765, 0.815, 0.865, 0.880, 0.885, 0.880, 0.740, 0.572],
           kinks={7: 1.0})
CR = Pchip([-1.45, -1.35, -1.22, -0.95, -0.74, -0.60, 1.10, Y_KNEE, 1.42, 1.60], [0.002, 0.004, 0.010, 0.014, 0.010, 0.0, 0.0, 0.004, 0.006, 0.006])


def t_low(x, y):
    return ZE(y) + CR(y) * (1.0 - min(abs(x) / 0.62, 1.2) ** 2.2)


def section(y, kind):
    """(z, inward offset) rows, bottom to top: sill, the flat flank with its pressed line (row 4), then by kind -
    'cabin': the shoulder rolling in to the foot of the glass (row 6) and the glass up past the rail; 'wing': the
    wing rolling in to the front lid / the engine cover; 'end': nose and tail, upright to their edge."""
    zb = ZBOT(y)
    rows = [(zb, 0.045), (zb + 0.025, 0.018), (zb + 0.075, 0.004), (lerp(zb, ZPRESS, 0.6), 0.000), (ZPRESS, 0.000)]
    if kind == 'cabin':
        return rows + [(0.850, 0.012), (BELT, 0.075), (1.11, 0.141), (1.34, 0.202), (1.55, 0.26), (1.80, 0.33)]
    ze = ZE(y)
    if kind == 'wing':
        return rows + [(ze - 0.070, 0.008), (ze - 0.018, 0.026), (ze + 0.03, 0.07), (ze + 0.15, 0.22), (ze + 0.35, 0.50), (ze + 0.60, 0.85)]
    return rows + [(ze - 0.070, 0.006), (ze - 0.018, 0.009), (ze + 0.03, 0.013), (ze + 0.15, 0.03), (ze + 0.35, 0.06), (ze + 0.60, 0.10)]


SECT = [(-1.24, 'wing'), (-1.05, 'wing'), (-0.90, 'wing'), (-0.78, 'wing'), (-0.62, 'cabin'), (0.00, 'cabin'), (0.90, 'cabin'), (1.18, 'cabin'),
        (1.30, 'wing')]
U_C0, U_C1 = uy(-1.24), uy(1.30)
side = sk.Side(G, [(0.0, section(YF, 'end')), (UN, section(YF, 'end'))] + [(uy(y), section(y, k)) for y, k in SECT]
               + [(U - UT, section(YR, 'end')), (U, section(YR, 'end'))],
               kinks={4: [(0.0, 0.0), (UN, 0.0), (U_C0, 1.0), (U_C1, 1.0), (U - UT, 0.0), (U, 0.0)],
                      6: [(0.0, 0.0), (uy(-0.78), 0.0), (uy(-0.62), 1.0), (uy(1.18), 1.0), (U_C1, 0.0), (U, 0.0)]})

ZP = sk.profile([(-1.30, 0.364), (-0.247, 1.372), (0.30, 1.376), (0.866, 1.372), (1.60, 0.352)], [0.10, 3.0, 0.12])


def t_can(x, y):
    k = (abs(x) / 0.62) ** 2
    return ZP(y - 0.05 * k * (1.0 - smooth01((y + 0.1) / 0.4)) + 0.04 * k * smooth01((y - 0.55) / 0.3)) - 0.068 * x * x


UR_LID = 0.39
U_KNEE = uy(Y_KNEE)
SETBACK = Pchip([0.0, UN, uy(-1.20), uy(-0.85), uy(-0.55), uy(-0.15), uy(0.85), uy(1.12), U_C1, U - UT, U],
                [0.014, 0.014, 0.024, 0.026, 0.018, 0.022, 0.022, 0.018, 0.022, 0.016, 0.016])
ZROWS = [0.30, 0.36, 0.42, 0.48, 0.54, 0.665, 0.715, 0.765, 0.81, 0.93, 0.98, 1.03, 1.08, 1.13, 1.18, 1.23, 1.28]
sh = sk.Shell(side, t_low, t_can, sk.stations(G, 0.06, 0.028, at=(UN, U_KNEE, U - UT)), SETBACK, k=3, cuts=[(U - UR_LID, 0.008)], zrows=ZROWS,
              top_step=0.065, top_w=0.75)
Y_COWL, Y_FOOT = sh.feet[0], sh.feet[1]


def zt(y):
    return sh.z_top(uy(y))


def SV(pts):
    return [(uy(p[0]), p[1]) for p in pts]


def pane(y0, y1, lo, m, rake=None, r=0.03, step=0.04):
    """A side window: from 'lo' over the glass's foot to 'm' under the roof rail / pillar edge; rake: y where a
    hind edge raked like the rear window meets the foot."""
    ys = list(np.arange(y0, y1 - 1e-6, step)) + [y1]
    n = len(ys)

    def top(y):
        z = zt(y) - m
        return min(z, BELT + lo + (rake - y) * TAN) if rake is not None else z
    pts = [(y, BELT + lo) for y in ys] + [(y, top(y)) for y in reversed(ys)]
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
    return sk.rrect(U - a1, z0, U - a0, z1, r)


TURN_LVL = 0.003
HL = cl.Unit(side, sk.rrect(0.378, 0.549, 0.562, 0.666, 0.014), depth=0.072, seat=0.003, crown=0.002, margin=0.010,
             flutes=dict(dir="v", pitch=0.014, amp=0.0020), gap=0.004, gasket=0.006, wall="LampSilver", name=NAME + " head",
             panel="body_panel_headlamp_{s}")
HL.bezel(0.009, 0.0055)
HL.reflector(0.470, 0.6075, w=0.158, h=0.094, depth=0.046, bulb=0.011)
TURN = cl.Unit(side, sk.rrect(0.400, 0.478, 0.540, 0.516, 0.006), depth=0.020, base=TURN_LVL, seat=0.002, crown=0.003, margin=0.005,
               flutes=dict(dir="v", pitch=0.012, amp=0.0015), gap=0.003, lens="LensAmber", lens_tag="TurnFront", name=NAME + " turn")

# engine lid's shut line runs inboard (a = 0.39) and under the pressed panel (z = 0.475, inboard only)
TAIL_LVL = 0.003
TAILS = tc.cluster(side, [(tr(0.469, 0.635, 0.571, 0.698, 0.005), "LensAmber", "TurnRear"),
                          (tr(0.469, 0.543, 0.571, 0.627, 0.005), "LensRed", "Brake"),
                          (tr(0.469, 0.472, 0.571, 0.535, 0.005), "LensWhite", "Reverse")],
                   gap=0.003, gap_mat="Trim", base=TAIL_LVL, seat=0.003, crown=0.001, margin=0.005, name=NAME + "_tail")


def door_path(ztop=0.836):
    """The door's shut line (side view y, z): open at the top (it ends under the belt); ztop 0.85 closes it on the
    shoulder line (zf[5]) for the panel's outline."""
    return sk.round_poly([(-0.52, ztop), (-0.52, 0.27), (0.33, 0.27), (0.36 + 0.03 * (ztop - 0.836) / 0.566, ztop)], [0, 0.03, 0.03, 0], 3, closed=False)


def lid_side_path():
    (a0, a1), _ = sh.cut_ends(0)
    um = 0.5 * (a0[0] + a1[0])
    return sk.round_poly([(um, 0.5 * (a0[1] + a1[1])), (um, 0.475), (U + 0.2, 0.475)], [0, 0.03, 0], 3, closed=False), (a0, a1), um


def side_regions(left):
    R, L = [], []
    us, zf = sh.us, side.zf
    L.append(Line([(u, zf[4](u)) for u in us if UN + 0.03 <= u <= U - UT - 0.03], sharp=True, step=0.3))
    cab = [u for u in us if uy(-0.60) <= u <= uy(1.16) and sh.z_top(u) > zf[6](u) + 0.03]
    L.append(Line([(u, zf[5](u)) for u in cab], step=0.3))
    L.append(Line([(u, zf[6](u)) for u in cab], sharp=True, step=0.3))
    for uc in (uy(-AX), uy(AX)):
        R.append(Region(sk.ring((uc, WR), RA + 0.034, 40, -40, 220), inner=sk.ring((uc, WR), RA + 0.012, 40, -40, 220), level=0.008, sharp=(True, True), step=0.2))
        R.append(Region(sk.ring((uc, WR), RA + 0.008, 40, -40, 220), inner=sk.ring((uc, WR), RA, 40, -40, 220), level=-0.010, hole=True, step=0.2, name="arch"))
    R.append(Region(SV(sk.rrect(-0.585, 0.224, 0.585, 0.246, 0.005)), level=0.004, ramp=0.003, mat="Trim"))
    R += HL.regions()
    R.append(Region(sk.rrect(0.390, 0.468, 0.550, 0.526, 0.008), level=TURN_LVL, ramp=0.003, mat="Trim"))
    R += TURN.regions()
    R.append(Region(sk.rrect(-0.2, 0.600, 0.345, 0.615, 0.005), level=0.004, ramp=0.003, mat="Chrome"))
    R.append(Region(tr(0.462, 0.462, 0.578, 0.708, 0.010), level=TAIL_LVL, ramp=0.003, mat="Trim"))
    for un in TAILS:
        R += un.regions()
    R.append(Region(tr(-0.2, 0.500, 0.30, 0.620, 0.016), level=-0.006, ramp=0.008))
    R.append(Region(tr(-0.2, 0.650, 0.055, 0.674, 0.006), level=0.008, ramp=0.004, mat="Trim"))
    y0 = scan(lambda y: zt(y) - 0.040 - BELT - 0.020 > 0.07, -0.72, 0.0)
    R.append(Region(SV(sk.offset_poly(pane(y0, 0.30, 0.020, 0.040), 0.014)), mat="Rubber"))
    for nm, a, b, r in (("glass_q", y0, -0.315, 0.02), ("glass_a", -0.285, 0.30, 0.03)):
        R.append(Region(SV(pane(a, b, 0.020, 0.040, r=r)), level=-0.004, ramp=0.003, mat="Glass", ramp_mat="Rubber", name=nm))
    g = pane(0.39, 0.985, 0.020, 0.040, 1.00)
    R.append(Region(SV(sk.offset_poly(g, 0.014)), mat="Rubber"))
    R.append(Region(SV(g), level=-0.004, ramp=0.003, mat="Glass", ramp_mat="Rubber", name="glass_b"))
    R.append(Region(sk.strip([(uy(y), zt(y) - 0.016) for y in np.linspace(-0.22, 0.84, 18)], 0.012), level=0.004, ramp=0.002))
    for z in lin(0.768, 0.834, 4):
        R.append(Region(sk.strip(SV([(1.035, z - 0.007), (1.175, z + 0.007)]), 0.012), level=-0.006, ramp=0.003, mat="Trim"))
    rg, ln = sk.groove(SV(door_path()))
    path, ends, _ = lid_side_path()
    rg2, ln2 = sk.groove(path, start=ends)
    return R + rg + rg2, L + ln + ln2


def sym(half):
    half = [(max(0.0, float(p[0])), float(p[1])) for p in half]
    half[0], half[-1] = (0.0, half[0][1]), (0.0, half[-1][1])
    return half + [(-x, y) for x, y in reversed(half) if x > 1e-6]


def screen(e1, e2, xs_of, r=0.05):
    x1 = x2 = 0.4
    for _ in range(12):
        x1 = xs_of(e1(x1))
        x2 = xs_of(e2(x2))
    pts = [(x, e1(x)) for x in np.linspace(0.0, x1, 7)]
    pts += [(xs_of(y), y) for y in np.linspace(e1(x1), e2(x2), 7)[1:-1]]
    pts += [(x, e2(x)) for x in np.linspace(x2, 0.0, 6)]
    rr = [0.0] * len(pts)
    rr[6] = rr[12] = r
    return sym([(p.x, p.y) for p in sk.round_poly(pts, rr, 4, closed=False)])


def front_lid():
    """The front (luggage) lid's shut line in the top view."""
    B, iA = sh.B, sh.us.index(sh.kinks[0])
    lid = [tuple(p) for p in sk.offset_line(B[:iA + 1], -0.040) if p[1] < sh.ycr(0, p[0]) - 0.11]
    k = len(lid)
    lid += [(x, sh.ycr(0, x) - 0.080) for x in np.linspace(lid[-1][0], 0.0, 8)]
    return sym([(p.x, p.y) for p in sk.round_poly(lid, [0.0] * k + [0.05] + [0.0] * 7, 4, closed=False)])


def lid_top_path():
    _, (b0, b1) = sh.cut_ends(0)
    path = [(0.5 * (b0[0] + b1[0]), 0.5 * (b0[1] + b1[1]))] + [(x, sh.ycr(1, x) + 0.025) for x in (UR_LID, 0.26, 0.13, 0.0)] + [(-0.3, sh.ycr(1, 0.0) + 0.025)]
    return [(p.x, p.y) for p in sk.round_poly(path, [0, 0.03, 0, 0, 0, 0], 4, closed=False)], (b0, b1)


def top_regions():
    R, L = [], []
    for c in sh.creases:
        L.append(Line(c, sharp=True, step=0.2))
    lid = front_lid()
    rg, ln = sk.gap(lid, [lid])
    R += rg
    L += ln
    R.append(Region(sym([(x, sh.ycr(0, x) - 0.062) for x in np.linspace(0, 0.50, 8)] + [(x, sh.ycr(0, x) - 0.012) for x in np.linspace(0.50, 0, 8)]),
                    level=-0.003, ramp=0.003, mat="Trim"))
    for nm, g in (("glass_front", screen(lambda x: sh.ycr(0, x) + 0.028, lambda x: -0.272 + 0.05 * (x / 0.62) ** 2, lambda y: sh.xB(y) - 0.040)),
                  ("glass_rear", screen(lambda x: 0.915 - 0.04 * (x / 0.62) ** 2, lambda x: sh.ycr(1, x) - 0.035, lambda y: sh.xB(y) - 0.040))):
        R.append(Region(sk.offset_poly(g, 0.014), mat="Rubber"))
        R.append(Region(g, level=-0.004, ramp=0.003, mat="Glass", ramp_mat="Rubber", name=nm))
    bk = sh.B[sh.us.index(U_KNEE)]
    L.append(Line([(x, Y_KNEE + (bk[1] - Y_KNEE) * (x / bk[0]) ** 2) for x in np.linspace(0.0, bk[0], 9)], step=0.2))
    for y in lin(1.295, 1.375, 5):
        R.append(Region(sk.rrect(0.06, y - 0.005, 0.33, y + 0.005, 0.004), level=-0.008, ramp=0.003, mat="GrilleDark"))
    path, ends = lid_top_path()
    rg, ln = sk.groove(path, start=ends)
    return R + rg, L + ln


_lp, _le, UM_LID = lid_side_path()
_lt, _ = lid_top_path()
Y_BAY0, Y_BAY1, Z_BAY = 1.16, 1.38, 0.26        # the engine bay's floor behind the rear seat, between the wheel wells
PANELS = [
    sk.Panel("door", side=SV(door_path(0.850)), per_side=True, cavity=sk.Doorway()),
    sk.Panel("bonnet", top=front_lid(), cavity=sk.Tub(0.40, 0.36, -1.08, -0.80, wall="BootLiner")),
    sk.Panel("boot", side=[(p.x, p.y) for p in _lp] + [(U + 0.2, 3.0), (UM_LID, 3.0)], top=_lt + [(-0.3, 4.0), (_lt[0][0], 4.0)],
             seam=(UM_LID, U + 1.0), cavity=sk.Tub(Z_BAY, 0.37, Y_BAY0, Y_BAY1, wall="EngineBay")),
]
root = cp.empty(NAME)
skin, T = sh.build(side_regions, top_regions, PANELS)
HL.cavity(skin)
rig = cp.lamp_rig(root, {})
LAMPS = cl.build([HL, TURN], rig)
TAIL_OBJS = tc.build(TAILS, rig)
it = Geo()
sh.lining(it, lambda y: BELT, Y_COWL - 0.1, YR + 0.1)
body, panes = sh.finish(root, [("glass_front", "LR", "body_glass_front"), ("glass_rear", "LR", "body_glass_rear"), ("glass_q", "L", "body_panel_door_L_vent"),
                               ("glass_a", "L", "body_panel_door_L_glass"), ("glass_b", "L", "body_glass_L3"), ("glass_q", "R", "body_panel_door_R_vent"),
                               ("glass_a", "R", "body_panel_door_R_glass"), ("glass_b", "R", "body_glass_R3")])
cl.attach(LAMPS, body)
tc.attach(TAIL_OBJS, body)
PO = sh.panel_objs
SG = cp.Surf(body, *panes, *PO.values())


def across(pts):
    return [Vector((-p.x, p.y, p.z)) for p in reversed(pts[1:])] + list(pts)


def bar_path(u_end, z, o_end, o_side):
    """A bumper bar's middle line: along the body's outline from the centre line to u_end (measured from that end
    of the outline), standing o_end off the nose / tail and o_side off the flank."""
    pts = []
    for a in list(np.arange(0.0, abs(u_end), 0.02)) + [abs(u_end)]:
        x, y, tx, ty = G.at(a if u_end > 0 else U - a)
        o = lerp(o_side, o_end, tx * tx)
        pts.append(Vector((x + ty * o, y - tx * o, z)))
    return pts


d = Geo()
BUMP = cp.rounded_rect(0.07, 0.12, 0.022, 3)
for nm, path in (("front", bar_path(uy(-1.225), 0.400, (YF - Y_BF) - 0.035, -0.013)), ("rear", bar_path(-(U - uy(1.225)), 0.395, (Y_BR - YR) - 0.035, -0.013))):
    bg = Geo()
    bg.sweep(across(path), BUMP, "Trim", up=(0, 0, 1))
    bg.to_object("body_panel_bumper_" + nm, body)
cp.exhaust_tip(d, (-0.33, YR + 0.03, 0.235), r=0.020, length=0.18)
Lg = Geo()
cp.door_handle(Lg, SG, 0.245, 0.775, 1, 0.13, "flap", mat_name="ChromeDark")
xs = SG.x(0.30, 0.715)
Lg.prism(cp.circle(0.011, 10), "Chrome", (xs - 0.002, 0.30, 0.715), (0, 1, 0), (0, 0, 1), 0.007, bevel=0.002)
cp.merge_into(PO["body_panel_door_L"], Lg)
cp.merge_into(PO["body_panel_door_R"], Lg, mirror=True)
Lg.bm.free()
Mg = Geo()
cp.side_mirror(Mg, (X_MIRROR - 0.150, -0.49, 0.90), 1, w=0.12, h=0.085, d=0.06, arm=0.03, mat_name="Trim", r=0.014)
cp.side_pair(Mg, "body_panel_mirror", body)
cp.wiper(d, SG, (0.40, Y_COWL + 0.045), (0.10, Y_COWL + 0.080), blade=0.34)
cp.wiper(d, SG, (-0.10, Y_COWL + 0.045), (-0.40, Y_COWL + 0.080), blade=0.34)
d.to_object("body_details", body)

ys = list(np.arange(-0.70, 1.12, 0.2)) + [1.12]
wall = [(side.P(uy(y), BELT).x - 0.03, y, BELT + 0.004) for y in ys]
ZFL = 0.30
for sx in (1, -1):
    it.grid([[(sx * w[0], w[1], ZFL) for w in wall], [(sx * w[0], w[1], w[2]) for w in wall]], "Interior", (-sx, 0, 0))
it.grid([[(-w[0], w[1], ZFL) for w in wall], [(w[0], w[1], ZFL) for w in wall]], "Interior", (0, 0, 1))
w0, w1 = wall[0], wall[-1]
it.poly([(-w0[0], w0[1], ZFL), (w0[0], w0[1], ZFL), (w0[0], w0[1], w0[2]), (-w0[0], w0[1], w0[2])], "Interior", (0, 1, 0))
it.poly([(-w1[0], w1[1], ZFL), (w1[0], w1[1], ZFL), (w1[0], w1[1], w1[2]), (-w1[0], w1[1], w1[2])], "Interior", (0, -1, 0))
it.rbox((-0.57, 0.86, ZFL), (0.57, 1.11, 0.80), "Interior", 0.02)
cp.dashboard(it, -0.715, -0.50, 0.85, 0.56, 0.585, cluster_x=0.28, vents=False, console=False)
cp.steering_wheel(it, (0.28, -0.33, 0.83), tilt=28.0, r=0.175, spokes=2, column=0.20)
for sx in (1, -1):
    cp.seat(it, sx * 0.28, -0.24, 0.50, w=0.42, cushion=0.42, back_h=0.50, recline=14.0, thick=0.09, bolster=0.0)
cp.seat(it, 0.0, 0.50, 0.50, w=0.72, cushion=0.36, back_h=0.42, recline=14.0, thick=0.09, headrest=False, bench=True)
cp.gear_lever(it, 0.0, -0.20, 0.30, h=0.22)
cp.rearview_mirror(it, (0.0, -0.29, 1.30), w=0.16, h=0.045)
sk.open_sides(it)
it.to_object("body_interior", body)

ul = Geo()
wells = []
for yc in (-AX, AX):
    rim = [side.P(uy(yc) + RA * math.cos(math.radians(a)), WR + RA * math.sin(math.radians(a)), -0.010) for a in lin(-12.0, 192.0, 37)]
    wells.append(([p for p in rim if p.z > ZBOT(p.y) + 0.004], (yc, WR)))
sh.underside(ul, wells, 0.40, 0.20)

u_ = Geo()
u_.both(ul)
ul.bm.free()
u_.rbox((-0.26, 0.98, 0.115), (0.26, 1.36, 0.215), "Chassis", 0.04)
u_.cyl((-0.38, 1.30, 0.200), (-0.04, 1.30, 0.200), 0.050, "Exhaust", 12)
for sx in (1, -1):
    u_.cyl((sx * 0.20, AX, 0.19), (sx * 0.50, AX, WR), 0.018, "Chassis", 8)
    u_.cyl((sx * 0.37, AX - 0.20, 0.21), (sx * 0.50, AX, WR - 0.07), 0.020, "Chassis", 8)
    u_.cyl((sx * 0.37, -AX, 0.24), (sx * 0.50, -AX, WR), 0.016, "Chassis", 8)
u_.rbox((-0.52, -AX - 0.03, 0.150), (0.52, -AX + 0.03, 0.185), "Chassis", 0.01)
u_.rbox((-0.30, -1.20, 0.17), (0.30, -1.02, 0.215), "Chassis", 0.03)
u_.to_object("body_under", body)
# the exhaust and engine boxes stay above the body's lower edge (seen from the side they read as a loose block)
cp.tuck_under(body, (-AX, AX), RA)

W = 0.15
RIM = 0.1524
af = cw.flange_a(W)
wheel = dict(R=WR, W=W, rim_R=RIM, N=36, lip=0.011, barrel_drop=0.022, tyre=dict(grooves=3, groove_w=0.008, groove_d=0.006, bulge=0.010),
             face=[dict(kind="disc", prof=[(af - 0.010, 0.034), (af - 0.010, 0.066), (af - 0.026, 0.082), (af - 0.026, 0.112), (af - 0.012, RIM - 0.012)],
                        th=0.005, mat="Rim", wall="RimDark", holes=dict(n=8, shape="trap", r0=0.086, r1=0.108, w0=0.012, w1=0.016, fillet=0.004)),
                   dict(kind="cap", r=0.040, a=af - 0.010, h=0.018, mat="Chrome"),
                   dict(kind="lugs", n=4, r=0.052, a=af - 0.012, mat="RimShade", size=0.008, h=0.010, phase=45.0)])
cw.add_wheels(root, wheel, wheel, TRACK, TRACK, -AX, AX)

# under the engine lid: the air-cooled twin, its fan housing on the right
eg = Geo()
xe, ye0, ye1 = 0.30, 1.258, 1.37       # behind the bay's front wall (y 1.24), over the chassis rails and exhaust (z 0.34)
ztop = min(t_low(x, y) for x in np.linspace(-xe, xe, 7) for y in np.linspace(ye0, ye1, 7)) - 0.012 - 0.040
_fb = ((-xe, ye0, 0.345), (xe, ye1, ztop))      # the 126's bay is 12 cm deep: no real twin fits, it fills this box
cp.engine(eg, (-0.60, Y_BAY0 - 0.10, Z_BAY), (0.60, Y_BAY1 + 0.20, 3.0), layout="twin", n=2, front=-1, aircooled=True, cover="black",
          lid=PO["body_panel_boot"], seat="rear", sump=0.14, gearbox=None, fallback=_fb)
eg.to_object("body_engine", body)

cp.finish(root, rig, NAME, OUT, panels=[p for p in cp.PANELS if p != "grille"])
