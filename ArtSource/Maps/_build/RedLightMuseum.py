# -*- coding: utf-8 -*-
# KIRMIZI IŞIK map 4 - "Gece Müzesi" (docs/MapPlan.md 3.10.4): a natural history museum at night. Three parallel gallery
# corridors (dinosaurs / space / Egypt) split by walls with doorways, rejoining at every checkpoint hall; marble floors,
# moonlight through real holes in the roof, a giant night guard whose flashlight sweeps on red.
# Usage: blender -b --factory-startup --python ArtSource/Maps/_build/RedLightMuseum.py
# Out:   Assets/_Game/Art/Resources/Party/RedLightMuseum*.fbx, ArtSource/Maps/RedLightMuseum.blend, ArtSource/Maps/_build/RedLightMuseum_report.json
# Sizes are (X, Y, Z) = Unity box (x, z, y). A model's front is Blender +Y (ArenaKit turns it to the box's +Z), its +X
# stays the box's +X. RedLightMuseumArena.cs places these: keep the sizes in step with its constants.
import bpy, math, os, sys, json

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402

A = F.A
TAU = 2 * math.pi

MARBLE = "#EDEDEB"
MARBLE2 = "#D9D9D3"
MARBLE3 = "#B8B5AD"
INLAY = "#45454A"
INLAY2 = "#7A2024"
PLASTER = "#CFC8B6"
PLASTER2 = "#B5A784"
CORNICE = "#D8D1BE"
OAK = "#45331F"
OAK2 = "#5E4A36"
GILT = "#B58A20"
GOLD = "#E0B030"
GLASS = "#3B4F60"
LAMP = "#FFE27A"
LAMP2 = "#FFF2BF"
BONE = "#D9C79E"
BONE2 = "#B5A784"
IRON = "#3A3C41"
VELVET = "#A82A22"
NAVY = "#172438"
SHIRT = "#2F4468"
SKIN = "#FADBBD"
BLACK = "#121214"
TEAL = "#58A6B8"
TERRA = "#C46A45"
SAND = "#D9C79E"
ROCKET = "#F2F2F7"
RED = "#CC1F1A"
ROOF = "#33373D"


def rects(mb, x0, x1, y0, y1, z, nx, ny, colour):
    """A flat top cut into tiles side by side in one plane (nothing overlaps). colour(i, j) gives each tile's colour."""
    for i in range(nx):
        for j in range(ny):
            xa, xb = x0 + (x1 - x0) * i / nx, x0 + (x1 - x0) * (i + 1) / nx
            ya, yb = y0 + (y1 - y0) * j / ny, y0 + (y1 - y0) * (j + 1) / ny
            mb.face([(xa, ya, z), (xb, ya, z), (xb, yb, z), (xa, yb, z)], colour(i, j), hint=(0, 0, 1))


def sides(mb, x0, x1, y0, y1, z0, z1, col):
    """The four sides of a slab, no top or bottom."""
    F.b2(mb, x0, x1, y0, y1, z0, z1, col, skip=("+z", "-z"))


# ---------------------------------------------------------------- floors
def floor(mb):
    # 41.4 x 20 x 0.4: checker marble with a dark border strip across each end, the piece's top at 0.4.
    X, Y, Z = 20.7, 10.0, 0.4
    sides(mb, -X, X, -Y, Y, 0, Z, INLAY)
    rects(mb, -X, X, -Y, -Y + 0.5, Z, 1, 1, lambda i, j: INLAY)
    rects(mb, -X, X, Y - 0.5, Y, Z, 1, 1, lambda i, j: INLAY)
    rects(mb, -X, X, -Y + 0.5, -Y + 1.0, Z, 1, 1, lambda i, j: MARBLE3)
    rects(mb, -X, X, Y - 1.0, Y - 0.5, Z, 1, 1, lambda i, j: MARBLE3)
    rects(mb, -X, X, -Y + 1.0, Y - 1.0, Z, 18, 8, lambda i, j: MARBLE if (i + j) % 2 == 0 else MARBLE2)


def hall_floor(mb):
    # 41.4 x 41.4 x 0.4: a marble rosette in a square of tiles, the mark of a checkpoint hall.
    X, Z = 20.7, 0.4
    sides(mb, -X, X, -X, X, 0, Z, INLAY)
    S = 13.0  # half the rosette's square
    # the tiled ring round the square, four strips
    rects(mb, -X, X, S, X, Z, 16, 3, lambda i, j: MARBLE if (i + j) % 2 == 0 else MARBLE2)
    rects(mb, -X, X, -X, -S, Z, 16, 3, lambda i, j: MARBLE if (i + j) % 2 == 0 else MARBLE2)
    rects(mb, -X, -S, -S, S, Z, 3, 10, lambda i, j: MARBLE if (i + j) % 2 == 0 else MARBLE2)
    rects(mb, S, X, -S, S, Z, 3, 10, lambda i, j: MARBLE if (i + j) % 2 == 0 else MARBLE2)
    # the rosette: 16 sectors from the middle out to the square's edge (rays through its corners)
    n = 16
    radii = (4.0, 7.5, 10.5)
    def ray(k, r):
        a = TAU * k / n
        return (r * math.cos(a), r * math.sin(a), Z)
    def edge(k):
        a = TAU * k / n
        c, s = math.cos(a), math.sin(a)
        d = S / max(abs(c), abs(s))
        return (d * c, d * s, Z)
    for k in range(n):
        odd = k % 2
        mb.face([(0, 0, Z), ray(k, radii[0]), ray(k + 1, radii[0])], INLAY2 if odd else GILT, hint=(0, 0, 1))
        mb.face([ray(k, radii[0]), ray(k, radii[1]), ray(k + 1, radii[1]), ray(k + 1, radii[0])], MARBLE if odd else INLAY, hint=(0, 0, 1))
        mb.face([ray(k, radii[1]), ray(k, radii[2]), ray(k + 1, radii[2]), ray(k + 1, radii[1])], INLAY if odd else MARBLE2, hint=(0, 0, 1))
        mb.face([ray(k, radii[2]), edge(k), edge(k + 1), ray(k + 1, radii[2])], MARBLE3, hint=(0, 0, 1))


# ---------------------------------------------------------------- walls
def proud(mb, sign, y0, y1, z0, z1, d0, d1, col):
    """A panel on one face of a wall along Y. sign: which face (+1 +x, -1 -x); d0..d1: distance from the wall's middle."""
    if sign > 0:
        F.b2(mb, d0, d1, y0, y1, z0, z1, col, skip=("-x",))
    else:
        F.b2(mb, -d1, -d0, y0, y1, z0, z1, col, skip=("+x",))


def picture(mb, sign, y, z0, z1, w, canvas):
    """A framed painting: a gilt frame on the wall, its canvas in bands (bottom to top) a little prouder."""
    proud(mb, sign, y - w / 2, y + w / 2, z0, z1, 0.5, 0.54, GILT)
    n = len(canvas)
    for i, col in enumerate(canvas):
        za = z0 + 0.1 + (z1 - z0 - 0.2) * i / n
        zb = z0 + 0.1 + (z1 - z0 - 0.2) * (i + 1) / n
        proud(mb, sign, y - w / 2 + 0.1, y + w / 2 - 0.1, za, zb, 0.54, 0.56, col)


def sconce(mb, sign, y, z):
    proud(mb, sign, y - 0.14, y + 0.14, z - 0.2, z + 0.1, 0.5, 0.54, GILT)
    proud(mb, sign, y - 0.2, y + 0.2, z + 0.1, z + 0.42, 0.5, 0.58, LAMP)


def wall_base(mb, Y, z_top):
    """The core with oak wainscot and moulding on both faces, up to z_top. Its ends are capped."""
    F.b2(mb, -0.5, 0.5, -Y, Y, 0, z_top, PLASTER, skip=("-z", "+z"))
    for s in (1, -1):
        proud(mb, s, -Y, Y, 0, 1.3, 0.5, 0.55, OAK2)
        proud(mb, s, -Y, Y, 0, 0.25, 0.55, 0.6, OAK)
        proud(mb, s, -Y, Y, 1.3, 1.42, 0.5, 0.6, OAK)


def wall(mb):
    # 1.2 x 10 x 5: the corridor dividers, the same on both faces.
    Y = 5.0
    wall_base(mb, Y, 4.7)
    F.b2(mb, -0.6, 0.6, -Y, Y, 4.7, 5.0, CORNICE)
    for s in (1, -1):
        picture(mb, s, -2.3, 2.1, 3.7, 2.4, ("#5F7A6B", "#9DB08A", "#2F4468"))
        picture(mb, s, 2.3, 2.1, 3.7, 2.4, ("#C46A45", "#D9C79E", "#1A2E4D"))
        sconce(mb, s, 0.0, 3.3)
        sconce(mb, s, -4.6, 3.3)


def wall_tall(mb):
    # 1.2 x 20 x 14.3: the outer wall, up past the roof's top; pilasters and tall blind windows with moon glass.
    Y = 10.0
    wall_base(mb, Y, 13.2)
    F.b2(mb, -0.6, 0.6, -Y, Y, 13.2, 14.3, ROOF)
    for s in (1, -1):
        proud(mb, s, -Y, Y, 4.9, 5.2, 0.5, 0.6, CORNICE)
        proud(mb, s, -Y, Y, 12.4, 12.9, 0.5, 0.6, CORNICE)
        for y in (-10.0, 0.0):
            proud(mb, s, y, y + 0.9, 1.42, 4.9, 0.5, 0.56, PLASTER2)
            proud(mb, s, y, y + 0.9, 5.2, 12.4, 0.5, 0.56, PLASTER2)
        for yc in (-5.0, 5.0):
            # a tall window: frame, moon glass in rows, a lit bar along the sill, a round head in steps
            proud(mb, s, yc - 2.2, yc + 2.2, 5.7, 10.9, 0.5, 0.53, CORNICE)
            proud(mb, s, yc - 1.5, yc + 1.5, 10.9, 11.4, 0.5, 0.53, CORNICE)
            proud(mb, s, yc - 1.9, yc + 1.9, 6.0, 10.7, 0.53, 0.55, GLASS)
            proud(mb, s, yc - 1.2, yc + 1.2, 10.7, 11.2, 0.53, 0.55, GLASS)
            proud(mb, s, yc - 0.04, yc + 0.04, 6.0, 11.2, 0.55, 0.575, BLACK)
            for z in (7.5, 9.0, 10.5):
                proud(mb, s, yc - 1.9, yc + 1.9, z - 0.04, z + 0.04, 0.55, 0.568, BLACK)
            proud(mb, s, yc - 2.3, yc + 2.3, 5.5, 5.7, 0.5, 0.6, LAMP2)
            picture(mb, s, yc, 2.1, 4.0, 3.6, ("#4A4034", "#8A8A4A", "#3D5485"))
            sconce(mb, s, yc + 2.9, 3.4)


def doorway(mb):
    # 1.2 x 10 x 5: a piece of divider with an 8 m opening: two 1 m jambs, a lintel with a gilt keystone.
    Y, O = 5.0, 4.0
    for s in (1, -1):
        y0, y1 = (O, Y) if s > 0 else (-Y, -O)
        F.b2(mb, -0.5, 0.5, y0, y1, 0, 4.0, PLASTER, skip=("-z", "+z"))
        for f in (1, -1):
            proud(mb, f, y0, y1, 0, 1.3, 0.5, 0.55, OAK2)
            proud(mb, f, y0, y1, 0, 0.25, 0.55, 0.6, OAK)
            proud(mb, f, y0, y1, 1.3, 1.42, 0.5, 0.6, OAK)
        # a slanted corner bracket under the lintel, for the arch
        yi = s * O
        yo = s * (O - 1.2)
        for x, h in ((0.5, (1, 0, 0)), (-0.5, (-1, 0, 0))):
            mb.face([(x, yi, 3.0), (x, yi, 4.0), (x, yo, 4.0)], CORNICE, hint=h)
        mb.face([(-0.5, yi, 3.0), (0.5, yi, 3.0), (0.5, yo, 4.0), (-0.5, yo, 4.0)], CORNICE, hint=(0, -s, -1))
    F.b2(mb, -0.5, 0.5, -Y, Y, 4.0, 4.7, PLASTER)
    F.b2(mb, -0.6, 0.6, -Y, Y, 4.7, 5.0, CORNICE)
    for f in (1, -1):
        proud(mb, f, -0.5, 0.5, 4.0, 4.7, 0.5, 0.58, GILT)


# ---------------------------------------------------------------- roofs
def slab_with_holes(mb, X, Y, z0, z1, holes, ctop, cbot, cwell):
    """A slab with rectangular holes right through it (x0, x1, y0, y1): cut into cells, wells round the holes."""
    xs = sorted({-X, X} | {h[0] for h in holes} | {h[1] for h in holes})
    ys = sorted({-Y, Y} | {h[2] for h in holes} | {h[3] for h in holes})
    for i in range(len(xs) - 1):
        for j in range(len(ys) - 1):
            cx, cy = (xs[i] + xs[i + 1]) / 2, (ys[j] + ys[j + 1]) / 2
            if any(h[0] < cx < h[1] and h[2] < cy < h[3] for h in holes):
                continue
            a, b, c, d = xs[i], xs[i + 1], ys[j], ys[j + 1]
            mb.face([(a, c, z1), (b, c, z1), (b, d, z1), (a, d, z1)], ctop, hint=(0, 0, 1))
            mb.face([(a, c, z0), (b, c, z0), (b, d, z0), (a, d, z0)], cbot, hint=(0, 0, -1))
    sides(mb, -X, X, -Y, Y, z0, z1, ctop)
    for x0, x1, y0, y1 in holes:
        mb.face([(x0, y0, z0), (x0, y1, z0), (x0, y1, z1), (x0, y0, z1)], cwell, hint=(1, 0, 0))
        mb.face([(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)], cwell, hint=(-1, 0, 0))
        mb.face([(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)], cwell, hint=(0, 1, 0))
        mb.face([(x0, y1, z0), (x1, y1, z0), (x1, y1, z1), (x0, y1, z1)], cwell, hint=(0, -1, 0))


def mullions(mb, x0, x1, y0, y1, z0, z1, nx, ny):
    """Iron bars across a hole: the moon's shadow on the floor shows them."""
    for i in range(1, nx):
        x = x0 + (x1 - x0) * i / nx
        F.b2(mb, x - 0.1, x + 0.1, y0, y1, z0, z1, IRON, skip=("+y", "-y"))
    for j in range(1, ny):
        y = y0 + (y1 - y0) * j / ny
        F.b2(mb, x0, x1, y - 0.07, y + 0.07, z0 + 0.1, z1 - 0.1, IRON, skip=("+x", "-x"))


def roof(mb):
    # 41.4 x 20 x 1: one skylight over each corridor (RedLightMuseumArena.cs: SkylightHalf). Coffer beams under it.
    X, Y, zb = 20.7, 10.0, 0.25
    holes = [(c - 4.0, c + 4.0, -6.0, 6.0) for c in (-14.1, 0.0, 14.1)]
    slab_with_holes(mb, X, Y, zb, 1.0, holes, ROOF, CORNICE, OAK2)
    for h in holes:
        mullions(mb, h[0], h[1], h[2], h[3], zb, 1.0, 3, 4)
    for x in (-7.05, 7.05):
        F.b2(mb, x - 0.45, x + 0.45, -Y, Y, 0.0, zb, OAK, skip=("+z",))
    for x in (-20.2, 20.2):
        F.b2(mb, x - 0.5, x + 0.5, -Y, Y, 0.0, zb, OAK, skip=("+z",))
    for y in (-8.0, 8.0):
        F.b2(mb, -X + 1.0, X - 1.0, y - 0.4, y + 0.4, 0.05, zb, OAK2, skip=("+z",))


def hall_roof(mb):
    # 41.4 x 41.4 x 1: a great square lantern over a checkpoint hall, small lights in the corners (SkylightHall).
    X, zb = 20.7, 0.25
    c = 13.0
    holes = [(-8.0, 8.0, -8.0, 8.0), (-c - 3, -c + 3, -c - 3, -c + 3), (c - 3, c + 3, -c - 3, -c + 3),
             (-c - 3, -c + 3, c - 3, c + 3), (c - 3, c + 3, c - 3, c + 3)]
    slab_with_holes(mb, X, X, zb, 1.0, holes, ROOF, CORNICE, OAK2)
    mullions(mb, -8, 8, -8, 8, zb, 1.0, 4, 4)
    for h in holes[1:]:
        mullions(mb, h[0], h[1], h[2], h[3], zb, 1.0, 2, 2)
    for x in (-20.2, 20.2):
        F.b2(mb, x - 0.5, x + 0.5, -X, X, 0.0, zb, OAK, skip=("+z",))
    for x in (-9.0, 9.0):
        F.b2(mb, x - 0.4, x + 0.4, -X, X, 0.0, zb, GILT, skip=("+z",))
    for y in (-9.0, 9.0):
        F.b2(mb, -X + 1.0, X - 1.0, y - 0.4, y + 0.4, 0.05, zb, GILT, skip=("+z",))


# ---------------------------------------------------------------- props
def pillar(mb):
    # 1.8 x 1.8 x 13.1: a marble column up into the roof (its underside at 13; the top 10 cm is inside the slab).
    F.b2(mb, -0.9, 0.9, -0.9, 0.9, 0, 0.5, MARBLE3, skip=("-z",))
    F.cyl(mb, 0, 0, 0.5, 0.8, 0.82, 0.72, 16, CORNICE, bottom=False)
    n = 8
    top = 11.5
    for i in range(n):
        za, zb = 0.8 + (top - 0.8) * i / n, 0.8 + (top - 0.8) * (i + 1) / n
        ra, rb = 0.62 - 0.09 * i / n, 0.62 - 0.09 * (i + 1) / n
        F.cyl(mb, 0, 0, za, zb, ra, rb, 16, MARBLE if i % 2 == 0 else MARBLE2, bottom=False)
    F.cyl(mb, 0, 0, top, top + 0.7, 0.53, 0.78, 16, GILT, bottom=False)
    F.b2(mb, -0.9, 0.9, -0.9, 0.9, top + 0.7, 13.1, CORNICE, skip=("+z",))


def egypt_column(mb):
    # 1.8 x 1.8 x 8: a lotus column in painted bands.
    F.cyl(mb, 0, 0, 0, 0.35, 0.9, 0.82, 12, SAND, bottom=False)
    z = 0.35
    bands = [(0.6, SAND), (0.25, TEAL), (0.9, SAND), (0.25, TERRA), (1.2, SAND), (0.25, GOLD), (1.5, SAND), (0.25, TEAL), (0.8, SAND)]
    for i, (h, c) in enumerate(bands):
        ra = 0.72 - 0.015 * i
        F.cyl(mb, 0, 0, z, z + h, ra, ra - 0.015, 12, c, bottom=False)
        z += h
    F.cyl(mb, 0, 0, z, z + 0.7, 0.58, 0.9, 12, TEAL, bottom=False)
    F.cyl(mb, 0, 0, z + 0.7, 8.0, 0.9, 0.82, 12, GOLD, bottom=False)


def obelisk(mb):
    # 2.4 x 2.4 x 9: on a stepped base, gilt tip.
    F.b2(mb, -1.2, 1.2, -1.2, 1.2, 0, 0.5, "#8A8270", skip=("-z",))
    F.b2(mb, -0.95, 0.95, -0.95, 0.95, 0.5, 0.9, "#A89F8C", skip=("-z",))
    z, r = 0.9, 0.98
    rows = 8
    for i in range(rows):
        h = 7.0 / rows
        F.cyl(mb, 0, 0, z, z + h, r, r - 0.06, 4, "#B5AD98" if i % 2 == 0 else "#A89F8C", rot=math.pi / 4, bottom=False)
        z += h
        r -= 0.06
    F.cyl(mb, 0, 0, z, 9.0, r, 0.02, 4, GOLD, rot=math.pi / 4, bottom=False)


def ellipse(rx, ry, n=8):
    return [(rx * math.cos(TAU * i / n), ry * math.sin(TAU * i / n)) for i in range(n)]


def sarcophagus(mb):
    # 1.6 x 1 x 3.6: a standing mummy case, gold and blue, its face to +Y.
    F.b2(mb, -0.8, 0.8, -0.5, 0.5, 0, 0.2, INLAY, skip=("-z",))
    bands = [(0.2, 0.55, "#1F47B8"), (0.55, 0.9, GOLD), (0.9, 1.2, "#1F47B8"), (1.2, 1.6, GOLD), (1.6, 1.85, "#1F47B8"), (1.85, 2.4, GOLD)]
    for z0, z1, c in bands:
        F.pprism(mb, ellipse(0.6, 0.38), z0, z1, c, bottom=False)
    F.pprism(mb, ellipse(0.74, 0.42), 2.4, 3.0, "#1F47B8", bottom=False)
    F.pprism(mb, ellipse(0.5, 0.42), 3.0, 3.6, "#1F47B8", bottom=False)
    F.b2(mb, -0.3, 0.3, 0.38, 0.5, 2.5, 3.2, GOLD, skip=("-y",))
    F.b2(mb, -0.18, -0.06, 0.5, 0.52, 2.95, 3.03, BLACK, skip=("-y",))
    F.b2(mb, 0.06, 0.18, 0.5, 0.52, 2.95, 3.03, BLACK, skip=("-y",))


def case(mb, exhibit):
    # 3 x 2 x 1.5: an oak cabinet, brass frame, lit lid; the sides are open so the exhibit shows.
    X, Y = 1.5, 1.0
    F.b2(mb, -X, X, -Y, Y, 0, 0.7, OAK, skip=("-z", "+z"))
    F.b2(mb, -X, X, -Y, Y, 0.7, 0.72, INLAY2, skip=("-z",))
    for (x, y) in ((-1, -1), (1, -1), (-1, 1), (1, 1)):
        px, py = x * (X - 0.05), y * (Y - 0.05)
        F.b2(mb, px - 0.05, px + 0.05, py - 0.05, py + 0.05, 0.72, 1.4, GILT, skip=("-z", "+z"))
    F.b2(mb, -X, X, -Y, Y, 1.4, 1.46, GILT)
    F.b2(mb, -X + 0.1, X - 0.1, -Y + 0.1, Y - 0.1, 1.46, 1.5, GLASS, skip=("-z",))
    F.b2(mb, -0.8, 0.8, -0.12, 0.12, 1.33, 1.4, LAMP2, skip=("+z",))
    exhibit(mb)


def ex_mask(mb):
    z = 0.72
    F.b2(mb, -0.28, 0.28, -0.2, 0.2, z, z + 0.08, INLAY, skip=("-z",))
    F.pprism(mb, ellipse(0.26, 0.2), z + 0.08, z + 0.34, GOLD, bottom=False)
    F.pprism(mb, ellipse(0.36, 0.22), z + 0.34, z + 0.58, "#1F47B8", bottom=False)
    F.pprism(mb, ellipse(0.2, 0.2), z + 0.58, z + 0.62, GOLD, bottom=False)


def ex_fossil(mb):
    z = 0.72
    F.b2(mb, -0.7, 0.7, -0.45, 0.45, z, z + 0.05, "#8A8270", skip=("-z",))
    for i in range(6):
        y = -0.3 + i * 0.12
        F.beam(mb, (-0.3, y, z + 0.09), (0.3, y, z + 0.09), 0.05, BONE)
    F.beam(mb, (-0.6, 0, z + 0.14), (0.6, 0, z + 0.14), 0.09, BONE2)
    F.cyl(mb, 0.72, 0, z + 0.05, z + 0.3, 0.2, 0.12, 6, BONE, bottom=False)


def ex_moonrock(mb):
    z = 0.72
    F.cyl(mb, 0, 0, z, z + 0.14, 0.4, 0.4, 8, IRON, bottom=False)
    F.cyl(mb, 0, 0, z + 0.14, z + 0.4, 0.28, 0.36, 5, "#8D8478", bottom=False)
    F.cyl(mb, 0, 0, z + 0.4, z + 0.56, 0.36, 0.14, 5, "#7D746A", rot=0.5, bottom=False)


def case_mask(mb):
    case(mb, ex_mask)


def case_fossil(mb):
    case(mb, ex_fossil)


def case_moon(mb):
    case(mb, ex_moonrock)


def rope(mb):
    # 0.5 x 8 x 1.1: brass posts, red velvet rope sagging between them. Along Y; RedLightMuseumArena.cs stretches it.
    posts = [-3.75, -1.875, 0.0, 1.875, 3.75]
    for y in posts:
        F.cyl(mb, 0, y, 0, 0.06, 0.25, 0.25, 6, GILT, bottom=False)
        F.cyl(mb, 0, y, 0.06, 0.98, 0.05, 0.05, 6, GILT, bottom=False)
        F.cyl(mb, 0, y, 0.98, 1.1, 0.09, 0.05, 6, GOLD, bottom=False)
    seg = 3
    for k in range(len(posts) - 1):
        a, b = posts[k], posts[k + 1]
        for i in range(seg):
            ta, tb = i / seg, (i + 1) / seg
            sag = lambda t: 0.95 - 0.22 * 4 * t * (1 - t)
            F.beam(mb, (0, a + (b - a) * ta, sag(ta)), (0, a + (b - a) * tb, sag(tb)), 0.07 + 0.006 * ((k * seg + i) % 2), VELVET)
    # the ends reach the box's ends: small end caps on the outer posts
    F.b2(mb, -0.05, 0.05, -4.0, -3.75, 0.86, 0.94, GILT)
    F.b2(mb, -0.05, 0.05, 3.75, 4.0, 0.86, 0.94, GILT)


def skeleton(mb):
    # 6 x 20 x 9: a T. rex on a plinth (19 x 4.6 on the floor; RedLightMuseumArena.cs: its collider), head turned to -X
    # and tail swung to +X, both above a car's roof. Its front is +Y (the head).
    F.b2(mb, -2.3, 2.3, -9.0, 9.0, 0, 0.45, INLAY, skip=("-z",))
    F.b2(mb, -2.1, 2.1, -8.8, 8.8, 0.45, 0.6, "#8A8270", skip=("-z",))
    F.b2(mb, -1.1, 1.1, 8.8, 9.0 + 0.04, 0.12, 0.42, GILT, skip=("-y",))  # the plaque on the plinth's front
    # the spine, tail tip to neck
    spine = [(3.0, -10.0, 3.1), (2.4, -8.6, 3.5), (1.2, -7.0, 4.1), (0.2, -5.2, 4.9), (-0.1, -3.2, 5.7), (0.0, -1.0, 6.4), (0.0, 1.2, 6.8),
             (0.0, 3.2, 7.0), (0.0, 4.6, 7.3), (-0.3, 5.6, 7.9), (-0.7, 6.4, 8.25)]
    for i in range(len(spine) - 1):
        w = (0.22 + 0.34 * i / (len(spine) - 1) if i < 6 else 0.46) + 0.012 * (i % 2)
        F.beam(mb, spine[i], spine[i + 1], w, BONE)
    for i in range(1, len(spine) - 1):  # the spines on the vertebrae
        p = spine[i]
        F.beam(mb, p, (p[0], p[1] - 0.15, p[2] + 0.3 + 0.05 * i), 0.12, BONE2)
    # ribs, pairs from the back round to the belly
    for k, y in enumerate((0.0, 0.8, 1.6, 2.4, 3.2, 4.0)):
        top = 6.65 + 0.11 * k
        depth = 2.3 - 0.14 * abs(k - 2)
        for s in (1, -1):
            a = (s * 0.1, y, top)
            b = (s * 1.45, y + 0.1, top - depth * 0.42)
            c = (s * 1.25, y + 0.2, top - depth * 0.85)
            d = (s * 0.3, y + 0.3, top - depth)
            F.beam(mb, a, b, 0.14, BONE)
            F.beam(mb, b, c, 0.13, BONE)
            F.beam(mb, c, d, 0.11, BONE2)
    # hips and legs, on the plinth
    F.b2(mb, -0.75, 0.75, -1.9, -0.1, 5.5, 6.25, BONE, skip=())
    for s in (1, -1):
        hip = (s * 0.72, -1.0, 5.75)
        knee = (s * 1.05, 1.1, 3.55)
        ankle = (s * 1.05, -1.1, 1.55)
        ball = (s * 1.1, 0.5, 0.82)
        F.beam(mb, hip, knee, 0.55, BONE)
        F.beam(mb, knee, ankle, 0.42, BONE)
        F.beam(mb, ankle, ball, 0.34, BONE)
        for t in (-0.32, 0.0, 0.32):
            F.beam(mb, ball, (s * 1.1 + t, 1.75, 0.68), 0.16, BONE2)
        F.beam(mb, (s * 0.9, 3.0, 5.2), (s * 1.25, 3.6, 4.7), 0.14, BONE)  # the little arms
        F.beam(mb, (s * 1.25, 3.6, 4.7), (s * 1.3, 4.3, 4.85), 0.1, BONE2)
    # steel props from the plinth
    for (x, y, z) in ((0.0, -4.0, 5.2), (0.0, 3.0, 4.6), (0.6, -7.0, 3.9)):
        F.cyl(mb, min(x, 1.2), y, 0.6, z, 0.07, 0.07, 6, IRON, bottom=False)
    # the skull, turned to -X: built along u (snout), v (across), z
    O = (-0.7, 6.4, 8.25)
    ang = math.radians(30)
    def P(u, v, z):
        return (O[0] + u * -math.sin(ang) + v * math.cos(ang), O[1] + u * math.cos(ang) + v * math.sin(ang), z)
    def block(u0, u1, w0, w1, z0, z1, col):
        # a wedge along u: width and heights given at each end by z0, z1 (tuples)
        for v in (1,):
            a = [P(u0, -w0, z0[0]), P(u0, w0, z0[0]), P(u1, w1, z1[0]), P(u1, -w1, z1[0])]
            b = [P(u0, -w0, z0[1]), P(u0, w0, z0[1]), P(u1, w1, z1[1]), P(u1, -w1, z1[1])]
        c = tuple(sum(q[i] for q in a + b) / 8 for i in range(3))
        mb.face(a, col, away=c)
        mb.face(b, col, away=c)
        for i in range(4):
            j = (i + 1) % 4
            mb.face([a[i], a[j], b[j], b[i]], col, away=c)
    block(0.0, 1.5, 0.62, 0.5, (8.0, 8.98), (8.1, 8.9), BONE)      # cranium
    block(1.5, 3.9, 0.5, 0.34, (8.1, 8.9), (8.2, 8.55), BONE)      # snout
    block(0.3, 3.7, 0.46, 0.28, (7.3, 7.62), (7.45, 7.72), BONE2)  # the open lower jaw
    block(0.1, 0.5, 0.42, 0.42, (7.5, 8.05), (7.55, 8.05), BONE2)  # the hinge
    for s in (1, -1):
        e = P(1.05, s * 0.53, 8.55)
        F.beam(mb, (e[0], e[1], 8.42), (e[0], e[1], 8.68), 0.3, BLACK)
        for k in range(5):
            u = 1.75 + k * 0.42
            v = s * (0.44 - 0.03 * k)
            t = P(u, v, 8.14)
            F.beam(mb, t, (t[0], t[1], 7.86), 0.08, MARBLE)
    # neck, head to spine
    F.beam(mb, (-0.7, 6.4, 8.25), P(0.3, 0, 8.3), 0.5, BONE)


def guard(mb):
    # 4 x 4 x 7.7: the night guard's body on a marble block (his head and flashlight arm are their own parts, 9 m with
    # the head). Front +Y; his right is +X. Shoulder at (+1.55, 0, 6.6): RedLightMuseumArena.cs hangs the arm there.
    F.b2(mb, -2.0, 2.0, -2.0, 2.0, 0, 0.45, "#8A8270", skip=("-z",))
    F.b2(mb, -1.75, 1.75, -1.75, 1.75, 0.45, 0.6, MARBLE3, skip=("-z",))
    # legs
    for s in (1, -1):
        F.b2(mb, s * 0.55 - 0.4, s * 0.55 + 0.4, -0.5, 0.8, 0.6, 1.0, BLACK, skip=("-z",))
        F.b2(mb, s * 0.55 - 0.36, s * 0.55 + 0.36, -0.4, 0.4, 1.0, 3.8, NAVY, skip=("-z", "+z"))
    # torso
    F.b2(mb, -1.05, 1.05, -0.5, 0.5, 3.5, 3.9, BLACK, skip=("-z",))
    F.b2(mb, -1.0, 1.0, -0.46, 0.46, 3.9, 6.5, SHIRT, skip=("-z", "+z"))
    F.b2(mb, -1.25, 1.25, -0.52, 0.52, 6.5, 7.0, SHIRT, skip=("-z",))
    F.b2(mb, -0.1, 0.1, 0.5, 0.56, 3.55, 3.85, GOLD, skip=("-y",))         # the buckle
    F.b2(mb, -0.08, 0.08, 0.46, 0.5, 4.5, 6.4, NAVY, skip=("-y",))         # the tie
    F.b2(mb, 0.35, 0.8, 0.46, 0.49, 5.5, 5.95, GOLD, skip=("-y",))         # the badge
    F.b2(mb, -0.85, -0.35, 0.46, 0.49, 5.3, 5.8, NAVY, skip=("-y",))       # a pocket
    # shoulders: epaulettes, the right shoulder cap (the arm's socket)
    for s in (1, -1):
        F.b2(mb, s * 1.0 - 0.28, s * 1.0 + 0.28, -0.3, 0.3, 7.0, 7.08, GOLD, skip=("-z",))
    F.cyl(mb, 1.5, 0, 6.2, 7.03, 0.3, 0.3, 8, SHIRT)
    # the left arm hangs, a ring of keys at the hand
    F.beam(mb, (-1.5, 0, 6.8), (-1.65, 0.1, 5.1), 0.55, SHIRT)
    F.beam(mb, (-1.65, 0.1, 5.1), (-1.6, 0.25, 3.6), 0.48, SHIRT)
    F.beam(mb, (-1.6, 0.25, 3.6), (-1.6, 0.3, 3.15), 0.42, SKIN)
    F.cyl(mb, -1.6, 0.3, 2.65, 3.05, 0.16, 0.16, 6, GOLD)
    # the neck
    F.cyl(mb, 0, 0, 7.0, 7.7, 0.32, 0.3, 8, SKIN, bottom=False)


def guard_head(mb):
    # 1.4 x 1.7 x 1.4: a face with a moustache under a peaked cap; its bottom is the neck, its front +Y.
    F.cyl(mb, 0, 0, 0, 0.14, 0.42, 0.5, 10, SKIN, bottom=True)
    F.cyl(mb, 0, 0, 0.14, 0.72, 0.5, 0.5, 10, SKIN, bottom=False)
    F.cyl(mb, 0, 0, 0.72, 0.92, 0.5, 0.56, 10, NAVY, bottom=False)
    F.cyl(mb, 0, 0, 0.92, 1.1, 0.56, 0.7, 10, GOLD, bottom=False)
    F.cyl(mb, 0, 0, 1.1, 1.4, 0.7, 0.44, 10, NAVY, bottom=False)
    # peak, forward
    mb.face([(-0.55, 0.3, 0.8), (0.55, 0.3, 0.8), (0.4, 0.85, 0.72), (-0.4, 0.85, 0.72)], BLACK, hint=(0, 0, -1))
    mb.face([(-0.55, 0.3, 0.86), (0.55, 0.3, 0.86), (0.4, 0.85, 0.78), (-0.4, 0.85, 0.78)], BLACK, hint=(0, 0, 1))
    mb.face([(-0.4, 0.85, 0.72), (0.4, 0.85, 0.72), (0.4, 0.85, 0.78), (-0.4, 0.85, 0.78)], BLACK, hint=(0, 1, 0))
    F.b2(mb, -0.08, 0.08, 0.46, 0.68, 0.26, 0.52, SKIN, skip=("-y",))     # nose
    F.b2(mb, -0.34, 0.34, 0.45, 0.56, 0.14, 0.24, "#221E19", skip=("-y",))  # moustache
    # the back of the head, so its depth reaches the box (-0.85): a hair knot under the cap
    F.b2(mb, -0.3, 0.3, -0.85, -0.42, 0.3, 0.7, "#221E19", skip=("+y",))
    # the sides, so its width reaches the box
    F.b2(mb, -0.7, -0.48, -0.1, 0.1, 0.3, 0.55, SKIN, skip=("+x",))
    F.b2(mb, 0.48, 0.7, -0.1, 0.1, 0.3, 0.55, SKIN, skip=("-x",))


def guard_arm(mb):
    # 1 x 3.4 x 1: the raised right arm and flashlight, shoulder at -Y, lens at +Y. The game turns it about the shoulder.
    F.beam(mb, (0, -1.7, 0), (0, 0.0, 0), 0.55, SHIRT)
    F.beam(mb, (0, 0.0, 0), (0, 0.45, 0), 0.42, SKIN)
    F.cylY(mb, 0, 0, 0.3, 1.1, 0.26, 8, IRON, cap=IRON)
    # the head of the torch, flaring: rings of faces from the shaft out to the rim
    n = 12
    for i in range(n):
        a0, a1 = TAU * i / n, TAU * (i + 1) / n
        c0, s0, c1, s1 = math.cos(a0), math.sin(a0), math.cos(a1), math.sin(a1)
        mb.face([(0.26 * c0, 1.1, 0.26 * s0), (0.26 * c1, 1.1, 0.26 * s1), (0.5 * c1, 1.45, 0.5 * s1), (0.5 * c0, 1.45, 0.5 * s0)], IRON, away=(0, 1.2, 0))
        mb.face([(0.5 * c0, 1.45, 0.5 * s0), (0.5 * c1, 1.45, 0.5 * s1), (0.5 * c1, 1.68, 0.5 * s1), (0.5 * c0, 1.68, 0.5 * s0)], GILT, away=(0, 1.5, 0))
        mb.face([(0.5 * c0, 1.68, 0.5 * s0), (0.5 * c1, 1.68, 0.5 * s1), (0.42 * c1, 1.7, 0.42 * s1), (0.42 * c0, 1.7, 0.42 * s0)], GILT, hint=(0, 1, 0))
        mb.face([(0.42 * c0, 1.7, 0.42 * s0), (0.42 * c1, 1.7, 0.42 * s1), (0, 1.7, 0)], LAMP2, hint=(0, 1, 0))


def rocket(mb):
    # 3.6 x 3.6 x 11: a stubby moon rocket standing on its fins.
    F.cyl(mb, 0, 0, 0, 0.2, 1.8, 1.8, 16, INLAY, bottom=False)
    z = 0.2
    stages = [(0.6, 0.55, 0.85, IRON), (2.8, 0.95, 0.95, ROCKET), (0.3, 0.95, 0.95, BLACK), (1.8, 0.95, 0.72, ROCKET), (1.6, 0.72, 0.72, ROCKET),
              (0.3, 0.72, 0.72, RED), (1.2, 0.72, 0.5, ROCKET), (1.2, 0.5, 0.2, RED), (1.0, 0.2, 0.02, IRON)]
    for h, r0, r1, c in stages:
        F.cyl(mb, 0, 0, z, z + h, r0, r1, 14, c, bottom=False)
        z += h
    for a in range(4):
        t = a * TAU / 4
        c, s = math.cos(t), math.sin(t)
        u, v = -s * 0.07, c * 0.07
        p = [(0.85 * c, 0.85 * s, 3.4), (1.76 * c, 1.76 * s, 0.2), (1.76 * c, 1.76 * s, 1.0), (0.9 * c, 0.9 * s, 0.2)]
        q = [(px + u, py + v, pz) for px, py, pz in p]
        r = [(px - u, py - v, pz) for px, py, pz in p]
        mb.face([q[0], q[2], q[1], q[3]], RED, hint=(-s, c, 0))
        mb.face([r[0], r[2], r[1], r[3]], RED, hint=(s, -c, 0))
        mb.face([q[0], r[0], r[2], q[2]], RED, away=(0.9 * c, 0.9 * s, 0.6))
        mb.face([q[2], r[2], r[1], q[1]], RED, away=(0.9 * c, 0.9 * s, 0.6))
    # a porthole band
    for a in range(4):
        t = a * TAU / 4 + TAU / 8
        c, s = math.cos(t), math.sin(t)
        F.cyl(mb, 0.92 * c, 0.92 * s, 3.2, 3.5, 0.13, 0.13, 6, "#4D99FF")


def sphere_bands(mb, r, bands, n=14):
    """A ball in latitude bands, bottom to top, colours given per band."""
    m = len(bands)
    for j in range(m):
        a0, a1 = -math.pi / 2 + math.pi * j / m, -math.pi / 2 + math.pi * (j + 1) / m
        r0, r1 = r * math.cos(a0), r * math.cos(a1)
        z0, z1 = r * math.sin(a0), r * math.sin(a1)
        F.cyl(mb, 0, 0, z0, z1, max(r0, 0.001), max(r1, 0.001), n, bands[j], bottom=False)


def planet_ring(mb):
    # 7 x 7 x 3.2: a ringed planet: the ball and a flat ring with thickness (tilted in the game by nothing: it spins flat).
    sphere_bands(mb, 1.6, ("#9C4F32", "#C66A3D", "#D9C79E", "#EBDDBE", "#D9C79E", "#C66A3D", "#9C4F32", "#C46A45"))
    n, r0, r1, h = 28, 2.2, 3.5, 0.05
    for i in range(n):
        a0, a1 = TAU * i / n, TAU * (i + 1) / n
        c0, s0, c1, s1 = math.cos(a0), math.sin(a0), math.cos(a1), math.sin(a1)
        col = "#EBDDBE" if i % 4 else "#B5A784"
        mb.face([(r0 * c0, r0 * s0, h), (r1 * c0, r1 * s0, h), (r1 * c1, r1 * s1, h), (r0 * c1, r0 * s1, h)], col, hint=(0, 0, 1))
        mb.face([(r0 * c0, r0 * s0, -h), (r1 * c0, r1 * s0, -h), (r1 * c1, r1 * s1, -h), (r0 * c1, r0 * s1, -h)], col, hint=(0, 0, -1))
        mb.face([(r1 * c0, r1 * s0, -h), (r1 * c1, r1 * s1, -h), (r1 * c1, r1 * s1, h), (r1 * c0, r1 * s0, h)], col, away=(0, 0, 0))
        mb.face([(r0 * c0, r0 * s0, -h), (r0 * c1, r0 * s1, -h), (r0 * c1, r0 * s1, h), (r0 * c0, r0 * s0, h)], col, hint=(-c0, -s0, 0))


def planet_ball(mb):
    # 4 x 4 x 4: a banded gas giant.
    sphere_bands(mb, 2.0, ("#7A4FC9", "#5A4A7A", "#3D5485", "#4C73B2", "#8CBFE6", "#4C73B2", "#3D5485", "#5A4A7A", "#40335A"), n=16)


def desk(mb):
    # 8 x 2.4 x 1.3: the ticket desk in the foyer.
    F.b2(mb, -4.0, 4.0, -1.1, 1.1, 0, 1.2, OAK2, skip=("-z", "+z"))
    F.b2(mb, -4.0, 4.0, -1.2, 1.2, 1.2, 1.3, MARBLE)
    for x in (-3, -1, 1, 3):
        F.b2(mb, x - 0.7, x + 0.7, -1.14, -1.1, 0.2, 1.05, OAK, skip=("+y",))
        F.b2(mb, x - 0.7, x + 0.7, 1.1, 1.14, 0.2, 1.05, OAK, skip=("-y",))


PARTS = [
    ("RedLightMuseumFloor", floor, (41.4, 20.0, 0.4)),
    ("RedLightMuseumHallFloor", hall_floor, (41.4, 41.4, 0.4)),
    ("RedLightMuseumWall", wall, (1.2, 10.0, 5.0)),
    ("RedLightMuseumWallTall", wall_tall, (1.2, 20.0, 14.3)),
    ("RedLightMuseumDoorway", doorway, (1.2, 10.0, 5.0)),
    ("RedLightMuseumRoof", roof, (41.4, 20.0, 1.0)),
    ("RedLightMuseumHallRoof", hall_roof, (41.4, 41.4, 1.0)),
    ("RedLightMuseumPillar", pillar, (1.8, 1.8, 13.1)),
    ("RedLightMuseumEgyptColumn", egypt_column, (1.8, 1.8, 8.0)),
    ("RedLightMuseumObelisk", obelisk, (2.4, 2.4, 9.0)),
    ("RedLightMuseumSarcophagus", sarcophagus, (1.6, 1.0, 3.6)),
    ("RedLightMuseumCase", case_mask, (3.0, 2.0, 1.5)),
    ("RedLightMuseumCaseFossil", case_fossil, (3.0, 2.0, 1.5)),
    ("RedLightMuseumCaseMoon", case_moon, (3.0, 2.0, 1.5)),
    ("RedLightMuseumRope", rope, (0.5, 8.0, 1.1)),
    ("RedLightMuseumSkeleton", skeleton, (6.0, 20.0, 9.0)),
    ("RedLightMuseumGuard", guard, (4.0, 4.0, 7.7)),
    ("RedLightMuseumGuardHead", guard_head, (1.4, 1.7, 1.4)),
    ("RedLightMuseumGuardArm", guard_arm, (1.0, 3.4, 1.0)),
    ("RedLightMuseumRocket", rocket, (3.6, 3.6, 11.0)),
    ("RedLightMuseumPlanetRing", planet_ring, (7.0, 7.0, 3.2)),
    ("RedLightMuseumPlanetBall", planet_ball, (4.0, 4.0, 4.0)),
    ("RedLightMuseumDesk", desk, (8.0, 2.4, 1.3)),
]
TRI_MAX = {"RedLightMuseumFloor": 9000, "RedLightMuseumHallFloor": 9000, "RedLightMuseumWallTall": 2500, "RedLightMuseumWall": 2500,
           "RedLightMuseumDoorway": 2500, "RedLightMuseumRoof": 2500, "RedLightMuseumHallRoof": 2500, "RedLightMuseumSkeleton": 2500,
           "RedLightMuseumRocket": 2000}
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "RedLightMuseum.blend")
OUT_REPORT = os.path.join(HERE, "RedLightMuseum_report.json")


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
    A.finish(OUT_BLEND)
    F.export_all(objs)
    rep = []
    for key, ob, dims, raw, rc in objs:
        tris, uv_ok = F.check_mesh(ob)
        rep.append({"key": key, "target": list(dims), "raw": [round(v, 3) for v in raw], "tris": tris,
                    "tris_ok": tris <= TRI_MAX.get(key, 1500), "uv_in_cells": uv_ok})
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep}, f, indent=1)
    print("REPORT_WRITTEN", OUT_REPORT)


if __name__ == "__main__":
    main()
