"""
The wedge supercar ("Countach", the 5000 look): a flat nose rising in one line into a huge raked windscreen, the
flank folded along a waist crease, wheel arch extensions with a chin spoiler, the slanted flat-topped rear arch, a
scoop pressed into each door, air boxes behind the side windows running out over the engine deck, a tail wing.
Built for Unity (ARABA_MODELI_TEKNIK.md) from designed surfaces (carskin.py), with the details and wheels of
carparts.py / carwheels.py. Same wheelbase, tracks, tyre size and bounding box as the model before it. No lettering.

  blender -b --python gen_lamborghini_countach.py -- <out .blend>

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

NAME = "lamborghini-countach"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None

cp.reset()
cp.materials(CarPaint=((0.50, 0.58, 0.70), 0.45, 0.28),
             Seat=((0.42, 0.30, 0.17), 0.0, 0.60))               # tan leather

# ------------------------------------------------------------------ the measures the game takes (kept as they were)
AXF, AXR = -1.10, 1.35          # axles
TF, TR = 0.745, 0.800           # half tracks
WR = 0.31                       # tyre radius (front and rear)
WF_, WRR = 0.224, 0.340         # tyre widths
RAF = 0.358                     # front wheel opening
YF, YR = -2.100, 2.070          # chin spoiler's edge, tail face
Y_PIPE = 2.087                  # the tailpipes' mouths (the bounding box's rear end)
X_MAX = 0.997                   # the rear arch extensions (the bounding box's width)

# ------------------------------------------------------------------ top view: a wedge, narrow at the nose, widest at the
# rear wheels; flat ends, small corners. The arch extensions are not in the outline (they are steps in the sections).
WID = Pchip([-2.10, -2.00, -1.80, -1.50, -1.10, -0.64, -0.30, 0.40, 0.78, 1.10, 1.35, 1.80, 1.95, 2.07],
            [0.780, 0.808, 0.845, 0.868, 0.872, 0.875, 0.878, 0.888, 0.897, 0.925, 0.937, 0.930, 0.920, 0.900])
HW = 0.937


def outline(x, y):
    k = x / HW
    y2 = y + 0.006 * k * k * smooth01((-1.90 - y) / 0.15) - 0.006 * k * k * smooth01((y - 1.90) / 0.15)
    return x * WID(clamp(y, YF, YR)) / HW, y2


G = sk.Guide([outline(p.x, p.y) for p in sk.arc_path([(0, YF), (HW, YF), (HW, YR), (0, YR)], [0.07, 0.07], 0.004)])
G.T[0], G.T[-1] = (1.0, 0.0), (-1.0, 0.0)
assert np.all(np.diff(G.P[:, 1]) > -1e-9), "outline folds back"
U = G.U
uy = G.u_of_y

# ------------------------------------------------------------------ the lines of the side view (functions of y)
ZB = Pchip([-2.2, -1.9, -1.0, 0.8, 1.2, 1.35, 1.8, 2.07, 2.2], [0.18, 0.18, 0.175, 0.175, 0.19, 0.20, 0.23, 0.28, 0.28])          # lower edge
ZW = Pchip([-2.2, -1.8, -1.10, -0.85, -0.3, 0.78, 1.2, 2.2], [0.36, 0.40, 0.52, 0.56, 0.58, 0.60, 0.66, 0.66])                    # waist crease
ZS = Pchip([-0.90, -0.64, -0.30, 0.40, 0.77, 0.83, 1.20, 1.35, 1.80, 2.00, 2.07],
           [0.772, 0.760, 0.745, 0.750, 0.780, 0.800, 0.945, 0.955, 0.925, 0.895, 0.880])                                      # shoulder edge: door top, rear wing top
XS = Pchip([-2.10, -2.00, -1.80, -1.57, -1.10, -0.85, -0.64, -0.30, 0.40, 0.78, 0.84, 1.20, 1.35, 1.80, 2.00, 2.07],
           [0.735, 0.750, 0.790, 0.815, 0.850, 0.845, 0.815, 0.800, 0.800, 0.810, 0.840, 0.870, 0.875, 0.870, 0.860, 0.840])       # ... and its half width
# the lower deck: front lid (dished between the wing tops, which rise over the wheels), engine deck
ZC = Pchip([-2.25, -2.066, -1.80, -1.50, -1.10, -0.85, -0.50, 0.60, 0.90, 1.05, 1.35, 1.80, 2.00, 2.07, 2.25],
           [0.355, 0.405, 0.478, 0.560, 0.668, 0.735, 0.740, 0.740, 0.940, 0.955, 0.958, 0.925, 0.895, 0.882, 0.860])              # on the centre line
ZE = Pchip([-2.25, -2.066, -1.80, -1.50, -1.10, -0.85, -0.60, 0.60, 0.90, 1.20, 1.35, 1.60, 1.80, 2.00, 2.07, 2.25],
           [0.355, 0.405, 0.490, 0.578, 0.715, 0.775, 0.700, 0.700, 0.780, 0.925, 0.945, 0.940, 0.918, 0.888, 0.876, 0.855])       # at the edges
WE = 0.85


def t_low(x, y):
    t = min(abs(x) / WE, 1.05)
    return ZE(y) + (ZC(y) - ZE(y)) * (1.0 - t ** 4)


def flare(y):
    """How far the arch extensions stand out of the body's side."""
    return (0.040 * smooth01((y + 1.60) / 0.06) * (1.0 - smooth01((y + 0.70) / 0.06))
            + 0.062 * smooth01((y - 0.77) / 0.06) * (1.0 - smooth01((y - 1.80) / 0.20)))


def section(y, kind):
    """(z, inward offset) rows, bottom to top. 0-4: sill to waist crease (the arch extensions are steps in these);
    5: shoulder edge; then 'hood': on past the lid's edge - 'cabin': 6 the glass's foot, 8 the roof rail, the flat
    side glass between - 'box': the air box's / rear wing's wall leaning in a little."""
    zb, zw, w, fl = ZB(y), ZW(y), WID(y), flare(y)
    a5 = w - XS(y)
    rows = [(zb, 0.060 - fl), (zb + 0.04, 0.030 - fl), (lerp(zb, zw, 0.40), 0.012 - fl), (lerp(zb, zw, 0.72), 0.004 - fl), (zw, -fl)]
    if kind == 'hood':
        zs = ZE(y) + 0.025
        rows += [(zs, a5), (zs + 0.04, a5 + 0.012), (zs + 0.12, a5 + 0.06), (zs + 0.25, a5 + 0.20), (zs + 0.40, a5 + 0.40), (zs + 0.60, a5 + 0.70)]
    elif kind == 'cabin':
        zs, zr, ar = ZS(y), 1.04, w - 0.505
        rows += [(zs, a5), (zs + 0.02, a5 + 0.012), (0.5 * (zs + 0.02 + zr), 0.5 * (a5 + 0.012 + ar)), (zr, ar), (zr + 0.11, ar + 0.11), (zr + 0.26, ar + 0.26)]
    else:
        zs = ZS(y)
        rows += [(zs, a5), (zs + 0.02, a5 + 0.004), (zs + 0.10, a5 + 0.018), (zs + 0.24, a5 + 0.045), (zs + 0.40, a5 + 0.15), (zs + 0.60, a5 + 0.40)]
    return rows


# nose: 0-1 the chin spoiler's edge, 2 its shelf, 3-5 the bumper face (lamps, intakes); tail: an upright face
NOSE = [(0.175, 0.000), (0.215, 0.000), (0.222, 0.030), (0.262, 0.034), (0.330, 0.036), (0.400, 0.040), (0.44, 0.10), (0.52, 0.28), (0.65, 0.50), (0.85, 0.80), (1.10, 1.10)]
TAIL = [(0.280, 0.030), (0.320, 0.012), (0.400, 0.004), (0.500, 0.000), (0.620, 0.002), (0.800, 0.012), (0.860, 0.020), (0.92, 0.07), (1.00, 0.20), (1.15, 0.40), (1.30, 0.60)]
SECT = [(-1.95, 'hood'), (-1.80, 'hood'), (-1.60, 'hood'), (-1.54, 'hood'), (-1.10, 'hood'), (-0.90, 'hood'), (-0.84, 'cabin'), (-0.70, 'cabin'),
        (-0.64, 'cabin'), (-0.30, 'cabin'), (0.40, 'cabin'), (0.77, 'cabin'), (0.83, 'box'), (1.20, 'box'), (1.35, 'box'), (1.80, 'box'), (1.95, 'box')]
side = sk.Side(G, [(0.0, NOSE), (0.45, NOSE)] + [(uy(y), section(y, k)) for y, k in SECT] + [(U - 0.50, TAIL), (U, TAIL)],
               kinks={1: [(0.0, 1.0), (0.45, 1.0), (uy(-1.95), 0.0), (U, 0.0)],
                      2: [(0.0, 1.0), (0.45, 1.0), (uy(-1.95), 0.0), (U, 0.0)],
                      4: [(0.0, 0.0), (0.45, 0.0), (uy(-1.95), 0.7), (uy(-1.80), 1.0), (uy(1.95), 1.0), (U - 0.50, 0.0), (U, 0.0)],
                      5: [(0.0, 0.0), (uy(-1.10), 0.0), (uy(-0.84), 1.0), (uy(1.95), 1.0), (U - 0.50, 0.0), (U, 0.0)],
                      6: [(0.0, 0.0), (uy(-0.90), 0.0), (uy(-0.84), 1.0), (uy(0.77), 1.0), (uy(0.83), 0.0), (U, 0.0)]})

# ------------------------------------------------------------------ the canopy: windscreen and roof in one line with the
# front lid; behind the roof the air boxes run on down to the deck, the engine cover lies between them
ZPS = sk.profile([(-1.60, 0.460), (0.10, 1.045), (0.50, 1.078), (0.86, 1.062), (1.75, 0.930), (2.40, 0.835)], [0.25, 1.5, 0.3, 3.0])     # roof and air boxes
ZPC = sk.profile([(-1.60, 0.460), (0.10, 1.045), (0.50, 1.078), (0.90, 1.060), (1.02, 0.900), (1.60, 0.200)], [0.25, 1.5, 0.02, 0.0])    # roof and rear window
XW, WW = 0.62, 0.03             # the engine bay between the air boxes: half width, the walls' width


def t_can(x, y):
    ax = abs(x)
    z = ZPS(y - 0.03 * (ax / 0.8) ** 2 * (1.0 - smooth01(y / 0.4))) - 0.03 * x * x
    if y > 0.86:
        d = ZPS(y) - ZPC(y)
        if d > 0.0:
            z -= d * (1.0 - smooth01((ax - (XW - WW)) / WW))
    return z


# ------------------------------------------------------------------ the shell: sharp edges everywhere
SETBACK = Pchip([0.0, 0.80, uy(-1.50), uy(-0.90), uy(-0.30), uy(0.80), uy(1.50), uy(1.95), U - 0.50, U],
                [0.006, 0.007, 0.008, 0.010, 0.014, 0.014, 0.010, 0.008, 0.006, 0.006])
ZROWS = [0.25, 0.29, 0.33, 0.37, 0.42, 0.47, 0.52, 0.64, 0.69, 0.73, 0.82, 0.87, 0.92, 0.97, 1.02]
sh = sk.Shell(side, t_low, t_can, sk.stations(G, 0.07, 0.025, at=[uy(y) for y in (-1.60, -1.57, -1.54, -0.70, -0.67, -0.64, 0.77, 0.80, 0.83, AXR)]),
              SETBACK, k=2, zrows=ZROWS, top_w=1.0, crease_x=((), (XW + 0.006, XW, XW - WW / 3, XW - 2 * WW / 3, XW - WW, XW - WW - 0.006)))
Y_COWL, Y_BULK = sh.feet                  # the windscreen's foot, the rear window's foot (centre line)
uAF, uAR = uy(AXF), uy(AXR)
REAR = [(p.x, p.y) for p in sk.round_poly([(0.40, -0.40), (0.40, 0.10), (0.33, 0.30), (0.14, 0.385), (-0.20, 0.385), (-0.36, 0.26), (-0.415, 0.05),
                                           (-0.415, -0.40)], 0.07, 4)]          # the rear wheel opening about (axle, wheel centre)
REAR_UZ = [(uy(AXR + dy), WR + dz) for dy, dz in REAR]


def zrow(k, y):
    return side.zf[k](uy(y))


def zt(y):
    return sh.z_top(uy(y))


def zg(y):
    """The foot of the side glass."""
    return zrow(6, y)


def SV(pts):
    """Side view (y, z) -> the side patch's (u, z)."""
    return [(uy(p[0]), p[1]) for p in pts]


def band(y0, y1, lo, m, r=0.0, step=0.04):
    """The side window's outline: from 'lo' over the glass's foot to 'm' under the roof rail."""
    ys = list(np.arange(y0, y1 - 1e-6, step)) + [y1]
    n = len(ys)
    pts = [(y, zg(y) + lo) for y in ys] + [(y, zt(y) - m) for y in reversed(ys)]
    if r > 0:
        rr = [0.0] * (2 * n)
        for k in (0, n - 1, n, 2 * n - 1):
            rr[k] = r
        pts = [(p.x, p.y) for p in sk.round_poly(pts, rr, 3)]
    return pts


def scan(f, a, b, step=0.004):
    y = a
    while y < b and not f(y):
        y += step
    return y


def tr(a0, z0, a1, z1, r=0.012):
    """A rounded rectangle on the tail, by distance from the tail's centre line."""
    return sk.rrect(U - a1, z0, U - a0, z1, r)


def side_regions(left):
    R, L = [], []
    us = sh.us
    # ---- creases: the waist, the shoulder edge, the foot of the glass; the chin spoiler's edge and shelf
    L.append(Line([(u, side.zf[4](u)) for u in us if uy(-1.90) <= u <= uy(1.95)], sharp=True, step=0.3))
    L.append(Line([(u, side.zf[5](u)) for u in us if uy(-0.84) <= u <= uy(1.95) and sh.z_top(u) > side.zf[5](u) + 0.03], sharp=True, step=0.3))
    L.append(Line([(u, side.zf[6](u)) for u in us if uy(-0.84) <= u <= uy(0.77) and sh.z_top(u) > side.zf[6](u) + 0.03], sharp=True, step=0.3))
    for k in (1, 2):
        L.append(Line([(u, side.zf[k](u)) for u in us if u <= uy(-1.95)], sharp=True, step=0.3))
    # ---- wheel openings with a black lip: round in front, the slanted flat-topped one behind
    R.append(Region(sk.ring((uAF, WR), RAF + 0.012, 40, -40, 220), inner=sk.ring((uAF, WR), RAF, 40, -40, 220), level=-0.030, hole=True,
                    ramp_mat="Trim", step=0.2, name="arch"))
    R.append(Region(sk.offset_poly(REAR_UZ, 0.012), inner=REAR_UZ, level=-0.030, hole=True, ramp_mat="Trim", step=0.05, name="arch"))
    # ---- nose: the lamp units in the bumper face, the intakes under them
    R.append(Region(sk.rrect(0.448, 0.330, 0.722, 0.392, 0.006), level=-0.002, ramp=0.002, mat="Trim"))
    R.append(Region(sk.rrect(0.455, 0.337, 0.585, 0.385, 0.005), level=0.001, ramp=0.002, mat="LensClear", name="Headlight"))
    R.append(Region(sk.rrect(0.592, 0.337, 0.715, 0.385, 0.005), level=0.001, ramp=0.002, mat="LensAmber", name="TurnFront"))
    R.append(Region(sk.rrect(-0.30, 0.262, 0.30, 0.322, 0.008), level=-0.030, ramp=0.008, mat="GrilleDark", ramp_mat="Trim"))
    R.append(Region(sk.rrect(0.47, 0.262, 0.70, 0.322, 0.008), level=-0.030, ramp=0.008, mat="GrilleDark", ramp_mat="Trim"))
    R.append(Region(SV(sk.rrect(-1.97, 0.345, -1.91, 0.372, 0.006)), level=0.002, ramp=0.003, mat="LensAmber", ramp_mat="Trim"))
    # ---- flank: the scoop pressed into the door (deepening rearward to its dark mouth), the brake duct before the rear wheel
    tri = sk.round_poly([(0.10, 0.672), (0.585, 0.615), (0.585, 0.728)], [0.012, 0.015, 0.015], 3)
    R.append(Region(SV(tri), inner=SV([(0.40, 0.652), (0.573, 0.630), (0.573, 0.714), (0.40, 0.690)]), level=-0.070, name="scoop"))
    R.append(Region(SV(sk.rrect(0.548, 0.640, 0.570, 0.704, 0.004)), level=-0.074, ramp=0.002, mat="GrilleDark"))
    R.append(Region(SV(sk.rrect(0.685, 0.235, 0.755, 0.455, 0.012)), level=-0.040, ramp=0.012, mat="GrilleDark", ramp_mat="Trim"))
    # ---- side window: a dark frame, the pane, the bar across it; the air box's dark mouth behind it
    yA = scan(lambda y: zt(y) - 0.016 - zg(y) - 0.004 > 0.012, -0.90, 0.0)
    R.append(Region(SV(band(yA, 0.752, 0.004, 0.016)), level=-0.002, ramp=0.002, mat="Trim", name="dlo"))
    yg0 = scan(lambda y: zt(y) - 0.034 - zg(y) - 0.020 > 0.05, -0.90, 0.0)
    R.append(Region(SV(band(yg0, 0.732, 0.020, 0.034, r=0.02)), level=-0.005, ramp=0.003, mat="Glass", ramp_mat="Rubber", name="glass_side"))
    yb0 = scan(lambda y: zt(y) - 0.034 - zg(y) - 0.020 > 0.15, -0.90, 0.0)
    bar = [(y, zg(y) + 0.020 + 0.47 * (zt(y) - 0.054 - zg(y))) for y in np.linspace(yb0, 0.712, 9)]
    R.append(Region(sk.strip(SV(bar), 0.016), level=-0.002, ramp=0.002, mat="Trim"))
    R.append(Region(SV([(0.776, zrow(5, 0.776) + 0.03), (0.824, zrow(5, 0.824) + 0.03), (0.824, zt(0.824) - 0.03), (0.776, zt(0.776) - 0.03)]),
                    level=None, mat="GrilleDark", name="mouth"))
    # ---- tail: lamp clusters in dark surrounds (amber, red, red, white from outside in), the vent between them, mesh below
    R.append(Region(tr(0.40, 0.545, 0.82, 0.675, 0.010), level=-0.003, ramp=0.003, mat="Trim"))
    for a0, a1, m, nm in ((0.705, 0.810, "LensAmber", "TurnRear"), (0.620, 0.697, "LensRed", "Brake"), (0.535, 0.612, "LensRed", "Brake"),
                          (0.410, 0.527, "LensWhite", "Reverse")):
        R.append(Region(tr(a0, 0.556, a1, 0.664, 0.006), level=0.001, ramp=0.003, mat=m, name=nm))
    R.append(Region(tr(-0.2, 0.722, 0.36, 0.848, 0.010), level=-0.020, ramp=0.008, mat="GrilleDark", ramp_mat="Trim"))
    R.append(Region(tr(0.46, 0.362, 0.80, 0.468, 0.010), level=-0.015, ramp=0.006, mat="GrilleDark", ramp_mat="Trim"))
    # ---- the door's shut line (raked front edge), over the rest
    ys = list(np.linspace(0.62, -0.62, 14))
    C = sk.round_poly([(-0.40, 0.262), (0.62, 0.262)] + [(y, ZS(y) - 0.012) for y in ys], [0.03, 0.03, 0.03] + [0] * 12 + [0.04], 3)
    rg, ln = sk.groove(SV(C), closed=True)
    return R + rg, L + ln


def sym(half):
    half = [(max(0.0, float(p[0])), float(p[1])) for p in half]
    half[0], half[-1] = (0.0, half[0][1]), (0.0, half[-1][1])
    return half + [(-x, y) for x, y in reversed(half) if x > 1e-6]


def screen(e1, e2, xs_of, r=0.04):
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
    L.append(Line([(XW, y) for y in np.linspace(0.93, sh.ycr(1, XW), 8)], sharp=True, step=0.3))             # the air boxes' inner walls
    L.append(Line([(XW - WW, y) for y in np.linspace(0.93, sh.ycr(1, XW - WW), 4)], sharp=True, step=0.3))
    # ---- front lid, the pop-up lamps' lids
    lid = sym([(p.x, p.y) for p in sk.round_poly([(0.0, -2.02), (0.47, -2.02), (0.34, -0.90), (0.0, -0.90)], [0, 0.03, 0.03, 0], 3, closed=False)])
    rg, ln = sk.gap(lid, [lid], width=0.007, depth=0.005)
    R += rg
    L += ln
    pod = sk.rrect(0.50, -1.66, 0.765, -1.36, 0.02)
    rg, ln = sk.gap(pod, [pod], width=0.007, depth=0.005)
    R += rg
    L += ln
    # ---- the huge windscreen in a dark surround; the slit of a rear window
    g = screen(lambda x: sh.ycr(0, x) + 0.025, lambda x: 0.060, lambda y: sh.xB(y) - 0.030)
    R.append(Region(sk.offset_poly(g, 0.014), mat="Trim"))
    R.append(Region(g, level=-0.004, ramp=0.003, mat="Glass", ramp_mat="Rubber", name="glass_front"))
    rw = sk.rrect(-0.46, 0.916, 0.46, 0.966, 0.012)
    R.append(Region(sk.offset_poly(rw, 0.008), mat="Trim"))
    R.append(Region(rw, level=-0.002, ramp=0.002, mat="Glass", ramp_mat="Rubber", name="glass_rear"))
    # ---- engine cover: a dark well (the louvres stand in it)
    R.append(Region(sk.rrect(-0.42, 1.22, 0.42, 1.94, 0.02), level=-0.006, ramp=0.004, mat="GrilleDark", ramp_mat="Trim", name="engine"))
    return R, L


root = cp.empty(NAME)
skin, T = sh.build(side_regions, top_regions)
lamps = {}
for s in "LR":
    for nm in ("Headlight", "TurnFront", "Brake", "TurnRear", "Reverse"):
        lamps[nm + "_" + s] = sh.tagged(s, nm)
rig = cp.lamp_rig(root, lamps)
it = Geo()
sh.lining(it, zg, Y_COWL - 0.1, 0.95)
body, panes = sh.finish(root, [("glass_front", "LR", "body_glass_front"), ("glass_rear", "LR", "body_glass_rear"),
                               ("glass_side", "L", "body_glass_L"), ("glass_side", "R", "body_glass_R")])
SG = cp.Surf(body, *panes)


def both(pts):
    """A path across the car from its mirror image to itself (pts: the left half, centre line outward)."""
    return [Vector((-p.x, p.y, p.z)) for p in reversed(pts[1:])] + list(pts)


# ------------------------------------------------------------------ details
d = Geo()
SLAT = [(-0.005, -0.004), (0.005, -0.004), (0.005, 0.004), (-0.005, 0.004)]
# a slat in each nose intake; the tail vent's slats; bars in the mesh grilles
d.sweep(both([side.P(u, 0.292, -0.012) for u in np.linspace(0.0, 0.29, 5)]), SLAT, "CarPaint", up=(0, 0, 1))
for sx in (1, -1):
    pts = [side.P(u, 0.292, -0.012) for u in np.linspace(0.48, 0.69, 4)]
    d.sweep([Vector((sx * p.x, p.y, p.z)) for p in pts][::sx], SLAT, "CarPaint", up=(0, 0, 1))
    for z in (0.390, 0.415, 0.440):
        pts = [side.P(U - a, z, -0.006) for a in np.linspace(0.475, 0.785, 4)]
        d.sweep([Vector((sx * p.x, p.y, p.z)) for p in pts][::-sx], [(-0.004, -0.004), (0.004, -0.004), (0.004, 0.004), (-0.004, 0.004)], "ChromeDark", up=(0, 0, 1))
for z in np.linspace(0.745, 0.825, 5):
    d.sweep(both([side.P(U - a, z, -0.008) for a in np.linspace(0.0, 0.345, 4)])[::-1], [(-0.006, -0.005), (0.006, -0.005), (0.006, 0.005), (-0.006, 0.005)], "CarPaint", up=(0, 0, 1))
for x in (-0.37, -0.285, 0.285, 0.37):
    cp.exhaust_tip(d, (x, Y_PIPE, 0.25), r=0.034, length=0.14)
# the tail wing on two struts
WING = [(1.70, 1.098), (1.78, 1.100), (1.95, 1.112), (2.06, 1.126), (2.06, 1.140), (1.95, 1.134), (1.78, 1.124), (1.70, 1.104)]
d.prism(WING, "CarPaint", (-0.955, 0.0, 0.0), (0, 1, 0), (0, 0, 1), 1.91)
for m in (False, True):
    d.rbox((0.955, 1.68, 1.070), (0.975, 2.075, 1.152), "CarPaint", 0.006, 1, mirror=m)
    zs = SG.z(0.42, 1.86) - 0.02
    g = Geo()
    g.hexa([(0.400, 1.800, zs), (0.445, 1.800, zs), (0.445, 1.930, zs), (0.400, 1.930, zs),
            (0.400, 1.860, 1.106), (0.445, 1.860, 1.106), (0.445, 1.960, 1.110), (0.400, 1.960, 1.110)], "Trim")
    d.stamp(g, mirror=m)
    g.bm.free()
# nine louvres over the engine
for i in range(9):
    y = 1.27 + i * 0.08
    z = SG.z(0.0, y + 0.011)
    d.slab((0.0, y + 0.011, z + 0.014), (1, 0, 0), (0, math.cos(0.35), math.sin(0.35)), (0.39, 0.018, 0.005), "CarPaint", 0.002, 1)
# door mirrors, the wiper
Lg = Geo()
Lg.rbox((0.760, -0.555, 0.772), (0.850, -0.515, 0.797), "Trim", 0.008, 1)
Lg.rbox((0.835, -0.585, 0.770), (0.955, -0.495, 0.848), "Trim", 0.018, 2)
Lg.poly([(0.847, -0.4915, 0.782), (0.943, -0.4915, 0.782), (0.943, -0.4915, 0.836), (0.847, -0.4915, 0.836)], "Mirror", (0, 1, 0))
d.both(Lg)
Lg.bm.free()
cp.wiper(d, SG, (0.10, Y_COWL + 0.04), (-0.30, Y_COWL + 0.12), blade=0.56)
d.to_object("body_details", body)

# ------------------------------------------------------------------ cockpit: two low seats either side of the tunnel
ys = list(np.arange(-0.60, 0.70, 0.2)) + [0.70]
wall = [(side.P(uy(y), zg(y)).x - 0.03, y, zg(y) + 0.004) for y in ys]
ZFL = 0.26
for sx in (1, -1):
    it.grid([[(sx * w[0], w[1], ZFL) for w in wall], [(sx * w[0], w[1], w[2]) for w in wall]], "Interior", (-sx, 0, 0))
it.grid([[(-w[0], w[1], ZFL) for w in wall], [(w[0], w[1], ZFL) for w in wall]], "Interior", (0, 0, 1))
w0, w1 = wall[0], wall[-1]
it.poly([(-w0[0], w0[1], ZFL), (w0[0], w0[1], ZFL), (w0[0], w0[1], w0[2]), (-w0[0], w0[1], w0[2])], "Interior", (0, 1, 0))
it.poly([(-w1[0], w1[1], ZFL), (w1[0], w1[1], ZFL), (w1[0], w1[1], 0.94), (-w1[0], w1[1], 0.94)], "Interior", (0, -1, 0))
cp.dashboard(it, -0.55, -0.31, 0.72, 0.71, 0.44, cluster_x=0.37, console=False)
cp.steering_wheel(it, (0.37, -0.13, 0.69), tilt=18.0, r=0.165, spokes=3, column=0.20)
for sx in (1, -1):
    cp.seat(it, sx * 0.38, -0.02, 0.40, w=0.46, cushion=0.44, back_h=0.56, recline=30.0, bolster=0.05)
it.rbox((-0.13, -0.50, 0.25), (0.13, 0.64, 0.46), "Dash", 0.03)                               # the wide tunnel
cp.gear_lever(it, 0.0, 0.02, 0.46, h=0.11)
cp.rearview_mirror(it, (0.0, 0.33, 1.03), w=0.16, h=0.04)
it.to_object("body_interior", body)

# ------------------------------------------------------------------ underside
ul = Geo()
front_rim = [side.P(uAF + RAF * math.cos(math.radians(a)), WR + RAF * math.sin(math.radians(a)), -0.030) for a in lin(-40.0, 220.0, 41)]
rear_rim = [side.P(u, z, -0.030) for u, z in REAR_UZ if z > 0.17]
sh.underside(ul, [(front_rim, (AXF, WR)), (rear_rim, (AXR, WR))], 0.50, 0.20)
u_ = Geo()
u_.both(ul)
ul.bm.free()
u_.rbox((-0.30, 0.86, 0.11), (0.30, 1.62, 0.20), "Chassis", 0.04)                                      # V12 sump
u_.rbox((-0.52, 1.74, 0.20), (0.52, 2.00, 0.33), "Exhaust", 0.06)                                      # silencer across the tail
for sx in (1, -1):
    u_.cyl((sx * 0.28, AXR, 0.20), (sx * 0.62, AXR, WR), 0.026, "Chassis", 8)                          # half shaft
    u_.cyl((sx * 0.50, AXR - 0.20, 0.22), (sx * 0.60, AXR, WR - 0.10), 0.024, "Chassis", 8)
    u_.cyl((sx * 0.50, AXF, 0.30), (sx * 0.62, AXF, WR), 0.020, "Chassis", 8)
    u_.cyl((sx * 0.50, AXF + 0.14, 0.22), (sx * 0.61, AXF, WR - 0.10), 0.022, "Chassis", 8)
    u_.tube([(sx * 0.20, 1.50, 0.16), (sx * 0.30, 1.74, 0.22)], 0.028, "Exhaust", 8)
    for x in (0.285, 0.37):
        u_.cyl((sx * x, 1.95, 0.25), (sx * x, Y_PIPE - 0.12, 0.25), 0.030, "Exhaust", 8)
u_.to_object("body_under", body)

# ------------------------------------------------------------------ wheels: "telephone dial" rims, the rears far wider
RIM = 0.19


def dial(Wd, dish):
    af = cw.flange_a(Wd)
    return dict(R=WR, W=Wd, rim_R=RIM, N=40, tyre=dict(grooves=3 if Wd < 0.3 else 4, bulge=0.010, groove_w=0.012),
                disc=dict(r=0.135, a=af - dish - 0.055),
                face=[dict(kind="disc", prof=[(af - dish - 0.004, 0.0), (af - dish - 0.004, 0.05), (af - dish, 0.10), (af - dish + 0.012, 0.160),
                                              (af - 0.018, RIM - 0.014)],
                           th=0.016, mat="Rim", wall="RimShade", holes=dict(n=5, shape="round", r=0.112, d=0.084, seg=14, phase=90.0)),
                      dict(kind="cap", r=0.030, a=af - dish - 0.004, h=0.008, mat="Rim", shape="flat"),
                      dict(kind="lugs", n=5, r=0.052, a=af - dish - 0.006, mat="RimShade", size=0.009, h=0.012, phase=54.0)])


cw.add_wheels(root, dial(WF_, 0.020), dial(WRR, 0.075), TF, TR, AXF, AXR)

# ------------------------------------------------------------------ z-fighting, checks, report, save
cp.finish(root, rig, NAME, OUT)
