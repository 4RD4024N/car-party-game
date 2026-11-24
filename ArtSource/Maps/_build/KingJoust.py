# -*- coding: utf-8 -*-
# KingJoust.py - KRAL ARABASI: "Turnuva Meydani". A medieval jousting tournament on a bright banner-day.
# Run: blender -b --factory-startup --python ArtSource/Maps/_build/KingJoust.py
# Writes Assets/_Game/Art/Resources/Party/KingJoust*.fbx, ArtSource/Maps/KingJoust.blend, ArtSource/Maps/_build/KingJoust_report.json
#
# Dims (X, Y, Z) = Unity (x, z, height). Blender (x, y, z) arrives in the shape's space as (x, z, y) through ArenaKit's
# half turn, so a part's front is +Y (door, flag's tail) or +X (the stand's seats). The numbers the code needs for parts
# whose box is not the obvious one (crowd, land) are printed in the report and written down in KingCarMode.KingJoust.cs.
#
# Walls and tilt pieces are laid at exactly their length, so they have NO end faces: nothing coplanar at a joint.
import bpy, bmesh, math, os, sys, json, random

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402

A = F.A
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "KingJoust.blend")
OUT_REPORT = os.path.join(HERE, "KingJoust_report.json")

WOOD_L, WOOD_M, WOOD_D, WOOD_K = "#B07A45", "#7A5A3C", "#5A4332", "#45331F"
RED, WHITE, GOLD, BLUE, GREEN = "#C8403A", "#EFEFEA", "#FAD940", "#2A5FA8", "#3E8A48"
STONE, STONE_D, STONE_L, SLATE, DARK = "#9E9E98", "#7C7F76", "#BDB5A2", "#30475C", "#232428"
METAL = "#9AA0A8"
ENDS = ("+y", "-y")


# ---------------------------------------------------------------- the tilt, the posts
def tilt(mb):
    # 0.9 x 10 x 1.6: skids, a painted board (four panels), three posts with feet, a rail on top, shields both sides.
    L = 5.0
    F.b2(mb, -0.45, 0.45, -L, L, 0, 0.1, WOOD_D, skip=ENDS + ("-z",))
    for i in range(4):
        y0 = -L + i * 2.5
        F.b2(mb, -0.16, 0.16, y0, y0 + 2.5, 0.1, 1.2, RED if i % 2 == 0 else WHITE, skip=ENDS + ("-z",))
    for y in (-2.5, 0.0, 2.5):
        F.b2(mb, -0.2, 0.2, y - 0.1, y + 0.1, 0.1, 1.45, WOOD_D, skip=("-z", "+z"))
        F.b2(mb, -0.45, 0.45, y - 0.13, y + 0.13, 0.1, 0.32, WOOD_M, skip=("-z",))
    F.b2(mb, -0.24, 0.24, -L, L, 1.3, 1.6, WOOD_L, skip=ENDS)
    for y, col in ((-3.75, GOLD), (-1.25, BLUE), (1.25, GOLD), (3.75, BLUE)):
        for s in (-1, 1):
            pts = [(s * 0.175, y - 0.42, 1.05), (s * 0.175, y + 0.42, 1.05), (s * 0.175, y + 0.42, 0.62), (s * 0.175, y, 0.32), (s * 0.175, y - 0.42, 0.62)]
            mb.face(pts, col, hint=(s, 0, 0))


def tilt_post(mb):
    # 1.4 x 1.4 x 4.4: closes a tilt section's open end; a pole above for the pennant.
    F.b2(mb, -0.7, 0.7, -0.7, 0.7, 0, 0.25, WOOD_D, skip=("-z",))
    F.b2(mb, -0.45, 0.45, -0.45, 0.45, 0.25, 2.2, WOOD_L, skip=("-z", "+z"))
    F.b2(mb, -0.48, 0.48, -0.48, 0.48, 1.0, 1.25, RED, skip=("-z", "+z"))
    F.b2(mb, -0.48, 0.48, -0.48, 0.48, 1.25, 1.5, WHITE, skip=("-z", "+z"))
    F.b2(mb, -0.6, 0.6, -0.6, 0.6, 2.2, 2.45, WOOD_D)
    F.cyl(mb, 0, 0, 2.45, 2.7, 0.42, 0.1, 4, GOLD, rot=math.pi / 4, bottom=False)
    F.cyl(mb, 0, 0, 2.6, 4.24, 0.05, 0.05, 6, WOOD_D, bottom=False)
    F.cyl(mb, 0, 0, 4.2, 4.4, 0.13, 0.02, 6, GOLD)


# ---------------------------------------------------------------- the palisade, the keep
def palisade(mb):
    # 1.5 x 10 x 3: the lists' outer wall, logs on both faces (it is seen from the field and from the stands), a stone
    # footing, a rail, a painted cloth at each quarter. No end faces.
    L = 5.0
    F.b2(mb, -0.75, 0.75, -L, L, 0, 0.4, STONE_D, top=STONE, skip=ENDS + ("-z",))
    F.b2(mb, -0.3, 0.3, -L, L, 0.4, 2.4, WOOD_K, skip=ENDS + ("-z", "+z"))
    tones = (WOOD_M, WOOD_L, WOOD_D, WOOD_M, "#6B4A2E")
    prof = [(0.25, 0.3), (0.25, 2.5), (0.02, 3.0)]
    for side in (-1, 1):
        for i in range(20):
            y = -L + 0.25 + i * 0.5
            c = tones[(i * 3 + (side > 0)) % len(tones)]
            F.revolve(mb, prof, 6, [c, c], cx=side * 0.49, cy=y)
        F.b2(mb, side * 0.70 if side > 0 else -0.745, 0.745 if side > 0 else -0.70, -L, L, 1.85, 2.05, WOOD_K, skip=ENDS)
        for y, col in ((-2.5, RED), (2.5, GOLD)):
            pts = [(side * 0.75, y - 0.62, 1.85), (side * 0.75, y + 0.62, 1.85), (side * 0.75, y + 0.62, 0.95), (side * 0.75, y, 0.55), (side * 0.75, y - 0.62, 0.95)]
            mb.face(pts, col, hint=(side, 0, 0))


def keep_wall(mb):
    # 1.5 x 8 x 6: the castle's stone, the same on both faces, battlements. No end faces.
    L = 4.0
    F.b2(mb, -0.75, 0.75, -L, L, 0, 0.8, STONE_D, skip=ENDS + ("-z",))
    F.b2(mb, -0.62, 0.62, -L, L, 0.8, 5.0, STONE, skip=ENDS + ("-z", "+z"))
    F.b2(mb, -0.75, 0.75, -L, L, 5.0, 5.2, STONE_D, top=STONE_L, skip=ENDS)
    rnd = random.Random(52)
    for s in (-1, 1):
        for y in (-3.2, -1.6, 0.0, 1.6, 3.2):
            F.b2(mb, 0.47 if s > 0 else -0.75, 0.75 if s > 0 else -0.47, y - 0.42, y + 0.42, 5.2, 6.0, STONE, top=STONE_L, skip=("-z",))
        # A few blocks standing proud of the face, on a grid so they never overlap.
        for iy in range(5):
            for iz in range(4):
                if rnd.random() < 0.45:
                    y = -3.2 + iy * 1.6 + (0.4 if iz % 2 else 0.0) - 0.2
                    z = 1.15 + iz * 0.95
                    col = rnd.choice((STONE_L, STONE_D, "#8A8A85"))
                    pts = [(s * 0.635, y - 0.55, z), (s * 0.635, y + 0.55, z), (s * 0.635, y + 0.55, z + 0.62), (s * 0.635, y - 0.55, z + 0.62)]
                    mb.face(pts, col, hint=(s, 0, 0))


def tower(mb):
    # 6 x 6 x 19: an octagon of stone with a slate cone and a pole for the great pennant (at z 17-18.4).
    R = 3.0 / math.cos(math.pi / 8)
    rot = math.pi / 8
    prof = [(R, 0.0), (2.9, 0.7), (2.9, 9.6), (R, 10.2), (R, 11.0), (2.45, 11.0)]
    F.revolve(mb, prof, 8, [STONE_D, STONE, STONE_D, STONE_L, STONE_L], rot=rot)
    for k in range(8):
        a = k * math.pi / 4
        x, y = 2.72 * math.cos(a), 2.72 * math.sin(a)
        F.b2(mb, x - 0.24, x + 0.24, y - 0.24, y + 0.24, 11.0, 11.75, STONE, top=STONE_L, skip=("-z",))
    F.cyl(mb, 0, 0, 10.96, 15.6, 2.45, 0.12, 8, SLATE, rot=rot, bottom=False)
    F.cyl(mb, 0, 0, 15.4, 18.8, 0.07, 0.07, 6, WOOD_D, bottom=False)
    F.cyl(mb, 0, 0, 18.7, 19.0, 0.17, 0.02, 6, GOLD)
    for x, y in ((2.68, 0.0), (-2.68, 0.0), (0.0, 2.68), (0.0, -2.68)):
        hx, hy = (0.03, 0.2) if y == 0.0 else (0.2, 0.03)
        F.b2(mb, x - hx, x + hx, y - hy, y + hy, 5.0, 6.5, DARK, skip=("-z", "+z"))


def gate(mb):
    # 18 x 2.4 x 9: the gatehouse over a mouth 14 wide (x +-7), its two jambs solid in code.
    for s in (-1, 1):
        a, b = (7.0, 9.0) if s > 0 else (-9.0, -7.0)
        F.b2(mb, a, b, -1.2, 1.2, 0, 0.5, STONE_D, skip=("-z",))
        F.b2(mb, a + 0.2, b - 0.2, -1.05, 1.05, 0.5, 8.0, STONE, skip=("-z", "+z"))
        F.b2(mb, a, b, -1.2, 1.2, 8.0, 8.3, STONE_D, top=STONE_L)
        for y in (-0.95, 0.95):
            F.b2(mb, a + 0.25, b - 0.25, y - 0.25, y + 0.25, 8.3, 9.0, STONE, top=STONE_L, skip=("-z",))
    F.b2(mb, -7.2, 7.2, -1.0, 1.0, 6.6, 8.0, STONE_D, skip=("+x", "-x"))
    F.b2(mb, -7.0, 7.0, -1.1, 1.1, 8.0, 8.2, STONE_L, skip=("+x", "-x"))
    for x in (-5.1, -2.55, 0.0, 2.55, 5.1):
        for y in (-0.8, 0.8):
            F.b2(mb, x - 0.5, x + 0.5, y - 0.2, y + 0.2, 8.2, 8.8, STONE, top=STONE_L, skip=("-z",))
    # The portcullis, drawn up: its teeth show under the lintel.
    for i in range(13):
        x = -6.0 + i
        F.b2(mb, x - 0.07, x + 0.07, -0.07, 0.07, 6.05, 6.6, "#2B2D33", skip=("+z",))
    for s in (-1, 1):
        pts = [(-1.1, s * 1.02, 7.9), (1.1, s * 1.02, 7.9), (1.1, s * 1.02, 7.2), (0, s * 1.02, 6.72), (-1.1, s * 1.02, 7.2)]
        mb.face(pts, GOLD, hint=(0, s, 0))


# ---------------------------------------------------------------- the tent
def tent(mb):
    # 6 x 6 x 7: a striped pavilion, door on +Y.
    n = 16
    def ring(r):
        return [(r * math.cos(2 * math.pi * i / n), r * math.sin(2 * math.pi * i / n)) for i in range(n)]
    wall, eave, top = ring(2.75), ring(3.0), ring(0.34)
    for i in range(n):
        j = (i + 1) % n
        c = RED if i % 2 == 0 else WHITE
        a, b = wall[i], wall[j]
        mb.face([(a[0], a[1], 0), (b[0], b[1], 0), (b[0], b[1], 2.6), (a[0], a[1], 2.6)], WHITE, away=(0, 0, 1.3))
        ea, eb = eave[i], eave[j]
        # The roof dips: an eave, a concave run up to the crown.
        ma, mb_ = (ea[0] * 0.52, ea[1] * 0.52, 4.2), (eb[0] * 0.52, eb[1] * 0.52, 4.2)
        ta, tb = top[i], top[j]
        mb.face([(ea[0], ea[1], 2.75), (eb[0], eb[1], 2.75), mb_, ma], c, away=(0, 0, 2.0))
        mb.face([ma, mb_, (tb[0], tb[1], 5.7), (ta[0], ta[1], 5.7)], c, away=(0, 0, 3.0))
        # The scalloped valance: a band and a point below it, both ways round.
        em = ((ea[0] + eb[0]) / 2, (ea[1] + eb[1]) / 2)
        val = [(ea[0], ea[1], 2.75), (eb[0], eb[1], 2.75), (eb[0], eb[1], 2.42), (em[0], em[1], 2.1), (ea[0], ea[1], 2.42)]
        mb.face(val, GOLD if i % 2 else BLUE, away=(0, 0, 2.5))
        # Under the eave.
        mb.face([(a[0], a[1], 2.6), (b[0], b[1], 2.6), (eb[0], eb[1], 2.745), (ea[0], ea[1], 2.745)], WOOD_K, hint=(0, 0, -1))
    F.cyl(mb, 0, 0, 5.7, 6.05, 0.34, 0.08, 8, GOLD, bottom=False)
    F.cyl(mb, 0, 0, 6.0, 6.62, 0.05, 0.05, 6, WOOD_D, bottom=False)
    F.cyl(mb, 0, 0, 6.58, 6.72, 0.11, 0.02, 6, GOLD, bottom=False)
    # A small fixed pennant on the crown, to the top of the box.
    mb.face([(0.05, 0, 6.2), (0.85, 0, 6.42), (0.05, 0, 6.62)], RED, hint=(0, 1, 0))
    mb.face([(0.05, -0.02, 6.2), (0.85, -0.02, 6.42), (0.05, -0.02, 6.62)], RED, hint=(0, -1, 0))
    F.cyl(mb, 0, 0, 6.72, 7.0, 0.02, 0.02, 4, GOLD, bottom=False)
    # The door: a dark opening between two tied-back flaps, standing proud of the wall.
    F.b2(mb, -0.72, 0.72, 2.66, 2.8, 0, 2.15, DARK, skip=("-z", "-y"))
    F.b2(mb, -1.0, -0.72, 2.66, 2.86, 0, 2.2, GOLD, skip=("-z", "-y"))
    F.b2(mb, 0.72, 1.0, 2.66, 2.86, 0, 2.2, GOLD, skip=("-z", "-y"))
    F.b2(mb, -1.0, 1.0, 2.66, 2.86, 2.2, 2.34, BLUE, skip=("-y",))


# ---------------------------------------------------------------- the stand and its crowd
TIERS = 5
def tier_front(k):
    return 5.0 - 1.7 * k
def tier_top(k):
    return 4.0 + 1.2 * k
def canopy_z(x):
    return 12.4 + (6.0 - x) * (2.0 / 12.0)


def stand_common(mb):
    # 12 x 40 x 15: seats rise to -X; front +X (toward the field). Stands on the land, 2 m under the field's floor.
    Y = 20.0
    # The solid dark underneath, so it does not read as a see-through scaffold.
    F.b2(mb, -3.85, 4.9, -19.75, 19.75, 0, 3.7, WOOD_K, skip=("-z",))
    # Tiers: a board to sit on, a riser up to the next.
    for k in range(TIERS):
        f, t = tier_front(k), tier_top(k)
        F.b2(mb, f - 1.7, f, -19.8, 19.8, t - 0.25, t, WOOD_L, skip=ENDS)
        if k < TIERS - 1:
            F.b2(mb, f - 1.82, f - 1.62, -19.8, 19.8, t, tier_top(k + 1) - 0.25, WOOD_D, skip=ENDS + ("+z", "-z"))
    # The back wall and the side cheeks.
    z_top = canopy_z(-3.7) - 0.14
    F.b2(mb, -3.9, -3.5, -19.8, 19.8, 3.0, z_top, WOOD_M, skip=ENDS + ("+z",))
    for s in (-1, 1):
        a, b = (19.8, 20.0) if s > 0 else (-20.0, -19.8)
        F.b2(mb, -4.2, 5.2, a, b, 2.0, 9.4, WOOD_M, top=WOOD_L)
    # Posts, front and back; a rail; a brace at each pair.
    for i in range(9):
        y = -19.8 + i * (39.6 / 8.0)
        for x in (5.4, -5.4):
            F.b2(mb, x - 0.15, x + 0.15, y - 0.15, y + 0.15, 0, canopy_z(x) - 0.06, WOOD_D, skip=("-z", "+z"))
        F.beam(mb, (5.4, y, 0.2), (0.9, y, 3.6), 0.14, WOOD_M)
    F.b2(mb, 5.3, 5.5, -20.0, 20.0, 4.62, 4.78, WOOD_L)
    # The hanging cloths along the front.
    for i in range(16):
        y0 = -20.0 + i * 2.5
        c = RED if i % 2 == 0 else GOLD
        pts = [(5.02, y0 + 0.08, 3.7), (5.02, y0 + 2.42, 3.7), (5.02, y0 + 2.42, 2.1), (5.02, y0 + 1.25, 1.5), (5.02, y0 + 0.08, 2.1)]
        mb.face(pts, c, hint=(1, 0, 0))
    # The canopy: strips of red and white, a thin solid, a scalloped front.
    for i in range(16):
        y0, y1 = -Y + i * 2.5, -Y + (i + 1) * 2.5
        c = RED if i % 2 == 0 else WHITE
        z0, z1 = canopy_z(-6.0), canopy_z(6.0)
        mb.face([(-6, y0, z0), (6, y0, z1), (6, y1, z1), (-6, y1, z0)], c, hint=(0.16, 0, 1))
        mb.face([(-6, y0, z0 - 0.12), (6, y0, z1 - 0.12), (6, y1, z1 - 0.12), (-6, y1, z0 - 0.12)], WOOD_K, hint=(-0.16, 0, -1))
        ym = (y0 + y1) / 2
        scal = [(6, y0, z1), (6, y1, z1), (6, y1, z1 - 0.5), (6, ym, z1 - 0.95), (6, y0, z1 - 0.5)]
        mb.face(scal, c, hint=(1, 0, 0))
        mb.face([(p[0] - 0.02, p[1], p[2]) for p in scal], c, hint=(-1, 0, 0))
        mb.face([(-6, y0, z0), (-6, y1, z0), (-6, y1, z0 - 0.12), (-6, y0, z0 - 0.12)], c, hint=(-1, 0, 0))
    for s in (-1, 1):
        z0, z1 = canopy_z(-6.0), canopy_z(6.0)
        mb.face([(-6, s * Y, z0), (6, s * Y, z1), (6, s * Y, z1 - 0.12), (-6, s * Y, z0 - 0.12)], RED, hint=(0, s, 0))


def stand(mb):
    stand_common(mb)
    # Plain stand: three short finials along the back reach the top of the box.
    for y in (-13.0, 0.0, 13.0):
        F.b2(mb, -5.45, -5.35, y - 0.05, y + 0.05, canopy_z(-5.4) - 0.3, 14.8, WOOD_D, skip=("-z",))
        F.cyl(mb, -5.4, y, 14.75, 15.0, 0.14, 0.02, 6, GOLD)


def stand_royal(mb):
    stand_common(mb)
    # The royal box in the middle: a gable of blue and gold over the canopy, gold cloth, two thrones.
    for s in (-1, 1):
        mb.face([(6, s * 6.0, canopy_z(6) + 0.04), (6, 0, 15.0), (-6, 0, 15.0), (-6, s * 6.0, canopy_z(-6) + 0.04)], BLUE, hint=(0, s, 1))
    mb.face([(6, -6, canopy_z(6) + 0.04), (6, 6, canopy_z(6) + 0.04), (6, 0, 15.0)], GOLD, hint=(1, 0, 0))
    mb.face([(-6, -6, canopy_z(-6) + 0.04), (-6, 6, canopy_z(-6) + 0.04), (-6, 0, 15.0)], BLUE, hint=(-1, 0, 0))
    t = tier_top(2)
    f = tier_front(2)
    F.b2(mb, f - 1.6, f + 0.02, -6.0, 6.0, t, t + 0.04, BLUE, skip=("-z",))
    for y in (-2.0, 2.0):
        F.b2(mb, f - 1.4, f - 0.4, y - 0.6, y + 0.6, t + 0.04, t + 0.55, GOLD, skip=("-z",))
        F.b2(mb, f - 1.5, f - 1.2, y - 0.66, y + 0.66, t + 0.04, t + 2.2, GOLD, top=RED, skip=("-z",))


CROWD_COLOURS = ("#C8403A", "#2A5FA8", "#FAD940", "#3E8A48", "#EFEFEA", "#F28C26", "#963028", "#1E2E52", "#8FB4D9", "#E2CFA3")
SKIN = ("#FADBBD", "#C46A45", "#D9C79E", "#9C4F32")


def crowd(mb):
    # In the stand's own coordinates, then centred by the fit: the code knows the offset (see CROWD_* in the report).
    rnd = random.Random(1209)
    ys = [-18.5 + i * (37.0 / 21.0) for i in range(22)]
    for k in range(TIERS):
        mid = tier_front(k) - 0.95
        t = tier_top(k)
        for iy, y in enumerate(ys):
            end = iy in (0, len(ys) - 1) and k in (0, TIERS - 1)
            if not end and rnd.random() > 0.62:
                continue
            col = rnd.choice(CROWD_COLOURS)
            F.b2(mb, mid - 0.3, mid + 0.3, y - 0.28, y + 0.28, t - 0.15, t + 0.85, col, skip=("-z",))
            F.b2(mb, mid - 0.17, mid + 0.17, y - 0.17, y + 0.17, t + 0.85, t + 1.2, rnd.choice(SKIN), skip=("-z",))


# ---------------------------------------------------------------- flags and strings
def flag(mb, main, band):
    # 0.5 x 3 x 1.4: cloth from the hoist (-Y) to a swallow tail (+Y), set in a wave so it reads as moving even still.
    L, H, n, t = 3.0, 0.7, 7, 0.012
    def x_at(y):
        return 0.238 * math.sin((y + L / 2) / L * 2.5 * math.pi)
    def strip(y0, y1, side, col, tail=False):
        x0, x1 = x_at(y0) + side * t, x_at(y1) + side * t
        if not tail:
            mb.face([(x0, y0, -H), (x1, y1, -H), (x1, y1, H), (x0, y0, H)], col, hint=(side, 0, 0))
        else:
            xm = x_at((y0 + y1) / 2) + side * t
            ym = (y0 + y1) / 2
            mb.face([(x0, y0, -H), (x1, y1, -H), (xm, ym, -0.02), (x0, y0, -0.02)], col, hint=(side, 0, 0))
            mb.face([(x0, y0, 0.02), (xm, ym, 0.02), (x1, y1, H), (x0, y0, H)], col, hint=(side, 0, 0))
    for i in range(n):
        y0 = -L / 2 + i * L / n
        y1 = y0 + L / n
        col = band if i in (2, 4) else main
        for side in (-1, 1):
            strip(y0, y1, side, col, tail=i == n - 1)


def pennant_red(mb):
    flag(mb, RED, GOLD)


def pennant_blue(mb):
    flag(mb, BLUE, WHITE)


def pole(mb):
    # 0.3 x 0.3 x 6: a pole on the palisade, for the pennant and the bunting.
    F.cyl(mb, 0, 0, 0, 0.25, 0.15, 0.1, 8, WOOD_D, bottom=False)
    F.cyl(mb, 0, 0, 0.25, 5.8, 0.07, 0.05, 6, WOOD_L, bottom=False)
    F.cyl(mb, 0, 0, 5.75, 6.0, 0.14, 0.02, 8, GOLD, bottom=False)


def bunting(mb):
    # 0.12 x 20 x 1.6: a sagging cord between two poles, sixteen little flags, both faces.
    cols = (RED, GOLD, BLUE, WHITE, GREEN, "#F28C26")
    def cz(y):
        return 0.55 + 1.05 * (y / 10.0) ** 2
    n = 16
    for i in range(n):
        y0, y1 = -10.0 + i * 1.25, -10.0 + (i + 1) * 1.25
        F.beam(mb, (0, y0, cz(y0) - 0.02), (0, y1, cz(y1) - 0.02), 0.04, WOOD_K)
        ym = (y0 + y1) / 2
        a, b = (y0 + 0.14, cz(y0 + 0.14) - 0.04), (y1 - 0.14, cz(y1 - 0.14) - 0.04)
        tip = (ym, min(a[1], b[1]) - 0.55)
        c = cols[i % len(cols)]
        for s in (-1, 1):
            mb.face([(s * 0.06, a[0], a[1]), (s * 0.06, b[0], b[1]), (0, tip[0], tip[1])], c, hint=(s, 0, 0.1))


# ---------------------------------------------------------------- field props
def hay(mb):
    # 2 x 3 x 1.5: three straw bales with twine; low cover.
    for a, b in ((-1.0, -0.02), (0.02, 1.0)):
        F.b2(mb, a, b, -1.5, 1.5, 0, 0.75, "#DBB85C" if a < 0 else "#B8A56A", top="#E6C35A", skip=("-z",))
    F.b2(mb, -0.6, 0.6, -1.25, 1.0, 0.76, 1.5, "#B8A56A", top="#DBB85C", skip=("-z",))
    for y in (-0.8, 0.8):
        for a, b in ((-1.0, -0.02), (0.02, 1.0)):
            F.b2(mb, a - 0.004 if a < 0 else a, b if a < 0 else b + 0.004, y - 0.05, y + 0.05, 0, 0.755, "#59401F", skip=("-z", "-x" if a > 0 else "+x"))


def lances(mb):
    # 1.2 x 3 x 5: a rack of striped lances on end.
    F.b2(mb, -0.6, 0.6, -1.5, 1.5, 0, 0.3, WOOD_D, skip=("-z",))
    for y in (-1.35, 1.35):
        F.b2(mb, -0.09, 0.09, y - 0.09, y + 0.09, 0.3, 3.3, WOOD_M, skip=("-z",))
    F.b2(mb, -0.14, 0.14, -1.45, 1.45, 2.8, 3.0, WOOD_L)
    for i in range(7):
        y = -1.05 + i * 0.35
        for s in (-1, 1):
            x = s * 0.3
            c0, c1 = (RED, WHITE) if (i + (s > 0)) % 2 == 0 else (BLUE, GOLD)
            F.cyl(mb, x, y, 0.3, 1.3, 0.05, 0.05, 6, WOOD_K, bottom=False, top=WOOD_K)
            F.cyl(mb, x, y, 1.3, 1.5, 0.15, 0.05, 6, METAL, bottom=False, top=METAL)
            for b in range(3):
                z0 = 1.5 + b * 1.05
                F.cyl(mb, x, y, z0, z0 + 1.05, 0.06 - b * 0.008, 0.052 - b * 0.008, 6, c0 if b % 2 == 0 else c1, bottom=False, top=c0)
            F.cyl(mb, x, y, 4.65, 5.0, 0.03, 0.005, 6, METAL, bottom=False)


def quintain_post(mb):
    # 1.6 x 1.6 x 3.6: a practice target's stone foot and post; its arm turns on top (KingJoustQuintainArm).
    F.cyl(mb, 0, 0, 0, 0.55, 0.8, 0.62, 8, STONE_D, top=STONE, bottom=False)
    F.cyl(mb, 0, 0, 0.5, 3.45, 0.2, 0.16, 8, WOOD_M, bottom=False)
    F.cyl(mb, 0, 0, 1.6, 1.85, 0.215, 0.205, 8, RED, bottom=False, top=RED)
    F.cyl(mb, 0, 0, 3.4, 3.6, 0.26, 0.26, 8, METAL)


def quintain_arm(mb):
    # 0.5 x 6 x 1.4: symmetrical about its pivot: a target shield hung at one end, a sandbag at the other.
    F.b2(mb, -0.1, 0.1, -3.0, 3.0, 0.62, 0.8, WOOD_L)
    F.b2(mb, -0.12, 0.12, -0.3, 0.3, 0.58, 1.4, METAL)
    # Shield at +Y.
    y = 2.72
    for s in (-1, 1):
        pts = [(s * 0.06, y - 0.28, 0.62), (s * 0.06, y + 0.28, 0.62), (s * 0.06, y + 0.28, 0.28), (s * 0.06, y, 0.0), (s * 0.06, y - 0.28, 0.28)]
        mb.face(pts, RED if s > 0 else GOLD, hint=(s, 0, 0))
    # Sandbag at -Y, on a short rope.
    F.cyl(mb, 0, -2.72, 0.36, 0.62, 0.02, 0.02, 4, WOOD_K, bottom=False, top=WOOD_K)
    F.revolve(mb, [(0.02, 0.0), (0.2, 0.08), (0.25, 0.22), (0.14, 0.38)], 8, ["#8A8458", "#8A8458", "#8A8458"], cx=0.0, cy=-2.72)
    # Cross-bar: fills the box's width, so the arm does not read as a plank.
    F.b2(mb, -0.25, 0.25, 2.62, 2.8, 0.66, 0.76, WOOD_D)
    F.b2(mb, -0.25, 0.25, -2.8, -2.62, 0.66, 0.76, WOOD_D)


# ---------------------------------------------------------------- the floor
FX, FY = 62.0, 87.0
GRASS_Z, DIRT_Z, TOP_Z = 0.955, 0.98, 1.0


def floor(mb):
    # 124 x 174 x 1: mown meadow in stripes, the raked lists either side of the tilt, the road to each gate, gravel in each
    # castle's yard, chalk round the lists, a churned patch at each gap of the tilt. Top of the box = chalk rung = code's y 0.
    F.b2(mb, -FX, FX, -FY, FY, 0, GRASS_Z, "#403326", skip=("+z",))
    cols = ("#579940", "#4C7A38")
    n = 22
    for i in range(n):
        y0, y1 = -FY + i * (2 * FY / n), -FY + (i + 1) * (2 * FY / n)
        mb.face([(-FX, y0, GRASS_Z), (FX, y0, GRASS_Z), (FX, y1, GRASS_Z), (-FX, y1, GRASS_Z)], cols[i % 2], hint=(0, 0, 1))
    # Map revision (ART_BIBLE §3, colour = surface): the lists raked sand on the Sand cell, the gate roads Dirt, the
    # yards stay Dirt. #B08A5A / #A8845A snapped to WoodPlanks: the lists read as a plank floor.
    D = "#B5A784"
    # The lists: one box, the two gate roads and the two yards joined to it with no inner faces at the joins.
    F.b2(mb, -18, 18, -46, 46, GRASS_Z, DIRT_Z, D, skip=("-z", "+y", "-y"))
    for s in (-1, 1):
        a, b = (46, 62) if s > 0 else (-62, -46)
        # The road: its sides show, its ends meet the lists and the yard. Where it meets the lists the lists' end shows.
        F.b2(mb, -7, 7, a, b, GRASS_Z, DIRT_Z, "#8C7F6B", skip=("-z", "+y", "-y"))
        for xa, xb in ((-18, -7), (7, 18)):
            yy = s * 46.0
            mb.face([(xa, yy, GRASS_Z), (xb, yy, GRASS_Z), (xb, yy, DIRT_Z), (xa, yy, DIRT_Z)], D, hint=(0, s, 0))
        c, d = (62, 85) if s > 0 else (-85, -62)
        F.b2(mb, -19.25, 19.25, c, d, GRASS_Z, DIRT_Z, "#8C806B", skip=("-z",))
    # Chalk, on the top rung.
    C = "#EDEDEB"
    t = 0.14
    for x in (-17.5, 17.5):
        F.b2(mb, x - t, x + t, -45.5 + t, 45.5 - t, DIRT_Z, TOP_Z, C, skip=("-z", "+y", "-y"))
    for y in (-45.5, 45.5):
        for xa, xb in ((-17.5 - t, -7.5), (7.5, 17.5 + t)):
            F.b2(mb, xa, xb, y - t, y + t, DIRT_Z, TOP_Z, C, skip=("-z",))
    # Churned earth at the three gaps of the tilt, and scattered patches in the lanes.
    W = "#8A6E48"
    for y, r in ((-26.0, 8.5), (0.0, 8.5), (26.0, 8.5)):
        F.pprism(mb, F.octagon(0, y, r, n=10, rot=0.3), DIRT_Z, TOP_Z, W, bottom=False)
    rnd = random.Random(44)
    for x, y, r in ((12.5, 12.0, 1.6), (-11.0, -12.5, 1.9), (9.0, -38.5, 1.5), (-12.5, 39.0, 1.7), (-13.5, 11.0, 1.2), (13.0, -14.5, 1.4)):
        F.pprism(mb, F.octagon(x, y, r, n=7, rot=rnd.random()), DIRT_Z, TOP_Z, "#66543D", bottom=False)
    # Clover patches on the meadow out toward the walls: darker grass on the dirt rung (nothing else there).
    for x, y, r in ((42, 8, 3.0), (-44, -10, 3.4), (28, -52, 2.8), (-30, 52, 3.1), (50, -38, 3.6), (-52, 34, 2.8), (40, 70, 3.4), (-44, -72, 3.0)):
        F.pprism(mb, F.octagon(x, y, r, n=8, rot=0.2), GRASS_Z, DIRT_Z, "#6FA84A", bottom=False)


# ---------------------------------------------------------------- the land round it, far clouds
LAND_R = 700.0
FLAT_R = 130.0
LAND_FIELDS = ("#6FA84A", "#579940", "#8FC35A", "#4C7A38", "#5B9040", "#DBB85C", "#C8D88A", "#6EAD4D")
LAND_FAR = ("#4C7A38", "#3F7A3A", "#4A7838", "#38853D")


def land_h(r, a):
    if r <= FLAT_R:
        return 0.0
    u = (r - FLAT_R) / (LAND_R - FLAT_R)
    base = (u ** 1.5) * 46.0
    wob = (math.sin(a * 3.0 + 0.7) + 0.7 * math.sin(a * 7.0 + 2.1) + 0.4 * math.sin(a * 13.0)) * (u ** 1.2) * 14.0
    return max(0.0, base + wob + (u * 3.0))


def land_pt(r, a):
    return (r * math.cos(a), r * math.sin(a), land_h(r, a))


def land(mb):
    # 1400 wide: a flat green at the lists (the stands stand on it), fields rising to wooded hills, a far village, a windmill,
    # a castle on a hill. Open below; no colliders in the game.
    n = 48
    rings = [FLAT_R, 165, 210, 265, 335, 420, 510, 600, LAND_R]
    rnd = random.Random(1187)
    centre = [(FLAT_R * math.cos(2 * math.pi * i / n), FLAT_R * math.sin(2 * math.pi * i / n), 0.0) for i in range(n)]
    mb.face(centre, "#579940", hint=(0, 0, 1))
    for k in range(len(rings) - 1):
        for i in range(n):
            a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
            pts = [land_pt(rings[k], a0), land_pt(rings[k], a1), land_pt(rings[k + 1], a1), land_pt(rings[k + 1], a0)]
            col = rnd.choice(LAND_FIELDS if k < 5 else LAND_FAR)
            mb.face(pts, col, hint=(0, 0, 1))
    # Woods.
    placed = 0
    while placed < 95:
        r = rnd.uniform(190, 660)
        a = rnd.uniform(0, 2 * math.pi)
        if abs(math.sin(a * 2.0)) < 0.25 and r < 400:
            continue
        x, y, z = land_pt(r, a)
        h = rnd.uniform(9, 16)
        w = h * 0.34
        col = rnd.choice(("#2F6A32", "#3A7A3A", "#335C29", "#4A8442"))
        F.cyl(mb, x, y, z - 1.0, z + h * 0.25, 0.5, 0.4, 4, "#6A4A28", bottom=False)
        F.cyl(mb, x, y, z + h * 0.2, z + h * 0.68, w, w * 0.5, 5, col, rot=a, bottom=True)
        F.cyl(mb, x, y, z + h * 0.6, z + h, w * 0.74, 0.02, 5, F.shade(col, 1.0), rot=a + 0.4, bottom=False)
        placed += 1
    # The village, on the far +X side.
    for i in range(16):
        r = 300 + rnd.uniform(-34, 34)
        a = rnd.uniform(-0.55, 0.15)
        x, y, z = land_pt(r, a)
        w, d, h = rnd.uniform(6, 10), rnd.uniform(8, 13), rnd.uniform(4, 6)
        rc = rnd.choice(("#9C4F32", "#C66A3D", "#8F4230", "#6E4330"))
        F.b2(mb, x - w / 2, x + w / 2, y - d / 2, y + d / 2, z - 2.0, z + h, rnd.choice(("#F0E6D0", "#D9C79E", "#EBDDBE")), skip=("-z", "+z"))
        mb.face([(x - w / 2 - 0.5, y - d / 2 - 0.5, z + h), (x, y - d / 2 - 0.5, z + h + w * 0.55), (x, y + d / 2 + 0.5, z + h + w * 0.55), (x - w / 2 - 0.5, y + d / 2 + 0.5, z + h)], rc, hint=(-1, 0, 1))
        mb.face([(x + w / 2 + 0.5, y - d / 2 - 0.5, z + h), (x, y - d / 2 - 0.5, z + h + w * 0.55), (x, y + d / 2 + 0.5, z + h + w * 0.55), (x + w / 2 + 0.5, y + d / 2 + 0.5, z + h)], rc, hint=(1, 0, 1))
        mb.face([(x - w / 2, y - d / 2, z + h), (x + w / 2, y - d / 2, z + h), (x, y - d / 2, z + h + w * 0.5)], "#D9C79E", hint=(0, -1, 0))
        mb.face([(x - w / 2, y + d / 2, z + h), (x + w / 2, y + d / 2, z + h), (x, y + d / 2, z + h + w * 0.5)], "#D9C79E", hint=(0, 1, 0))
    # The church tower in the village.
    x, y, z = land_pt(305, -0.2)
    F.b2(mb, x - 4, x + 4, y - 4, y + 4, z - 2.0, z + 26, "#BDB5A2", skip=("-z", "+z"))
    F.cyl(mb, x, y, z + 25.9, z + 40, 5.6, 0.1, 4, "#30475C", rot=math.pi / 4, bottom=False)
    # A windmill on the -X side.
    x, y, z = land_pt(350, 3.5)
    F.cyl(mb, x, y, z - 1.0, z + 22, 7.0, 4.2, 8, "#F0E6D0", bottom=False)
    F.cyl(mb, x, y, z + 21.9, z + 28, 4.6, 0.3, 8, "#6E4330", bottom=False)
    for k in range(4):
        a = math.pi / 4 + k * math.pi / 2
        p0 = (x + 5.0, y + 1.0 * math.cos(a), z + 22 + 1.0 * math.sin(a))
        p1 = (x + 5.0, y + 18 * math.cos(a), z + 22 + 18 * math.sin(a))
        F.beam(mb, p0, p1, 1.8, "#D9C79E", h=0.3)
    # The castle on a hill on the far -Y side: the lord's seat, far and blue in the haze.
    x, y, z = land_pt(560, 4.5)
    F.cyl(mb, x, y, z - 2.0, z + 18, 62, 40, 10, "#4C7A38", bottom=False)
    z += 18
    F.b2(mb, x - 26, x + 26, y - 18, y + 18, z - 1.0, z + 18, "#9E9E98", skip=("-z", "+z"))
    F.b2(mb, x - 28, x + 28, y - 20, y + 20, z + 18, z + 21, "#8A8A85", skip=("-z",))
    for tx, ty in ((-28, -20), (28, -20), (-28, 20), (28, 20), (0, 0)):
        h = 42 if tx == 0 else 32
        F.cyl(mb, x + tx, y + ty, z - 1.0, z + h, 7.5, 6.5, 8, "#9E9E98", bottom=False, top="#8A8A85")
        F.cyl(mb, x + tx, y + ty, z + h - 0.05, z + h + 13, 8.2, 0.2, 8, "#30475C", bottom=False)


def cloud(mb):
    # 60 x 90 x 18, flat-bottomed puffs; far away, drifting round the lists.
    prof = [(0.0, 0.0), (0.62, 0.05), (1.0, 0.32), (0.86, 0.72), (0.42, 1.0), (0.02, 1.06)]
    col = "#F4ECD8"
    for cx, cy, r, h in ((0, 0, 30, 18), (-14, 28, 20, 13), (12, -28, 22, 14), (8, 34, 13, 9), (-8, -36, 14, 9)):
        pr = [(p[0] * r, p[1] * h / 1.06) for p in prof]
        F.revolve(mb, pr, 9, [col] * (len(pr) - 1), cx=cx, cy=cy)


# ---------------------------------------------------------------- the parts
PARTS = [
    ("KingJoustTilt", tilt, (0.9, 10.0, 1.6)),
    ("KingJoustTiltPost", tilt_post, (1.4, 1.4, 4.4)),
    ("KingJoustWall", palisade, (1.5, 10.0, 3.0)),
    ("KingJoustKeepWall", keep_wall, (1.5, 8.0, 6.0)),
    ("KingJoustTower", tower, (6.0, 6.0, 19.0)),
    ("KingJoustGate", gate, (18.0, 2.4, 9.0)),
    ("KingJoustTent", tent, (6.0, 6.0, 7.0)),
    ("KingJoustStand", stand, (12.0, 40.0, 15.0)),
    ("KingJoustStandRoyal", stand_royal, (12.0, 40.0, 15.0)),
    ("KingJoustCrowd", crowd, None),
    ("KingJoustPennant", pennant_red, (0.5, 3.0, 1.4)),
    ("KingJoustPennantBlue", pennant_blue, (0.5, 3.0, 1.4)),
    ("KingJoustPole", pole, (0.3, 0.3, 6.0)),
    ("KingJoustBunting", bunting, (0.12, 20.0, 1.6)),
    ("KingJoustHay", hay, (2.0, 3.0, 1.5)),
    ("KingJoustLances", lances, (1.2, 3.0, 5.0)),
    ("KingJoustQuintain", quintain_post, (1.6, 1.6, 3.6)),
    ("KingJoustQuintainArm", quintain_arm, (0.5, 6.0, 1.4)),
    ("KingJoustFloor", floor, (124.0, 174.0, 1.0)),
    ("KingJoustLand", land, None),
    ("KingJoustCloud", cloud, None),
]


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
        if dims is None:
            me = ob.data
            dims = tuple(max(v.co[i] for v in me.vertices) - min(v.co[i] for v in me.vertices) for i in range(3))
        raw, rc = F.fit(ob, dims)
        objs.append((key, ob, dims, raw, rc))
    x = 0.0
    for key, ob, dims, raw, rc in objs:
        x += dims[0] / 2
        ob.location = (x, 0, dims[2] / 2)
        x += dims[0] / 2 + 8
    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    A.finish(OUT_BLEND)
    F.export_all(objs)
    rep = []
    for key, ob, dims, raw, rc in objs:
        tris, uv_ok = F.check_mesh(ob)
        rep.append({"key": key, "dims": [round(v, 3) for v in dims], "raw": [round(v, 3) for v in raw], "centre": [round(v, 3) for v in rc], "tris": tris, "uv_in_cell": uv_ok})
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep}, f, indent=1)
    print("REPORT_WRITTEN", OUT_REPORT)


if __name__ == "__main__":
    main()
