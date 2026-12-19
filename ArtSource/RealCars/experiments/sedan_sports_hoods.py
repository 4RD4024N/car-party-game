"""
EXPERIMENT (nothing here reaches the game): ../gen_sedan_sports.py with the bonnet's and the bumpers' gaps where a real
saloon of its kind (the S13 it is drawn after) has them, bonnet variants, and a real front and rear end behind the
bumpers. The gaps are drawn into the surfaces like every other gap, nothing is cut or welded afterwards.

  bonnet      over the lamps and the grille; its side gap runs forward in one line onto the lamp's upper edge
  bumpers     up to the lamps / the grille, and level back into the wheel arches
  bonnet_<id>, body_engine_blower   the variants (hidden), body_frontend, body_rearend   what stands behind the bumpers

  blender -b --python sedan_sports_hoods.py -- <out .blend>

The sports saloon ("Spor Sedan"): low three-box touring car with splitter and boot wing.
Built for Unity (ARABA_MODELI_TEKNIK.md) from carskin.py surfaces plus carparts.py / carwheels.py. Same size, wheelbase,
track and bounding box as the model before it:

  blender -b --python gen_sedan_sports.py -- <out .blend>

Blender: Z up, front -Y, car's left +X, metres, ground Z=0.
"""
import bpy, bmesh, math, sys, os
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
import carparts as cp
import carwheels as cw
import carskin as sk
import carheadlamps as hl
import cartaillamps as tl
from carparts import Geo, lerp, clamp, smooth01
from carskin import Pchip, Region, Line
from mathutils import Vector

NAME = "sedan-sports"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None
STAGE = int(os.environ.get("CAR_STAGE", "9"))

cp.reset()
cp.materials(CarPaint=((0.80, 0.80, 0.80), 0.60, 0.20),
             Seat=((0.055, 0.055, 0.060), 0.0, 0.70),
             TrimGrey=((0.045, 0.047, 0.050), 0.0, 0.65),
             Carbon=((0.030, 0.031, 0.034), 0.0, 0.32),
             BeamSteel=((0.50, 0.52, 0.55), 0.0, 0.50))

AXF, AXR = -1.36, 1.34
TRACK = 0.76
WR = 0.33
RA = 0.375
YF, YR, HW = -2.185, 2.200, 0.870
KIT = 0.026
X_MIRROR, Y_SPLIT, Y_PIPE = 1.04, -2.245, 2.25  # bounding box: mirror tips, splitter edge, tailpipes


def outline(x, y):
    f = smooth01((-1.25 - y) / 0.85)
    r = smooth01((y - 1.30) / 0.85)
    k = x / HW
    y2 = y + 0.050 * k * k * smooth01((-1.90 - y) / 0.25) - 0.035 * k * k * smooth01((y - 1.96) / 0.22)
    return x * (1 - 0.030 * f * f - 0.024 * r * r), y2


G = sk.Guide([outline(p.x, p.y) for p in sk.arc_path([(0, YF), (HW, YF), (HW, YR), (0, YR)], [0.26, 0.20], 0.004)])
G.T[0], G.T[-1] = (1.0, 0.0), (-1.0, 0.0)
assert np.all(np.diff(G.P[:, 1]) > -1e-9), "outline folds back"
U = G.U
uy = G.u_of_y

# section rows: 0 lower edge, 3 widest line (bumper line), 5 shoulder crease, 6 belt, 7-9 glass leaning in beyond the roof
NOSE = [(0.155, 0.052), (0.21, 0.040), (0.33, 0.014), (0.46, 0.000), (0.57, 0.007), (0.655, 0.030), (0.74, 0.072), (0.90, 0.19), (1.10, 0.36), (1.50, 0.70)]
WING_F = [(0.165, 0.062), (0.215, 0.032), (0.33, 0.009), (0.50, 0.000), (0.68, 0.004), (0.785, 0.011), (0.895, 0.045), (1.10, 0.135), (1.30, 0.230), (1.50, 0.335)]
COWL = [(0.165, 0.062), (0.215, 0.032), (0.33, 0.009), (0.52, 0.000), (0.70, 0.004), (0.795, 0.011), (0.905, 0.046), (1.10, 0.130), (1.30, 0.225), (1.50, 0.330)]
DOOR = [(0.165, 0.062), (0.215, 0.032), (0.33, 0.009), (0.52, 0.000), (0.70, 0.004), (0.800, 0.011), (0.915, 0.047), (1.10, 0.127), (1.30, 0.222), (1.50, 0.327)]
DOOR_R = [(0.165, 0.062), (0.215, 0.032), (0.33, 0.009), (0.52, 0.000), (0.70, 0.004), (0.810, 0.012), (0.925, 0.060), (1.10, 0.138), (1.30, 0.232), (1.50, 0.335)]
PILLAR = [(0.165, 0.062), (0.215, 0.032), (0.33, 0.009), (0.52, 0.000), (0.70, 0.004), (0.815, 0.012), (0.935, 0.082), (1.10, 0.150), (1.30, 0.240), (1.50, 0.340)]
QUARTER = [(0.175, 0.062), (0.225, 0.034), (0.34, 0.010), (0.52, 0.000), (0.70, 0.004), (0.815, 0.011), (0.945, 0.040), (1.10, 0.130), (1.30, 0.240), (1.50, 0.350)]
TAIL = [(0.185, 0.060), (0.245, 0.040), (0.36, 0.016), (0.47, 0.000), (0.62, 0.005), (0.815, 0.012), (0.955, 0.034), (1.10, 0.130), (1.30, 0.260), (1.50, 0.390)]
side = sk.Side(G, [(0.0, NOSE), (0.45, NOSE), (uy(-1.78), WING_F), (uy(AXF), WING_F), (uy(-0.74), COWL), (uy(0.25), DOOR),
                   (uy(1.05), DOOR_R), (uy(1.42), PILLAR), (uy(1.80), QUARTER), (U - 0.42, TAIL), (U, TAIL)],
               kinks={5: [(0.0, 0.0), (0.45, 0.0), (uy(-1.78), 0.7), (uy(AXF), 1.0), (uy(1.80), 1.0), (U - 0.42, 0.0), (U, 0.0)],
                      6: [(0.0, 0.0), (uy(AXF), 0.0), (uy(-0.74), 1.0), (uy(1.05), 1.0), (uy(1.42), 0.35), (uy(1.80), 0.0), (U, 0.0)]})
z_belt = side.zf[6]
z_crease = side.zf[5]

ZE = Pchip([-2.25, -2.15, -1.95, -1.36, -0.90, -0.60, 0.40, 1.20, 1.60, 2.00, 2.25],
           [0.684, 0.708, 0.765, 0.848, 0.892, 0.900, 0.912, 0.936, 0.953, 0.968, 0.972])
ZC = Pchip([-2.25, -2.15, -1.95, -1.36, -0.90, -0.60, 0.40, 1.20, 1.60, 2.00, 2.17, 2.25],
           [0.696, 0.728, 0.790, 0.878, 0.927, 0.936, 0.946, 0.966, 0.984, 0.996, 1.004, 1.000])
DOME = Pchip([-2.25, -2.10, -1.80, -1.00, -0.80, -0.60], [0.0, 0.003, 0.011, 0.012, 0.008, 0.0])
WE = 0.84


def t_low(x, y):
    ax = abs(x)
    z = ZE(y) + (ZC(y) - ZE(y)) * (1.0 - (ax / WE) ** 2.3)
    if y < -0.6:
        hw = lerp(0.19, 0.30, smooth01((y + 2.1) / 1.2))
        z += max(0.0, DOME(y)) * (1.0 - smooth01((ax - hw) / 0.085))
    return z


ZP = sk.profile([(-1.40, 0.632), (-0.20, 1.335), (0.32, 1.364), (0.98, 1.338), (1.90, 0.818)], [0.55, 2.5, 0.50])


def t_can(x, y):
    k = (x / 0.80) ** 2
    wf = 1.0 - smooth01((y + 0.05) / 0.60)
    wr = smooth01((y - 0.55) / 0.55)
    return ZP(y - 0.105 * k * wf + 0.075 * k * wr) - 0.072 * x * x


top = sk.Top(t_low, t_can)

us, u = [], 0.0
while u < U - 0.03:
    us.append(u)
    e = 0.01
    t0, t1 = G.at(max(0.0, u - e)), G.at(min(U, u + e))
    kap = math.hypot(t1[2] - t0[2], t1[3] - t0[3]) / (2 * e)
    u += 0.036 if kap > 0.8 else 0.072
us.append(U)
SETBACK = Pchip([0.0, 0.55, uy(-1.80), uy(-1.00), uy(-0.80), uy(-0.55), uy(-0.15), uy(0.30), uy(1.00), uy(1.35), uy(1.55), uy(1.90), U - 0.45, U],
                [0.028, 0.030, 0.045, 0.050, 0.040, 0.026, 0.030, 0.036, 0.036, 0.038, 0.045, 0.050, 0.032, 0.030])
UR_LID = 0.70


class NoseSeam(sk.Seam):
    """The rounded edge with its strips leaning near the bonnet's side gap: the gap then crosses it straight ahead,
    in line with the bonnet's side, not square to the nose's corner."""
    uc, shear, width = 0.8, 0.0, 0.11

    def _station(self, u):
        row = sk.Seam._station(self, u)
        sh = self.shear * math.exp(-((u - self.uc) / self.width) ** 2)
        if abs(sh) > 2e-4:
            row = row[:1] + [sk.Seam._station(self, u + sh * j / self.k)[j] for j in range(1, self.k + 1)]
        return row


def solve(f, a, b, n=30):
    s0 = f(a) > 0
    for _ in range(n):
        m = 0.5 * (a + b)
        if (f(m) > 0) == s0:
            a = m
        else:
            b = m
    return 0.5 * (a + b)


X_GAP_A, X_GAP_B = 0.747, 0.757        # the bonnet's side gap: over the lamp, and where it leaves the rounded edge
_s = sk.Seam(side, top, [0.7, 0.8, 0.9], SETBACK, k=4)
U_HOOD = solve(lambda u: _s._station(u)[0].x - X_GAP_A, 0.70, 0.90)
NoseSeam.uc, NoseSeam.shear = U_HOOD, solve(lambda u: _s._station(u)[-1].x - X_GAP_B, 0.74, 0.95) - U_HOOD
print("HOOD GAP u %.3f, leaning %.3f" % (U_HOOD, NoseSeam.shear))
seam = NoseSeam(side, top, us, SETBACK, k=4, cuts=[(U - UR_LID, 0.008), (U_HOOD, 0.008)])
us = seam.us
ZA = seam.zA
LID0, LID1 = seam.cut_pairs[0]
HD0, HD1 = seam.cut_pairs[1]
print("STATIONS", len(us), "kinks at y", [round(G.at(k)[1], 3) for k in seam.kinks])


def z_top(u):
    return float(np.interp(u, us, ZA))


ZROWS = [0.19, 0.225, 0.265, 0.31, 0.36, 0.42, 0.48, 0.54, 0.60, 0.66, 0.715, 0.76, 0.845, 0.885, 0.96, 1.01, 1.07, 1.13, 1.19, 1.25]


def edge_rows(u, zb, zt):
    return [z for z in ZROWS if zb + 0.02 < z < zt - 0.02]


bnd_side = [(u, side.zbot(u)) for u in us]
bnd_side += [(U, z) for z in edge_rows(U, side.zbot(U), ZA[-1])]
bnd_side += [(u, z) for u, z in zip(reversed(us), reversed(ZA))]
bnd_side += [(0.0, z) for z in reversed(edge_rows(0.0, side.zbot(0.0), ZA[0]))]
N_BOTTOM = len(us)
grid_side = [(u, z) for i, u in enumerate(us) if 0 < i < len(us) - 1 and i not in (LID0, LID1, HD0, HD1) for z in ZROWS]

uAF, uAR = uy(AXF), uy(AXR)
FL = RA + 0.095
uf1, uf2, ur1, ur2 = uy(AXF - FL), uy(AXF + FL), uy(AXR - FL), uy(AXR + FL)
ZF_TOP, ZR_TOP, Z_SILL, ZB0, ZB1 = 0.745, 0.775, 0.285, 0.385, 0.530
YB = 0.27
DOOR_Z0 = 0.31
TAN = math.tan(math.radians(56.0))


def zt(y):
    return z_top(uy(y))


def zb(y):
    return z_belt(uy(y))


def SV(pts):
    """Side view (y, z) -> the side patch's (u, z)."""
    return [(uy(p[0]), p[1]) for p in pts]


def dtop(y, m, off):
    """Upper edge of the side windows: under the roof rail / screen pillar, and under the rear pillar's raked edge."""
    return min(zt(y) - m, zb(y) + (1.10 + off - y) * TAN)


def band(y0, y1, lo, m, off, step=0.04, r=0.0):
    ys = list(np.arange(y0, y1 - 1e-6, step)) + [y1]
    n = len(ys)
    pts = [(y, zb(y) + lo) for y in ys] + [(y, dtop(y, m, off)) for y in reversed(ys)]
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


def belt_run(y1, y0):
    return [(y, zb(y) - 0.012) for y in np.linspace(y1, y0, max(2, int((y1 - y0) / 0.08) + 1))]


HL_U0, HL_U1, HL_LEAN, HL_Z0 = 0.285, 1.140, 0.40, 0.548


def hl_top(u):
    return z_top(u) - 0.024


def hl_bot(u):
    return HL_Z0 + 0.170 * clamp((u - 0.78) / 0.36, 0.0, 1.0) ** 1.4


def hl_edge(z):
    """u of the units' leaning inner edge at height z."""
    return HL_U0 + HL_LEAN * (hl_top(HL_U0) - z)


def hl_outline(n=28):
    pts = [(u + HL_LEAN * (hl_top(HL_U0) - z) * (1.0 - smooth01((u - HL_U0) / 0.16)), z) for u, z in hl.band(HL_U0, HL_U1, hl_bot, hl_top, n)]
    rr = [0.0] * (2 * n)
    rr[0], rr[n - 1], rr[n], rr[2 * n - 1] = 0.008, 0.005, 0.005, 0.005
    return sk.round_poly(pts, rr, 3)


HL = hl.Unit(side, hl_outline(), depth=lambda u, z: lerp(0.078, 0.022, smooth01((u - 0.80) / 0.32)), name=NAME,
             panel="body_panel_headlamp_{s}")
for uc, r in ((0.440, 0.030), (0.566, 0.033)):
    fs = HL.projector(uc, 0.627, r=r, ring=0.011, ring_mat="LampGuide")
    HL.tags["Headlight"] += [f for f in fs if f.is_valid and f.material_index == HL.g.mi("LampGuide")]
HL.reflector(0.706, 0.619, w=0.064, flange=0.005, depth=0.034)
HL.guide([(u, hl_bot(u) + 0.016) for u in np.linspace(0.378, 0.775, 9)], width=0.014)
HL.pad(sk.round_poly(hl.band(0.805, 1.065, lambda u: hl_bot(u) + 0.018, lambda u: hl_top(u) - 0.018, 10), [0.012] + [0.0] * 18 + [0.012], 3),
       depth=0.018, crown=0.003)

def tp(pts):
    """Points given on the tail (distance from its centre line, z) -> the side patch's (u, z)."""
    return [(U - a, z) for a, z in pts]


def tl_box(a0, z0, a1, z1, r):
    """A rounded rectangle on the tail by distance from the centre line, r: (inner foot, outer foot, outer top, inner top)."""
    pts = tp([(a0, z0), (a1, z0), (a1, z1), (a0, z1)])
    return [(p.x, p.y) for p in sk.round_poly(pts, list(r), 3)]


TL_A0, TL_A1, TL_Z0, TL_Z1 = 0.343, 0.865, 0.679, 0.795  # at least 12 mm (+ gap) clear of the shut line at a 0.325
TLU = tl.Unit(side, tl_box(TL_A0, TL_Z0, TL_A1, TL_Z1, (0.006, 0.010, 0.010, 0.006)),
              depth=lambda u, z: lerp(0.048, 0.028, smooth01((U - u - 0.66) / 0.20)), name=NAME)
TLU.bar(tp([(a, 0.698) for a in np.linspace(TL_A0 + 0.016, TL_A1 - 0.018, 14)]), width=0.012)
TLU.louvres(tl_box(TL_A0 + 0.014, 0.710, TL_A1 - 0.014, 0.737, (0.003,) * 4), pitch=0.009)
TLU.block(tl_box(TL_A0 + 0.014, 0.747, 0.553, 0.783, (0.004,) * 4), mat="LensWhite", tag="Reverse")
TLU.block(tl_box(0.567, 0.747, TL_A1 - 0.014, 0.783, (0.004, 0.006, 0.006, 0.004)), mat="LensAmber", tag="TurnRear")
TAIL_UNITS = [TLU]


Z_BFC, Z_BRC = 0.551, 0.553    # the bumpers' side gaps: from the head lamp / round the tail, level into the wheel arches


HLQ = sk.offset_poly(HL.P, HL.gap)          # the outer edge of the lamp's gasket: the bonnet and the bumper end on it


def lamp_run(start, stop):
    """The gasket's edge from the corner nearest 'start' outward (u growing) until stop(p)."""
    n = len(HLQ)
    i0 = min(range(n), key=lambda i: (HLQ[i][0] - start[0]) ** 2 + (HLQ[i][1] - start[1]) ** 2)
    up = start[1] > 0.62
    d = max((1, -1), key=lambda s: sum((HLQ[(i0 + s * k) % n][0] - HLQ[i0][0]) for k in (2, 3, 4, 5)))
    out, i = [], i0
    while not stop(HLQ[i]) and len(out) < n:
        out.append((float(HLQ[i][0]), float(HLQ[i][1])))
        i = (i + d) % n
    q = HLQ[i]
    return out, (float(q[0]), float(q[1]))


LAMP_TOP, _q = lamp_run((HL_U0, hl_top(HL_U0)), lambda p: p[0] > U_HOOD)
_t = (U_HOOD - LAMP_TOP[-1][0]) / (_q[0] - LAMP_TOP[-1][0])
LAMP_TOP.append((U_HOOD, lerp(LAMP_TOP[-1][1], _q[1], _t)))
LAMP_LOW, _q = lamp_run((hl_edge(HL_Z0), HL_Z0), lambda p: p[0] > 0.70 and p[1] > Z_BFC)
_t = (Z_BFC - LAMP_LOW[-1][1]) / (_q[1] - LAMP_LOW[-1][1])
LAMP_LOW.append((lerp(LAMP_LOW[-1][0], _q[0], _t), Z_BFC))


def bumper_front_path():
    """The front bumper's side gap: from under the lamp into the wheel arch."""
    return [LAMP_LOW[-1], (uAF, Z_BFC)]


def bumper_rear_path():
    return [(U + 0.2, Z_BRC), (uAR, Z_BRC)]


def hood_side_path():
    """The bonnet's gap from the rounded edge down to the lamp."""
    a0, a1 = (us[HD0], ZA[HD0]), (us[HD1], ZA[HD1])
    return [(U_HOOD, 0.5 * (a0[1] + a1[1])), (U_HOOD, LAMP_TOP[-1][1] - 0.001)], (a0, a1)


def door_outline():
    """The doors' common shut line (front and rear door, the rear one round the arch) in the side view (y, z)."""
    RD = RA + 0.040
    arc = [(AXR + RD * math.cos(math.radians(a)), WR + RD * math.sin(math.radians(a))) for a in np.arange(177.0, 134.0, -3.0)]
    zc = arc[-1][1] + (1.10 - arc[-1][0])  # arc leaves at 45 degrees and meets the upright at y 1.10
    br = belt_run(1.10, -0.66)
    return sk.round_poly([(-0.66, DOOR_Z0), (AXR - RD, DOOR_Z0)] + arc + [(1.10, zc)] + br,
                         [0.03, 0.03] + [0] * len(arc) + [0.09, 0.03] + [0] * (len(br) - 2) + [0.03], 3)


def boot_side_path():
    a0, a1 = (us[LID0], ZA[LID0]), (us[LID1], ZA[LID1])
    um = 0.5 * (a0[0] + a1[0])
    path = sk.round_poly([(um, 0.5 * (a0[1] + a1[1])), (um, 0.828), (U - 0.325, 0.828), (U - 0.325, 0.575), (U + 0.2, 0.575)],
                         [0, 0.03, 0.03, 0.03, 0], 3, closed=False)
    return path, (a0, a1), um


def side_regions(left):
    """Everything drawn on the car's flank, nose and tail (left: the car's left side - a few parts are on one side)."""
    R, L = [], []
    L.append(Line([(u, z_crease(u)) for u in us if uy(-1.05) <= u <= uy(1.95)], sharp=True, step=0.3))
    kit = sk.round_poly([(-0.2, ZB0), (uf1, ZB0), (uf1, 0.04), (ur2, 0.04), (ur2, ZB0 + 0.005), (U + 0.2, ZB0 + 0.005),
                         (U + 0.2, ZB1 + 0.005), (ur2, ZB1 + 0.005), (ur2, ZR_TOP), (ur1, ZR_TOP), (ur1, Z_SILL), (uf2, Z_SILL),
                         (uf2, ZF_TOP), (uy(AXF - 0.25), ZF_TOP), (uf1, 0.625), (uf1, ZB1), (-0.2, ZB1)],
                        [0, 0.02, 0, 0, 0.02, 0, 0, 0.03, 0.055, 0.055, 0.05, 0.05, 0.055, 0.10, 0.05, 0.03, 0], 4)
    R.append(Region(kit, level=KIT, ramp=0.026, name="kit"))
    for uc in (uAF, uAR):
        R.append(Region(sk.ring((uc, WR), RA + 0.007, 44, -40, 220), inner=sk.ring((uc, WR), RA, 44, -40, 220), level=KIT - 0.032,
                        hole=True, step=0.2, name="arch"))
    R.append(Region(sk.rrect(-0.2, 0.446, uf1 - 0.04, 0.478, 0.008), level=KIT + 0.004, ramp=0.004, mat="Trim"))
    R.append(Region(sk.rrect(ur2 + 0.04, 0.450, U + 0.2, 0.482, 0.008), level=KIT + 0.004, ramp=0.004, mat="Trim"))
    R.append(Region([(-0.20, 0.556), (hl_edge(0.556) - 0.004, 0.556), (hl_edge(0.683) - 0.004, 0.683), (-0.20, 0.683)], level=-0.004, ramp=0.004,
                    mat="Trim", ramp_mat="Trim", name="band"))
    R += HL.regions()
    R.append(Region(sk.round_poly([(-0.30, 0.570), (hl_edge(0.570) - 0.050, 0.570), (hl_edge(0.670) - 0.050, 0.670), (-0.30, 0.670)],
                                  [0.0, 0.012, 0.012, 0.0], 3), level=-0.028, ramp=0.010, mat="GrilleDark", ramp_mat="Trim", name="grille"))
    R.append(Region(sk.rrect(-0.42, 0.205, 0.42, 0.335, 0.03), level=-0.040, ramp=0.020, mat="GrilleDark"))
    R.append(Region(sk.rrect(0.52, 0.215, 0.82, 0.332, 0.03), level=-0.035, ramp=0.016, mat="GrilleDark"))
    R.append(Region(sk.ring((0.60, 0.273), 0.043, 16), level=-0.024, ramp=0.007, mat="LensWhite", ramp_mat="Chrome", step=0.2))
    R.append(Region(tr(-0.2, 0.664, 0.895, 0.810, 0.020), level=-0.004, ramp=0.004, mat="Trim"))
    R.append(Region(tr(-0.2, 0.679, 0.311, 0.795), level=-0.002, ramp=0.002, mat="LensRedDeep"))
    for un in TAIL_UNITS:
        R += un.regions()
    R.append(Region(tr(-0.2, 0.04, 0.62, 0.325, 0.03), level=-0.004, ramp=0.004, mat="TrimGrey"))
    if left:
        R.append(Region(tr(0.29, 0.04, 0.57, 0.300, 0.03), level=-0.020, ramp=0.006, hole=True, ramp_mat="TrimGrey"))
    yA = scan(lambda y: dtop(y, 0.022, 0.03) - zb(y) > 0.010, -0.80, 0.0)
    yE = 1.13 - 0.010 / TAN
    R.append(Region(SV(band(yA, yE, 0.0, 0.022, 0.03)), level=-0.003, ramp=0.003, mat="Trim", name="dlo"))
    yg0 = scan(lambda y: dtop(y, 0.048, 0.0) - zb(y) - 0.022 > 0.085, -0.80, 0.0)
    yg1 = 1.10 - 0.107 / TAN
    R.append(Region(SV(band(yg0, YB - 0.035, 0.022, 0.048, 0.0, r=0.03)), level=-0.006, ramp=0.003, mat="Glass", ramp_mat="Rubber", name="glass_f"))
    R.append(Region(SV(band(YB + 0.035, yg1, 0.022, 0.048, 0.0, r=0.03)), level=-0.006, ramp=0.003, mat="Glass", ramp_mat="Rubber", name="glass_r"))
    GR, GL = [], []
    for path, closed in ((SV(door_outline()), True), (SV([(YB, DOOR_Z0), (YB, zb(YB) - 0.012)]), False), (bumper_front_path(), False),
                         (bumper_rear_path(), False)):
        rg, ln = sk.groove(path, closed=closed)
        GR += rg
        GL += ln
    for path, ends in (boot_side_path()[:2], hood_side_path()):
        rg, ln = sk.groove(path, start=ends, short=0.015 if path[0][0] > 2.0 else 0.006)
        GR += rg
        GL += ln
    for y0, y1 in ((0.085, 0.215), (0.665, 0.795)):
        R.append(Region(SV(sk.rrect(y0, 0.838, y1, 0.874, 0.008)), level=-0.014, ramp=0.006, mat="Trim", ramp_mat="Trim"))
        R.append(Region(SV(sk.rrect(y0 + 0.012, 0.850, y1 - 0.012, 0.869, 0.004)), level=-0.004, ramp=0.006, mat="CarPaint", ramp_mat="Trim"))
    R.append(Region(SV(sk.rrect(-0.855, 0.615, -0.785, 0.640, 0.008)), level=0.002, ramp=0.003, mat="LensAmber", ramp_mat="Trim"))
    if not left:
        flap = sk.rrect(1.60, 0.830, 1.74, 0.892, 0.018)
        rg, ln = sk.gap(SV(flap), [SV(flap)], width=0.006, depth=0.004)
        R += rg
        L += ln
    R_check = list(R)
    R += GR
    L += GL
    for r in R_check:  # must not reach the rounded edge, its vertices are shared with the blend strip
        for p in r.out:
            if 0.0 < p[0] < U and p[1] > z_top(p[0]) - 0.004:
                print("WARN region %s touches the upper border at u %.3f z %.3f" % (r.name, p[0], p[1]))
                break
    return R, L


B = seam.B
creases = []
for uk in sorted(seam.kinks):
    i = us.index(uk)
    bx, by = B[i]
    pts = [(bx, by)]
    n = max(3, int(bx / 0.09))
    for j in range(1, n + 1):
        x = bx * (1 - j / n)
        lo, hi = by - 0.6, by + 0.6
        s0 = t_can(x, lo) - t_low(x, lo)
        for _ in range(50):
            mid = 0.5 * (lo + hi)
            if (t_can(x, mid) - t_low(x, mid)) * s0 > 0:
                lo = mid
            else:
                hi = mid
        pts.append((x, 0.5 * (lo + hi)))
    creases.append(pts)
iA, iC = [us.index(k) for k in sorted(seam.kinks)]
Y_COWL, Y_BACK = creases[0][-1][1], creases[1][-1][1]
print("SCREEN FEET y", round(Y_COWL, 3), round(Y_BACK, 3))
cl = [y for y in np.arange(B[0][1] + 0.07, B[-1][1] - 0.05, 0.075) if abs(y - Y_COWL) > 0.03 and abs(y - Y_BACK) > 0.03]
cl = sorted(cl + [Y_COWL, Y_BACK])
bnd_top = list(B) + [(0.0, y) for y in reversed(cl)]
grid_top = [(x, y) for x in np.arange(0.075, 0.9, 0.075) for y in np.arange(YF, YR, 0.075)]      # the bonnet's part: hood_grid
Bx, By = np.array([b[0] for b in B]), np.array([b[1] for b in B])


def xB(y):
    return float(np.interp(y, By, Bx))


def ycr_f(x):
    c = creases[0]
    return float(np.interp(abs(x), [p[0] for p in reversed(c)], [p[1] for p in reversed(c)]))


def ycr_r(x):
    c = creases[1]
    return float(np.interp(abs(x), [p[0] for p in reversed(c)], [p[1] for p in reversed(c)]))


def sym(half):
    half = [(max(0.0, float(p[0])), float(p[1])) for p in half]
    half[0], half[-1] = (0.0, half[0][1]), (0.0, half[-1][1])
    return half + [(-x, y) for x, y in reversed(half) if x > 1e-6]


def screen(e1, e2, m, r=0.05):
    """A screen's outline between two edges y = e(x) and the pillars (m inside the border)."""
    x1 = x2 = 0.6
    for _ in range(10):
        x1 = xB(e1(x1)) - m
        x2 = xB(e2(x2)) - m
    pts = [(x, e1(x)) for x in np.linspace(0.0, x1, 7)]
    pts += [(xB(y) - m, y) for y in np.linspace(e1(x1), e2(x2), 7)[1:-1]]
    pts += [(x, e2(x)) for x in np.linspace(x2, 0.0, 6)]
    rr = [0.0] * len(pts)
    rr[6] = rr[12] = r
    return sym([(p.x, p.y) for p in sk.round_poly(pts, rr, 4, closed=False)])


def hood_top_path():
    """The bonnet's gap on top: from the rounded edge over the lamp straight back along the wing, then across the cowl."""
    b0, b1 = B[HD0], B[HD1]
    p0 = (0.5 * (b0[0] + b1[0]), 0.5 * (b0[1] + b1[1]))
    back = [tuple(p) for p in sk.offset_line(B[:iA + 1], -0.035) if -1.80 < p[1] < ycr_f(p[0]) - 0.13]
    k = len(back) + 1
    path = [p0] + back + [(x, ycr_f(x) - 0.100) for x in np.linspace(back[-1][0], 0.0, 8)]
    path = [(p.x, p.y) for p in sk.round_poly(path, [0.0] * k + [0.05] + [0.0] * 7, 4, closed=False)]
    return path + [(-path[-2][0], path[-2][1])], (b0, b1)


def hood_grid():
    """The bonnet's points in rows across and columns that run with it: along the dome's two edges and the side gap."""
    path = sorted((p[1], p[0]) for p in hood_top_path()[0] if p[0] > 0.6)
    ey, ex = [p[0] for p in path], [p[1] for p in path]
    pts = []
    for y in np.linspace(-2.030, -0.925, 18):
        hw = lerp(0.19, 0.30, smooth01((y + 2.1) / 1.2))
        e = float(np.interp(y, ey, ex)) if y > ey[0] else xB(y)
        for x in [hw / 3, hw * 2 / 3, hw, hw + 0.030, hw + 0.057, hw + 0.085] + [lerp(hw + 0.085, e, t) for t in (1 / 3, 2 / 3)] + [e - 0.022]:
            if y < ycr_f(x) - 0.118:
                pts.append((x, y))
    return pts


def boot_top_path():
    b0, b1 = B[LID0], B[LID1]
    xf = 0.6
    for _ in range(8):
        xf = xB(ycr_r(xf) + 0.075) - 0.045
    front = [(x, ycr_r(x) + 0.075) for x in np.linspace(xf, 0.0, 8)]
    path = sk.round_poly([(0.5 * (b0[0] + b1[0]), 0.5 * (b0[1] + b1[1]))] + front + [(-front[-2][0], front[-2][1])],
                         [0, 0.06] + [0] * len(front), 4, closed=False)
    return [(p.x, p.y) for p in path], (b0, b1)


grid_top = [p for p in grid_top if p[1] > ycr_f(p[0]) - 0.085] + hood_grid()


def top_regions():
    R, L = [], []
    for c in creases:
        L.append(Line(c, sharp=True, step=0.2))
    path, ends = hood_top_path()
    rg, ln = sk.groove(path, start=ends)
    R += rg
    L += ln
    xc = B[iA][0] - 0.06
    R.append(Region(sym([(x, ycr_f(x) - 0.085) for x in np.linspace(0, xc, 8)] + [(x, ycr_f(x) - 0.008) for x in np.linspace(xc, 0, 8)]),
                    level=-0.003, ramp=0.003, mat="Trim"))
    for name, e1, e2, m in (("glass_front", lambda x: ycr_f(x) + 0.030, lambda x: -0.235 + 0.105 * (x / 0.8) ** 2, 0.045),
                            ("glass_rear", lambda x: ycr_r(x) - 0.030, lambda x: 1.045 - 0.075 * (x / 0.8) ** 2, 0.050)):
        g = screen(e1, e2, m)
        R.append(Region(sk.offset_poly(g, 0.012), mat="Rubber"))
        R.append(Region(g, level=-0.004, ramp=0.003, mat="Glass", ramp_mat="Rubber", name=name))
    R.append(Region(sk.strip([(xB(y) - 0.05, y) for y in np.linspace(-0.10, 0.90, 12)], 0.014), level=-0.002, ramp=0.002, mat="Trim"))
    sun = sk.rrect(-0.37, -0.02, 0.37, 0.50, 0.07, 4)
    rg, ln = sk.gap(sun, [sun], width=0.007, depth=0.005)
    R += rg
    L += ln
    path, ends = boot_top_path()
    rg, ln = sk.groove(path, start=ends)
    R += rg
    L += ln
    return R, L


def build_half(left, extra=None, lid=None):
    """extra: more regions on the bonnet, lid: another Top (a bonnet variant's surface)."""
    g = Geo()
    tags = {}
    R, L = side_regions(left)
    ps = sk.mesh_patch(bnd_side, lambda p, q, l: side.P(p, q, l), R, L, grid_side, name="side",
                       snap=lambda p, q: (0.0 if abs(p) < 1e-4 else U if abs(p - U) < 1e-4 else p, q))
    sk.claim(ps, "side", PANELS)
    tags.update(sk.emit(g, ps))
    seam.emit(g)
    sk.claim_seam(tags, seam, PANELS)       # the rounded edge's strips the boot lid wraps over
    R, L = top_regions()
    R += extra or []
    pt = sk.mesh_patch(bnd_top, lambda p, q, l: (lid or top).P(p, q, l), R, L, grid_top, name="top", snap=lambda p, q: (0.0 if abs(p) < 1e-4 else p, q))
    sk.claim(pt, "top", PANELS)
    for k, v in sk.emit(g, pt).items():
        tags.setdefault(k, []).extend(v)
    sk.weld(g)
    return g, tags, ps


def closed_below(path, z=-1.0):
    """A cut path that runs off the patch's lower edge, closed under it: the outline of what lies below / inside."""
    return list(path) + [(path[-1][0], z), (path[0][0], z)]


Y_BAY0, Y_BAY1, Z_BAY, X_BAY = -2.02, -1.02, 0.36, 0.38      # the engine bay's floor (between the wheel wells)
_bp, _be, UM_LID = boot_side_path()
_tp, _te = boot_top_path()
_hp, _he = hood_top_path()
PANELS = [
    sk.Panel("grille", tags=("grille",), cavity=sk.Box(-2.034)),
    sk.Panel("bumper_front", side=[(-0.3, 0.556), (hl_edge(0.556) - 0.004, 0.556)] + LAMP_LOW + [(uAF, Z_BFC), (uAF, -1.0), (-0.3, -1.0)], cavity=None),
    sk.Panel("bumper_rear", side=closed_below(bumper_rear_path()), cavity=None),
    sk.Panel("door", side=sk.clip_poly(SV(door_outline()), 0, uy(YB)), per_side=True, cavity=0.03),
    sk.Panel("rdoor", side=sk.clip_poly(SV(door_outline()), 0, uy(YB), keep_below=False), per_side=True, cavity=0.03),
    sk.Panel("bonnet", side=[(-0.3, 0.683), (hl_edge(0.683) - 0.004, 0.683)] + LAMP_TOP + [(U_HOOD, 3.0), (-0.3, 3.0)],
             top=_hp[:-1] + [(-0.3, _hp[-2][1]), (-0.3, -4.0), (_hp[0][0], -4.0)], seam=(-1.0, U_HOOD),
             cavity=sk.Tub(Z_BAY, X_BAY, Y_BAY0, Y_BAY1, wall="CarPaint", floor_mat="EngineBay", ledge="y", rim=0.014)),
    sk.Panel("boot", side=[(p.x, p.y) for p in _bp] + [(U + 0.2, 3.0), (UM_LID, 3.0)], top=_tp + [(-0.3, 4.0), (_tp[0][0], 4.0)],
             seam=(UM_LID, U + 1.0), cavity=sk.Tub(0.44, 0.62, 1.76, 2.00, wall="BootLiner", rim=0.065)),   # rim: in over the tail lamps first
]

root = cp.empty(NAME)
skin = Geo()
T = {}
for left in (True, False):
    g, tags, ps = build_half(left)
    order = {f: i for i, f in enumerate(g.bm.faces)}
    new = skin.stamp(g, mirror=not left)
    for name, fs in tags.items():
        T[("L:" if left else "R:") + name] = [new[order[f]] for f in fs if f.is_valid]
    if left:
        floor_pts = [ps.co[ps.bnd[i]].copy() if i in ps.bnd else None for i in range(N_BOTTOM)]
    g.bm.free()
sk.weld(skin)


def tagged(side_, *names):
    return [f for n in names for f in T.get(side_ + ":" + n, []) if f.is_valid]


HL.cavity(skin)
rig = cp.lamp_rig(root, {})
HL.build(rig)
TL_OBJS = tl.build(TAIL_UNITS, rig)

it = Geo()
skin.bm.normal_update()
gi = skin.slots.index("Glass")
inner = []
for f in skin.bm.faces:
    if f.material_index == gi:
        continue
    c = f.calc_center_median()
    if Y_COWL - 0.15 < c.y < Y_BACK + 0.1 and c.z > zb(c.y) + 0.004 and t_can(c.x, c.y) > t_low(c.x, c.y) + 0.004:
        inner.append(f)
sk.lining(skin, inner, it, 0.022)

objs = []
for name, sides_, out in (("glass_front", "LR", "body_glass_front"), ("glass_rear", "LR", "body_glass_rear"),
                          ("glass_f", "L", "body_panel_door_L_glass"), ("glass_r", "L", "body_panel_rdoor_L_glass"),
                          ("glass_f", "R", "body_panel_door_R_glass"), ("glass_r", "R", "body_panel_rdoor_R_glass")):
    objs.append(sk.split_off(skin, [f for s in sides_ for f in tagged(s, name)], out, None))
_own = set(skin.bm.faces)
PO = sk.cut_panels(skin, T, PANELS)

for v in {v for f in skin.bm.faces if f not in _own and skin.slots[f.material_index] == "CarPaint" for v in f.verts}:      # the slam panel stays over the lamps' housings
    if v.co.y < -1.90 and abs(v.co.x) > 0.25 and v.co.z > 0.60 and not any(f in _own for f in v.link_faces):
        v.co.z = max(v.co.z, hl_top(G.u_front(min(abs(v.co.x), 0.80))) + 0.006)
        if v.co.y < Y_BAY0 + 0.05:       # and its wall goes down behind them
            v.co.y = max(v.co.y, Y_BAY0 + 0.058 * smooth01((abs(v.co.x) - 0.42) / 0.15)) if abs(v.co.y - Y_BAY0) < 0.004 else v.co.y


def inside_out():
    """The game draws one side of a face. With the bumpers off the wings' inner faces and the outside of the engine bay
    and the boot are in view: copies that look the other way, body colour, merged where they are nearly flat."""
    skin.bm.normal_update()
    g = Geo()
    vm = {}
    for f in skin.bm.faces:
        c, m = f.calc_center_median(), skin.slots[f.material_index]
        walls = f not in _own and m in ("CarPaint", "BootLiner") and not (m == "BootLiner" and f.normal.x * c.x + f.normal.y * (c.y - 1.9) > 0)
        wing = f in _own and m in ("CarPaint", "Trim") and c.z < 0.76 and (c.y < AXF - 0.2 or c.y > AXR + 0.2) and abs(c.x) > 0.60
        tail = f in _own and m in ("CarPaint", "Trim") and c.z < 0.60 and c.y > 2.0
        if walls or wing or tail:
            key = lambda v: (v, f not in _own)
            for v in f.verts:
                if key(v) not in vm:
                    vm[key(v)] = g.bm.verts.new(v.co - (f.normal if walls else v.normal) * 0.004)
            g._face([vm[key(v)] for v in reversed(f.verts)], "CarPaint", False)
    edge = {v for v in g.bm.verts if v.is_boundary}
    t = g.tris()
    sk._thin_out(g.bm, list(g.bm.faces), edge, 20.0)
    sk._triangulate(g.bm, [f for f in g.bm.faces if len(f.verts) > 4])
    print("INSIDE %d -> %d tris" % (t, g.tris()))
    skin.stamp(g)
    g.bm.free()


inside_out()
cut = list(PO.values())
bmesh.ops.delete(skin.bm, geom=[v for v in skin.bm.verts if not v.link_faces], context='VERTS')
body = skin.to_object("body", root)
objs = [o for o in objs if o]
for o in objs + cut:
    o.parent = body
HL.attach(body)
tl.attach(TL_OBJS, body)
print("SKIN tris", sum(len(p.vertices) - 2 for p in body.data.polygons), "panes", [o.name for o in objs])
SG = cp.Surf(body, *objs, *cut)


def nose(u, z, lift=0.0):
    return side.P(u, z, lift)


d = Geo()
gg, bg = Geo(), Geo()         # the grille's bars go with the grille, the intakes' bars and the splitter with the bumper
for z, u1, lift, m, w in ((0.595, 0.236, -0.014, "ChromeDark", 0.007), (0.620, 0.236, -0.014, "ChromeDark", 0.007), (0.645, 0.236, -0.014, "ChromeDark", 0.007),
                          (0.248, 0.40, -0.024, "TrimGrey", 0.010), (0.292, 0.40, -0.024, "TrimGrey", 0.010)):
    half = [nose(u, z, lift) for u in np.linspace(0.0, u1, 7)]
    path = [Vector((-p.x, p.y, p.z)) for p in reversed(half[1:])] + half
    (gg if z > 0.5 else bg).sweep(path, [(-0.006, -w / 2), (0.006, -w / 2), (0.006, w / 2), (-0.006, w / 2)], m, up=(0, 0, 1))
cp.merge_into(PO["body_panel_grille"], gg)
gg.bm.free()
half = []
for u in np.linspace(0.0, uf1 - 0.03, 26):
    x, y, tx, ty = G.at(u)
    half.append(Vector((x, y, 0.150)))
path = [Vector((-p.x, p.y, p.z)) for p in reversed(half[1:])] + half
fs = bg.sweep(path, [(-0.050, -0.007), (0.060, -0.004), (0.060, 0.003), (-0.050, 0.006)], "Trim", up=(0, 0, 1))
bg.shade(40, fs)
cp.merge_into(PO["body_panel_bumper_front"], bg)
bg.bm.free()
prof = [(0.0, 0.0), (0.02, 0.015), (0.08, 0.025), (0.16, 0.023), (0.25, 0.008), (0.25, 0.001), (0.16, -0.007), (0.06, -0.011), (0.015, -0.008)]
ca, sa = math.cos(math.radians(-8.0)), math.sin(math.radians(-8.0))
ZW = 1.135
wing = [(2.170 + (c - 0.25) * ca - h * sa, ZW + (c - 0.25) * sa + h * ca) for c, h in prof]
wg = Geo()                    # the wing stands on the boot lid and goes with it
wg.prism(wing, "CarPaint", (-0.69, 0.0, 0.0), (0, 1, 0), (0, 0, 1), 1.38, angle=50.0)
plate = [(p.x, p.y) for p in sk.round_poly([(1.895, ZW - 0.070), (2.195, ZW - 0.050), (2.195, ZW + 0.050), (1.915, ZW + 0.012)], [0.02, 0.03, 0.03, 0.015], 3)]
for m in (False, True):
    wg.prism(plate, "Trim", (0.690, 0.0, 0.0), (0, 1, 0), (0, 0, 1), 0.014, bevel=0.003, mirror=m)
    wg.prism([(1.995, 0.955), (2.135, 0.965), (2.120, ZW - 0.012), (2.020, ZW - 0.030)], "Trim", (0.372, 0.0, 0.0), (0, 1, 0), (0, 0, 1), 0.018, bevel=0.004, mirror=m)
wg.to_object("body_panel_boot_wing", body)
for a in (0.37, 0.49):
    cp.exhaust_tip(d, (G.at(U - a)[0], Y_PIPE, 0.252), r=0.037, length=0.22)
Lg = Geo()
mg = Geo()
x0, x1, y0, y1, z0, z1 = X_MIRROR - 0.185, X_MIRROR, -0.665, -0.550, 0.930, 1.045
mg.rbox((x0, y0, z0), (x1, y1, z1), "CarPaint", 0.040, 3)
cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
for v in mg.bm.verts:
    t = clamp((v.co.y - y0) / (y1 - y0), 0.0, 1.0)
    sc = lerp(0.66, 1.0, t ** 0.5)
    v.co.x = cx + (v.co.x - cx) * sc
    v.co.z = cz + (v.co.z - cz) * sc - (1 - sc) * 0.012
dx = X_MIRROR - max(v.co.x for v in mg.bm.verts)
for v in mg.bm.verts:
    v.co.x += dx
mg.shade(50)
Lg.stamp(mg)
mg.bm.free()
gx0, gx1 = x0 + dx + 0.026, x1 - 0.022
Lg.poly([(p.x, y1 + 0.0012, p.y) for p in sk.round_poly([(gx0, z0 + 0.022), (gx1, z0 + 0.022), (gx1, z1 - 0.022), (gx0, z1 - 0.022)], 0.02, 3)],
        "Mirror", (0, 1, 0))
sail = side.P(uy(-0.600), zb(-0.600) + 0.030)
Lg.bar(sail + Vector((-0.015, 0, 0)), Vector((x0 + dx + 0.05, -0.605, z0 + 0.035)), 0.075, 0.045, "Trim", (0, 0, 1), 0.014)
cp.side_pair(Lg, "body_panel_mirror", body)
cp.wiper(d, SG, (0.50, Y_COWL + 0.10), (0.16, Y_COWL + 0.085), blade=0.50)
cp.wiper(d, SG, (-0.08, Y_COWL + 0.03), (-0.42, Y_COWL + 0.075), blade=0.46)
d.to_object("body_details", body)

ys = list(np.arange(-0.82, 1.33, 0.2)) + [1.33]
wall = [(side.P(uy(y), zb(y)).x - 0.05, y, zb(y) + 0.004) for y in ys]
ZFL = 0.22
for sx in (1, -1):
    it.grid([[(sx * w[0], w[1], ZFL) for w in wall], [(sx * w[0], w[1], w[2]) for w in wall]], "Interior", (-sx, 0, 0))
it.grid([[(-w[0], w[1], ZFL) for w in wall], [(w[0], w[1], ZFL) for w in wall]], "Interior", (0, 0, 1))
w0, w1 = wall[0], wall[-1]
it.poly([(-w0[0], w0[1], ZFL), (w0[0], w0[1], ZFL), (w0[0], w0[1], w0[2]), (-w0[0], w0[1], w0[2])], "Interior", (0, 1, 0))
it.poly([(-w1[0], w1[1], ZFL), (w1[0], w1[1], ZFL), (w1[0], w1[1], w1[2]), (-w1[0], w1[1], w1[2])], "Interior", (0, -1, 0))
it.poly([(-w1[0], w1[1], w1[2]), (w1[0], w1[1], w1[2]), (w1[0] - 0.03, Y_BACK + 0.06, w1[2] + 0.02), (-w1[0] + 0.03, Y_BACK + 0.06, w1[2] + 0.02)], "Interior", (0, 0, 1))
cp.dashboard(it, -0.88, -0.52, 0.875, 0.72, 0.50, cluster_x=0.36)
cp.steering_wheel(it, (0.36, -0.33, 0.855), tilt=20.0, r=0.175, spokes=3, column=0.22)
for sx in (1, -1):
    cp.seat(it, sx * 0.36, -0.14, 0.45, w=0.48, cushion=0.46, back_h=0.60, recline=15.0, bolster=0.05)
cp.seat(it, 0.0, 0.70, 0.47, w=1.18, cushion=0.42, back_h=0.50, recline=20.0, bench=True)
it.rbox((-0.08, -0.56, ZFL), (0.08, 0.40, 0.43), "Dash", 0.03)
cp.gear_lever(it, 0.0, -0.22, 0.43, h=0.13)
cp.rearview_mirror(it, (0.0, -0.33, 1.262))
it.to_object("body_interior", body)

ul = Geo()
for uc, yc in ((uAF, AXF), (uAR, AXR)):
    rim, back = [], []
    for k in range(45):
        th = math.radians(lerp(-40.0, 220.0, k / 44))
        p = side.P(uc + RA * math.cos(th), WR + RA * math.sin(th), KIT - 0.032)
        rim.append(p)
        back.append((0.40, p.y, p.z))
    ul.grid([rim, back], "Underbody", lambda c, yc=yc: Vector((0.0, yc - c.y, WR - c.z)))
    ul.poly(back, "Underbody", (1, 0, 0), smooth=False)
for i in range(N_BOTTOM - 1):
    a, b = floor_pts[i], floor_pts[i + 1]
    ya, yb_ = G.at(us[i])[1], G.at(us[i + 1])[1]
    a = a if a is not None else Vector((0.40, ya, 0.20))
    b = b if b is not None else Vector((0.40, yb_, 0.20))
    if abs(b.y - a.y) < 1e-4:
        continue
    ul.poly([a, b, (0.0, b.y, b.z), (0.0, a.y, a.z)], "Underbody", (0, 0, -1))
u_ = Geo()
u_.both(ul)
ul.bm.free()
u_.rbox((-0.16, -1.30, 0.10), (0.16, -0.90, 0.165), "Chassis", 0.03)
u_.rbox((-0.12, -0.90, 0.105), (0.12, -0.45, 0.165), "Chassis", 0.03)
u_.cyl((0.0, -0.45, 0.13), (0.0, 1.24, 0.135), 0.030, "Chassis", 10)
u_.ball((0.0, AXR, 0.17), 0.07, "Chassis", 12, 6)
for sx in (1, -1):
    u_.cyl((sx * 0.08, AXR, 0.17), (sx * 0.66, AXR, WR), 0.022, "Chassis", 8)
    u_.cyl((sx * 0.47, AXR - 0.16, 0.19), (sx * 0.65, AXR, WR - 0.10), 0.024, "Chassis", 8)
    u_.cyl((sx * 0.47, AXF, 0.28), (sx * 0.66, AXF, WR), 0.020, "Chassis", 8)
    u_.cyl((sx * 0.47, AXF + 0.14, 0.19), (sx * 0.65, AXF, WR - 0.10), 0.024, "Chassis", 8)
u_.tube([(0.20, -0.95, 0.125), (0.27, 0.0, 0.120), (0.27, 0.95, 0.120)], 0.030, "Exhaust", 8)
u_.rbox((0.17, 0.95, 0.10), (0.56, 1.50, 0.158), "Exhaust", 0.025)
for a in (0.37, 0.49):
    x = G.at(U - a)[0]
    u_.tube([(x, 1.50, 0.13), (x, 1.85, 0.252), (x, Y_PIPE - 0.20, 0.252)], 0.030, "Exhaust", 8)
u_.to_object("body_under", body)

# under the bonnet: a longitudinal inline six with its air box beside it
eg = Geo()
xe, ye0, ye1 = 0.30, -1.96, -1.08
ztop = min(t_low(x, y) for x in np.linspace(-xe, xe, 7) for y in np.linspace(ye0, ye1, 9)) - 0.012 - 0.040
cp.engine(eg, (-xe, ye0, Z_BAY), (xe, ye1, ztop), layout="inline", n=6, along_y=True, slant=-10.0, front=-1, intake="box", cover="red", radiator=(0.16, -1.95, ztop - 0.12))
zr = min(t_low(x, -2.02) for x in np.linspace(-0.40, 0.40, 5)) - 0.060
eg.tube([(0.26, -2.00, zr - 0.05), (0.24, -1.98, ztop - 0.12), (0.16, -1.95, ztop - 0.12)], 0.022, "Hose", 6)
eg.to_object("body_engine", body)

W = 0.225
RIM = 0.226
af = cw.flange_a(W)
wheel = dict(R=WR, W=W, rim_R=RIM, N=40, rim_mat="Rim", barrel_mat="RimShade", tyre=dict(grooves=4, groove_w=0.010, bulge=0.007),
             disc=dict(r=0.158, a=af - 0.078, th=0.024), caliper=dict(mat="Caliper"),
             face=[dict(kind="spokes", n=5, r0=0.045, r1=RIM - 0.006, a0=af - 0.052, a1=af - 0.010, w0=0.034, w1=0.024, th=0.028, mat="Rim",
                        side_mat="RimShade", twin=0.060, curve=0.7),
                   dict(kind="ring", prof=[(af - 0.074, 0.0), (af - 0.074, 0.068), (af - 0.046, 0.068), (af - 0.046, 0.0)], mat="Rim", N=20),
                   dict(kind="cap", r=0.033, a=af - 0.046, h=0.008, mat="RimShade", shape="flat"),
                   dict(kind="lugs", n=5, r=0.050, a=af - 0.048, mat="RimDark", size=0.008, h=0.010, phase=54.0)])
cw.add_wheels(root, wheel, wheel, TRACK, TRACK, AXF, AXR)


# ---- behind the bumpers ----------------------------------------------------------------------------------------------
Z_GF, Z_GR = Z_BFC, Z_BRC


def nose_y(x):
    """The bare skin's nose line, seen from above."""
    u = G.u_front(abs(x))
    return G.at(u)[1]


def core(g, x1, z0, z1, rows, fins):
    """A radiator core seen from the front: tubes across, fins between them."""
    g.rbox((-x1, -2.052, z0), (x1, -2.036, z1), "EngineCover", 0.0)
    for i in range(rows):
        z = lerp(z0 + 0.008, z1 - 0.008, i / (rows - 1))
        g.box((-x1, -2.066, z - 0.0035), (x1, -2.050, z + 0.0035), "EngineMetal")
    for i in range(fins):
        x = lerp(-x1 + 0.01, x1 - 0.01, i / (fins - 1))
        g.box((x - 0.002, -2.060, z0 + 0.004), (x + 0.002, -2.050, z1 - 0.004), "EngineMetal")


def clip_rail(g, u0, u1, z):
    """The rail under a wing's edge that the bumper's skin clips onto."""
    S = side
    for s in (1, -1):
        P = [S.P(u, z, -0.016) for u in np.linspace(u0, u1, 7)]
        P = [Vector((s * p.x, p.y, p.z)) for p in P]
        g.sweep(P, [(-0.004, -0.016), (0.004, -0.016), (0.004, 0.014), (-0.004, 0.014)], "EnginePlastic", up=(0, 0, 1), smooth=False)
        for i in (1, 3, 5):
            p = P[i]
            o = Vector((p.x, 0.35 * (p.y - math.copysign(1.6, p.y)), 0)).normalized()
            g.slab(p + o * 0.006 - Vector((0, 0, 0.002)), (0, 1, 0), (0, 0, 1), (0.011, 0.007, 0.004), "EngineBright", 0.002, 1)


fe = Geo()
clip_rail(fe, 0.86, uf1 + 0.030, Z_GF - 0.020)
core(fe, 0.475, 0.232, 0.512, 12, 40)
core(fe, 0.212, 0.588, 0.652, 4, 18)
for s in (1, -1):
    fe.rbox((s * 0.470, -2.078, 0.222), (s * 0.525, -2.036, 0.518), "EnginePlastic", 0.010, 1)      # side tanks
    fe.bar((s * 0.500, -2.040, 0.300), (s * 0.590, -2.040, 0.300), 0.022, 0.006, "Chassis", (0, 1, 0))  # horn bracket
    fe.cyl((s * 0.585, -2.036, 0.300), (s * 0.585, -2.066, 0.300), 0.040, "EngineMetal", 14)        # horns
    fe.cyl((s * 0.585, -2.066, 0.300), (s * 0.585, -2.070, 0.300), 0.028, "EngineCover", 14)
# crash beam: a pressed steel section that follows the nose, on two crush cans
xs = np.linspace(-0.615, 0.615, 15)
beam = [Vector((x, nose_y(x) + 0.046, 0.440)) for x in xs]
fe.shade(35, fe.sweep(beam, [(0.026, 0.052), (0.026, 0.022), (0.004, 0.013), (0.004, -0.013), (0.026, -0.022), (0.026, -0.052),
                             (-0.018, -0.052), (-0.018, 0.052)], "BeamSteel", up=(0, 0, 1)))
for s in (1, -1):
    fe.rbox((s * 0.385, -2.110, 0.395), (s * 0.465, -2.036, 0.485), "EngineMetal", 0.006, 1)
    for x, dz in ((0.400, 0.034), (0.450, 0.034), (0.400, -0.034), (0.450, -0.034)):
        y = nose_y(x) + 0.020
        fe.cyl((s * x, y + 0.004, 0.440 + dz), (s * x, y - 0.006, 0.440 + dz), 0.008, "EngineMetal", 6)
ty = nose_y(0.30) + 0.040
fe.torus((-0.30, ty - 0.004, 0.400), (1, 0, 0), 0.017, 0.006, "CapRed", 14, 6)                        # tow eye
# the chassis legs the beam stands on, and the crossmember under the radiator
for s in (1, -1):
    fe.rbox((s * 0.385, -2.040, 0.385), (s * 0.465, -1.700, 0.495), "Chassis", 0.008, 1)
    fe.rbox((s * 0.440, -2.070, 0.185), (s * 0.480, -2.030, 0.395), "Chassis", 0.006, 1)
fe.rbox((-0.560, -2.080, 0.178), (0.560, -2.025, 0.224), "Chassis", 0.010, 1)
# engine side: shroud with two fans, top tank and cap
z_rad = min(t_low(x, -2.0) for x in np.linspace(-0.42, 0.42, 7)) - 0.050
fe.rbox((-0.420, -2.028, 0.375), (0.420, -2.006, z_rad - 0.022), "EnginePlastic", 0.006, 1)
fe.rbox((-0.440, -2.029, z_rad - 0.036), (0.440, -1.990, z_rad), "EngineBlock", 0.010, 1)
fe.cyl((-0.330, -2.008, z_rad - 0.002), (-0.330, -2.008, z_rad + 0.014), 0.019, "EngineBright", 12)
zf = 0.5 * (0.375 + z_rad - 0.030)
for s in (1, -1):
    c = Vector((s * 0.205, -2.004, zf))
    fe.torus(c, (0, 1, 0), 0.128, 0.009, "EngineMetal", 24, 6)
    fe.cyl(c, c + Vector((0, 0.016, 0)), 0.034, "EngineMetal", 12)
    for k in range(7):
        a = 2 * math.pi * k / 7
        d = Vector((math.cos(a), 0, math.sin(a)))
        fe.bar(c + d * 0.028 + Vector((0, 0.007, 0)), c + d * 0.118 + Vector((0, 0.007, 0)), 0.034, 0.004, "EngineCover",
               Vector((-d.z, 0, d.x)) * 0.5 + Vector((0, 1, 0)))
# strut towers on the wheel wells, and the brace between them
YT, XT = -1.300, 0.560
zs = t_low(XT, YT) - 0.062
for s in (1, -1):
    fe.cyl((s * XT, YT, 0.560), (s * XT, YT, zs), 0.105, "CarPaint", 18, r1=0.088)
    fe.cyl((s * XT, YT, zs - 0.004), (s * XT, YT, zs + 0.006), 0.080, "BeamSteel", 18)
    fe.cyl((s * XT, YT, zs), (s * XT, YT, zs + 0.016), 0.028, "EngineCover", 12)
    for k in range(3):
        a = math.radians(90 + 120 * k)
        p = Vector((s * XT + 0.056 * math.cos(a), YT + 0.056 * math.sin(a), zs))
        fe.cyl(p, p + Vector((0, 0, 0.016)), 0.008, "EngineBright", 6)
brace = [(-XT + 0.05, YT, zs + 0.014), (-0.36, YT, zs + 0.026), (0.36, YT, zs + 0.026), (XT - 0.05, YT, zs + 0.014)]
fe.tube(brace, 0.015, "EngineCoverBlue", 10)
for s in (1, -1):
    fe.rbox((s * (XT - 0.070), YT - 0.028, zs + 0.004), (s * (XT + 0.030), YT + 0.028, zs + 0.013), "EngineCoverBlue", 0.003, 1)
# what carries all this: the painted panel round the radiator, flanges and crush cans, stays from the beam's ends
def bolt(g, p, n, r=0.007, h=0.006):
    p, n = Vector(p), Vector(n)
    g.cyl(p, p + n * h, r, "EngineBright", 6)


for s in (1, -1):
    fe.rbox((s * 0.528, -2.058, 0.200), (s * 0.600, -2.030, 0.560), "CarPaint", 0.006, 1)                  # upright beside the radiator
    for z in (0.262, 0.345):
        fe.cyl((s * 0.566, -2.060, z), (s * 0.566, -2.057, z), 0.017, "PanelCavity", 12)                  # pressed holes
    fe.rbox((s * 0.360, -2.062, 0.370), (s * 0.490, -2.052, 0.510), "EngineMetal", 0.004, 1)               # flange on the leg
    for x, z in ((0.374, 0.386), (0.476, 0.386), (0.374, 0.494), (0.476, 0.494)):
        bolt(fe, (s * x, -2.062, z), (0, -1, 0))
    for y in (-2.074, -2.088, -2.102):
        fe.rbox((s * 0.380, y - 0.004, 0.390), (s * 0.470, y + 0.004, 0.490), "EngineMetal", 0.003, 1)     # the can's folds
    a, b = Vector((s * 0.585, nose_y(0.585) + 0.062, 0.440)), Vector((s * 0.585, -2.052, 0.440))
    fe.rbox((s * 0.560, a.y, 0.405), (s * 0.600, b.y, 0.475), "Chassis", 0.004, 1)                         # the beam's end on the upright
    fe.tube([(s * 0.575, -2.040, 0.440), (s * 0.500, -1.960, 0.440), (s * 0.440, -1.880, 0.440)], 0.013, "Chassis", 8)   # stay back to the leg
    fe.tube([(s * 0.180, -2.076, 0.200), (s * 0.180, -2.080, 0.350), (s * 0.180, nose_y(0.18) + 0.062, 0.395)], 0.008, "Chassis", 8)
fe.rbox((-0.530, -2.058, 0.522), (0.530, -2.034, 0.556), "CarPaint", 0.005, 1)                            # upper tie bar
for x in (-0.22, 0.22):
    fe.rbox((x - 0.016, nose_y(x) + 0.050, 0.485), (x + 0.016, nose_y(x) + 0.062, 0.545), "Chassis", 0.003, 1)
    fe.rbox((x - 0.016, nose_y(x) + 0.050, 0.538), (x + 0.016, -2.050, 0.548), "Chassis", 0.003, 1)      # beam to tie bar
# the lamps' loom, clipped along the tie bar, and the washer bottle in the wing
loom = [(0.64, -2.02, 0.575), (0.50, -2.066, 0.538), (0.25, -2.070, 0.534), (-0.25, -2.070, 0.534), (-0.50, -2.066, 0.538), (-0.64, -2.02, 0.575)]
fe.tube(loom, 0.007, "Hose", 6)
for x in (-0.42, -0.12, 0.12, 0.42):
    fe.rbox((x - 0.006, -2.080, 0.526), (x + 0.006, -2.060, 0.544), "EngineBright", 0.002, 1)
fe.rbox((-0.700, -2.000, 0.300), (-0.615, -1.880, 0.455), "Reservoir", 0.018, 2)
fe.cyl((-0.657, -1.940, 0.452), (-0.657, -1.940, 0.476), 0.020, "CapBlue", 12)
fe.rbox((-0.712, -1.945, 0.440), (-0.600, -1.930, 0.545), "Chassis", 0.003, 1)
# the wheel wells' tops stand in the bay: their outside, in body colour (body_under only has the side the wheel sees)
um = bpy.data.objects["body_under"].data
ui = um.materials.find("Underbody")
for pl in um.polygons:
    c = pl.center
    if pl.material_index != ui or not -1.80 < c.y < -0.95 or abs(c.x) < 0.30:
        continue
    if (c.z > 0.34 and abs(pl.normal.z) > 0.02) or (abs(pl.normal.x) > 0.95 and abs(c.x) < 0.45):     # the arch, its inner end
        fe._face([fe.bm.verts.new(um.vertices[i].co) for i in reversed(pl.vertices)], "CarPaint", pl.use_smooth)
fe.to_object("body_frontend", body)


def tail_y(x):
    return G.at(G.u_rear(abs(x)))[1]


re_ = Geo()
clip_rail(re_, ur2 - 0.030, U - 0.86, Z_GR - 0.020)
xs = np.linspace(0.64, -0.64, 15)
re_.shade(35, re_.sweep([Vector((x, tail_y(x) - 0.048, 0.455)) for x in xs],
                        [(0.026, 0.050), (0.026, 0.021), (0.004, 0.012), (0.004, -0.012), (0.026, -0.021), (0.026, -0.050),
                         (-0.018, -0.050), (-0.018, 0.050)], "BeamSteel", up=(0, 0, 1)))
for s in (1, -1):
    re_.rbox((s * 0.500, 1.760, 0.405), (s * 0.580, 2.120, 0.505), "Chassis", 0.008, 1)             # legs
    for x in (0.515, 0.565):
        for dz in (0.034, -0.034):
            y = tail_y(x) - 0.022
            re_.cyl((s * x, y - 0.004, 0.455 + dz), (s * x, y + 0.006, 0.455 + dz), 0.008, "EngineMetal", 6)
re_.rbox((-0.560, 1.770, 0.380), (0.560, 1.820, 0.430), "Chassis", 0.008, 1)                        # crossmember
re_.rbox((0.270, 1.860, 0.180), (0.590, 2.085, 0.325), "Exhaust", 0.050, 3)                         # silencer on the two tailpipes
for y in (1.915, 2.030):
    re_.prism([(p[0], p[1]) for p in sk.rrect(0.265, 0.175, 0.595, 0.330, 0.052, 4)], "EngineMetal", (0, y + 0.007, 0), (1, 0, 0), (0, 0, 1), 0.014)
    re_.bar((0.430, y, 0.325), (0.430, y, 0.425), 0.020, 0.006, "Chassis", (0, 1, 0))
re_.lathe([(0.0, 0.0), (0.0, 0.195), (0.022, 0.222), (0.200, 0.232)][::-1], "CarPaint", (-0.170, 1.880, 0.235), (0, 0, 1), 28)  # spare wheel well
re_.torus((-0.170, 1.880, 0.425), (0, 0, 1), 0.232, 0.008, "CarPaint", 28, 6)
ty = tail_y(0.46) - 0.065
re_.torus((-0.460, ty, 0.385), (1, 0, 0), 0.019, 0.006, "CapRed", 14, 6)                            # tow eye
# the tail panel between the body's edge and the boot floor: pressed, body colour; the beam is bolted to it
xs = np.linspace(-0.655, 0.655, 25)


def tail_in(x, z):
    """The tail panel: 85 mm in from the skin, with a shallow pressing along its middle."""
    k = smooth01((0.60 - abs(x)) / 0.04) * smooth01((z - 0.385) / 0.012) * smooth01((0.530 - z) / 0.012)
    return Vector((x, tail_y(x) - 0.095 - 0.014 * k, z))


rows = [[tail_in(x, z) for x in xs] for z in (0.350, 0.385, 0.397, 0.457, 0.518, 0.530, 0.556)]
re_.shade(30, re_.grid(rows, "CarPaint", (0, 1, 0)))
re_.grid([[tail_in(x, 0.556) for x in xs], [Vector((x, tail_y(x) - 0.004, 0.560)) for x in xs]], "CarPaint", (0, 0, -1), smooth=False)   # its upper flange
re_.grid([[tail_in(x, 0.350) for x in xs], [Vector((x, tail_y(x) - 0.200, 0.345)) for x in xs]], "CarPaint", (0, 0, -1), smooth=False)
for s in (1, -1):
    y1 = tail_y(0.54)
    re_.rbox((s * 0.480, y1 - 0.104, 0.385), (s * 0.600, y1 - 0.090, 0.525), "EngineMetal", 0.004, 1)      # flange
    re_.rbox((s * 0.500, y1 - 0.094, 0.405), (s * 0.580, y1 - 0.064, 0.505), "EngineMetal", 0.004, 1)
    for x, z in ((0.491, 0.396), (0.589, 0.396), (0.491, 0.514), (0.589, 0.514)):
        re_.cyl((s * x, y1 - 0.092, z), (s * x, y1 - 0.082, z), 0.007, "EngineBright", 6)
    x = 0.28
    re_.rbox((s * x - 0.020, tail_y(x) - 0.110, 0.425), (s * x + 0.020, tail_y(x) - 0.062, 0.485), "Chassis", 0.003, 1)
for k in range(5):                                                                                          # cabin vent
    z = 0.412 + 0.018 * k
    re_.slab((-0.400, tail_y(0.40) - 0.098, z), (1, 0, 0), (0, 0.8, -0.6), (0.048, 0.010, 0.0015), "EnginePlastic")
re_.tube([(-0.62, tail_y(0.62) - 0.080, 0.540), (-0.30, tail_y(0.30) - 0.086, 0.537), (0.30, tail_y(0.30) - 0.086, 0.537), (0.62, tail_y(0.62) - 0.080, 0.540)],
         0.006, "Hose", 6)
re_.to_object("body_rearend", body)


cp.finish(root, rig, NAME, None, panels=cp.PANELS4)


# ---- surfaces: quads, and the normals of the design itself ------------------------------------------------------------
def polish(ob, lid=None, keep=12.0):
    """Joins the triangles into quads and gives the paint the design surface's own normals: the reflections then follow
    the surface, not the mesh. A corner that stands more than 'keep' degrees off it (a chamfer, a gap) keeps its own."""
    lid = lid or top
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    t = len(bm.faces)
    names = [m.name for m in ob.data.materials]
    paint = {i for i, n in enumerate(names) if n.split(".")[0] in ("CarPaint", "Carbon")}
    bmesh.ops.join_triangles(bm, faces=[f for f in bm.faces if len(f.verts) == 3], cmp_sharp=True, cmp_materials=True,
                             angle_face_threshold=math.radians(14), angle_shape_threshold=math.radians(50), topology_influence=1.6, deselect_joined=False)
    q = sum(len(f.verts) == 4 for f in bm.faces)
    n = len(bm.faces)
    bm.to_mesh(ob.data)
    bm.free()
    me = ob.data
    want = {}
    for v in me.vertices:
        x, y, z = v.co
        if abs(y) < 2.12 and abs(lid.z(x, y) - z) < 4e-4:
            want[v.index] = lid.nrm(x, y)
        elif abs(x) > 0.60 and -1.95 < y < 1.95 and z < z_top(uy(y)):
            u = uy(y)
            for lv in (0.0, KIT):
                if abs(side.P(u, z, lv).x - abs(x)) < 6e-4:
                    m = side.nrm(u, z)
                    want[v.index] = Vector((math.copysign(m.x, x), m.y, m.z))
                    break
    cos_k = math.cos(math.radians(keep))
    nl = [Vector(c.vector) for c in me.corner_normals]
    hit = 0
    for p in me.polygons:
        if p.material_index not in paint or not p.use_smooth:
            continue
        for li in p.loop_indices:
            w = want.get(me.loops[li].vertex_index)
            if w is not None and w.dot(nl[li]) > cos_k:
                nl[li] = w
                hit += 1
    me.normals_split_custom_set([tuple(c) for c in nl])
    print("POLISH %-26s faces %5d -> %5d (%d quads), %d of %d corners on the design surface" % (ob.name, t, n, q, hit, len(nl)))


# ---- bonnet variants ---------------------------------------------------------------------------------------------------
def hump(g, y_mouth, y_tail, w, h, mat, p=3.4, lean=0.0, p_tail=None, lip=0.012, deep=0.16, bars=0, n=20, m=13):
    """A scoop lying on the bonnet: an arched hood from an open mouth at y_mouth running out at y_tail (either way
    round). w(t), h(t): half width and height along it. The mouth has a lip of its own and a dark throat."""
    d = 1.0 if y_tail > y_mouth else -1.0

    def arch(t, inset=0.0, y_in=0.0):
        ww, hh = w(t) - inset, h(t) - inset
        row = []
        q = lerp(p, p_tail or p, smooth01(t))      # boxy at the mouth, rounder where it runs out
        for i in range(n + 1):
            a = math.pi * i / n
            c, s = math.cos(a), math.sin(a)
            x = ww * math.copysign(abs(c) ** (2 / q), c)
            k = max(0.0, s) ** (2 / q)
            y = lerp(y_mouth, y_tail, t) + y_in * d + lean * k * max(0.0, 1 - 3 * t) * d
            row.append(Vector((x, y, t_low(x, y) - 0.006 + (hh + 0.006) * k)))
        return row

    rows = [arch(t) for t in [0.0, 0.02] + [((j + 1) / m) ** 1.15 for j in range(m)]]
    mid = Vector((0, 0.5 * (y_mouth + y_tail), 0.5))
    g.grid(rows, mat, lambda c: c - Vector((0, c.y, t_low(0, c.y) - 0.15)))
    inner = arch(0.0, lip)
    g.grid([rows[0], inner], mat, Vector((0, -d, 0.15)), smooth=False)
    td = deep / abs(y_tail - y_mouth)          # follows the shell inward, so it stays under it where that narrows
    throat = [inner, arch(td * 0.5, lip + 0.004), arch(td, lip + 0.010)]
    g.grid(throat, "Trim", lambda c: Vector((0, c.y, t_low(0, c.y) + 0.02)) - c)
    g.poly(throat[-1], "Trim", Vector((0, -d, 0)))
    for i in range(bars):
        x = lerp(-w(0.0), w(0.0), (i + 1) / (bars + 1))
        y = y_mouth + d * (0.030 + max(0.0, lean))
        g.bar((x, y, t_low(x, y)), (x, y, t_low(x, y) + h(0.0) - lip), 0.007, 0.010, "TrimGrey", (0, 1, 0))



BP = next(p for p in PANELS if p.name == "bonnet")


def bonnet(name, extra=None, h=None, parts=None, paint=None):
    """A variant of the bonnet, cut from a skin of its own: extra - regions drawn on it (the left half's), h(x, y) - height
    over the stock surface, parts(geo) - what stands on it, paint - another material."""
    lid = sk.Top(lambda x, y: t_low(x, y) + h(x, y), t_can) if h else None
    sk2, T2 = Geo(), {}
    for left in (True, False):
        g, tags, _ps = build_half(left, extra, lid)
        order = {f: i for i, f in enumerate(g.bm.faces)}
        new = sk2.stamp(g, mirror=not left)
        for nm, fs in tags.items():
            T2[("L:" if left else "R:") + nm] = [new[order[f]] for f in fs if f.is_valid]
        g.bm.free()
    sk.weld(sk2)
    p = sk.Panel("bonnet", cavity=None)
    ob = list(sk.cut_panels(sk2, T2, [p]).values())[0]
    sk2.bm.free()
    ob.name = "bonnet_" + name
    ob.parent = body
    if paint:
        ob.data.materials[ob.data.materials.find("CarPaint")] = cp.M[paint]
    polish(ob, lid, 5.0)
    if parts:
        g = Geo()
        parts(g)
        join_parts(ob, g)
    ob.hide_render = True
    ob.hide_set(True)
    print("BONNET %-8s tris %d" % (name, sum(len(q.vertices) - 2 for q in ob.data.polygons)))
    return ob


def join_parts(ob, g):
    """Adds parts to a polished object, whose normals stay."""
    o2 = g.to_object("tmp", None)
    for o in bpy.context.selected_objects:
        o.select_set(False)
    ob.select_set(True)
    o2.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.join()


def patch_under(x, y0, y1):
    return sk.Region([(-0.2, y0), (x, y0), (x, y1), (-0.2, y1)], level=0.0, mat="Trim")


for _n in ["body", "body_panel_bonnet", "body_panel_boot", "body_panel_bumper_front", "body_panel_bumper_rear"] + [
        "body_panel_%sdoor_%s" % (a, b) for a in ("", "r") for b in "LR"]:
    polish(bpy.data.objects[_n])

# 1 rally: one wide scoop
def rally(g):
    hump(g, -1.70, -1.04, lambda t: lerp(0.265, 0.110, t ** 1.2), lambda t: 0.088 * (1 - smooth01((t - 0.08) / 0.92)), "CarPaint",
         lean=0.030, p_tail=2.0, deep=0.09, bars=5)


bonnet("rally", [patch_under(0.215, -1.665, -1.60)], parts=rally)

# 2 GT: hot air out through two big louvred vents, and slots over the wheels
VA = [(0.085, -1.760), (0.400, -1.700), (0.435, -1.450), (0.085, -1.505)]
VB = [(0.470, -1.270), (0.600, -1.250), (0.625, -1.010), (0.500, -1.010)]


def gt(g):
    for quad, n in ((VA, 7), (VB, 6)):
        a, b, c, d = (Vector((p[0], p[1], 0)) for p in quad)
        for i in range(n):
            t = (i + 0.5) / n
            p0, p1 = a.lerp(d, t), b.lerp(c, t)
            e = (p1 - p0).normalized() * 0.012          # ends on the hole's wall, under the skin
            pts = [p0 + e, (p0 + p1) / 2, p1 - e]
            for s in (1, -1):
                path = [Vector((s * p.x, p.y, t_low(p.x, p.y) - 0.010)) for p in pts]
                # blades climb toward the rear: the openings look at the windscreen, air leaves backwards
                g.sweep(path, [(-0.020, -0.012), (0.018, 0.010), (0.020, 0.006), (-0.018, -0.016)] if s > 0 else
                        [(0.020, -0.012), (0.018, -0.016), (-0.020, 0.006), (-0.018, 0.010)], "Trim", up=(0, 0, 1), smooth=False)


bonnet("gt", [sk.Region(sk.round_poly(v, [0.025] * 4, 3), level=-0.010, ramp=0.014, hole=True, ramp_mat="Trim") for v in (VA, VB)], parts=gt)

# 3 muscle: cowl induction, a long flat-topped bulge open toward the windscreen
def muscle(g):
    hump(g, -0.955, -1.93, lambda t: lerp(0.300, 0.150, t), lambda t: 0.092 * (1 - t) ** 0.85, "CarPaint", p=5.5, deep=0.12, m=15)


bonnet("muscle", [patch_under(0.275, -1.06, -0.965)], parts=muscle)

# 4 blower: an opening with a raised lip; the supercharger standing through it belongs to the engine
BL = (0.185, -1.800, -1.400)


def t_flat(x, y):
    return ZE(y) + (ZC(y) - ZE(y)) * (1.0 - (abs(x) / WE) ** 2.3) + 0.5 * max(0.0, DOME(y))


def half_rect(m, r):
    x, y0, y1 = BL[0] + m, BL[1] - m, BL[2] + m
    return [(p.x, p.y) for p in sk.round_poly([(-0.2, y0), (x, y0), (x, y1), (-0.2, y1)], [0, r, r, 0], 4)]


bonnet("blower", [sk.Region(half_rect(0.030, 0.055), level=0.014, ramp=0.016), sk.Region(half_rect(0.0, 0.035), level=0.004, ramp=0.006, hole=True, ramp_mat="Trim")],
       h=lambda x, y: (t_flat(x, y) - t_low(x, y)) * smooth01((y + 2.03) / 0.14) * (1.0 - smooth01((y + 1.30) / 0.25)))     # no dome round the opening
bl = Geo()
bl.rbox((-0.125, -1.760, 0.600), (0.125, -1.450, 0.790), "EngineBlock", 0.015, 1)
for i in range(7):
    y = lerp(-1.735, -1.475, i / 6)
    bl.rbox((-0.140, y - 0.008, 0.700), (0.140, y + 0.008, 0.868), "EngineBright", 0.004, 1)
bl.rbox((-0.128, -1.750, 0.760), (0.128, -1.460, 0.880), "EngineBright", 0.030, 2)
bl.rbox((-0.150, -1.765, 0.878), (0.150, -1.445, 0.900), "EngineMetal", 0.005, 1)
hat = [(-1.765, 0.900), (-1.450, 0.900), (-1.450, 0.935), (-1.560, 1.010), (-1.765, 1.030)]
bl.prism(hat, "EngineBright", (-0.140, 0, 0), (0, 1, 0), (0, 0, 1), 0.280, bevel=0.0, angle=30)
bl.rbox((-0.128, -1.772, 0.912), (0.128, -1.760, 1.018), "Trim", 0.004, 1)
for x in (-0.083, 0.0, 0.083):
    bl.cyl((x, -1.776, 0.965), (x, -1.768, 0.965), 0.036, "EngineCoverRed", 14)
bl.cyl((-0.120, -1.780, 0.965), (0.120, -1.780, 0.965), 0.005, "EngineBright", 6)
bl.cyl((0.0, -1.760, 0.770), (0.0, -1.815, 0.770), 0.055, "EngineMetal", 16)
_b = bl.to_object("body_engine_blower", body)
_b.hide_render = True
_b.hide_set(True)


# 5 carbon: two NACA ducts and four bonnet pins
NACA = [(0.012, 0.00), (0.020, 0.25), (0.036, 0.50), (0.060, 0.75), (0.085, 1.00)]
NX, NY0, NY1, ND = 0.300, -1.720, -1.330, 0.030


def duct(s):
    rt = [(s * NX + w, lerp(NY0, NY1, t)) for w, t in NACA]
    lf = [(s * NX - w, lerp(NY0, NY1, t)) for w, t in reversed(NACA)]
    return rt + lf


INNER = {s: sk.offset_poly(sk.as_poly(duct(s)), -0.003) for s in (1, -1)}


def sunk(x, y):
    s = 1 if x > 0 else -1
    if not (NY0 < y < NY1 and abs(abs(x) - NX) < 0.09):
        return 0.0
    return -ND * ((y - NY0) / (NY1 - NY0)) ** 1.2 if sk.pip(np.array([[x, y]]), INNER[s])[0] else 0.0


def ridge(x, y):
    """Two long shallow ridges that frame the middle."""
    k = smooth01((y + 1.98) / 0.35) * (1 - smooth01((y + 1.12) / 0.18))
    return 0.016 * k * (smooth01((0.185 - abs(x)) / 0.045))


def pins(g):
    for s in (1, -1):
        for x, y in ((0.50, -1.90), (0.60, -1.00)):
            z = t_low(x, y)
            g.cyl((s * x, y, z - 0.002), (s * x, y, z + 0.004), 0.030, "ChromeDark", 16)
            g.cyl((s * x, y, z + 0.002), (s * x, y, z + 0.018), 0.008, "EngineBright", 8)
            g.bar((s * x - 0.024, y, z + 0.011), (s * x + 0.024, y, z + 0.011), 0.005, 0.005, "EngineBright")


ducts = [sk.Region(duct(1), level=0.0, ramp=0.006, step=0.04), sk.Region(sk.rrect(NX - 0.074, NY1 - 0.050, NX + 0.074, NY1 - 0.008, 0.004), level=0.0, mat="Trim")]
bonnet("carbon", ducts, h=lambda x, y: sunk(x, y) + ridge(x, y), parts=pins, paint="Carbon")

for m in bpy.data.materials:
    m.use_backface_culling = True          # as the game draws them
for p in ("body", "body_panel_bonnet", "body_panel_bumper_front", "body_panel_bumper_rear", "body_frontend", "body_rearend"):
    print("TRIS %-26s %d" % (p, sum(len(q.vertices) - 2 for q in bpy.data.objects[p].data.polygons)))
cp.save(OUT)

