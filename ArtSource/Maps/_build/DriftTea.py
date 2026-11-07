# -*- coding: utf-8 -*-
# DriftTea.py - DRIFT KRALI: "Rize Cay Bahceleri" (MapPlan 3.6.3): the Pass course re-dressed as foggy Black Sea tea terraces.
# Run: blender -b --factory-startup --python ArtSource/Maps/_build/DriftTea.py
# Writes Assets/_Game/Art/Arenas/DriftTea*.fbx, ArtSource/Maps/DriftTea.blend, ArtSource/Maps/_build/DriftTea_report.json
#
# Blender (x, y, z) arrives through DriftTeaBuilder's half turn as Unity (x, height z, y): model +Y is the part's forward.
# Parts (DriftTeaBuilder.cs bakes each into a mesh with its foot at y = 0, or the foot named there):
#   DriftTeaTerrace      3 x 10 x 1.2   one row tile of tea bushes on its soil bed (terrain tree, near look)
#   DriftTeaTerraceLow   3 x 10 x 1.2   the same row as a plain ridge (terrain tree, far look)
#   DriftTeaWall         0.85 x 10 x 2.25  concrete and moss, swept along the road: course face at x = 0 side, road level 0.4 up
#   DriftTeaHut          6.4 x 5.4 x 5.4   tea pickers' timber hut on stilts
#   DriftTeaCable        2.2 x 0.9 x 9  timber pylon of the carrier line: wire wheels at x +-0.7, wire height 8.6
#   DriftTeaCableStation 7 x 7 x 6      end station: wire wheels at x +-0.7, wire height 4.4
#   DriftTeaSack         0.9 x 0.9 x 2.2  a sack of leaf on its pulley: the wire runs over its top
#   DriftTeaVillage      150 x 90 x 46  far hill backdrop: three stepped tiers of houses, the mosque and its minaret
#   DriftTeaStall        6 x 4 x 4.2    the paddock's tea stall: awning, samovar, a giant tulip glass on its sign
# Nothing has a bottom face where it stands on something; end faces of the wall tiles are left off (tiles run on).
import bpy, bmesh, math, os, sys, json, random

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402

A = F.A
F.OUT_FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "DriftTea.blend")
OUT_REPORT = os.path.join(HERE, "DriftTea_report.json")

UP = (0, 0, 1)
# Hedge cells: the bright tea greens, the darker flanks; a Grass cell for the new flush.
TEA_TOP = ["#78B35E", "#6FAE59", "#6B9E5C", "#78B35E"]
TEA_SIDE = ["#5C9E4D", "#4F8F45", "#4A8A42", "#5E9B4F"]
FLUSH = "#8FC35A"
SOIL, SOIL_D = "#5C452E", "#403326"
CONC = ["#9A9A94", "#8E8D86", "#B0AFA8"]
CONC_D = ["#7A7C74", "#6B6E66"]
JOINT = "#45423D"
MOSS = ["#4C7A38", "#4A7838", "#5B9040", "#3F7A3A"]
FERN = ["#579940", "#38853D", "#6FA84A"]
PLANK, PLANK_D, PLANK_L = "#5E4A36", "#4B3524", "#7A5A3C"
BATTEN = "#6B4A2E"
TIN, TIN_D, RUST = "#8A8D92", "#62666C", "#8A4A24"
GLASS, DARK = "#3B4F60", "#2A2A2A"
SACK, SACK2 = "#D8C68A", "#C8B88C"
ROPE = "#8A8458"
STONE, STONE_D, STONE_L = "#8C8578", "#7C7F76", "#A89F8C"
PLASTER, PLASTER2, PLASTER3 = "#F0ECE0", "#EBDDBE", "#F4ECD8"
TILE, TILE2, TILE3 = "#AD5233", "#9E402E", "#8F4230"
LEAD, LEAD_D = "#8E949B", "#6B7380"
IRON = "#3A3C41"
CYPRESS = ["#2F4A2B", "#335C29", "#2E5C29"]


def tri_ellipsoid(mb, c, r, col, nlat=3, nlon=6, colfn=None):
    rings = []
    for i in range(1, nlat):
        a = math.pi * i / nlat - math.pi / 2
        rings.append([(c[0] + r[0] * math.cos(a) * math.cos(2 * math.pi * j / nlon), c[1] + r[1] * math.cos(a) * math.sin(2 * math.pi * j / nlon),
                       c[2] + r[2] * math.sin(a)) for j in range(nlon)])
    bot, top = (c[0], c[1], c[2] - r[2]), (c[0], c[1], c[2] + r[2])
    for j in range(nlon):
        k = (j + 1) % nlon
        fc = colfn(j) if colfn else col
        mb.face([bot, rings[0][k], rings[0][j]], fc, away=c)
        mb.face([top, rings[-1][j], rings[-1][k]], fc, away=c)
        for i in range(len(rings) - 1):
            mb.face([rings[i][j], rings[i][k], rings[i + 1][k], rings[i + 1][j]], fc, away=c)


# ---------------------------------------------------------------- the row tile: 3 x 10 x 1.2
def terrace(mb):
    rng = random.Random(4)
    # The soil bed, its sloping sides and ends: open underneath; the bushes rise through its top.
    bx, tx, bz = 1.5, 1.34, 0.26
    mb.face([(-tx, -5, bz), (tx, -5, bz), (tx, 5, bz), (-tx, 5, bz)], SOIL_D, hint=UP)
    for s in (-1, 1):
        mb.face([(s * bx, -5, 0), (s * bx, 5, 0), (s * tx, 5, bz), (s * tx, -5, bz)], SOIL, hint=(s, 0, 0.5))
    for s in (-1, 1):
        mb.face([(-bx, s * 5, 0), (bx, s * 5, 0), (tx, s * 5, bz), (-tx, s * 5, bz)], SOIL, hint=(0, s, 0))
    # Five rounded clumps along the row: a ridge-backed section, so no two ever share a flat top.
    n = 5
    for c in range(n):
        yc = -4 + c * 2.0
        half = 0.98 if c in (0, n - 1) else 1.06
        cx = rng.uniform(-0.05, 0.05)
        h = 1.2 if c == 2 else rng.uniform(1.06, 1.17)
        w = rng.uniform(1.18, 1.3)
        top = TEA_TOP[c % 4]
        side = TEA_SIDE[(c * 3 + 1) % 4]
        st = [(-half, 0.7), (-half * 0.5, 1.0), (half * 0.45, 1.0), (half, 0.72)]
        rings = []
        for yo, k in st:
            y = yc + yo
            hh = 0.2 + (h - 0.2) * (0.72 + 0.28 * k) if k < 1 else h
            rings.append([(cx - w * k, y, 0.2), (cx - w * k * 0.84, y, 0.2 + (hh - 0.2) * 0.62), (cx, y, hh),
                          (cx + w * k * 0.84, y, 0.2 + (hh - 0.2) * 0.62), (cx + w * k, y, 0.2)])
        centre = (cx, yc, 0.3)
        for i in range(len(rings) - 1):
            for j in range(4):
                col = top if j in (1, 2) else side
                mb.face([rings[i][j], rings[i][j + 1], rings[i + 1][j + 1], rings[i + 1][j]], col, away=centre)
        mb.face(rings[0], side, hint=(0, -1, 0))
        mb.face(rings[-1], side, hint=(0, 1, 0))
        # The new flush: a few bright tips on its shoulders.
        for t in range(3):
            sx = (-1, 1, -1)[t] * (0.32 + 0.1 * t)
            ty = yc + (-0.5, 0.05, 0.55)[t]
            tz = 0.2 + (h - 0.2) * (1 - abs(sx) / w * 0.62) - 0.03
            r = 0.13
            base = [(cx + sx + r, ty, tz), (cx + sx, ty + r, tz), (cx + sx - r, ty, tz), (cx + sx, ty - r, tz)]
            tip = (cx + sx, ty, tz + 0.15)
            for k in range(4):
                mb.face([base[k], base[(k + 1) % 4], tip], FLUSH, away=(cx + sx, ty, tz - 0.3))


def terrace_low(mb):
    # A plain ridge: what the row is from afar. The top faces the bright green.
    prof = [(-1.5, 0.0), (-1.15, 0.64), (0.0, 1.2), (1.15, 0.64), (1.5, 0.0)]
    c = (0, 0, 0.2)
    for j in range(4):
        a, b = prof[j], prof[j + 1]
        mb.face([(a[0], -5, a[1]), (b[0], -5, b[1]), (b[0], 5, b[1]), (a[0], 5, a[1])], TEA_TOP[1] if j in (1, 2) else TEA_SIDE[1], away=c)
    for s in (-1, 1):
        mb.face([(p[0], s * 5, p[1]) for p in prof], TEA_SIDE[2], hint=(0, s, 0))


# ---------------------------------------------------------------- the wall: 0.85 x 10 x 2.25 (z -0.4 to 1.85, road level at 0)
def wall(mb):
    rng = random.Random(9)
    # (x, z): the course face leaning back a little, a chamfered top, the back. Open at its ends: the next tile runs on.
    sec = [(0.0, -0.4), (0.02, 0.32), (0.04, 0.9), (0.06, 1.42), (0.11, 1.5), (0.6, 1.5), (0.67, 1.42), (0.72, 0.5), (0.72, -0.4)]
    rows = [-5.0, -2.5, -0.03, 0.03, 2.5, 5.0]
    centre_x = 0.36
    for r in range(len(rows) - 1):
        y0, y1 = rows[r], rows[r + 1]
        joint = y1 - y0 < 0.1
        for s in range(len(sec) - 1):
            a, b = sec[s], sec[s + 1]
            if joint:
                col = JOINT
            elif s == 0:
                col = rng.choice(MOSS[:2]) if rng.random() < 0.3 else CONC_D[1]
            elif s == 1:
                col = rng.choice(CONC)
            elif s == 2:
                col = rng.choice(MOSS) if rng.random() < 0.45 else rng.choice(CONC)
            elif s in (3, 4):
                col = rng.choice(MOSS[:3]) if rng.random() < 0.55 else CONC_D[0]
            else:
                col = CONC_D[rng.randrange(2)]
            mb.face([(a[0], y0, a[1]), (b[0], y0, b[1]), (b[0], y1, b[1]), (a[0], y1, a[1])], col, away=(centre_x, (y0 + y1) / 2, 0.5))
    # Moss on the coping: low cushions over its top and its back edge, none on the course side.
    for k in range(7):
        yc = -4.3 + k * 1.45 + rng.uniform(-0.2, 0.2)
        ln = rng.uniform(0.42, 0.62)
        x0, x1 = rng.uniform(0.2, 0.34), rng.choice((0.66, 0.78, 0.85))
        zt = 1.53 + (k % 3) * 0.015
        col = MOSS[k % 4]
        pts = [(x0, yc - ln * 0.6), (x1 - 0.1, yc - ln), (x1, yc - ln * 0.3), (x1, yc + ln * 0.4), (x1 - 0.12, yc + ln), (x0 + 0.05, yc + ln * 0.5)]
        low = 1.47 if x1 > 0.7 else 1.49
        top = [(p[0], p[1], zt) for p in pts]
        mb.face(top, col, hint=UP)
        n = len(pts)
        for i in range(n):
            a, b = pts[i], pts[(i + 1) % n]
            mb.face([(a[0], a[1], low), (b[0], b[1], low), (b[0], b[1], zt), (a[0], a[1], zt)], MOSS[(k + 1) % 4], away=(sum(p[0] for p in pts) / n, yc, 1.5))
    # Ferns out of the cracks, behind the course face: three crossed blades each, leaning out over the back.
    for k in range(4):
        yc = -3.6 + k * 2.4 + rng.uniform(-0.3, 0.3)
        xc = 0.5
        for a in (0.3, 1.35, 2.4):
            dx, dy = math.cos(a) * 0.16, math.sin(a) * 0.16
            lean = 0.12
            tip = (min(0.85, xc + lean), yc, 1.85 if a == 1.35 else 1.72)
            col = FERN[k % 3]
            mb.face([(xc - dx, yc - dy, 1.5), (xc + dx, yc + dy, 1.5), tip], col, hint=(dy, -dx, 0.1))
            mb.face([(xc + dx, yc + dy, 1.5), (xc - dx, yc - dy, 1.5), tip], col, hint=(-dy, dx, 0.1))


# ---------------------------------------------------------------- the hut: 6.4 x 5.4 x 5.4 (x +-3.2, y -2.4..3)
def roof_slope(mb, y0, z0, y1, z1, x0, x1, strips, seed):
    rng = random.Random(seed)
    dx = (x1 - x0) / strips
    for i in range(strips):
        xa, xb = x0 + i * dx, x0 + (i + 1) * dx
        col = TIN if i % 2 == 0 else TIN_D
        if rng.random() < 0.18:
            col = RUST
        mb.face([(xa, y0, z0), (xb, y0, z0), (xb, y1, z1), (xa, y1, z1)], col, hint=(0, 0, 1))
    # The underside, 6 cm lower.
    mb.face([(x0, y0, z0 - 0.06), (x1, y0, z0 - 0.06), (x1, y1, z1 - 0.06), (x0, y1, z1 - 0.06)], PLANK_D, hint=(0, 0, -1))


def hut(mb):
    # Stilts and braces.
    fx, y0, y1 = 2.6, -1.9, 3.0
    for x in (-2.4, 0.0, 2.4):
        for y in (-1.7, 0.6, 2.8):
            b2(mb, x - 0.11, x + 0.11, y - 0.11, y + 0.11, 0, 1.4, PLANK_D, skip=("-z", "+z"))
    for y in (-1.7, 2.8):
        F.beam(mb, (-2.4, y + 0.14, 0.2), (0.0, y + 0.14, 1.3), 0.08, PLANK_D)
        F.beam(mb, (2.4, y + 0.24, 0.2), (0.0, y + 0.24, 1.3), 0.08, PLANK_D)
    # The floor.
    b2(mb, -fx, fx, y0, y1, 1.4, 1.55, PLANK_L, bot=PLANK_D)
    # The cabin: wall boxes with battens on them.
    wx, wy0, wy1, wz = 2.2, -1.6, 1.4, 4.0
    b2(mb, -wx, wx, wy0, wy1, 1.55, wz, PLANK, skip=("-z", "+z"))
    for side in (-1, 1):
        y = wy1 + 0.03 if side > 0 else wy0 - 0.03
        ya, yb = (wy1, y) if side > 0 else (y, wy0)
        x = -wx + 0.2
        while x < wx - 0.1:
            door = side > 0 and -0.7 < x < 0.5
            win = side > 0 and 1.0 < x < 1.9
            if not door and not win:
                b2(mb, x, x + 0.09, ya, yb, 1.55, wz, BATTEN, skip=("-z", "+z", "+y" if side < 0 else "-y"))
            x += 0.52
    for side in (-1, 1):
        x = wx + 0.03 if side > 0 else -wx - 0.03
        xa, xb = (wx, x) if side > 0 else (x, -wx)
        y = wy0 + 0.2
        while y < wy1 - 0.1:
            win = side > 0 and -0.6 < y < 0.5
            if not win:
                b2(mb, xa, xb, y, y + 0.09, 1.55, wz, BATTEN, skip=("-z", "+z", "-x" if side > 0 else "+x"))
            y += 0.52
    # Front: the door and a window; a window on the right side.
    b2(mb, -0.6, 0.45, wy1, wy1 + 0.05, 1.55, 3.4, "#6E4A2A", skip=("-z", "-y"))
    b2(mb, 0.25, 0.35, wy1 + 0.05, wy1 + 0.09, 2.4, 2.5, IRON, skip=("-y",))
    b2(mb, 1.05, 1.95, wy1, wy1 + 0.03, 2.5, 3.4, BATTEN, skip=("-y",))
    b2(mb, 1.13, 1.87, wy1 + 0.03, wy1 + 0.05, 2.58, 3.32, GLASS, skip=("-y",))
    b2(mb, wx, wx + 0.03, -0.55, 0.45, 2.5, 3.4, BATTEN, skip=("-x",))
    b2(mb, wx + 0.03, wx + 0.05, -0.47, 0.37, 2.58, 3.32, GLASS, skip=("-x",))
    # Gables above the wall boxes, and the roof.
    for s in (-1, 1):
        pts = [(s * wx, wy0, wz), (s * wx, wy1, wz), (s * wx, wy1, 4.075), (s * wx, -0.1, 5.2), (s * wx, wy0, 4.22)]
        mb.face(pts, PLANK, hint=(s, 0, 0))
    roof_slope(mb, 1.9, 3.7, -0.1, 5.2, -3.2, 3.2, 14, 3)
    roof_slope(mb, -2.4, 3.7, -0.1, 5.2, -3.2, 3.2, 14, 8)
    # Gaps under the eaves, closing the wall box top against the slopes.
    mb.face([(-wx, wy0, wz), (wx, wy0, wz), (wx, wy0, 4.22), (-wx, wy0, 4.22)], PLANK, hint=(0, -1, 0))
    mb.face([(-wx, wy1, wz), (wx, wy1, wz), (wx, wy1, 4.075), (-wx, wy1, 4.075)], PLANK, hint=(0, 1, 0))
    # The porch: lean-to on posts, rail, steps down the left.
    for x in (-2.45, 2.45):
        b2(mb, x - 0.07, x + 0.07, 2.8, 2.94, 1.55, 3.32, PLANK_L, skip=("-z", "+z"))
    roof_slope(mb, 3.0, 3.3, 1.86, 3.655, -2.6, 2.6, 10, 5)
    b2(mb, -2.57, 2.57, 2.82, 2.9, 2.45, 2.53, PLANK_L)
    b2(mb, 2.42, 2.5, 1.45, 2.8, 2.45, 2.53, PLANK_L)
    for z, x in ((1.12, -2.86), (0.72, -3.08)):
        b2(mb, x - 0.13, x + 0.13, 1.7, 2.7, z - 0.05, z, PLANK_L)
    b2(mb, -3.2, -2.98, 1.65, 2.75, 0.3, 0.36, PLANK_L)
    # Sacks of leaf on the porch, a basket by the door, the stove's pipe.
    tri_ellipsoid(mb, (1.5, 2.35, 1.97), (0.42, 0.34, 0.42), SACK, colfn=lambda j: SACK if j % 2 else SACK2)
    tri_ellipsoid(mb, (0.8, 2.3, 1.93), (0.38, 0.32, 0.38), SACK2, colfn=lambda j: SACK2 if j % 2 else SACK)
    tri_ellipsoid(mb, (1.17, 2.25, 2.56), (0.38, 0.3, 0.3), SACK, colfn=lambda j: SACK if j % 2 else SACK2)
    F.cyl(mb, -1.5, 2.2, 1.55, 2.05, 0.27, 0.36, 8, "#8A6A38", top=TEA_TOP[1], bottom=False)
    # (The pipe comes out through the rear slope.)
    F.cyl(mb, 1.4, -1.0, 4.2, 5.4, 0.09, 0.09, 8, IRON, bottom=False)


# ---------------------------------------------------------------- the carrier's parts
def pylon(mb):
    # A timber A-frame: wire wheels at x +-0.7, the wire over them at 8.6.
    for s in (-1, 1):
        F.beam(mb, (s * 0.85, 0, 0), (s * 0.28, 0, 8.05), 0.22, PLANK_D)
        b2(mb, s * 0.85 - 0.28, s * 0.85 + 0.28, -0.45, 0.45, 0, 0.3, STONE_D, skip=("-z",))
    for z, w in ((2.3, 0.72), (4.6, 0.56), (6.6, 0.42)):
        F.beam(mb, (-w, 0.12, z), (w, 0.12, z), 0.1, PLANK)
    F.beam(mb, (-0.74, -0.12, 1.2), (0.46, -0.12, 6.4), 0.07, PLANK)
    F.beam(mb, (0.74, 0.24, 1.2), (-0.46, 0.24, 6.4), 0.07, PLANK)
    b2(mb, -1.1, 1.1, -0.14, 0.14, 8.02, 8.18, PLANK_L)
    for x in (-0.7, 0.7):
        b2(mb, x - 0.03, x + 0.03, -0.09, 0.09, 8.18, 8.42, IRON, skip=("-z",))
        F.loftX(mb, [(x - 0.05, 0.18), (x + 0.05, 0.18)], 0.0, 8.42, 8, lambda i, k: IRON, cap0=TIN_D, cap1=TIN_D)
    # A tin hat keeps the rain off the head; the top of the part.
    mb.face([(-0.42, -0.2, 8.72), (0.42, -0.2, 8.72), (0.0, -0.2, 9.0)], TIN_D, hint=(0, -1, 0))
    mb.face([(-0.42, 0.2, 8.72), (0.42, 0.2, 8.72), (0.0, 0.2, 9.0)], TIN_D, hint=(0, 1, 0))
    mb.face([(-0.42, -0.2, 8.72), (0.0, -0.2, 9.0), (0.0, 0.2, 9.0), (-0.42, 0.2, 8.72)], TIN, hint=(-1, 0, 1))
    mb.face([(0.42, -0.2, 8.72), (0.0, -0.2, 9.0), (0.0, 0.2, 9.0), (0.42, 0.2, 8.72)], TIN, hint=(1, 0, 1))
    mb.face([(-0.42, -0.2, 8.72), (0.42, -0.2, 8.72), (0.42, 0.2, 8.72), (-0.42, 0.2, 8.72)], PLANK_D, hint=(0, 0, -1))
    b2(mb, -0.05, 0.05, -0.05, 0.05, 8.18, 8.73, PLANK_D, skip=("-z", "+z"))


def station(mb):
    # A stone plinth and a timber deck, four posts, a tin roof; the bullwheel the wire turns round at 4.4 m.
    b2(mb, -3.5, 3.5, -3.5, 3.5, 0, 0.5, STONE, top=PLANK_L, skip=("-z",))
    for x in (-3.1, 3.1):
        for y in (-3.1, 3.1):
            b2(mb, x - 0.14, x + 0.14, y - 0.14, y + 0.14, 0.5, 5.0, PLANK_D, skip=("-z", "+z"))
    for y in (-3.1, 3.1):
        b2(mb, -3.3, 3.3, y - 0.1, y + 0.1, 4.82, 5.0, PLANK_L)
    b2(mb, -0.14, 0.14, -0.14, 0.14, 4.6, 5.0, PLANK_D, skip=("-z",))
    F.cyl(mb, 0, 0, 4.42, 4.6, 0.12, 0.12, 8, IRON, bottom=False)
    F.cyl(mb, 0, 0, 4.26, 4.42, 0.82, 0.82, 14, TIN_D, top=IRON, bcol=IRON)
    # The motor on its bench, a crate rack, stacked sacks.
    b2(mb, -2.9, -1.5, -2.9, -1.3, 0.5, 1.1, PLANK, skip=("-z",))
    b2(mb, -2.75, -1.7, -2.7, -1.5, 1.1, 1.75, "#337342", skip=("-z",))
    F.loftX(mb, [(-1.7, 0.18), (-1.45, 0.18)], -2.1, 1.42, 8, lambda i, k: IRON, cap0=IRON, cap1=TIN_D)
    F.beam(mb, (-1.5, -2.1, 1.42), (-0.2, -0.3, 4.5), 0.05, DARK)
    for i, (x, y, z) in enumerate(((1.6, -2.4, 0.86), (2.45, -2.4, 0.86), (2.03, -2.42, 1.42), (2.4, -1.5, 0.86))):
        tri_ellipsoid(mb, (x, y, z), (0.44, 0.38, 0.36), SACK, colfn=lambda j: SACK if (j + i) % 2 else SACK2)
    # Roof: a low gable along Y, its ridge the top of the part.
    slope = [(-3.5, 4.98), (0.0, 6.0), (3.5, 4.98)]
    for a, b, hx in ((slope[0], slope[1], -1), (slope[1], slope[2], 1)):
        strips = 10
        for i in range(strips):
            ya, yb = -3.5 + i * 0.7, -3.5 + (i + 1) * 0.7
            col = TIN if i % 2 else TIN_D
            if i == 6 and hx < 0:
                col = RUST
            mb.face([(a[0], ya, a[1]), (b[0], ya, b[1]), (b[0], yb, b[1]), (a[0], yb, a[1])], col, hint=(hx * 0.6, 0, 1))
        mb.face([(a[0], -3.5, a[1] - 0.05), (b[0], -3.5, b[1] - 0.05), (b[0], 3.5, b[1] - 0.05), (a[0], 3.5, a[1] - 0.05)], PLANK_D, hint=(-hx * 0.6, 0, -1))
    for s in (-1, 1):
        mb.face([(-3.5, s * 3.5, 4.98), (3.5, s * 3.5, 4.98), (0.0, s * 3.5, 5.95)], PLANK, hint=(0, s, 0))


def sack(mb):
    # 0.9 x 0.9 x 2.2: pulley on top, its bar, the bulging sack with leaf showing at the neck.
    F.loftX(mb, [(-0.05, 0.1), (0.05, 0.1)], 0.0, 2.1, 8, lambda i, k: IRON, cap0=TIN_D, cap1=TIN_D)
    b2(mb, -0.02, 0.02, -0.02, 0.02, 1.35, 2.0, DARK, skip=("-z",))
    F.beam(mb, (0, 0, 2.02), (0, 0.07, 2.12), 0.03, DARK)
    for a in (0.8, 2.4, 3.9, 5.5):
        F.beam(mb, (0, 0, 1.36), (math.cos(a) * 0.3, math.sin(a) * 0.3, 1.02), 0.025, ROPE)
    prof = [(0.26, 0.0), (0.42, 0.2), (0.45, 0.55), (0.38, 0.92), (0.26, 1.08)]
    F.revolve(mb, prof, 8, [SACK, SACK2, SACK, SACK2], rot=0.2)
    mb.face([(0.26 * math.cos(0.2 + i * math.pi / 4), 0.26 * math.sin(0.2 + i * math.pi / 4), 0.0) for i in range(8)], SACK2, hint=(0, 0, -1))
    # The leaf: a low green cone rising from the neck.
    F.cyl(mb, 0, 0, 1.08, 1.27, 0.26, 0.05, 8, TEA_SIDE[0], top=TEA_TOP[0], rot=0.2, bottom=False)


# ---------------------------------------------------------------- the village: 150 x 90 x 46
def roof_hip(mb, x0, x1, y0, y1, z0, h, col, col2):
    # A hipped roof with its eaves out from the walls: a ridge along the long side; a low soffit underneath.
    o = 0.45
    x0, x1, y0, y1 = x0 - o, x1 + o, y0 - o, y1 + o
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    w, d = x1 - x0, y1 - y0
    if w >= d:
        r = max(0.2, (w - d) / 2)
        a, b = (cx - r, cy, z0 + h), (cx + r, cy, z0 + h)
        mb.face([(x0, y0, z0), (x1, y0, z0), b, a], col, hint=(0, -1, 1))
        mb.face([(x1, y1, z0), (x0, y1, z0), a, b], col, hint=(0, 1, 1))
        mb.face([(x0, y1, z0), (x0, y0, z0), a], col2, hint=(-1, 0, 1))
        mb.face([(x1, y0, z0), (x1, y1, z0), b], col2, hint=(1, 0, 1))
    else:
        r = max(0.2, (d - w) / 2)
        a, b = (cx, cy - r, z0 + h), (cx, cy + r, z0 + h)
        mb.face([(x1, y0, z0), (x1, y1, z0), b, a], col, hint=(1, 0, 1))
        mb.face([(x0, y1, z0), (x0, y0, z0), a, b], col, hint=(-1, 0, 1))
        mb.face([(x0, y0, z0), (x1, y0, z0), a], col2, hint=(0, -1, 1))
        mb.face([(x1, y1, z0), (x0, y1, z0), b], col2, hint=(0, 1, 1))
    mb.face([(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)], PLANK_D, hint=(0, 0, -1))


def house(mb, cx, cy, zb, w, d, floors, rng):
    # A Black Sea house: a stone ground floor, one or two plaster or timber floors out over it, a tile roof.
    x0, x1, y0, y1 = cx - w / 2, cx + w / 2, cy - d / 2, cy + d / 2
    g = 2.8
    b2(mb, x0, x1, y0, y1, zb, zb + g, rng.choice((STONE, STONE_D, STONE_L)), skip=("-z", "+z"))
    z = zb + g
    over = 0.35
    wallc = rng.choice((PLASTER, PLASTER2, PLASTER3, PLANK_L, PLASTER))
    for f in range(floors):
        fh = 2.9
        b2(mb, x0 - over, x1 + over, y0 - over, y1 + over, z, z + fh, wallc, top=PLANK_D, bot=PLANK_D)
        # The front's windows, each a little proud of the wall.
        n = max(2, int(w / 2.6))
        for i in range(n):
            wx = x0 + (i + 0.5) * w / n
            b2(mb, wx - 0.5, wx + 0.5, y1 + over, y1 + over + 0.04, z + 0.9, z + 2.2, BATTEN, skip=("-y",))
            b2(mb, wx - 0.36, wx + 0.36, y1 + over + 0.04, y1 + over + 0.07, z + 1.02, z + 2.08, GLASS, skip=("-y",))
        z += fh
    roof_hip(mb, x0 - over, x1 + over, y0 - over, y1 + over, z + 0.02, min(w, d) * 0.3, rng.choice((TILE, TILE2, TILE3)), TILE2)
    # A door in the stone.
    b2(mb, cx - 0.6, cx + 0.6, y1, y1 + 0.05, zb, zb + 2.2, PLANK_D, skip=("-z", "-y"))
    # A chimney through the roof.
    F.cyl(mb, cx + w * 0.22, cy, z, z + min(w, d) * 0.3 + 0.9, 0.4, 0.34, 6, STONE, bottom=False)


def mosque(mb, cx, cy, zb):
    # The hall, its dome on a drum, semi-domes, a portico; the minaret to its left (the part's top, 46 m).
    hw, hd = 11.0, 11.0
    b2(mb, cx - hw, cx + hw, cy - hd, cy + hd, zb, zb + 9, PLASTER, skip=("-z", "+z"))
    F.pprism(mb, F.octagon(cx, cy, 13.0, 16), zb + 9, zb + 9.5, STONE_L, top=LEAD_D, bottom=True)
    # The roof deck between the walls' top and the drum.
    F.revolve(mb, [(9.4, zb + 9.5), (9.4, zb + 12.4), (8.8, zb + 13.3), (7.2, zb + 15.3), (4.8, zb + 17.2), (2.2, zb + 18.3), (0.0, zb + 18.6)], 16,
              [PLASTER2, LEAD, LEAD, LEAD_D, LEAD, LEAD_D])
    # Arched windows round the drum: slim bars of dark, proud.
    for i in range(12):
        a = (i + 0.5) * math.pi / 6
        ca, sa = math.cos(a), math.sin(a)
        r1 = 9.46
        hw2 = 0.42
        tx, ty = -sa * hw2, ca * hw2
        mb.face([(cx + ca * r1 - tx, cy + sa * r1 - ty, zb + 10.1), (cx + ca * r1 + tx, cy + sa * r1 + ty, zb + 10.1), (cx + ca * r1 + tx, cy + sa * r1 + ty, zb + 11.9), (cx + ca * r1 - tx, cy + sa * r1 - ty, zb + 11.9)],
                GLASS, hint=(ca, sa, 0))
    # Wall windows, front and sides.
    for i in range(4):
        wx = cx - 7.5 + i * 5.0
        b2(mb, wx - 0.8, wx + 0.8, cy + hd, cy + hd + 0.05, zb + 3.2, zb + 7.2, GLASS, skip=("-y",))
    for s in (-1, 1):
        for i in range(4):
            wy = cy - 7.5 + i * 5.0
            xa, xb = (cx + hw, cx + hw + 0.05) if s > 0 else (cx - hw - 0.05, cx - hw)
            b2(mb, xa, xb, wy - 0.8, wy + 0.8, zb + 3.2, zb + 7.2, GLASS, skip=("-x" if s > 0 else "+x",))
    # The portico: columns, a low lead roof.
    py0, py1 = cy + hd + 0.05, cy + hd + 6.0
    for i in range(5):
        F.cyl(mb, cx - 8 + i * 4, py1 - 0.5, zb, zb + 5, 0.36, 0.3, 8, STONE_L, bottom=False)
    b2(mb, cx - 9.5, cx + 9.5, py0, py1, zb + 5, zb + 5.5, PLASTER2, top=LEAD)
    # The minaret.
    mx, my = cx - hw - 2.6, cy + hd - 2.0
    b2(mb, mx - 1.9, mx + 1.9, my - 1.9, my + 1.9, zb, zb + 5, PLASTER3, top=STONE, skip=("-z",))
    z2 = 46.0 - 8.4
    F.cyl(mb, mx, my, zb + 5, z2 - 7.2, 1.5, 1.28, 12, PLASTER, bottom=False)
    # The balcony (the şerefe): a corbel out, a railing ring.
    F.cyl(mb, mx, my, z2 - 7.2, z2 - 6.2, 1.28, 2.25, 12, STONE_L, top=STONE, bottom=False)
    F.cyl(mb, mx, my, z2 - 6.2, z2 - 5.3, 2.25, 2.25, 12, PLASTER3, top=STONE_D, bottom=False)
    F.cyl(mb, mx, my, z2 - 5.3, z2 + 2.2, 1.1, 1.0, 12, PLASTER, bottom=False)
    F.cyl(mb, mx, my, z2 + 2.2, z2 + 7.2, 1.28, 0.0, 12, LEAD, bottom=True)
    F.cyl(mb, mx, my, z2 + 7.1, z2 + 8.4, 0.09, 0.06, 6, "#E0B030", bottom=False)


def village(mb):
    rng = random.Random(21)
    # Three stepped stone terraces, front (+Y) low, back high; no faces between them.
    tiers = [(15.0, 45.0, 3.0), (-10.0, 15.0, 9.0), (-45.0, -10.0, 15.0)]
    for i, (y0, y1, z) in enumerate(tiers):
        skip = ["-z"]
        if i < 2:
            skip.append("-y")   # hidden behind the next tier's front
        b2(mb, -75, 75, y0, y1, 0, z, STONE_D, top="#4A7838", skip=tuple(skip))
    # Houses on each tier, leaving the middle of the top tier to the mosque and its forecourt.
    for i, (y0, y1, z) in enumerate(tiers):
        rows = 2 if y1 - y0 >= 30 else 1
        for r in range(rows):
            cy = y0 + (y1 - y0) * (r + 0.5) / rows
            x = -71.0
            while x < 62:
                w = rng.uniform(8, 12)
                d = rng.uniform(7, 9)
                cx = x + w / 2
                x += w + rng.uniform(1.8, 5.5)
                if i == 2 and -22 < cx < 19:
                    continue
                house(mb, cx, cy + rng.uniform(-1.2, 1.2), z, w, d, rng.choice((1, 1, 2)), rng)
    mosque(mb, -2.0, -28.0, 15.0)
    # Dark cypresses and round hazels between the houses, along the terraces' edges.
    for i, (y0, y1, z) in enumerate(tiers):
        for k in range(14):
            x = -72 + k * 11.0 + rng.uniform(-1.5, 1.5)
            y = y1 - 1.6
            if i == 0:
                y = 44.0
            if i == 2 and -24 < x < 22:
                continue
            h = rng.uniform(5, 9)
            F.cyl(mb, x, y, z, z + h, 1.25, 0.0, 6, rng.choice(CYPRESS), bottom=False, rot=rng.uniform(0, 1))


# ---------------------------------------------------------------- the tea stall: 6 x 4 x 4.2
def stall(mb):
    # The counter and back wall (timber), striped awning over the front (+Y), a samovar and glasses on the counter, a sign with a giant tulip glass.
    b2(mb, -2.6, 2.6, -1.9, -0.2, 0, 2.7, PLANK, skip=("-z",), top=PLANK_D)
    b2(mb, -2.6, 2.6, 0.6, 1.0, 0, 1.05, PLANK_L, skip=("-z",), top=TEA_SIDE[3])
    for x in (-2.5, 2.5):
        b2(mb, x - 0.08, x + 0.08, 1.75, 1.91, 0, 2.6, PLANK_D, skip=("-z", "+z"))
    for s in (-1, 1):
        b2(mb, s * 2.5 - 0.1, s * 2.5 + 0.1, -0.2, 0.6, 0, 1.05, PLANK, skip=("-z", "-y", "+y"))
    # The awning: bands of red and white from the back wall's top out over the posts.
    n = 12
    x0, x1 = -3.0, 3.0
    for i in range(n):
        xa, xb = x0 + (x1 - x0) * i / n, x0 + (x1 - x0) * (i + 1) / n
        col = "#C8403A" if i % 2 == 0 else "#EFEFEA"
        mb.face([(xa, -0.15, 3.0), (xb, -0.15, 3.0), (xb, 2.0, 2.45), (xa, 2.0, 2.45)], col, hint=UP)
        mb.face([(xa, 2.0, 2.45), (xb, 2.0, 2.45), (xb, 2.0, 2.2), (xa, 2.0, 2.2)], col, hint=(0, 1, 0))
    mb.face([(x0, -0.15, 2.96), (x1, -0.15, 2.96), (x1, 2.0, 2.41), (x0, 2.0, 2.41)], PLANK_D, hint=(0, 0, -1))
    # The samovar: a stepped metal urn with a dark tap.
    F.revolve(mb, [(0.2, 1.05), (0.13, 1.1), (0.24, 1.25), (0.26, 1.65), (0.15, 1.74), (0.05, 1.86), (0.0, 1.9)], 10,
              ["#9AA0A8", "#C9CDD2", "#CCCCD1", "#B6BDC4", "#9AA0A8", "#7C828A"], cx=-1.2, cy=0.8)
    b2(mb, -1.24, -1.16, 1.04, 1.12, 1.33, 1.41, DARK, skip=("-y",))
    # Tulip glasses of tea on a tray, in the counter's green.
    b2(mb, 0.1, 1.5, 0.66, 0.94, 1.05, 1.07, "#B6BDC4", skip=("-z",))
    for i in range(4):
        F.revolve(mb, [(0.05, 1.07), (0.035, 1.13), (0.05, 1.21), (0.0, 1.21)], 6, ["#8A4A22", "#9E402E", "#8A4A22"], cx=0.3 + i * 0.33, cy=0.8)
    # The sign on the roof line: a board on two posts and a giant glass of tea on it.
    for x in (-1.4, 1.4):
        b2(mb, x - 0.05, x + 0.05, -1.1, -1.0, 2.7, 3.45, PLANK_D, skip=("-z",))
    b2(mb, -1.7, 1.7, -1.13, -0.97, 3.25, 3.85, "#337342")
    F.revolve(mb, [(0.0, 3.85), (0.2, 3.85), (0.14, 3.97), (0.21, 4.2), (0.0, 4.2)], 8,
              ["#E8E4D4", "#8A4A22", "#8A4A22", "#9E402E"], cx=0.0, cy=-1.05)


def b2(*a, **k):
    return F.b2(*a, **k)


PARTS = [
    ("DriftTeaTerrace", terrace, (3.0, 10.0, 1.2)),
    ("DriftTeaTerraceLow", terrace_low, (3.0, 10.0, 1.2)),
    ("DriftTeaWall", wall, (0.85, 10.0, 2.25)),
    ("DriftTeaHut", hut, (6.4, 5.4, 5.4)),
    ("DriftTeaCable", pylon, (2.2, 0.9, 9.0)),
    ("DriftTeaCableStation", station, (7.0, 7.0, 6.0)),
    ("DriftTeaSack", sack, (0.9, 0.9, 2.2)),
    ("DriftTeaVillage", village, (150.0, 90.0, 46.0)),
    ("DriftTeaStall", stall, (6.0, 4.0, 4.2)),
]
TRI_MAX = {"DriftTeaTerrace": 300, "DriftTeaTerraceLow": 20, "DriftTeaWall": 340, "DriftTeaVillage": 9000, "DriftTeaHut": 1500, "DriftTeaCable": 500,
           "DriftTeaCableStation": 1000, "DriftTeaSack": 300, "DriftTeaStall": 1000}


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
        x += dims[0] / 2 + 4
    A.finish(OUT_BLEND)
    F.export_all(objs)
    rep = []
    for key, ob, dims, raw, rc in objs:
        tris, uv_ok = F.check_mesh(ob)
        rep.append({"key": key, "dims": [round(v, 3) for v in dims], "raw": [round(v, 3) for v in raw], "tris": tris, "max": TRI_MAX.get(key, 1500), "uv_in_cells": uv_ok})
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep}, f, indent=1)
    print("REPORT_WRITTEN", OUT_REPORT)


if __name__ == "__main__":
    main()
