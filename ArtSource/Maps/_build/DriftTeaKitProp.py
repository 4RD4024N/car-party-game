# -*- coding: utf-8 -*-
# DriftTeaKitProp.py: small props for the Rize tea terraces (a kit for DriftTeaBuilder; nothing places them yet)
# Run: blender -b --factory-startup --python ArtSource/Maps/_build/DriftTeaKitProp.py
# Writes Assets/_Game/Art/Arenas/DriftTeaKit*.fbx, ArtSource/Maps/DriftTeaKitProp.blend, ArtSource/Maps/_build/DriftTeaKitProp_report.json
# Same rules as DriftTea.py: Blender (x, y, z) arrives as Unity (x, height z, y), model +Y is the part's forward, colours are
# palette cells, nothing has a bottom face where it stands. F.fit centres each mesh on its bounds: the report's "centre" is where
# that centre sat in the model, so centre z - height / 2 is the foot (0 for everything but the cart).
# Parts (x, y, z):
#   DriftTeaKitBasket      0.6 x 0.45 x 0.75  picker's back basket, empty: straps on its -Y side
#   DriftTeaKitBasketFull  0.6 x 0.45 x 0.92  the same heaped with fresh leaf
#   DriftTeaKitSackPile    2.03 x 1.52 x 1.2  four sacks stacked and one standing open
#   DriftTeaKitRail        1 x 4 x 0.7        monorail tile along Y: rail top 0.7 up, open ends at y +-2, trestles at y +-1
#   DriftTeaKitRailEnd     0.6 x 1 x 1        buffer stop: open rail end at -Y, joins a tile's +Y end
#   DriftTeaKitCart        0.9 x 2.4 x 1.09   motor cart and loaded tray, modelled in the rail tile's frame: its lowest point is 0.46 up
#   DriftTeaKitCrate       0.8 x 0.55 x 0.55  slatted crate heaped with leaf
#   DriftTeaKitCrateStack  1.69 x 0.69 x 0.99 three crates
#   DriftTeaKitTable       1.1 x 1.91 x 1.02  low table, two stools, double teapot, tulip glasses on a tray
#   DriftTeaKitBench       2 x 0.7 x 0.92     timber bench with a kilim cushion, faces +Y
#   DriftTeaKitMilestone   0.44 x 0.28 x 0.72 roadside km stone, no lettering
#   DriftTeaKitTarp        4 x 3 x 0.4        drying tarp with leaf spread and heaped on it
#   DriftTeaKitHay         2 x 2 x 2.6        haystack round its pole
#   DriftTeaKitLogs        2 x 0.8 x 1.05     firewood stack on two runners, logs along Y
#   DriftTeaKitBarrel      0.62 x 0.62 x 0.99 blue water barrel
#   DriftTeaKitHoseReel    0.72 x 0.97 x 0.84 hose reel on its stand, hose end lying toward +Y
import bpy, bmesh, math, os, sys, json, random
from mathutils import Vector, Matrix, Euler

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402

A = F.A
F.OUT_FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "DriftTeaKitProp.blend")
OUT_REPORT = os.path.join(HERE, "DriftTeaKitProp_report.json")

UP = (0, 0, 1)
# DriftTea.py's colours
TEA_TOP = ["#78B35E", "#6FAE59", "#6B9E5C", "#78B35E"]
TEA_SIDE = ["#5C9E4D", "#4F8F45", "#4A8A42", "#5E9B4F"]
FLUSH = "#8FC35A"
CONC = ["#9A9A94", "#8E8D86", "#B0AFA8"]
PLANK, PLANK_D, PLANK_L = "#5E4A36", "#4B3524", "#7A5A3C"
BATTEN = "#6B4A2E"
TIN, TIN_D = "#8A8D92", "#62666C"
DARK = "#2A2A2A"
SACK, SACK2 = "#D8C68A", "#C8B88C"
ROPE = "#8A8458"
STONE, STONE_D, STONE_L = "#8C8578", "#7C7F76", "#A89F8C"
PLASTER = "#F0ECE0"
IRON = "#3A3C41"
# the kit's own, all cells the palette already has
WICK, WICK2, WICK_D, WICK_IN = "#C48D55", "#B07A45", "#8A6A2E", "#7D6A2C"
HAY = ["#D9A441", "#D9AD33", "#E8C547", "#C99A12"]
STRAW = "#E6D3A8"
BLUE, BLUE_D, BLUE_DD = "#1F66D9", "#1C56AA", "#1A4F8C"
TARP, TARP_HEM = "#2A5FA8", "#1C56AA"
ORANGE, ORANGE_D = "#F2801A", "#C9661A"
RED, RED_D = "#D9453A", "#A82A22"
YELLOW, YELLOW2 = "#F2C230", "#E8C547"
WHITE = "#EFEFEA"
SILVER, SILVER_L, SILVER_D = "#B6BDC4", "#C9CDD2", "#9AA0A8"
TEA_RED, TEA_RED2 = "#8A4A22", "#9E402E"
SLATE = "#4A4F57"
BRASS = "#D9AD33"

ZR = 0.70  # rail top above the rail tile's foot


def b2(*a, **k):
    return F.b2(*a, **k)


def bs(*a, **k):
    return F.bs(*a, **k)


class At:
    """A sub-part put somewhere: rolled about Y, turned about Z, then moved. Takes what MB.face takes."""

    def __init__(self, mb, x=0.0, y=0.0, z=0.0, yaw=0.0, roll=0.0):
        self.mb = mb
        self.r = Euler((0.0, math.radians(roll), math.radians(yaw))).to_matrix()
        self.m = Matrix.Translation((x, y, z)) @ self.r.to_4x4()

    def face(self, pts, color, hint=None, away=None):
        return self.mb.face([self.m @ Vector(p) for p in pts], color, hint=None if hint is None else self.r @ Vector(hint),
                            away=None if away is None else self.m @ Vector(away))


def rev(mb, prof, n, cols, rot=0.0, cx=0.0, cy=0.0, sy=1.0):
    # F.revolve with an oval section (sy) and a colour per face: prof is (r, z) running up the outside
    for k in range(len(prof) - 1):
        a, b = prof[k], prof[k + 1]
        dr, dz = b[0] - a[0], b[1] - a[1]
        col = cols[k % len(cols)]
        for i in range(n):
            t0, t1 = rot + 2 * math.pi * i / n, rot + 2 * math.pi * (i + 1) / n
            tm = (t0 + t1) / 2
            pts = [(cx + a[0] * math.cos(t0), cy + a[0] * sy * math.sin(t0), a[1]), (cx + a[0] * math.cos(t1), cy + a[0] * sy * math.sin(t1), a[1]),
                   (cx + b[0] * math.cos(t1), cy + b[0] * sy * math.sin(t1), b[1]), (cx + b[0] * math.cos(t0), cy + b[0] * sy * math.sin(t0), b[1])]
            mb.face(pts, col(i) if callable(col) else col, hint=(math.cos(tm) * dz, math.sin(tm) * dz, -dr))


def lathe_x(mb, prof, n, cols, cy=0.0, cz=0.0, rot=0.0):
    # the same about an axis along X: prof is (x, r) running toward +X along the outside
    for k in range(len(prof) - 1):
        a, b = prof[k], prof[k + 1]
        dx, dr = b[0] - a[0], b[1] - a[1]
        col = cols[k % len(cols)]
        for i in range(n):
            t0, t1 = rot + 2 * math.pi * i / n, rot + 2 * math.pi * (i + 1) / n
            tm = (t0 + t1) / 2
            pts = [(a[0], cy + a[1] * math.cos(t0), cz + a[1] * math.sin(t0)), (a[0], cy + a[1] * math.cos(t1), cz + a[1] * math.sin(t1)),
                   (b[0], cy + b[1] * math.cos(t1), cz + b[1] * math.sin(t1)), (b[0], cy + b[1] * math.cos(t0), cz + b[1] * math.sin(t0))]
            mb.face(pts, col(i) if callable(col) else col, hint=(-dr, math.cos(tm) * dx, math.sin(tm) * dx))


def bar(mb, p0, p1, w, h, col, side):
    # F.beam with its wide face named: w runs along `side`
    p0, p1 = Vector(p0), Vector(p1)
    d = (p1 - p0).normalized()
    a = Vector(side)
    a = (a - d * a.dot(d)).normalized() * (w / 2)
    b = d.cross(a).normalized() * (h / 2)
    c = (p0 + p1) / 2
    q0 = [p0 + a + b, p0 - a + b, p0 - a - b, p0 + a - b]
    q1 = [p1 + a + b, p1 - a + b, p1 - a - b, p1 + a - b]
    for i in range(4):
        j = (i + 1) % 4
        mb.face([q0[i], q0[j], q1[j], q1[i]], col, away=c)
    mb.face(q0, col, away=c)
    mb.face(q1, col, away=c)


def tuft(mb, x, y, z, r=0.07, h=0.09, col=FLUSH, rot=0.0):
    base = [(x + r * math.cos(rot + k * math.pi / 2), y + r * math.sin(rot + k * math.pi / 2), z) for k in range(4)]
    for k in range(4):
        mb.face([base[k], base[(k + 1) % 4], (x, y, z + h)], col, away=(x, y, z - h))


def heap(mb, cx, cy, rx, ry, levels, n, seed, cols, cap):
    # a low uneven mound: levels are (scale, z) from the rim up, cols one list per band
    rng = random.Random(seed)
    jit = [rng.uniform(0.84, 1.0) for _ in range(n)]
    rings = [[(cx + rx * s * jit[i] * math.cos(2 * math.pi * i / n), cy + ry * s * jit[i] * math.sin(2 * math.pi * i / n), z) for i in range(n)]
             for s, z in levels]
    for k in range(len(rings) - 1):
        for i in range(n):
            j = (i + 1) % n
            mb.face([rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]], cols[k][i % len(cols[k])], away=(cx, cy, levels[0][1] - 1.0))
    mb.face(rings[-1], cap, hint=UP)


def sack_lying(mb, L, W, H, cols=(SACK, SACK2), ear=True, bottom=True):
    # long axis Y, centred, resting on z = 0; the tied ear at +Y
    st = [(-L / 2, 0.6, 0.5), (-L * 0.3, 1.0, 1.0), (L * 0.3, 1.0, 1.0), (L / 2, 0.6, 0.5)]
    rings = []
    for y, kw, kh in st:
        w, h = W / 2 * kw, H * kh
        z0 = (H - h) * 0.35
        ex, ez = w * 0.32, h * 0.3
        rings.append([(-w + ex, y, z0), (w - ex, y, z0), (w, y, z0 + ez), (w, y, z0 + h - ez), (w - ex, y, z0 + h), (-w + ex, y, z0 + h),
                      (-w, y, z0 + h - ez), (-w, y, z0 + ez)])
    for s in range(3):
        mid = (0, (st[s][0] + st[s + 1][0]) / 2, H / 2)
        for e in range(8):
            if e == 0 and s == 1 and not bottom:
                continue
            col = cols[0] if e in (3, 4, 5) else cols[1]
            mb.face([rings[s][e], rings[s][(e + 1) % 8], rings[s + 1][(e + 1) % 8], rings[s + 1][e]], col, away=mid)
    mb.face(rings[0], cols[1], hint=(0, -1, 0))
    mb.face(rings[-1], cols[1], hint=(0, 1, 0))
    if ear:
        zc = H * 0.425
        b2(mb, -0.07, 0.07, L / 2, L / 2 + 0.06, zc - 0.05, zc + 0.05, ROPE, skip=("-y",))
        b2(mb, -0.12, 0.12, L / 2 + 0.06, L / 2 + 0.11, zc - 0.08, zc + 0.08, cols[0])


def sack_open(mb):
    # 0.66 across, 1.2 high: a standing sack rolled open on its leaf
    rev(mb, [(0.24, 0.0), (0.31, 0.16), (0.33, 0.5), (0.3, 0.8), (0.28, 0.9), (0.33, 0.9), (0.33, 0.99), (0.27, 0.99), (0.15, 1.1), (0.0, 1.14)], 8,
        [SACK2, SACK, SACK2, SACK, SACK2, SACK, SACK2, TEA_SIDE[0], TEA_TOP[0]])
    tuft(mb, 0.1, 0.05, 1.08, 0.08, 0.12)
    tuft(mb, -0.12, -0.08, 1.07, 0.07, 0.1, rot=0.6)
    tuft(mb, -0.02, 0.15, 1.06, 0.06, 0.09, rot=0.3)


BSY = 0.75  # the basket is an oval: 0.6 wide, 0.45 deep


def basket_shell(mb):
    rev(mb, [(0.17, 0.0), (0.2, 0.14), (0.225, 0.28), (0.25, 0.42), (0.268, 0.56), (0.28, 0.66)], 12, [WICK, WICK2, WICK, WICK2, WICK], sy=BSY)
    rev(mb, [(0.28, 0.66), (0.3, 0.66), (0.3, 0.75), (0.25, 0.75)], 12, [WICK_D], sy=BSY)
    k = math.cos(math.radians(15))
    for i in range(6):
        t = math.radians(15 + 60 * i)
        r0, r1 = 0.17 * k + 0.008, 0.28 * k + 0.008
        bar(mb, (r0 * math.cos(t), r0 * BSY * math.sin(t), 0.01), (r1 * math.cos(t), r1 * BSY * math.sin(t), 0.66), 0.055, 0.03, WICK_D,
            (-math.sin(t), BSY * math.cos(t), 0))
    for s in (-1, 1):
        bar(mb, (s * 0.11, -0.2, 0.62), (s * 0.09, -0.138, 0.08), 0.06, 0.025, RED_D, (1, 0, 0))


def basket(mb):
    basket_shell(mb)
    rev(mb, [(0.25, 0.75), (0.235, 0.5)], 12, [WICK_D], sy=BSY)
    mb.face([(0.235 * math.cos(i * math.pi / 6), 0.235 * BSY * math.sin(i * math.pi / 6), 0.5) for i in range(12)], WICK_IN, hint=UP)


def basket_full(mb):
    basket_shell(mb)
    rev(mb, [(0.25, 0.75), (0.2, 0.83), (0.1, 0.89), (0.0, 0.92)], 12,
        [lambda i: TEA_SIDE[i % 2], lambda i: TEA_TOP[(i + 1) % 2 * 2], FLUSH], sy=BSY)
    tuft(mb, 0.13, 0.03, 0.82, 0.06, 0.08)
    tuft(mb, -0.12, 0.06, 0.81, 0.055, 0.08, rot=0.5)
    tuft(mb, -0.02, -0.09, 0.81, 0.05, 0.07, rot=0.2)


def sack_pile(mb):
    sack_lying(At(mb, -0.6, 0.0, 0.0, yaw=4), 1.25, 0.7, 0.4, bottom=False)
    sack_lying(At(mb, 0.1, -0.04, 0.0, yaw=176), 1.25, 0.7, 0.4, cols=(SACK2, SACK), bottom=False)
    sack_lying(At(mb, -0.26, 0.0, 0.36, yaw=97), 1.3, 0.68, 0.38)
    sack_lying(At(mb, -0.3, 0.04, 0.7, yaw=24), 1.1, 0.62, 0.36, cols=(SACK2, SACK))
    sack_open(At(mb, 0.67, 0.3, 0.0))


def trestle(mb, y):
    for s in (-1, 1):
        bs(mb, s * 0.18, s * 0.5, y - 0.16, y + 0.16, 0, 0.16, CONC[0], top=CONC[2], skip=("-z",))
        F.beam(mb, (s * 0.34, y, 0.1), (s * 0.05, y, 0.5), 0.14, TIN_D)
    b2(mb, -0.2, 0.2, y - 0.04, y + 0.04, 0.24, 0.32, TIN_D, skip=("-x", "+x"))
    b2(mb, -0.14, 0.14, y - 0.12, y + 0.12, 0.44, 0.56, IRON)


def rail_run(mb, y0, y1, end=()):
    skip = tuple(k for k in ("-y", "+y") if k not in end)
    b2(mb, -0.08, 0.08, y0, y1, ZR - 0.16, ZR, TIN_D, top=TIN, skip=skip)
    b2(mb, -0.04, 0.04, y0, y1, ZR - 0.22, ZR - 0.16, IRON, skip=skip + ("+z",))


def rail(mb):
    rail_run(mb, -2.0, 2.0)
    trestle(mb, -1.0)
    trestle(mb, 1.0)


def rail_end(mb):
    rail_run(mb, -0.5, 0.22)
    b2(mb, -0.3, 0.3, 0.22, 0.5, 0, 1.0, CONC[0], top=CONC[2], skip=("-z",))
    b2(mb, -0.26, 0.26, 0.14, 0.22, 0.6, 0.94, YELLOW, skip=("+y",))


def roller(mb, s, y):
    xs = (0.2, 0.25) if s > 0 else (-0.25, -0.2)
    prof = [(xs[0], 0.085), (xs[1], 0.085), (xs[1], 0.0)] if s > 0 else [(xs[0], 0.0), (xs[0], 0.085), (xs[1], 0.085)]
    lathe_x(mb, prof, 6, [TIN, TIN_D] if s > 0 else [TIN_D, TIN], cy=y, cz=ZR - 0.13)


def cart(mb):
    # tray: two bogies gripping the rail, a timber deck, low boards, sacks of leaf
    for y in (-0.9, 0.0):
        for s in (-1, 1):
            bs(mb, s * 0.1, s * 0.2, y - 0.14, y + 0.14, ZR - 0.24, ZR + 0.06, IRON, skip=("+z",))
            roller(mb, s, y)
    b2(mb, -0.45, 0.45, -1.2, 0.3, ZR + 0.06, ZR + 0.14, TIN_D, top=PLANK_L)
    for s in (-1, 1):
        bs(mb, s * 0.39, s * 0.45, -1.2, 0.3, ZR + 0.14, ZR + 0.4, WICK2, top=WICK, skip=("-z",))
    b2(mb, -0.39, 0.39, 0.24, 0.3, ZR + 0.14, ZR + 0.52, WICK2, top=WICK, skip=("-z", "-x", "+x"))
    b2(mb, -0.39, 0.39, -1.2, -1.14, ZR + 0.14, ZR + 0.3, WICK2, top=WICK, skip=("-z", "-x", "+x"))
    sack_lying(At(mb, 0.0, -0.82, ZR + 0.14, yaw=90), 0.74, 0.5, 0.3, ear=False)
    sack_lying(At(mb, 0.0, -0.27, ZR + 0.14, yaw=90), 0.74, 0.5, 0.3, cols=(SACK2, SACK), ear=False)
    sack_lying(At(mb, 0.02, -0.56, ZR + 0.4, yaw=7), 0.8, 0.46, 0.28)
    # tractor: engine, tank, exhaust, the driver's bar
    b2(mb, -0.05, 0.05, 0.3, 0.42, ZR + 0.07, ZR + 0.13, IRON)
    b2(mb, -0.3, 0.3, 0.42, 1.2, ZR + 0.06, ZR + 0.16, TIN_D)
    for s in (-1, 1):
        bs(mb, s * 0.1, s * 0.2, 0.6, 1.02, ZR - 0.24, ZR + 0.06, IRON, skip=("+z",))
        roller(mb, s, 0.81)
    b2(mb, -0.26, 0.26, 0.6, 1.14, ZR + 0.16, ZR + 0.56, ORANGE, top=ORANGE_D, skip=("-z",))
    b2(mb, -0.18, 0.18, 1.14, 1.17, ZR + 0.24, ZR + 0.48, DARK, skip=("-y",))
    lathe_x(mb, [(0.26, 0.13), (0.3, 0.13), (0.3, 0.0)], 8, [WHITE, SILVER], cy=0.87, cz=ZR + 0.36)
    lathe_x(mb, [(-0.2, 0.0), (-0.2, 0.11), (0.2, 0.11), (0.2, 0.0)], 8, [WHITE], cy=0.82, cz=ZR + 0.67)
    F.cyl(mb, 0.1, 0.82, ZR + 0.77, ZR + 0.81, 0.04, 0.04, 6, RED, bottom=False)
    F.cyl(mb, -0.17, 1.03, ZR + 0.56, ZR + 0.85, 0.06, 0.06, 6, TIN_D, top=IRON, bottom=False)
    b2(mb, -0.035, 0.035, 0.46, 0.53, ZR + 0.16, ZR + 0.66, IRON, skip=("-z", "+z"))
    b2(mb, -0.24, 0.24, 0.455, 0.535, ZR + 0.66, ZR + 0.74, IRON, skip=("-x", "+x"))
    for s in (-1, 1):
        bs(mb, s * 0.24, s * 0.3, 0.45, 0.54, ZR + 0.655, ZR + 0.745, RED)


def crate(mb, heaped):
    # 0.8 x 0.55, 0.44 to its rim: three boards a side between corner posts, dark gaps, leaf to the brim
    b2(mb, -0.37, 0.37, -0.245, 0.245, 0, 0.4, PLANK_D, skip=("-z", "+z"))
    bands = [(0.02, 0.14), (0.17, 0.29), (0.32, 0.44)]
    for i, (z0, z1) in enumerate(bands):
        col = WICK if i % 2 == 0 else WICK2
        rim = z1 > 0.4  # the top board stands over the leaf: its inner face shows
        for s in (-1, 1):
            bs(mb, -0.34, 0.34, s * 0.245, s * 0.275, z0, z1, col, skip=("-x", "+x") if rim else ("-x", "+x", "-y" if s > 0 else "+y"))
            bs(mb, s * 0.37, s * 0.4, -0.215, 0.215, z0, z1, col, skip=("-y", "+y") if rim else ("-y", "+y", "-x" if s > 0 else "+x"))
    for sx in (-1, 1):
        for sy in (-1, 1):
            bs(mb, sx * 0.34, sx * 0.4, sy * 0.215, sy * 0.275, 0, 0.44, WICK_D, skip=("-z",))
    if not heaped:
        mb.face([(-0.37, -0.245, 0.4), (0.37, -0.245, 0.4), (0.37, 0.245, 0.4), (-0.37, 0.245, 0.4)], TEA_SIDE[1], hint=UP)
        return
    lo = [(-0.37, -0.245, 0.4), (0.37, -0.245, 0.4), (0.37, 0.245, 0.4), (-0.37, 0.245, 0.4)]
    hi = [(-0.23, -0.12, 0.5), (0.2, -0.14, 0.5), (0.24, 0.11, 0.5), (-0.19, 0.13, 0.5)]
    for i in range(4):
        j = (i + 1) % 4
        mb.face([lo[i], lo[j], hi[j], hi[i]], TEA_SIDE[i % 2 * 3], away=(0, 0, 0))
    mb.face(hi, TEA_TOP[0], hint=UP)
    tuft(mb, 0.08, 0.0, 0.49, 0.06, 0.06)
    tuft(mb, -0.1, 0.03, 0.49, 0.05, 0.05, rot=0.5)


def crate_one(mb):
    crate(mb, True)


def crate_stack(mb):
    crate(At(mb, -0.43, 0.0, 0.0, yaw=3), False)
    crate(At(mb, 0.43, 0.03, 0.0, yaw=-4), False)
    crate(At(mb, 0.04, 0.0, 0.44, yaw=11), True)


def stool(mb):
    for sx in (-1, 1):
        for sy in (-1, 1):
            bs(mb, sx * 0.12, sx * 0.2, sy * 0.12, sy * 0.2, 0, 0.36, PLANK_D, skip=("-z", "+z"))
    b2(mb, -0.2, 0.2, -0.2, 0.2, 0.36, 0.44, WICK2, top=STRAW)
    for s in (-1, 1):
        bs(mb, s * 0.13, s * 0.19, -0.12, 0.12, 0.1, 0.17, PLANK_D, skip=("-y", "+y"))


def teapot(mb, cx, cy, z):
    # the double pot: steel kettle below, porcelain pot with its red band above
    prof = [(0.1, 0.0), (0.15, 0.03), (0.16, 0.14), (0.115, 0.2), (0.09, 0.21), (0.12, 0.25), (0.12, 0.33), (0.07, 0.38), (0.03, 0.39), (0.035, 0.43), (0.0, 0.44)]
    rev(mb, [(r, z + h) for r, h in prof], 8, [SILVER_D, SILVER_L, SILVER, SILVER_D, WHITE, RED, WHITE, WHITE, RED_D, RED_D], cx=cx, cy=cy)
    F.beam(mb, (cx + 0.13, cy, z + 0.08), (cx + 0.27, cy, z + 0.2), 0.045, SILVER)
    F.beam(mb, (cx + 0.1, cy, z + 0.28), (cx + 0.21, cy, z + 0.36), 0.035, WHITE)
    for za, zb, zc, r, out in ((0.17, 0.15, 0.04, 0.13, 0.13), (0.33, 0.31, 0.25, 0.1, 0.1)):
        F.beam(mb, (cx - r, cy, z + za), (cx - r - out, cy, z + zb), 0.04, IRON)
        F.beam(mb, (cx - r - out, cy, z + zb), (cx - r - 0.01, cy, z + zc), 0.032, IRON, h=0.04)


def tea_glass(mb, cx, cy, z):
    F.cyl(mb, cx, cy, z, z + 0.015, 0.075, 0.075, 6, WHITE, bottom=False)
    F.revolve(mb, [(0.05, z + 0.015), (0.035, z + 0.075), (0.05, z + 0.155), (0.0, z + 0.155)], 6, [TEA_RED, TEA_RED2, TEA_RED], cx=cx, cy=cy)


def table(mb):
    b2(mb, -0.55, 0.55, -0.38, 0.38, 0.5, 0.58, WICK2, top=WICK)
    for s in (-1, 1):
        bs(mb, s * 0.37, s * 0.47, -0.3, 0.3, 0, 0.5, WICK_D, skip=("-z", "+z"))
    b2(mb, -0.37, 0.37, -0.05, 0.05, 0.14, 0.24, WICK_D, skip=("-x", "+x"))
    teapot(mb, -0.26, 0.06, 0.58)
    b2(mb, 0.03, 0.51, -0.22, 0.22, 0.58, 0.6, SILVER_L, skip=("-z",))
    tea_glass(mb, 0.15, -0.09, 0.6)
    tea_glass(mb, 0.29, 0.1, 0.6)
    tea_glass(mb, 0.41, -0.08, 0.6)
    stool(At(mb, -0.12, -0.72, 0.0, yaw=10))
    stool(At(mb, 0.16, 0.72, 0.0, yaw=-14))


def bench(mb):
    for s in (-1, 1):
        bs(mb, s * 0.88, s * 1.0, 0.22, 0.34, 0, 0.62, BATTEN, skip=("-z", "+z"))
        bs(mb, s * 0.88, s * 1.0, -0.34, -0.22, 0, 0.92, BATTEN, skip=("-z",))
        bs(mb, s * 0.88, s * 1.0, -0.22, 0.22, 0.33, 0.41, BATTEN, skip=("-y", "+y"))
        bs(mb, s * 0.88, s * 1.0, -0.22, 0.36, 0.62, 0.7, WICK_D, skip=("-y",))
    for i, (y0, y1) in enumerate(((-0.2, -0.07), (-0.05, 0.08), (0.1, 0.22))):
        b2(mb, -1.0, 1.0, y0, y1, 0.41, 0.47, WICK if i % 2 else WICK2)
    for i, (z0, z1) in enumerate(((0.56, 0.7), (0.74, 0.88))):
        b2(mb, -0.88, 0.88, -0.3, -0.24, z0, z1, WICK2 if i % 2 else WICK, skip=("-x", "+x"))
    # the kilim cushion over one half of the seat
    stripes = [RED, WHITE, RED_D, WHITE, RED]
    x0, w = -0.82, 0.19
    for i, col in enumerate(stripes):
        skip = ["-z"]
        if i > 0:
            skip.append("-x")
        if i < len(stripes) - 1:
            skip.append("+x")
        b2(mb, x0 + i * w, x0 + (i + 1) * w, -0.19, 0.21, 0.47, 0.55, col, skip=tuple(skip))


def milestone(mb):
    b2(mb, -0.22, 0.22, -0.14, 0.14, 0, 0.12, STONE_D, top=STONE, skip=("-z",))
    b2(mb, -0.17, 0.17, -0.11, 0.11, 0.12, 0.52, PLASTER, skip=("-z", "+z"))
    cap = [(-0.17, 0.52), (0.17, 0.52), (0.17, 0.6), (0.12, 0.68), (0.05, 0.72), (-0.05, 0.72), (-0.12, 0.68), (-0.17, 0.6)]
    F.ext_y(mb, cap, [-0.11, 0.11], lambda e, s: YELLOW, cap0=YELLOW, cap1=YELLOW)


def tarp(mb):
    hx, hy, z, hem = 2.0, 1.5, 0.03, 0.14
    mb.face([(-hx + hem, -hy + hem, z), (hx - hem, -hy + hem, z), (hx - hem, hy - hem, z), (-hx + hem, hy - hem, z)], TARP, hint=UP)
    outer = [(-hx, -hy), (hx, -hy), (hx, hy), (-hx, hy)]
    inner = [(-hx + hem, -hy + hem), (hx - hem, -hy + hem), (hx - hem, hy - hem), (-hx + hem, hy - hem)]
    for i in range(4):
        j = (i + 1) % 4
        mb.face([(outer[i][0], outer[i][1], z), (outer[j][0], outer[j][1], z), (inner[j][0], inner[j][1], z), (inner[i][0], inner[i][1], z)], TARP_HEM, hint=UP)
        mb.face([(outer[i][0], outer[i][1], 0), (outer[j][0], outer[j][1], 0), (outer[j][0], outer[j][1], z), (outer[i][0], outer[i][1], z)], TARP_HEM, away=(0, 0, 0))
    heap(mb, -0.25, 0.08, 1.5, 1.1, [(1.0, z), (0.93, 0.1), (0.55, 0.15), (0.36, 0.31), (0.13, 0.37)], 10, 5,
         [[TEA_SIDE[1], TEA_SIDE[2]], [TEA_SIDE[0], TEA_SIDE[3]], [TEA_TOP[1], TEA_TOP[2]], [TEA_TOP[0], FLUSH]], FLUSH)
    heap(mb, 1.1, -0.6, 0.5, 0.45, [(1.0, z), (0.6, 0.17), (0.2, 0.24)], 7, 11, [[TEA_SIDE[0], TEA_SIDE[1]], [TEA_TOP[0], TEA_TOP[1]]], FLUSH)
    for x, y, zt, r in ((-0.55, 0.3, 0.3, 0.09), (0.05, -0.1, 0.31, 0.1), (-0.2, 0.42, 0.27, 0.08), (0.5, 0.35, 0.13, 0.09), (-1.0, -0.3, 0.13, 0.09),
                        (0.35, -0.5, 0.13, 0.08)):
        tuft(mb, x, y, zt, r, 0.09, rot=x * 3)
    for i, (sx, sy) in enumerate(((-1, -1), (1, -1), (1, 1), (-1, 1))):
        c = (sx * 1.72, sy * 1.24, z + 0.12)
        r = (0.2, 0.16, 0.12) if i % 2 else (0.17, 0.2, 0.12)
        stone(mb, c, r, STONE if i % 2 else STONE_D, STONE_L)


def stone(mb, c, r, col, top):
    # a squat faceted stone: the half of an ellipsoid that shows
    n = 6
    ring = [(c[0] + r[0] * math.cos(2 * math.pi * j / n), c[1] + r[1] * math.sin(2 * math.pi * j / n), c[2] - r[2]) for j in range(n)]
    mid = [(c[0] + r[0] * 0.8 * math.cos(2 * math.pi * (j + 0.5) / n), c[1] + r[1] * 0.8 * math.sin(2 * math.pi * (j + 0.5) / n), c[2] + r[2] * 0.3) for j in range(n)]
    tip = (c[0], c[1], c[2] + r[2])
    low = (c[0], c[1], c[2] - r[2] - 1.0)
    for j in range(n):
        k = (j + 1) % n
        mb.face([ring[j], ring[k], mid[j]], col, away=low)
        mb.face([ring[k], mid[k], mid[j]], col, away=low)
        mb.face([mid[j], mid[k], tip], top, away=low)


def hay(mb):
    tone = lambda a, b: (lambda i: a if i % 2 == 0 else b)
    rev(mb, [(0.8, 0.0), (1.0, 0.45), (0.96, 1.05), (0.64, 1.75), (0.24, 2.25), (0.1, 2.32), (0.0, 2.32)], 8,
        [tone(HAY[3], HAY[0]), tone(HAY[0], HAY[1]), tone(HAY[1], HAY[0]), tone(HAY[2], HAY[1]), HAY[2], HAY[2]])
    F.cyl(mb, 0, 0, 2.3, 2.6, 0.08, 0.07, 6, PLANK_D, top=PLANK, bottom=False)


def log(mb, cx, cz, y0, y1, r, n, bark, cut, rot=0.0):
    ring = [(cx + r * math.cos(rot + 2 * math.pi * i / n), cz + r * math.sin(rot + 2 * math.pi * i / n)) for i in range(n)]
    for i in range(n):
        j = (i + 1) % n
        mb.face([(ring[i][0], y0, ring[i][1]), (ring[j][0], y0, ring[j][1]), (ring[j][0], y1, ring[j][1]), (ring[i][0], y1, ring[i][1])], bark,
                away=(cx, (y0 + y1) / 2, cz))
    mb.face([(p[0], y1, p[1]) for p in ring], cut, hint=(0, 1, 0))
    mb.face([(p[0], y0, p[1]) for p in ring], cut, hint=(0, -1, 0))


def logs(mb):
    for y in (-0.25, 0.25):
        b2(mb, -1.0, 1.0, y - 0.07, y + 0.07, 0, 0.1, PLANK_D, top=PLANK, skip=("-z",))
    bark = [PLANK, PLANK_D, BATTEN]
    cut = [WICK, WICK2]
    slide = [0.0, 0.03, -0.03, 0.02, -0.02, 0.01, 0.03, -0.01, -0.03, 0.02, 0.0, -0.02]
    k = 0
    r = 0.185
    z = 0.1 + r * math.sin(math.pi / 3)
    for row, count in enumerate((5, 4, 3)):
        for i in range(count):
            x = (i - (count - 1) / 2) * 0.375
            rr = r - (0.012 if (k % 3 == 1 and row > 0) else 0.0)
            log(mb, x, z, -0.37 + slide[k], 0.37 + slide[k], rr, 6, bark[(k + row) % 3], cut[k % 2], rot=0.0 if row == 0 else (0.25 if k % 2 else -0.2))
            k += 1
        z += 0.305


def barrel(mb):
    prof = [(0.26, 0.0), (0.29, 0.04), (0.29, 0.27), (0.31, 0.3), (0.31, 0.35), (0.29, 0.38), (0.29, 0.57), (0.31, 0.6), (0.31, 0.65), (0.29, 0.68),
            (0.29, 0.83), (0.24, 0.88), (0.26, 0.88), (0.26, 0.95), (0.0, 0.95)]
    cols = [BLUE_D, BLUE, BLUE_D, BLUE_D, BLUE_D, BLUE, BLUE_D, BLUE_D, BLUE_D, BLUE, BLUE, BLUE_DD, BLUE_DD, BLUE_DD]
    rev(mb, prof, 12, cols)
    b2(mb, -0.06, 0.06, -0.04, 0.04, 0.95, 0.99, BLUE_D, skip=("-z",))


def hose_reel(mb):
    zc = 0.5
    for s in (-1, 1):
        xa, xb = (0.24, 0.3) if s > 0 else (-0.3, -0.24)
        leg = [(-0.32, 0.0), (0.32, 0.0), (0.07, zc + 0.08), (-0.07, zc + 0.08)]
        for i in range(4):
            a, b = leg[i], leg[(i + 1) % 4]
            if i == 0:
                continue
            mb.face([(xa, a[0], a[1]), (xb, a[0], a[1]), (xb, b[0], b[1]), (xa, b[0], b[1])], SLATE, away=((xa + xb) / 2, 0, 0.25))
        mb.face([(xa, p[0], p[1]) for p in leg], SLATE, hint=(-1, 0, 0))
        mb.face([(xb, p[0], p[1]) for p in leg], SLATE, hint=(1, 0, 0))
    for y in (-0.26, 0.26):
        b2(mb, -0.24, 0.24, y - 0.05, y + 0.05, 0, 0.08, SLATE, skip=("-z", "-x", "+x"))
    lathe_x(mb, [(-0.24, 0.0), (-0.24, 0.34), (-0.18, 0.34), (-0.18, 0.27), (-0.06, 0.27), (0.06, 0.27), (0.18, 0.27), (0.18, 0.34), (0.24, 0.34), (0.24, 0.0)],
            10, [TIN_D, TIN, TIN_D, YELLOW, YELLOW2, YELLOW, TIN_D, TIN, TIN_D], cy=0.0, cz=zc, rot=math.pi / 2)
    # crank on the +X side
    b2(mb, 0.3, 0.34, -0.04, 0.04, zc - 0.04, zc + 0.24, IRON, skip=("-x",))
    b2(mb, 0.34, 0.42, -0.04, 0.04, zc + 0.16, zc + 0.24, RED, skip=("-x",))
    # the hose end, off the drum and along the ground
    bar(mb, (0.0, 0.2, 0.3), (0.04, 0.42, 0.05), 0.07, 0.07, YELLOW, (1, 0, 0))
    bar(mb, (0.04, 0.4, 0.045), (0.2, 0.56, 0.045), 0.07, 0.07, YELLOW2, (0, 0, 1))
    bar(mb, (0.19, 0.55, 0.045), (0.26, 0.62, 0.045), 0.09, 0.08, BRASS, (0, 0, 1))


PARTS = [
    ("DriftTeaKitBasket", basket, (0.6, 0.45, 0.75)),
    ("DriftTeaKitBasketFull", basket_full, (0.6, 0.45, 0.92)),
    ("DriftTeaKitSackPile", sack_pile, (2.03, 1.52, 1.2)),
    ("DriftTeaKitRail", rail, (1.0, 4.0, 0.7)),
    ("DriftTeaKitRailEnd", rail_end, (0.6, 1.0, 1.0)),
    ("DriftTeaKitCart", cart, (0.9, 2.4, 1.09)),
    ("DriftTeaKitCrate", crate_one, (0.8, 0.55, 0.55)),
    ("DriftTeaKitCrateStack", crate_stack, (1.69, 0.69, 0.99)),
    ("DriftTeaKitTable", table, (1.1, 1.91, 1.02)),
    ("DriftTeaKitBench", bench, (2.0, 0.7, 0.92)),
    ("DriftTeaKitMilestone", milestone, (0.44, 0.28, 0.72)),
    ("DriftTeaKitTarp", tarp, (4.0, 3.0, 0.4)),
    ("DriftTeaKitHay", hay, (2.0, 2.0, 2.6)),
    ("DriftTeaKitLogs", logs, (2.0, 0.8, 1.05)),
    ("DriftTeaKitBarrel", barrel, (0.62, 0.62, 0.99)),
    ("DriftTeaKitHoseReel", hose_reel, (0.72, 0.97, 0.84)),
]
TRI_MAX = {key: 600 for key, fn, dims in PARTS}
TRI_MAX["DriftTeaKitCart"] = 900


def triangulate(ob):
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bmesh.ops.triangulate(bm, faces=bm.faces[:], quad_method="BEAUTY", ngon_method="EAR_CLIP")
    bm.to_mesh(ob.data)
    bm.free()


def main():
    A.new_scene()
    objs = []
    for key, fn, dims in PARTS:
        mb = A.MB()
        fn(mb)
        ob = mb.build(key)
        triangulate(ob)
        raw, rc = F.fit(ob, dims)
        objs.append((key, ob, dims, raw, rc))
    x = 0.0
    for key, ob, dims, raw, rc in objs:
        x += dims[0] / 2
        ob.location = (x, 0, dims[2] / 2)
        x += dims[0] / 2 + 1.5
    new = A.finish(OUT_BLEND)
    if new:
        raise RuntimeError("palette changed: %s" % new)
    F.export_all(objs)
    rep = []
    for key, ob, dims, raw, rc in objs:
        tris, uv_ok = F.check_mesh(ob)
        rep.append({"key": key, "dims": [round(v, 3) for v in dims], "raw": [round(v, 3) for v in raw], "centre": [round(v, 3) for v in rc],
                    "tris": tris, "max": TRI_MAX.get(key, 600), "uv_in_cells": uv_ok})
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep}, f, indent=1)
    print("REPORT_WRITTEN", OUT_REPORT)


if __name__ == "__main__":
    main()
