# -*- coding: utf-8 -*-
# DerbyColosseum.py - DEMOLITION DERBY: "Gladyator Kolezyumu" (parts for the code-built arena,
# DerbyMode.Arena.DerbyColosseum.cs). A Roman colosseum at bright midday.
#
# Run:  blender -b --factory-startup --python ArtSource/Maps/_build/DerbyColosseum.py
# Out:  Assets/_Game/Art/Resources/Party/DerbyColosseum<Part>.fbx, ArtSource/Maps/DerbyColosseum.blend,
#       ArtSource/Maps/_build/derbycolosseum_report.json
#
# Conventions: dims = (X, Y, Z) in Blender = (Unity x, z, height). Blender +Y is the shape's local +Z (ArenaKit.Dress),
# so a part's front (what faces the sand) is built towards +Y; long pieces run along X and are turned by the code.
import bpy, math, os, sys, json, random

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Arenas", "_build"))
import crowd_lib as CL  # noqa: E402  (the shared spectator)
A = F.A

OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "DerbyColosseum.blend")
OUT_REPORT = os.path.join(HERE, "derbycolosseum_report.json")

SAND = "#E6D3A8"
SAND_W = ["#BE9C70", "#B89868"]
TRAV = "#D8D1BE"
TRAV_M = "#BDB5A2"
TRAV_D = "#A89F8C"
TRAV_DD = "#8A8270"
MARBLE = "#EAE6DC"
MARBLE_S = "#D0CFC8"
DARK = "#2C2E33"
BLACK = "#121214"
IRON = "#26262E"
STEEL = "#4A4E54"
GOLD = "#E0B030"
GOLD_L = "#F5CC1A"
GOLD_D = "#B58A20"
RED = "#A82A22"
RED_L = "#C8403A"
CRIMSON = "#7A2024"
OXBLOOD = "#5A1618"
PURPLE = "#5A4A7A"
PURPLE_D = "#40335A"
CREAM = "#F0E6D0"
WATER = "#79C3E8"
WOOD = ["#8A6A2E", "#7A5A3C", "#9E7A4C"]
WOOD_D = "#45331F"
LAMP = "#FFE27A"
FLAME = "#FF591A"
GRANITE = "#C46A45"
GRANITE_D = "#9C4F32"
TOGAS = ["#F0ECE0", "#EFEFEA", "#E8E4D4", "#C8403A", "#3A66C8", "#FAD940", "#3E8A48", "#7A4FC9", "#D8C68A", "#F28C26", "#F2F2ED", "#8FB4D9"]
SKIN = ["#FADBBD", "#C66A3D", "#9C4F32", "#D9C79E"]
LEAF = ["#2F4A2B", "#335C29", "#2E5C29"]
BARK = "#6A4A28"


def arch_face(mb, y, sgn, x0, x1, z0, z1, cx, w, zs, col, n=6):
    """A stone face in the plane y (looking along sgn) from x0..x1, z0..z1, with an arched opening at cx, half width w,
    springing at zs. The opening itself is left empty."""
    h = (0, sgn, 0)
    mb.face([(x0, y, z0), (cx - w, y, z0), (cx - w, y, z1), (x0, y, z1)], col, hint=h)
    mb.face([(cx + w, y, z0), (x1, y, z0), (x1, y, z1), (cx + w, y, z1)], col, hint=h)
    for i in range(n):
        t0, t1 = math.pi * i / n, math.pi * (i + 1) / n
        a = (cx + w * math.cos(t0), zs + w * math.sin(t0))
        b = (cx + w * math.cos(t1), zs + w * math.sin(t1))
        mb.face([(a[0], y, a[1]), (a[0], y, z1), (b[0], y, z1), (b[0], y, b[1])], col, hint=h)


def arch_reveal(mb, y0, y1, sgn, cx, w, z0, zs, col, n=6):
    """The opening's depth between the face y0 and the back y1: its jambs and soffit, seen from the sgn side."""
    for s in (-1, 1):
        x = cx + s * w
        mb.face([(x, y0, z0), (x, y1, z0), (x, y1, zs), (x, y0, zs)], col, hint=(-s, 0, 0))
    for i in range(n):
        t0, t1 = math.pi * i / n, math.pi * (i + 1) / n
        a = (cx + w * math.cos(t0), zs + w * math.sin(t0))
        b = (cx + w * math.cos(t1), zs + w * math.sin(t1))
        tm = (t0 + t1) / 2
        mb.face([(a[0], y0, a[1]), (b[0], y0, b[1]), (b[0], y1, b[1]), (a[0], y1, a[1])], col, hint=(-math.cos(tm), 0, -math.sin(tm)))


def head(mb, x, y, z, r, col, n=6):
    """A faceted ball centred at z."""
    prof = [(0.0001, z - r), (r * 0.8, z - r * 0.55), (r, z + r * 0.05), (r * 0.75, z + r * 0.65), (0.0001, z + r)]
    F.revolve(mb, prof, n, [col, col, col, col], cx=x, cy=y)


# ====================================================================== FLOOR 130 x 98 x 1: raked sand
def floor(mb):
    r = random.Random(50)
    nx, ny = 52, 39
    dx, dy = 130.0 / nx, 98.0 / ny
    for i in range(nx):
        for j in range(ny):
            x0, y0 = -65 + i * dx, -49 + j * dy
            x, y = x0 + dx / 2, y0 + dy / 2
            e = math.sqrt((x / 50.0) ** 2 + (y / 34.0) ** 2)
            # The worn track round the spina, the hoof-and-tyre ring just inside the wall: darker and patchy.
            worn = 0.0
            if 0.5 < e < 0.72:
                worn = 0.55
            elif 0.88 < e < 0.98:
                worn = 0.35
            col = SAND
            if r.random() < worn:
                col = SAND_W[r.randrange(2)]
            mb.face([(x0, y0, 1), (x0 + dx, y0, 1), (x0 + dx, y0 + dy, 1), (x0, y0 + dy, 1)], col, hint=(0, 0, 1))
    for (a, b) in (((-65, -49), (65, -49)), ((65, -49), (65, 49)), ((65, 49), (-65, 49)), ((-65, 49), (-65, -49))):
        mb.face([(a[0], a[1], 0), (b[0], b[1], 0), (b[0], b[1], 1), (a[0], a[1], 1)], TRAV_DD, away=(0, 0, 0.5))


# ====================================================================== WALL 10 x 1.4 x 3.5 (front +Y, the podium)
def wall(mb):
    # No end caps: the pier at every joint covers them.
    F.b2(mb, -5, 5, -0.7, 0.5, 0.0, 3.05, TRAV, skip=("-z", "+z", "+x", "-x"))
    F.b2(mb, -5, 5, 0.5, 0.62, 0.0, 0.5, TRAV_D, skip=("-y", "-z", "+x", "-x"))
    # Cornice over everything (the wall's top), its underside only where it stands proud.
    F.b2(mb, -5, 5, -0.7, 0.7, 3.2, 3.5, MARBLE, skip=("-z", "+x", "-x"))
    F.b2(mb, -5, 5, 0.5, 0.62, 3.05, 3.2, GOLD_D, skip=("-y", "+x", "-x", "+z"))
    mb.face([(-5, 0.62, 3.2), (5, 0.62, 3.2), (5, 0.7, 3.2), (-5, 0.7, 3.2)], TRAV_D, hint=(0, 0, -1))
    mb.face([(-5, -0.7, 3.05), (5, -0.7, 3.05), (5, -0.7, 3.2), (-5, -0.7, 3.2)], TRAV_D, hint=(0, -1, 0))
    mb.face([(-5, 0.5, 3.05), (5, 0.5, 3.05), (5, -0.7, 3.05), (-5, -0.7, 3.05)], TRAV_D, hint=(0, 0, 1))
    mb.face([(-5, 0.5, 3.2), (5, 0.5, 3.2), (5, -0.7, 3.2), (-5, -0.7, 3.2)], TRAV_D, hint=(0, 0, -1))
    # Two red panels with a gold frame and a bronze shield.
    for cx in (-3.25, 3.25):
        x0, x1 = cx - 1.35, cx + 1.35
        z0, z1 = 0.72, 2.85
        F.b2(mb, x0 + 0.12, x1 - 0.12, 0.5, 0.54, z0 + 0.12, z1 - 0.12, CRIMSON, skip=("-y", "-z", "+z", "+x", "-x"))
        F.b2(mb, x0, x1, 0.5, 0.58, z0, z0 + 0.12, GOLD_D, skip=("-y", "-z"))
        F.b2(mb, x0, x1, 0.5, 0.58, z1 - 0.12, z1, GOLD_D, skip=("-y", "-z"))
        F.b2(mb, x0, x0 + 0.12, 0.5, 0.58, z0 + 0.12, z1 - 0.12, GOLD_D, skip=("-y", "-z", "+z"))
        F.b2(mb, x1 - 0.12, x1, 0.5, 0.58, z0 + 0.12, z1 - 0.12, GOLD_D, skip=("-y", "-z", "+z"))
        F.cylY(mb, cx, 1.8, 0.52, 0.6, 0.62, 10, GOLD_D, cap=GOLD)
        F.cylY(mb, cx, 1.8, 0.58, 0.66, 0.2, 8, GOLD_L, cap=GOLD_L)
    # In the middle the barred gate of the beasts' tunnel under a stone arch.
    F.b2(mb, -1.2, 1.2, 0.5, 0.52, 0.55, 2.4, BLACK, skip=("-y", "-z", "+z", "+x", "-x"))
    for x in (-0.9, -0.45, 0.0, 0.45, 0.9):
        F.b2(mb, x - 0.05, x + 0.05, 0.52, 0.58, 0.55, 2.4, IRON, skip=("-y", "-z", "+z"))
    for z in (1.0, 1.75):
        F.b2(mb, -1.2, 1.2, 0.58, 0.61, z - 0.04, z + 0.04, STEEL, skip=("-y",))
    F.b2(mb, -1.5, -1.2, 0.5, 0.66, 0.5, 2.4, TRAV_M, skip=("-y", "-z", "+z"))
    F.b2(mb, 1.2, 1.5, 0.5, 0.66, 0.5, 2.4, TRAV_M, skip=("-y", "-z", "+z"))
    F.b2(mb, -1.5, 1.5, 0.5, 0.66, 2.4, 2.85, TRAV_M, skip=("-y",))
    F.b2(mb, -0.3, 0.3, 0.5, 0.68, 2.85, 3.0, MARBLE_S, skip=("-y", "-z"))


# ====================================================================== SPINA 10 x 2.6 x 1.4 (a low wall, both long faces alike)
def spina(mb):
    F.b2(mb, -5, 5, -1.3, 1.3, 0.0, 0.35, TRAV_D, skip=("-z",))
    F.b2(mb, -4.9, 4.9, -1.1, 1.1, 0.35, 1.1, TRAV, skip=("-z", "+z"))
    # Cap: a rim round a water basin (the spina's real ponds).
    F.b2(mb, -5, 5, 0.75, 1.25, 1.1, 1.4, MARBLE, bot=TRAV_D)
    F.b2(mb, -5, 5, -1.25, -0.75, 1.1, 1.4, MARBLE, bot=TRAV_D)
    F.b2(mb, -5, -4.4, -0.75, 0.75, 1.1, 1.4, MARBLE, skip=("+y", "-y"), bot=TRAV_D)
    F.b2(mb, 4.4, 5, -0.75, 0.75, 1.1, 1.4, MARBLE, skip=("+y", "-y"), bot=TRAV_D)
    mb.face([(-4.4, -0.75, 1.28), (4.4, -0.75, 1.28), (4.4, 0.75, 1.28), (-4.4, 0.75, 1.28)], WATER, hint=(0, 0, 1))
    # Relief panels on each long face, end panels on the short ones.
    for s in (-1, 1):
        y0, y1 = sorted((s * 1.1, s * 1.14))
        y2, y3 = sorted((s * 1.1, s * 1.17))
        skipb = "-y" if s > 0 else "+y"
        for k, cx in enumerate((-3.6, -1.2, 1.2, 3.6)):
            F.b2(mb, cx - 0.95, cx + 0.95, y0, y1, 0.48, 0.98, GRANITE_D if k % 2 else CRIMSON, skip=(skipb, "-z", "+z", "+x", "-x"))
            F.b2(mb, cx - 1.05, cx + 1.05, y2, y3, 0.38, 0.48, GOLD_D, skip=(skipb, "-z"))
            F.b2(mb, cx - 1.05, cx + 1.05, y2, y3, 0.98, 1.08, GOLD_D, skip=(skipb,))
            F.b2(mb, cx - 1.05, cx - 0.95, y2, y3, 0.48, 0.98, GOLD_D, skip=(skipb, "-z", "+z"))
            F.b2(mb, cx + 0.95, cx + 1.05, y2, y3, 0.48, 0.98, GOLD_D, skip=(skipb, "-z", "+z"))
    for s in (-1, 1):
        x0, x1 = sorted((s * 4.9, s * 4.94))
        F.b2(mb, x0, x1, -0.7, 0.7, 0.48, 0.98, CRIMSON, skip=("-x" if s > 0 else "+x", "-z"))


# ====================================================================== STATUE 2.2 x 2 x 5.6 (front +Y): a marble gladiator on a plinth
def statue(mb):
    F.b2(mb, -1.0, 1.0, -1.0, 1.0, 0.0, 0.3, TRAV_D, skip=("-z",))
    F.b2(mb, -0.8, 0.8, -0.8, 0.8, 0.3, 0.95, TRAV, skip=("-z",), top=TRAV_M)
    F.b2(mb, -0.8, 0.8, 0.8, 0.84, 0.42, 0.85, GOLD_D, skip=("-y", "-z"))
    # Legs in a wide stance, greaves, the skirt of straps.
    for s, y in ((-1, 0.18), (1, -0.18)):
        F.beam(mb, (s * 0.42, y, 0.92), (s * 0.24, y * 0.5, 2.05), 0.26, MARBLE)
        F.cyl(mb, s * 0.42, y + 0.09, 0.95, 1.02, 0.17, 0.17, 6, MARBLE_S)
    F.cyl(mb, 0, 0, 1.75, 2.35, 0.56, 0.32, 8, MARBLE_S, rot=math.pi / 8)
    # Torso (a broad chest), belt, shoulder guard.
    F.cyl(mb, 0, 0, 2.3, 2.5, 0.31, 0.33, 8, GOLD_D, rot=math.pi / 8, bottom=False, top=MARBLE)
    F.cyl(mb, 0, 0, 2.48, 3.35, 0.33, 0.47, 8, MARBLE, rot=math.pi / 8, bottom=False)
    F.cyl(mb, 0, 0, 3.33, 3.5, 0.47, 0.2, 8, MARBLE_S, rot=math.pi / 8, bottom=False, top=MARBLE)
    # The neck and the helmeted head, a gold crest front to back.
    F.cyl(mb, 0, 0, 3.48, 3.68, 0.13, 0.13, 6, MARBLE, bottom=False, top=MARBLE)
    head(mb, 0, 0, 3.85, 0.25, MARBLE_S, n=8)
    F.b2(mb, -0.34, 0.34, -0.3, 0.3, 3.68, 3.74, MARBLE_S)
    F.pprism(mb, [(-0.05, -0.4), (0.05, -0.4), (0.05, 0.3), (-0.05, 0.3)], 4.0, 4.26, GOLD)
    F.b2(mb, -0.05, 0.05, -0.2, 0.12, 4.26, 4.32, GOLD_L, skip=("-z",))
    # Right arm up with the spear (its head is the statue's top), left arm out with a round shield (its rim the width).
    F.beam(mb, (0.42, 0, 3.28), (0.82, 0.12, 3.8), 0.2, MARBLE)
    F.beam(mb, (0.82, 0.12, 3.8), (0.9, 0.22, 4.42), 0.15, MARBLE)
    F.cyl(mb, 0.93, 0.24, 0.3, 5.1, 0.05, 0.05, 5, GOLD_D, bottom=False, top=GOLD_D)
    F.cyl(mb, 0.93, 0.24, 5.08, 5.6, 0.13, 0.0, 4, GOLD_L, bottom=True, bcol=GOLD_D)
    F.beam(mb, (-0.42, 0, 3.28), (-0.8, 0.14, 2.82), 0.2, MARBLE)
    # The shield: a disc turned on its side (its axis along X), boss on the outside.
    F.loftX(mb, [(-1.04, 0.72), (-0.92, 0.72)], 0.14, 2.85, 12, lambda i, k: GOLD_D, rot=0.0, cap0=GOLD, cap1=MARBLE_S)
    F.loftX(mb, [(-1.2, 0.0), (-1.2, 0.2), (-1.04, 0.2)], 0.14, 2.85, 8, lambda i, k: GOLD_L, rot=0.0)
    # The other end of the box: a corner of the plinth's moulding carries +Y to 1.0, the cape's hem nothing more.
    mb.face([(-0.42, -0.34, 3.35), (0.42, -0.34, 3.35), (0.62, -0.72, 1.0), (-0.62, -0.72, 1.0)], RED, hint=(0, -1, 0))
    mb.face([(-0.42, -0.32, 3.35), (0.42, -0.32, 3.35), (0.62, -0.7, 1.0), (-0.62, -0.7, 1.0)], CRIMSON, hint=(0, 1, 0))


# ====================================================================== OBELISK 1.8 x 1.8 x 9
def obelisk(mb):
    F.b2(mb, -0.9, 0.9, -0.9, 0.9, 0.0, 0.5, TRAV_D, skip=("-z",))
    F.b2(mb, -0.72, 0.72, -0.72, 0.72, 0.5, 1.0, TRAV_M, skip=("-z",))
    z = 1.0
    rot = math.pi / 4
    r = 0.72
    bands = 9
    h = 6.9 / bands
    for k in range(bands):
        r1 = r - 0.033
        F.cyl(mb, 0, 0, z, z + h, r, r1, 4, GRANITE if k % 2 else GRANITE_D, rot=rot, bottom=False, top=GOLD)
        z += h
        r = r1
    F.cyl(mb, 0, 0, z, 9.0, r, 0.0, 4, GOLD_L, rot=rot, bottom=False)


# ====================================================================== PIER 1.7 x 1.7 x 5.4: covers every joint of the wall, a torch on top
def pier(mb):
    F.b2(mb, -0.85, 0.85, -0.85, 0.85, 0.0, 0.5, TRAV_D, skip=("-z",))
    F.b2(mb, -0.72, 0.72, -0.72, 0.72, 0.5, 3.75, TRAV, skip=("-z", "+z"))
    F.b2(mb, -0.85, 0.85, -0.85, 0.85, 3.75, 4.25, MARBLE, bot=TRAV_D, top=TRAV_M)
    F.b2(mb, -0.24, 0.24, 0.72, 0.76, 0.8, 3.5, GOLD_D, skip=("-y", "-z"))
    F.cyl(mb, 0, 0, 4.25, 4.72, 0.2, 0.55, 8, GOLD_D, bottom=False, top=BLACK)
    F.cyl(mb, 0, 0, 4.73, 5.2, 0.4, 0.14, 6, FLAME, bottom=False)
    F.cyl(mb, 0, 0, 4.8, 5.4, 0.24, 0.0, 5, LAMP, bottom=False)


# ====================================================================== LIFT 6 x 6 x 1.5: the hypogeum's trap as a wedge, hinge at -Y, lip at +Y.
# The code squashes it in height to lie flat (a tilt seen from outside), so the deck is one single plane: no relief at all.
def lift(mb):
    n = 12
    d = 6.0 / n
    dz = 1.5 / 6.0

    def zz(y):
        return (y + 3.0) * dz

    for i in range(n):
        for j in range(n):
            x0, y0 = -3 + i * d, -3 + j * d
            # Chevrons pointing at the lip, iron straps, wood between.
            c = (i - (n - 1) / 2.0)
            band = (j - abs(c) * 0.9) % 4.0
            col = WOOD[i % 3]
            if j in (0, n - 1) or i in (0, n - 1):
                col = IRON
            elif band < 1.2:
                col = GOLD
            mb.face([(x0, y0, zz(y0)), (x0 + d, y0, zz(y0)), (x0 + d, y0 + d, zz(y0 + d)), (x0, y0 + d, zz(y0 + d))], col, hint=(0, -dz, 1))
    # The flanks: triangles cut into three (shadowed stone and iron ribs).
    for s in (-1, 1):
        x = s * 3.0
        prev = -3.0
        for k, y in enumerate((-1.0, 1.0, 3.0)):
            pts = [(x, prev, 0), (x, y, 0), (x, y, zz(y))]
            if k:
                pts.append((x, prev, zz(prev)))
            mb.face(pts, STEEL if k % 2 else IRON, hint=(s, 0, 0))
            prev = y
    # The lip: bars and a red band.
    bars = 12
    w = 6.0 / bars
    for i in range(bars):
        x0 = -3 + i * w
        mb.face([(x0, 3, 0), (x0 + w, 3, 0), (x0 + w, 3, 0.9), (x0, 3, 0.9)], BLACK if i % 2 else IRON, hint=(0, 1, 0))
        mb.face([(x0, 3, 0.9), (x0 + w, 3, 0.9), (x0 + w, 3, 1.5), (x0, 3, 1.5)], RED if i % 2 else GOLD_D, hint=(0, 1, 0))


# ====================================================================== HATCH 6.7 x 6.7 x 0.08: the fixed rim of a trap in the sand
def hatch(mb):
    a, b = 3.02, 3.35
    h = 0.08
    for s in (-1, 1):
        y0, y1 = sorted((s * a, s * b))
        F.b2(mb, -a, a, y0, y1, 0, h, TRAV_DD, skip=("-z",))
        x0, x1 = sorted((s * a, s * b))
        F.b2(mb, x0, x1, -a, a, 0, h, TRAV_DD, skip=("-z",))
        for t in (-1, 1):
            yy0, yy1 = sorted((t * a, t * b))
            F.b2(mb, x0, x1, yy0, yy1, 0, h, GOLD_D, skip=("-z",))


# ====================================================================== DRUM 2.2 x 2.2 x 1.6: a fallen column's stump with a broken top
def drum(mb):
    F.b2(mb, -1.1, 1.1, -1.1, 1.1, 0.0, 0.32, TRAV_D, skip=("-z",))
    F.cyl(mb, 0, 0, 0.32, 0.5, 1.02, 0.93, 12, TRAV_M, bottom=False, top=TRAV)
    n = 12
    r = random.Random(7)
    tops = [1.2 + 0.4 * r.random() for _ in range(n)]
    tops[3] = 1.6
    pts = [(0.93 * math.cos(2 * math.pi * i / n), 0.93 * math.sin(2 * math.pi * i / n)) for i in range(n)]
    for i in range(n):
        j = (i + 1) % n
        mb.face([(pts[i][0], pts[i][1], 0.5), (pts[j][0], pts[j][1], 0.5), (pts[j][0], pts[j][1], tops[j]), (pts[i][0], pts[i][1], tops[i])],
                MARBLE if i % 2 else MARBLE_S, away=(0, 0, 1))
        mb.face([(pts[i][0], pts[i][1], tops[i]), (pts[j][0], pts[j][1], tops[j]), (0, 0, 1.1)], TRAV, hint=(0, 0, 1))


# ====================================================================== CHARIOT 2.4 x 3.6 x 1.8 (front +Y): a smashed racing chariot
def chariot(mb):
    F.b2(mb, -0.85, 0.85, -1.05, 0.35, 0.75, 0.86, WOOD_D)
    # The bowed front and low sides: red with gold edges (thin boxes standing on the deck).
    prof = [(-0.85, -0.2), (-0.72, 0.15), (-0.32, 0.35), (0.32, 0.35), (0.72, 0.15), (0.85, -0.2)]
    for i in range(len(prof) - 1):
        a, b = prof[i], prof[i + 1]
        mb.face([(a[0], a[1], 0.86), (b[0], b[1], 0.86), (b[0], b[1], 1.72), (a[0], a[1], 1.72)], RED if i % 2 else RED_L, away=(0, -0.5, 1.2))
        mb.face([(a[0], a[1] - 0.05, 0.86), (b[0], b[1] - 0.05, 0.86), (b[0], b[1] - 0.05, 1.72), (a[0], a[1] - 0.05, 1.72)], CRIMSON, hint=(0, -1, 0))
        mb.face([(a[0], a[1], 1.72), (b[0], b[1], 1.72), (b[0], b[1] - 0.05, 1.72), (a[0], a[1] - 0.05, 1.72)], GOLD, hint=(0, 0, 1))
    # A gold boss on the bow, reaching the top of the box.
    F.b2(mb, -0.18, 0.18, 0.35, 0.39, 1.1, 1.8, GOLD, skip=("-y", "-z"))
    # The axle and the wheels (the left one fell off and leans out, its rim the width).
    F.b2(mb, -1.2, 1.2, -0.42, -0.3, 0.68, 0.78, IRON)
    for x0, x1 in ((0.96, 1.08),):
        F.loftX(mb, [(x0, 0.78), (x1, 0.78)], -0.36, 0.78, 12, lambda i, k: WOOD_D, cap0=GOLD_D, cap1=WOOD[0])
    F.beam(mb, (-1.04, -0.36, 0.02), (-1.08, -0.36, 1.54), 0.14, WOOD_D)
    F.beam(mb, (-1.06, -1.1, 0.78), (-1.06, 0.38, 0.78), 0.14, WOOD_D)
    F.beam(mb, (-1.06, -0.9, 0.2), (-1.06, 0.18, 1.36), 0.12, WOOD[1])
    F.beam(mb, (-1.01, -0.9, 1.36), (-1.01, 0.18, 0.2), 0.12, WOOD[1])
    # The pole, down in the sand in front, a yoke across its end, a plank fallen behind.
    F.beam(mb, (0, 0.3, 0.85), (0, 1.75, 0.24), 0.14, WOOD[0])
    F.b2(mb, -0.9, 0.9, 1.5, 1.8, 0.12, 0.3, WOOD_D, skip=("-z",))
    F.b2(mb, -0.5, 0.3, -1.8, -1.2, 0.0, 0.1, WOOD[2], skip=("-z",))


# ====================================================================== STAND 16 x 16 x 13.6 (front +Y): stone tiers rising away from the sand
ROWS = 6
TREAD = 16.0 / ROWS
RISER = 1.6
Z0 = 4.2


def stand(mb):
    W = 8.0
    aisle = 0.8
    # What shows behind the wall (no end caps: the neighbour covers them), and the marble parapet.
    mb.face([(-W, 8, 0), (W, 8, 0), (W, 8, 3.0), (-W, 8, 3.0)], TRAV_DD, hint=(0, 1, 0))
    F.b2(mb, -W, W, 7.4, 8, 3.0, 4.75, MARBLE, skip=("-z", "+x", "-x"), top=GOLD_D)
    for k in range(ROWS):
        y1 = 8.0 - k * TREAD - (0.6 if k == 0 else 0.0)
        y0 = 8.0 - (k + 1) * TREAD
        z = Z0 + k * RISER
        low = z - RISER if k else 3.0
        col = TRAV if k % 2 else TRAV_M
        for (a, b, c, c2) in ((-W, -aisle, col, RED if k == 0 else TRAV_D), (-aisle, aisle, TRAV_DD, DARK), (aisle, W, col, RED if k == 0 else TRAV_D)):
            mb.face([(a, y0, z), (b, y0, z), (b, y1, z), (a, y1, z)], c, hint=(0, 0, 1))
            mb.face([(a, y1, low), (b, y1, low), (b, y1, z), (a, y1, z)], c2, hint=(0, 1, 0))
    top = Z0 + (ROWS - 1) * RISER
    F.b2(mb, -W, W, -8, -7.7, top, 13.6, MARBLE_S, skip=("-z", "+x", "-x", "-y"), top=TRAV_M)
    # A closed back for the bounding box: nobody sees it past the rim.
    mb.face([(-W, -8, top), (W, -8, top), (W, -8, 13.6), (-W, -8, 13.6)], TRAV_DD, hint=(0, -1, 0))


# ====================================================================== CROWD 16 x 0.6 x 2.0 (front +Y): a row of spectators on their feet
# (the shared spectator, crowd_lib, at its far detail), most cheering. Every row of the stands is one of these.
def crowd(mb):
    r = random.Random(1912)
    n = 18
    w = 16.0 / n
    for i in range(n):
        cx = -8 + (i + 0.5) * w + r.uniform(-0.12, 0.12)
        look = CL.look(r, shirts=TOGAS, skins=SKIN, pants=TOGAS, hairs=("2a231f", "1c1c1e", "5e3419"), shoes=("5e3419",))
        CL.spectator(mb, cx, 0.0, 0.0, 0.0, r, pose=r.choice(("cheer", "cheer", "wave", "stand")), lod=2, look=look,
                     height=r.uniform(1.6, 1.78))
    # The box's corners (the model's bounds stay 16 x 0.6 x 2.0 whoever stands where).
    mb.face([(-8, 0.3, 1.97), (-7.8, 0.3, 1.97), (-7.8, 0.3, 2.0), (-8, 0.3, 2.0)], TOGAS[0], hint=(0, 1, 0))
    mb.face([(7.8, -0.3, 0.0), (8, -0.3, 0.0), (8, -0.3, 0.03), (7.8, -0.3, 0.03)], TOGAS[1], hint=(0, -1, 0))


def crowd_cards_old(mb):
    r = random.Random(1912)
    n = 22
    w = 16.0 / n
    for row, y, zb in ((0, 0.15, 0.0), (1, -0.15, 0.22)):
        for i in range(n):
            cx = -8 + (i + 0.5) * w + (0.0 if row == 0 else w * 0.25)
            if row == 1 and i == n - 1:
                continue             # the staggered row stops one card short: nothing passes the box
            top = zb + 1.28 + r.random() * 0.12
            tw = w * 0.32
            col = TOGAS[r.randrange(len(TOGAS))]
            sk = SKIN[r.randrange(len(SKIN))]
            mb.face([(cx - tw * 1.1, y, zb), (cx + tw * 1.1, y, zb), (cx + tw, y, top), (cx - tw, y, top)], col, hint=(0, 1, 0))
            # A head, faceted as a hexagon, clear of the body.
            hr = 0.17
            hz = top + 0.03 + hr
            mb.face([(cx + hr * math.cos(a * math.pi / 3 + 0.5), y, hz + hr * math.sin(a * math.pi / 3 + 0.5)) for a in range(6)], sk, hint=(0, 1, 0))
            # Half of them have an arm up; a third of those waves a cloth.
            if r.random() < 0.55:
                sx = 1 if r.random() < 0.5 else -1
                x0, x1 = cx + sx * tw * 1.08, cx + sx * min(tw + 0.12, w * 0.48)
                a, b = sorted((x0, x1))
                armtop = top + 0.42 if top + 0.42 < 1.98 else 1.98
                mb.face([(a, y, top - 0.42), (b, y, top - 0.42), (b, y, armtop), (a, y, armtop)], sk, hint=(0, 1, 0))
    # The top of the box.
    mb.face([(-8, 0.15, 1.97), (-7.8, 0.15, 1.97), (-7.8, 0.15, 2.0), (-8, 0.15, 2.0)], TOGAS[0], hint=(0, 1, 0))
    mb.face([(7.8, -0.15, 1.97), (8, -0.15, 1.97), (8, -0.15, 2.0), (7.8, -0.15, 2.0)], TOGAS[1], hint=(0, 1, 0))


# ====================================================================== RIM 18 x 3 x 22: the outer arcade, the same on both faces (no end caps)
def rim(mb):
    W = 9.0
    bays = 3
    tiers = ((0.0, 6.5, 3.5), (7.0, 13.5, 10.5), (14.0, 19.5, 17.0))
    for sgn in (-1, 1):
        yf = sgn * 1.35
        yb = sgn * 0.95
        yp = sgn * 1.5
        skf = "-y" if sgn > 0 else "+y"
        for (z0, z1, zs) in tiers:
            for b in range(bays):
                cx = -W + (b + 0.5) * 6.0
                x0, x1 = cx - 3.0, cx + 3.0
                ww = 1.85
                arch_face(mb, yf, sgn, x0, x1, z0, z1, cx, ww, zs, TRAV_M)
                arch_reveal(mb, yf, yb, sgn, cx, ww, z0, zs, TRAV_DD)
                mb.face([(cx - ww, yb, z0), (cx + ww, yb, z0), (cx + ww, yb, zs + ww + 0.1), (cx - ww, yb, zs + ww + 0.1)], BLACK if b % 2 else DARK, hint=(0, sgn, 0))
                # An engaged column on each pier.
                y0, y1 = sorted((yf, yp))
                if b:
                    F.b2(mb, x0 - 0.32, x0 + 0.32, y0, y1, z0, z1, TRAV, skip=(skf, "-z", "+z"))
            # The cornice over the tier.
            y0, y1 = sorted((yf, yp))
            F.b2(mb, -W, W, y0, y1, z1, z1 + 0.5, MARBLE, skip=(skf, "+x", "-x"), bot=TRAV_D, top=TRAV_M)
            mb.face([(-W, yf, z1), (W, yf, z1), (W, yf, z1 + 0.5), (-W, yf, z1 + 0.5)], TRAV_DD, hint=(0, sgn, 0))
        # The attic with its small windows and shield bosses, up to the top.
        mb.face([(-W, yf, 20.0), (W, yf, 20.0), (W, yf, 22.0), (-W, yf, 22.0)], TRAV, hint=(0, sgn, 0))
        for x in (-6.0, 0.0, 6.0):
            y0, y1 = sorted((yf, sgn * 1.4))
            F.b2(mb, x - 0.9, x + 0.9, y0, y1, 20.5, 21.5, CRIMSON, skip=(skf, "-z"))
    mb.face([(-W, -1.35, 22), (W, -1.35, 22), (W, 1.35, 22), (-W, 1.35, 22)], TRAV_M, hint=(0, 0, 1))


# ====================================================================== AWNING 18 x 10 x 3.5 (front +Y): a velarium sail, high at the rim, striped
def awning(mb):
    n = 8
    w = 17.6 / n
    t = 0.06

    def zz(y):
        return 3.4 - (y + 5.0) * 0.28

    for i in range(n):
        x0 = -8.8 + i * w
        x1 = x0 + w
        for (y0, y1) in ((-5.0, 0.0), (0.0, 4.4)):
            col = RED if i % 2 else CREAM
            mb.face([(x0, y0, zz(y0)), (x1, y0, zz(y0)), (x1, y1, zz(y1)), (x0, y1, zz(y1))], col, hint=(0, 0, 1))
            mb.face([(x0, y0, zz(y0) - t), (x1, y0, zz(y0) - t), (x1, y1, zz(y1) - t), (x0, y1, zz(y1) - t)], CRIMSON if i % 2 else "#D8C68A", hint=(0, 0, -1))
        # The scalloped hem on the sand side.
        mb.face([(x0, 4.4, zz(4.4)), (x1, 4.4, zz(4.4)), ((x0 + x1) / 2, 5.0, zz(5.0))], GOLD if i % 2 else RED, hint=(0, 0, 1))
        mb.face([(x0, 4.4, zz(4.4) - t), (x1, 4.4, zz(4.4) - t), ((x0 + x1) / 2, 5.0, zz(5.0) - t)], GOLD_D, hint=(0, 0, -1))
    # The masts it is lashed to, and their stays.
    for s in (-1, 1):
        F.cyl(mb, s * 8.8, -4.93, 0.0, 3.44, 0.06, 0.06, 5, WOOD_D, bottom=False, top=GOLD)
        F.beam(mb, (s * 8.8, -4.9, 3.3), (s * 8.8, 4.4, zz(4.4)), 0.08, WOOD_D)
    # The box's X: the masts' ends are at 8.9, a batten across reaches 9.
    F.b2(mb, -9.0, 9.0, -5.0, -4.86, 3.42, 3.5, WOOD_D)


# ====================================================================== EMPEROR 36 x 10 x 17 (front +Y): the imperial box, the map's signature
def person(mb, x, y, z, col, sash=None, scale=1.0, laurel=False):
    """A figure in the imperial box (the shared spectator, crowd_lib): a toga to the ankles, facing the sand (+Y)."""
    s = scale
    r = random.Random(int(x * 31 + z * 7))
    # The toga: a robe from the ground to the chest, under the spectator's own body.
    F.cyl(mb, x, y, z, z + 1.12 * s, 0.30 * s, 0.22 * s, 8, col, bottom=False, top=col)
    CL.spectator(mb, x, y, z, 0.0, r, pose=("wave" if laurel else r.choice(("stand", "cheer", "clap"))), lod=0, height=1.75 * s,
                 look=dict(shirt=col, pants=col, skin=SKIN[0], hair="2a231f", shoes="5e3419", hat=None, scarf=None))
    if sash:
        F.beam(mb, (x - 0.3 * s, y + 0.2 * s, z + 0.3 * s), (x + 0.2 * s, y + 0.2 * s, z + 1.22 * s), 0.14 * s, sash)
    if laurel:
        F.cyl(mb, x, y, z + 1.66 * s, z + 1.72 * s, 0.135 * s, 0.135 * s, 8, GOLD_L, top=GOLD)


def eagle(mb, x, y, z):
    """A gold eagle standing at z, wings up: top at z + 1.1."""
    F.cyl(mb, x, y, z, z + 0.25, 0.25, 0.2, 6, GOLD_D, bottom=False, top=GOLD)
    F.cyl(mb, x, y, z + 0.25, z + 0.8, 0.14, 0.22, 6, GOLD, bottom=False, top=GOLD_L)
    head(mb, x, y + 0.08, z + 0.92, 0.12, GOLD_L)
    for s in (-1, 1):
        mb.face([(x + s * 0.18, y, z + 0.42), (x + s * 1.1, y, z + 0.6), (x + s * 1.0, y, z + 1.1), (x + s * 0.18, y, z + 0.76)], GOLD_L, hint=(0, 1, 0))
        mb.face([(x + s * 0.18, y - 0.03, z + 0.42), (x + s * 1.1, y - 0.03, z + 0.6), (x + s * 1.0, y - 0.03, z + 1.1), (x + s * 0.18, y - 0.03, z + 0.76)], GOLD_D, hint=(0, -1, 0))


def emperor(mb):
    W, B = 18.0, 11.0
    # The base up to the floor, whose lower part is behind the arena wall.
    F.b2(mb, -W, W, -5, 3, 0.0, 5.0, TRAV, skip=("-z", "+z"))
    # The floor: carpet in the open bay; the wings stand on it.
    mb.face([(-B, -5, 5), (B, -5, 5), (B, 3, 5), (-B, 3, 5)], RED, hint=(0, 0, 1))
    # The two wings: solid marble towers with a statue niche.
    for s in (-1, 1):
        a, b = sorted((s * B, s * W))
        F.b2(mb, a, b, -5, 3, 5.0, 13.0, MARBLE, skip=("-z", "+z"))
        cx = s * (B + W) / 2
        F.b2(mb, cx - 1.9, cx + 1.9, 3.0, 3.03, 6.0, 12.0, PURPLE_D, skip=("-y", "-z", "+z", "+x", "-x"))
        F.b2(mb, cx - 2.2, cx - 1.9, 3.0, 3.12, 5.8, 12.0, GOLD_D, skip=("-y", "-z", "+z"))
        F.b2(mb, cx + 1.9, cx + 2.2, 3.0, 3.12, 5.8, 12.0, GOLD_D, skip=("-y", "-z", "+z"))
        F.b2(mb, cx - 2.2, cx + 2.2, 3.0, 3.12, 12.0, 12.4, GOLD, skip=("-y",))
        F.b2(mb, cx - 1.9, cx + 1.9, 3.0, 3.12, 5.8, 6.0, GOLD_D, skip=("-y", "-z"))
        # A golden eagle on a bracket in the niche.
        F.b2(mb, cx - 0.5, cx + 0.5, 3.03, 3.8, 7.6, 8.0, TRAV_D, skip=("-y",))
        eagle(mb, cx, 3.4, 8.0)
        # A long hanging banner on the wing, down to the wall.
        y0, y1 = 3.0, 3.06
        F.b2(mb, cx - 1.1, cx + 1.1, y0, y1, 3.8, 5.6, CRIMSON, skip=("-y",))
        F.b2(mb, cx - 0.5, cx + 0.5, 3.06, 3.08, 4.2, 5.2, GOLD_L, skip=("-y", "-z"))
    # The back wall of the bay, draped in purple with gold seams.
    F.b2(mb, -B, B, -5, -4, 5.0, 13.0, DARK, skip=("-z", "+z", "+x", "-x", "-y"))
    n = 10
    w = 2 * B / n
    for i in range(n):
        x0 = -B + i * w
        mb.face([(x0, -3.96, 5.03), (x0 + w, -3.96, 5.03), (x0 + w, -3.96, 12.98), (x0, -3.96, 12.98)], PURPLE if i % 2 else PURPLE_D, hint=(0, 1, 0))
        F.b2(mb, x0 + w - 0.06, x0 + w + 0.06, -3.96, -3.92, 5.03, 12.98, GOLD_D, skip=("-y", "-z", "+z"))
    # The balcony in front: its floor, its bowed front down to the wall top, a gold rail.
    F.b2(mb, -B, B, 3.0, 4.9, 3.6, 5.0, CRIMSON, skip=("-y",), top=RED, bot=TRAV_D)
    F.b2(mb, -B, B, 4.6, 4.9, 5.0, 6.15, MARBLE, skip=("-z",), top=GOLD)
    for s in (-1, 1):
        a, b = sorted((s * (B - 0.3), s * B))
        F.b2(mb, a, b, 3.0, 4.6, 5.0, 6.15, MARBLE, skip=("-z", "+y", "-y"), top=GOLD)
    # Gold plaques along the balcony's front (the middle one wider), the box's front at y = 5.
    for i in range(-5, 6):
        x = i * 2.0
        hw = 1.0 if i == 0 else 0.42
        F.b2(mb, x - hw, x + hw, 4.9, 5.0, 4.0, 4.8, GOLD_L if i == 0 else GOLD, skip=("-y",))
    # The columns.
    for x in (-10.0, -6.0, -2.0, 2.0, 6.0, 10.0):
        F.b2(mb, x - 0.62, x + 0.62, 1.6, 2.84, 5.0, 5.4, TRAV_M, skip=("-z",))
        F.cyl(mb, x, 2.22, 5.4, 12.1, 0.46, 0.38, 8, MARBLE, rot=math.pi / 8, bottom=False)
        F.b2(mb, x - 0.62, x + 0.62, 1.6, 2.84, 12.1, 13.0, GOLD, skip=("+z",), bot=GOLD_D)
    # The entablature and the pediment.
    F.b2(mb, -W, W, -5, 3.6, 13.0, 14.0, MARBLE, top=TRAV_M, bot=TRAV_D, skip=("-y",))
    F.b2(mb, -W, W, 3.6, 3.75, 13.25, 13.75, GOLD, skip=("-y",))
    P = 13.0
    for (y, h) in ((3.4, (0, 1, 0)), (-5.0, (0, -1, 0))):
        mb.face([(-P, y, 14.0), (P, y, 14.0), (0, y, 16.0)], MARBLE if y > 0 else TRAV_D, hint=h)
    for s in (-1, 1):
        mb.face([(s * P, -5.0, 14.0), (s * P, 3.6, 14.0), (0, 3.6, 16.05), (0, -5.0, 16.05)], RED, hint=(s * 0.15, 0, 1))
    # What the pediment holds: a gold relief in the triangle, an eagle on the peak (the map's highest point).
    mb.face([(-4.0, 3.42, 14.15), (4.0, 3.42, 14.15), (0, 3.42, 15.4)], GOLD, hint=(0, 1, 0))
    eagle(mb, 0.0, 0.0, 15.9)
    # The court in the bay: the throne on a dais, the emperor, two guards, the senators.
    F.b2(mb, -3.2, 3.2, -3.6, 0.5, 5.0, 5.5, GOLD_D, skip=("-z",), top=PURPLE)
    F.b2(mb, -1.1, 1.1, -2.2, -1.0, 5.5, 6.25, GOLD, skip=("-z",))
    F.b2(mb, -1.1, 1.1, -2.6, -2.2, 5.5, 8.4, GOLD, skip=("-z",), top=GOLD_L)
    person(mb, 0.0, -1.5, 6.25, CREAM, sash=PURPLE, laurel=True)
    for s in (-1, 1):
        person(mb, s * 4.2, -2.0, 5.0, RED, scale=1.15)
        F.cyl(mb, s * 4.75, -2.0, 5.0, 8.5, 0.05, 0.05, 5, GOLD_D, bottom=False, top=GOLD_L)
        for k in range(3):
            person(mb, s * (6.4 + k * 1.5), -2.4 + 0.4 * (k % 2), 5.0, TOGAS[k], scale=1.0)


# ====================================================================== GATE 20 x 10 x 15 (front +Y): the triumphal gate at each end of the long axis
def gate(mb):
    W = 10.0
    yf = 4.4
    # Solid: the opening is a recess with red doors.
    arch_face(mb, yf, 1, -W, W, 0.0, 12.5, 0.0, 4.6, 6.4, TRAV_M, n=8)
    arch_reveal(mb, yf, 2.8, 1, 0.0, 4.6, 0.0, 6.4, TRAV_DD, n=8)
    n = 8
    w = 9.2 / n
    for i in range(n):
        x0 = -4.6 + i * w
        mb.face([(x0, 2.8, 0), (x0 + w, 2.8, 0), (x0 + w, 2.8, 11.1), (x0, 2.8, 11.1)], RED if i % 2 else CRIMSON, hint=(0, 1, 0))
    for z in (4.2, 6.4, 8.6):
        F.b2(mb, -4.6, 4.6, 2.8, 2.9, z - 0.1, z + 0.1, GOLD_D, skip=("-y", "+x", "-x"))
    F.b2(mb, -0.08, 0.08, 2.8, 2.86, 0.0, 10.8, BLACK, skip=("-y", "-z"))
    # Pilasters either side and the outer columns.
    for x in (-8.2, -5.6, 5.6, 8.2):
        F.b2(mb, x - 0.45, x + 0.45, yf, 5.0, 0.0, 12.5, MARBLE, skip=("-y", "-z"), top=GOLD)
    # Niches with shields between them.
    for x in (-6.9,  6.9):
        F.cylY(mb, x, 8.5, yf - 0.02, yf + 0.08, 0.72, 10, GOLD_D, cap=GOLD)
    # The entablature, the attic plate and the battlements.
    F.b2(mb, -W, W, 3.0, 5.0, 12.5, 13.0, MARBLE, skip=("-y",), bot=TRAV_D, top=TRAV_M)
    F.b2(mb, -W, W, 3.0, 4.6, 13.0, 15.0, TRAV, skip=("-y", "-z"), top=TRAV_M)
    F.b2(mb, -5.0, 5.0, 4.6, 4.66, 13.2, 14.6, GOLD, skip=("-y", "-z"))
    F.b2(mb, -4.6, 4.6, 4.66, 4.7, 13.5, 14.3, CRIMSON, skip=("-y", "-z"))
    # The solid behind (seen from over the stands only): roof and flanks.
    mb.face([(-W, -5, 15), (W, -5, 15), (W, 3.0, 15), (-W, 3.0, 15)], TRAV_D, hint=(0, 0, 1))
    mb.face([(-W, -5, 0), (W, -5, 0), (W, -5, 15), (-W, -5, 15)], TRAV_D, hint=(0, -1, 0))
    for s in (-1, 1):
        mb.face([(s * W, -5, 0), (s * W, yf, 0), (s * W, yf, 12.5), (s * W, -5, 12.5)], TRAV_M, hint=(s, 0, 0))
        mb.face([(s * W, -5, 12.5), (s * W, 3.0, 12.5), (s * W, 3.0, 15), (s * W, -5, 15)], TRAV_M, hint=(s, 0, 0))


# ====================================================================== BANNER 2.4 x 0.24 x 7.2: hangs from a yard, both faces alike
def banner(mb, cloth, dark):
    F.b2(mb, -1.2, 1.2, -0.12, 0.12, 6.96, 7.2, GOLD_D, top=GOLD)
    W = 1.0
    t0, t1, t2 = 0.02, 0.035, 0.05
    for sgn in (-1, 1):
        h = (0, sgn, 0)
        y = sgn * t0
        # The cloth with a swallow tail: a body and two points.
        mb.face([(-W, y, 1.1), (W, y, 1.1), (W, y, 6.96), (-W, y, 6.96)], cloth, hint=h)
        mb.face([(-W, y, 0.0), (0.0, y, 1.1), (-W, y, 1.1)], dark, hint=h)
        mb.face([(W, y, 0.0), (W, y, 1.1), (0.0, y, 1.1)], dark, hint=h)
        # Gold trim near top and tail.
        yt = sgn * t1
        for z0, z1 in ((6.3, 6.5), (1.3, 1.45)):
            mb.face([(-W, yt, z0), (W, yt, z0), (W, yt, z1), (-W, yt, z1)], GOLD, hint=h)
        # The laurel ring and an eagle's lozenge in it.
        ye = sgn * t2
        n = 12
        cz = 4.0
        for i in range(n):
            a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
            mb.face([(0.72 * math.cos(a0), ye, cz + 0.72 * math.sin(a0)), (0.72 * math.cos(a1), ye, cz + 0.72 * math.sin(a1)),
                     (0.56 * math.cos(a1), ye, cz + 0.56 * math.sin(a1)), (0.56 * math.cos(a0), ye, cz + 0.56 * math.sin(a0))], GOLD_L if i % 2 else GOLD, hint=h)
        mb.face([(0, ye, cz - 0.42), (0.26, ye, cz), (0, ye, cz + 0.42), (-0.26, ye, cz)], GOLD_L, hint=h)
        for s in (-1, 1):
            mb.face([(s * 0.3, ye, cz - 0.1), (s * 0.5, ye, cz - 0.02), (s * 0.5, ye, cz + 0.2), (s * 0.3, ye, cz + 0.16)], GOLD, hint=h)
    # Its edges.
    for s in (-1, 1):
        mb.face([(s * W, -t0, 1.1), (s * W, t0, 1.1), (s * W, t0, 6.96), (s * W, -t0, 6.96)], dark, hint=(s, 0, 0))


def banner_red(mb):
    banner(mb, RED, CRIMSON)


def banner_purple(mb):
    banner(mb, PURPLE, PURPLE_D)


# ====================================================================== CYPRESS 4 x 4 x 14: the far Roman hills (looks only)
def cypress(mb):
    F.cyl(mb, 0, 0, 0.0, 2.2, 0.4, 0.3, 6, BARK, bottom=False, top=BARK)
    F.cyl(mb, 0, 0, 1.2, 6.0, 1.6, 2.0, 8, LEAF[0], bcol=LEAF[0])
    F.cyl(mb, 0, 0, 6.0, 10.5, 2.0, 1.2, 8, LEAF[1], bottom=False, top=LEAF[1])
    F.cyl(mb, 0, 0, 10.5, 14.0, 1.2, 0.0, 8, LEAF[2], bottom=False)


PARTS = [
    ("DerbyColosseumFloor", floor, (130, 98, 1)),
    ("DerbyColosseumWall", wall, (10, 1.4, 3.5)),
    ("DerbyColosseumSpina", spina, (10, 2.6, 1.4)),
    ("DerbyColosseumStatue", statue, (2.2, 2, 5.6)),
    ("DerbyColosseumObelisk", obelisk, (1.8, 1.8, 9)),
    ("DerbyColosseumPier", pier, (1.7, 1.7, 5.4)),
    ("DerbyColosseumLift", lift, (6, 6, 1.5)),
    ("DerbyColosseumHatch", hatch, (6.7, 6.7, 0.08)),
    ("DerbyColosseumDrum", drum, (2.2, 2.2, 1.6)),
    ("DerbyColosseumChariot", chariot, (2.4, 3.6, 1.8)),
    ("DerbyColosseumStand", stand, (16, 16, 13.6)),
    ("DerbyColosseumCrowd", crowd, (16, 0.6, 2.0)),
    ("DerbyColosseumRim", rim, (18, 3, 22)),
    ("DerbyColosseumAwning", awning, (18, 10, 3.5)),
    ("DerbyColosseumEmperor", emperor, (36, 10, 17)),
    ("DerbyColosseumGate", gate, (20, 10, 15)),
    ("DerbyColosseumBanner", banner_red, (2.4, 0.24, 7.2)),
    ("DerbyColosseumBannerPurple", banner_purple, (2.4, 0.24, 7.2)),
    ("DerbyColosseumCypress", cypress, (4, 4, 14)),
]
TRI_MAX = {"DerbyColosseumFloor": 9000, "DerbyColosseumWall": 2500, "DerbyColosseumSpina": 2500, "DerbyColosseumStand": 2500,
           "DerbyColosseumRim": 2500, "DerbyColosseumEmperor": 6000, "DerbyColosseumGate": 2500}


def main():
    A.new_scene()
    objs = []
    for key, fn, dims in PARTS:
        mb = A.MB()
        fn(mb)
        ob = mb.build(key)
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
        rep.append({"key": key, "dims": list(dims), "raw": [round(v, 3) for v in raw],
                    "dev_pct": [round((raw[i] / dims[i] - 1) * 100, 2) for i in range(3)],
                    "tris": tris, "tris_ok": tris <= TRI_MAX.get(key, 1500), "uv_in_cells": uv_ok})
    with open(OUT_REPORT, "w", encoding="utf-8") as fh:
        json.dump({"parts": rep}, fh, indent=1)
    for r in rep:
        print("DC_PART", r["key"], r["dev_pct"], r["tris"], r["tris_ok"], r["uv_in_cells"])


if __name__ == "__main__":
    main()
