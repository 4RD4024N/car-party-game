# -*- coding: utf-8 -*-
# MineRetro.py - MAYIN TARLASI, "Dev Mayin Avcisi": inside a retro 90s desktop. Parts for the code-built arena
# (Assets/_Game/Scripts/Runtime/Modes/Party/MineRetroArena.cs).
# Run: blender -b --factory-startup --python ArtSource/Maps/_build/MineRetro.py
# Out: Assets/_Game/Art/Resources/Party/MineRetro*.fbx, ArtSource/Maps/MineRetro.blend, ArtSource/Maps/_build/MineRetro_report.json
#
# Axes: Blender (x, y, z) reaches Unity as (x, z, y) inside an ArenaKit box, not mirrored. So a glyph drawn in XY with
# +Y as "up" reads right from above with Unity +Z as "up"; a standing piece has its front on -Y (the box's local -Z)
# and reads right from there with +X to the right.
#
# Heights in the field (Unity y, the floor collider's top is 0, the plate under the seams is -0.30):
#   MineRetroCell       top  0.00  (bevel down to -0.12, skirt to -0.25)   shown while untouched
#   MineRetroCellOpen   top -0.03  (skirt to -0.25)                        shown instead of it once crossed
#   MineRetroNumberN    0.00 .. 0.02 (the decal rung, +0.03 over the open top)
#   MineRetroCellBlown  top -0.03, mine glyph 0.00 .. 0.02
#   MineRetroCellFinish top -0.03 (checks in the same plane, side by side)
import bpy, os, sys, json

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402

A = F.A
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "MineRetro.blend")
OUT_REPORT = os.path.join(HERE, "MineRetro_report.json")
F.OUT_FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Resources", "Party")

# ---------------------------------------------------------------- palette cells (PaintedMetal / Plaster / Plastic)
HI = "#F2F2F7"; PALE = "#E6E6E6"; GREY = "#C9CDD2"; MID = "#B6BDC4"; LOW = "#8E949B"; DUSK = "#6B7380"; DEEP = "#4A4E54"
INK = "#121214"; WHITE = "#F2F2ED"; RED = "#CC1F1A"; LCDRED = "#F23333"
NAVY = "#172438"; BLUE = "#264CB2"; ROYAL = "#1F47B8"; SKY = "#3380BF"; PALEBLUE = "#4C73B2"
YELLOW = "#FFCC33"; AMBER = "#E0B030"; GOLD = "#B58A20"; GREEN = "#337342"; TEAL = "#4AA58E"; MAROON = "#7A2024"
NUMBER_COLOURS = {1: BLUE, 2: GREEN, 3: RED, 4: NAVY, 5: MAROON, 6: TEAL, 7: INK, 8: DUSK}

CELL = 4.97  # 3 cm of seam between two neighbours, so their skirts never share a plane
H = CELL / 2


# ---------------------------------------------------------------- pixel blocks
def merged_rects(rows, key):
    """Rectangles covering the pixels marked key. (col0, row0, col1, row1), exclusive ends."""
    w = len(rows[0]); h = len(rows)
    done = [[False] * w for _ in range(h)]
    out = []
    for r in range(h):
        for c in range(w):
            if rows[r][c] != key or done[r][c]:
                continue
            c1 = c
            while c1 < w and rows[r][c1] == key and not done[r][c1]:
                c1 += 1
            r1 = r + 1
            while r1 < h and all(rows[r1][k] == key and not done[r1][k] for k in range(c, c1)):
                r1 += 1
            for rr in range(r, r1):
                for k in range(c, c1):
                    done[rr][k] = True
            out.append((c, r, c1, r1))
    return out


def pixels(mb, rows, layers, px, py, place, back=False):
    """Blocks from a bitmap. layers: char -> (colour, near, far): a block spans near..far along its depth axis, 'near' being
    the viewer's side. place(u, v, d) -> (x, y, z): u right, v up (row 0 is the top), d the depth value. Side faces only
    where the neighbour pixel stands lower or is empty; a back face only with back=True."""
    w = len(rows[0]); h = len(rows)

    def at(c, r):
        return rows[r][c] if 0 <= r < h and 0 <= c < w else "."

    def u(c):
        return (c - w / 2) * px

    def v(r):
        return (h / 2 - r) * py

    for key, (col, near, far) in layers.items():
        c_out = place(0, 0, far + (far - near))  # behind everything of this layer: faces point away from it
        for c0, r0, c1, r1 in merged_rects(rows, key):
            mb.face([place(u(c0), v(r0), near), place(u(c1), v(r0), near), place(u(c1), v(r1), near), place(u(c0), v(r1), near)],
                    col, away=c_out)
            if back:
                mb.face([place(u(c0), v(r0), far), place(u(c1), v(r0), far), place(u(c1), v(r1), far), place(u(c0), v(r1), far)],
                        col, away=place(0, 0, near - (far - near)))
        for r in range(h):
            for c in range(w):
                if rows[r][c] != key:
                    continue
                mid = place(u(c) + px / 2, v(r) - py / 2, (near + far) / 2)
                for dc, dr, a, b in ((1, 0, (c + 1, r), (c + 1, r + 1)), (-1, 0, (c, r), (c, r + 1)),
                                     (0, -1, (c, r), (c + 1, r)), (0, 1, (c, r + 1), (c + 1, r + 1))):
                    other = at(c + dc, r + dr)
                    if other == key:
                        continue
                    # The neighbour's near face hides this side up to there.
                    if other in layers:
                        n2 = layers[other][1]
                        # Depth runs from far (behind) to near (front): show only what stands proud of the neighbour.
                        sign = 1 if near > far else -1
                        if (near - n2) * sign <= 1e-6:
                            continue
                        lo = n2
                    else:
                        lo = far
                    mb.face([place(u(a[0]), v(a[1]), near), place(u(b[0]), v(b[1]), near),
                             place(u(b[0]), v(b[1]), lo), place(u(a[0]), v(a[1]), lo)], col, away=mid)


def flat_place(x0=0.0, y0=0.0):
    """A glyph lying down: u -> +X, v -> +Y, depth -> Z."""
    return lambda u, v, d: (x0 + u, y0 + v, d)


def front_place(x0=0.0, z0=0.0):
    """A glyph standing, seen from -Y: u -> +X, v -> +Z, depth -> Y."""
    return lambda u, v, d: (x0 + u, d, z0 + v)


# ---------------------------------------------------------------- cells
def part_cell(mb):
    """Raised grey key: flat top at 0, four bevels (lit from up-left, as the old desktop's), a skirt into the seam."""
    t = H - 0.42
    zb = -0.12
    z0 = -0.25
    c = (0, 0, -1)
    mb.face([(-t, -t, 0), (t, -t, 0), (t, t, 0), (-t, t, 0)], MID, hint=(0, 0, 1))
    mb.face([(-H, H, zb), (H, H, zb), (t, t, 0), (-t, t, 0)], HI, hint=(0, 0, 1))      # north, lit
    mb.face([(-H, -H, zb), (-H, H, zb), (-t, t, 0), (-t, -t, 0)], PALE, hint=(0, 0, 1))  # west, lit
    mb.face([(-H, -H, zb), (H, -H, zb), (t, -t, 0), (-t, -t, 0)], DUSK, hint=(0, 0, 1))  # south, shade
    mb.face([(H, -H, zb), (H, H, zb), (t, t, 0), (t, -t, 0)], LOW, hint=(0, 0, 1))      # east, shade
    for a, b in (((-H, H), (H, H)), ((-H, -H), (H, -H)), ((-H, -H), (-H, H)), ((H, -H), (H, H))):
        mb.face([(a[0], a[1], z0), (b[0], b[1], z0), (b[0], b[1], zb), (a[0], a[1], zb)], DEEP, away=c)


def open_plate(mb, colour):
    """A pressed cell: a flat top at -0.03 with a thin dark line on two sides (a neighbour draws the other two)."""
    z = -0.03
    z0 = -0.25
    e = 0.09
    mb.face([(-H + e, -H, z), (H, -H, z), (H, H - e, z), (-H + e, H - e, z)], colour, hint=(0, 0, 1))
    mb.face([(-H, H - e, z), (H, H - e, z), (H, H, z), (-H, H, z)], LOW, hint=(0, 0, 1))
    mb.face([(-H, -H, z), (-H + e, -H, z), (-H + e, H - e, z), (-H, H - e, z)], LOW, hint=(0, 0, 1))
    c = (0, 0, -1)
    for a, b in (((-H, H), (H, H)), ((-H, -H), (H, -H)), ((-H, -H), (-H, H)), ((H, -H), (H, H))):
        mb.face([(a[0], a[1], z0), (b[0], b[1], z0), (b[0], b[1], z), (a[0], a[1], z)], DUSK, away=c)


def part_cell_open(mb):
    open_plate(mb, PALE)


MINE_GLYPH = [
    "......K......",
    "......K......",
    "..K.KKKKK.K..",
    "...KKKKKKK...",
    "..KKWWKKKKK..",
    "..KKWWKKKKK..",
    "KKKKKKKKKKKKK",
    "..KKKKKKKKK..",
    "..KKKKKKKKK..",
    "...KKKKKKK...",
    "..K.KKKKK.K..",
    "......K......",
    "......K......",
]


def part_cell_blown(mb):
    open_plate(mb, RED)
    # 3 cm over the red, as a number is over its cell. White on the black at the same height, side by side.
    pixels(mb, MINE_GLYPH, {"K": (INK, 0.02, 0.0), "W": (WHITE, 0.02, 0.0)}, 0.3, 0.3, flat_place())


def part_cell_finish(mb):
    z = -0.03
    z0 = -0.25
    n = 4
    s = 2 * H / n
    for i in range(n):
        for j in range(n):
            x = -H + i * s
            y = -H + j * s
            mb.face([(x, y, z), (x + s, y, z), (x + s, y + s, z), (x, y + s, z)], INK if (i + j) % 2 else WHITE, hint=(0, 0, 1))
    c = (0, 0, -1)
    for a, b in (((-H, H), (H, H)), ((-H, -H), (H, -H)), ((-H, -H), (-H, H)), ((H, -H), (H, H))):
        mb.face([(a[0], a[1], z0), (b[0], b[1], z0), (b[0], b[1], z), (a[0], a[1], z)], DUSK, away=c)


# ---------------------------------------------------------------- the numbers: pixel digits, every one touching all four sides
DIGITS = {
    1: ["..NN..", ".NNN..", "NNNN..", "..NN..", "..NN..", "..NN..", "..NN..", "NNNNNN"],
    2: [".NNNN.", "NN..NN", "....NN", "...NN.", "..NN..", ".NN...", "NN....", "NNNNNN"],
    3: ["NNNNN.", "....NN", "....NN", ".NNNN.", "....NN", "....NN", "NN..NN", "NNNNN."],
    4: ["...NN.", "..NNN.", ".NNNN.", "NN.NN.", "NN.NN.", "NNNNNN", "...NN.", "...NN."],
    5: ["NNNNNN", "NN....", "NN....", "NNNNN.", "....NN", "....NN", "NN..NN", ".NNNN."],
    6: [".NNNN.", "NN....", "NN....", "NNNNN.", "NN..NN", "NN..NN", "NN..NN", ".NNNN."],
    7: ["NNNNNN", "....NN", "....NN", "...NN.", "..NN..", "..NN..", "..NN..", "..NN.."],
    8: [".NNNN.", "NN..NN", "NN..NN", ".NNNN.", "NN..NN", "NN..NN", "NN..NN", ".NNNN."],
}


def part_number(n):
    def build(mb):
        pixels(mb, DIGITS[n], {"N": (NUMBER_COLOURS[n], 0.02, 0.0)}, 0.5, 0.475, flat_place())
    return build


# ---------------------------------------------------------------- the smileys (10 x 2 x 10), pixel faces on a grey button
FACE_SMILE = [
    ".....KKKKKK.....",
    "...KKYYYYYYKK...",
    "..KYYYYYYYYYYK..",
    ".KYYYYYYYYYYYYK.",
    ".KYYYKKYYKKYYYK.",
    "KYYYYKKYYKKYYYYK",
    "KYYYYKKYYKKYYYYK",
    "KYYYYYYYYYYYYYYK",
    "KYYYYYYYYYYYYYYK",
    "KYYKYYYYYYYYKYYK",
    "KYYKKYYYYYYKKYYK",
    ".KYYKKKKKKKKYYK.",
    ".KYYYYKKKKYYYYK.",
    "..KYYYYYYYYYYK..",
    "...KKYYYYYYKK...",
    ".....KKKKKK.....",
]
FACE_DEAD = [
    ".....KKKKKK.....",
    "...KKYYYYYYKK...",
    "..KYYYYYYYYYYK..",
    ".KYKYKYYYYKYKYK.",
    ".KYYKYYYYYYKYYK.",
    "KYYKYKYYYYKYKYYK",
    "KYYYYYYYYYYYYYYK",
    "KYYYYYYYYYYYYYYK",
    "KYYYYYYYYYYYYYYK",
    "KYYYYKKKKKKYYYYK",
    "KYYYKKYYYYKKYYYK",
    ".KYKKYYYYYYKKYK.",
    ".KYYYYYYYYYYYYK.",
    "..KYYYYYYYYYYK..",
    "...KKYYYYYYKK...",
    ".....KKKKKK.....",
]
FACE_COOL = [
    ".....KKKKKK.....",
    "...KKYYYYYYKK...",
    "..KYYYYYYYYYYK..",
    ".KYYYYYYYYYYYYK.",
    ".KKKKKKKKKKKKKK.",
    "KYKKKKKYYKKKKKYK",
    "KYYKKKYYYYKKKYYK",
    "KYYYYYYYYYYYYYYK",
    "KYYYYYYYYYYYYYYK",
    "KYYKYYYYYYYYKYYK",
    "KYYKKYYYYYYKKYYK",
    ".KYYKKKKKKKKYYK.",
    ".KYYYYKKKKYYYYK.",
    "..KYYYYYYYYYYK..",
    "...KKYYYYYYKK...",
    ".....KKKKKK.....",
]


def bevel_ring(mb, half, inner, y_out, y_in, zc=0.0, lit=HI, lit2=PALE, shade=DUSK, shade2=LOW):
    """Four trapezoids from an outer square (half, at y_out) in to an inner one (at y_in), front to -Y, lit from up-left."""
    n = (0, -1, 0)
    mb.face([(-half, y_out, zc + half), (half, y_out, zc + half), (inner, y_in, zc + inner), (-inner, y_in, zc + inner)], lit, hint=n)
    mb.face([(-half, y_out, zc - half), (-half, y_out, zc + half), (-inner, y_in, zc + inner), (-inner, y_in, zc - inner)], lit2, hint=n)
    mb.face([(-half, y_out, zc - half), (half, y_out, zc - half), (inner, y_in, zc - inner), (-inner, y_in, zc - inner)], shade, hint=n)
    mb.face([(half, y_out, zc - half), (half, y_out, zc + half), (inner, y_in, zc + inner), (inner, y_in, zc - inner)], shade2, hint=n)


def part_smiley(face):
    def build(mb):
        # The button: its back and sides, a bevel in to its front plate at y -0.2.
        F.b2(mb, -5, 5, 0.1, 1.0, -5, 5, GREY, skip=("-y",))
        bevel_ring(mb, 5.0, 4.45, 0.1, -0.2)
        mb.face([(-4.45, -0.2, -4.45), (4.45, -0.2, -4.45), (4.45, -0.2, 4.45), (-4.45, -0.2, 4.45)], MID, hint=(0, -1, 0))
        # The face stands proud of it: yellow to -0.7, its black lines on to -1.0. Back at -0.2 is on the plate: no back face.
        pixels(mb, face, {"Y": (YELLOW, -0.7, -0.2), "K": (INK, -1.0, -0.2)}, 0.54, 0.54, front_place())
    return build


# ---------------------------------------------------------------- the giant pointer: lying down, its tip up-left (+Y, -X)
ARROW = [
    "K...........",
    "KK..........",
    "KWK.........",
    "KWWK........",
    "KWWWK.......",
    "KWWWWK......",
    "KWWWWWK.....",
    "KWWWWWWK....",
    "KWWWWWWWK...",
    "KWWWWWWWWK..",
    "KWWWWWWWWWK.",
    "KWWWWWWKKKKK",
    "KWWWKWWK....",
    "KWWKKWWK....",
    "KWK..KWWK...",
    "KK...KWWK...",
    "K.....KWWK..",
    "......KWWK..",
    ".......KK...",
]


def part_cursor(mb):
    # Black stands 0.2 proud of the white on both sides: the outline reads from above and below, no shared planes.
    pixels(mb, ARROW, {"W": (WHITE, 1.3, 0.2), "K": (INK, 1.5, 0.0)}, 1.0, 1.0, flat_place(), back=True)
    # The recess under the white: its walls, where the black's underside steps up to it.
    rows = ARROW
    w = len(rows[0]); h = len(rows)
    for r in range(h):
        for c in range(w):
            if rows[r][c] != "W":
                continue
            x0 = c - w / 2; y0 = h / 2 - r
            for dc, dr, a, b in ((1, 0, (x0 + 1, y0), (x0 + 1, y0 - 1)), (-1, 0, (x0, y0), (x0, y0 - 1)),
                                 (0, -1, (x0, y0), (x0 + 1, y0)), (0, 1, (x0, y0 - 1), (x0 + 1, y0 - 1))):
                if 0 <= r + dr < h and 0 <= c + dc < w and rows[r + dr][c + dc] == "K":
                    # Seen from below, in the recess: facing the white pixel.
                    mb.face([(a[0], a[1], 0.0), (b[0], b[1], 0.0), (b[0], b[1], 0.2), (a[0], a[1], 0.2)], INK, hint=(-dc, dr, 0))


# ---------------------------------------------------------------- the frame
def part_wall(mb):
    """A window frame's run, 20 m along Y, no end caps (laid end to end). -X faces the field. Real heights: -0.5 .. 3.0."""
    y0, y1 = -10.0, 10.0
    profile = [(0.72, 3.0, 1.0, 2.6, LOW), (1.0, 2.6, 1.0, -0.5, DUSK), (-0.72, 3.0, 0.72, 3.0, GREY)]
    for xa, za, xb, zb, col in profile:
        mb.face([(xa, y0, za), (xa, y1, za), (xb, y1, zb), (xb, y0, zb)], col, away=(0, 0, 1))
    # The lit edge toward the field, and the face of the run set back to -0.94 behind its panels' frames.
    mb.face([(-1.0, y0, 2.62), (-1.0, y1, 2.62), (-0.72, y1, 3.0), (-0.72, y0, 3.0)], HI, hint=(-1, 0, 1))
    # Skirting and the top rail, the outermost plane (x -1): strips along the whole run.
    mb.face([(-1.0, y0, -0.5), (-1.0, y1, -0.5), (-1.0, y1, 0.34), (-1.0, y0, 0.34)], DEEP, hint=(-1, 0, 0))
    mb.face([(-1.0, y0, 2.42), (-1.0, y1, 2.42), (-1.0, y1, 2.62), (-1.0, y0, 2.62)], PALE, hint=(-1, 0, 0))
    # Four panels between them: each a recessed grey plate at x -0.94, with a bevel frame up to x -1.
    step = 5.0
    for k in range(4):
        a = y0 + k * step
        b = a + step
        ins = 0.14
        za, zb = 0.34, 2.42
        pa, pb, qa, qb = a + ins, b - ins, za + ins, zb - ins
        n = (-1, 0, 0)
        mb.face([(-1.0, a, zb), (-1.0, b, zb), (-0.94, pb, qb), (-0.94, pa, qb)], DUSK, hint=n)
        mb.face([(-1.0, a, za), (-1.0, b, za), (-0.94, pb, qa), (-0.94, pa, qa)], HI, hint=n)
        mb.face([(-1.0, a, za), (-1.0, a, zb), (-0.94, pa, qb), (-0.94, pa, qa)], LOW, hint=n)
        mb.face([(-1.0, b, za), (-1.0, b, zb), (-0.94, pb, qb), (-0.94, pb, qa)], PALE, hint=n)
        mb.face([(-0.94, pa, qa), (-0.94, pb, qa), (-0.94, pb, qb), (-0.94, pa, qb)], MID, hint=n)
        # A row of small vents on the plate, proud of it but behind the frame's plane.
        for v in range(5):
            cy = (a + b) / 2 + (v - 2) * 0.62
            F.b2(mb, -0.98, -0.94, cy - 0.2, cy + 0.2, 1.3, 1.46, DEEP, skip=("+x",))


def part_corner(mb):
    """A square post at the frame's corners. 2.3 x 2.3 x 3.6: real heights -0.5 .. 3.1."""
    h = 1.15
    t = 0.72
    F.b2(mb, -h, h, -h, h, -0.5, 2.7, MID, skip=("-z", "+z"))
    for a, b, col in (((-h, h), (h, h), HI), ((-h, -h), (-h, h), PALE), ((-h, -h), (h, -h), DUSK), ((h, -h), (h, h), LOW)):
        ia = (a[0] * t / h, a[1] * t / h)
        ib = (b[0] * t / h, b[1] * t / h)
        mb.face([(a[0], a[1], 2.7), (b[0], b[1], 2.7), (ib[0], ib[1], 3.1), (ia[0], ia[1], 3.1)], col, away=(0, 0, 2.5))
    mb.face([(-t, -t, 3.1), (t, -t, 3.1), (t, t, 3.1), (-t, t, 3.1)], GREY, hint=(0, 0, 1))


def plate(mb, x0, x1, z0, z1, y_front, y_back, col):
    """A plate on something behind it: open at its back."""
    F.b2(mb, x0, x1, y_front, y_back, z0, z1, col, skip=("+y",))


def part_title_bar(mb):
    """The giant window's title bar (80 x 1.2 x 8), a blue gradient and three buttons at its right end. Front -Y."""
    F.b2(mb, -40, 40, -0.3, 0.6, -4, 4, GREY)
    # The gradient: dark to pale in bands, side by side in one plane.
    bands = [NAVY, ROYAL, ROYAL, BLUE, BLUE, SKY, PALEBLUE, PALEBLUE]
    w = 77.0 / len(bands)
    for i, col in enumerate(bands):
        x = -38.5 + i * w
        mb.face([(x, -0.4, -3.3), (x + w, -0.4, -3.3), (x + w, -0.4, 3.3), (x, -0.4, 3.3)], col, hint=(0, -1, 0))
    for x0, z0, x1, z1 in ((-38.5, -3.3, 38.5, -3.3), (-38.5, 3.3, 38.5, 3.3)):
        mb.face([(x0, -0.3, z0), (x1, -0.3, z1), (x1, -0.4, z1), (x0, -0.4, z0)], DEEP, away=(0, 0, 0))
    for x in (-38.5, 38.5):
        mb.face([(x, -0.3, -3.3), (x, -0.3, 3.3), (x, -0.4, 3.3), (x, -0.4, -3.3)], DEEP, away=(0, 0, 0))
    # The buttons, from the right: close, grow, shrink.
    for i, glyph in enumerate(("X", "O", "_")):
        cx = 34.6 - i * 5.0
        F.b2(mb, cx - 2.1, cx + 2.1, -0.5, -0.4, -2.3, 2.3, GREY, skip=("+y",))
        if glyph == "X":
            rows = ["K....K", ".K..K.", "..KK..", "..KK..", ".K..K.", "K....K"]
        elif glyph == "O":
            rows = ["KKKKKK", "KKKKKK", "K....K", "K....K", "K....K", "KKKKKK"]
        else:
            rows = ["......", "......", "......", "......", "KKKKKK", "KKKKKK"]
        pixels(mb, rows, {"K": (INK, -0.6, -0.5)}, 0.5, 0.5, front_place(cx))


def part_lcd(mb):
    """The red-digit counter's housing (14 x 1.5 x 6): a recessed black plate in a grey frame. Front -Y. The digits are text."""
    F.b2(mb, -7, 7, -0.5, 0.75, -3, 3, MID, skip=("-y",))  # back and sides down to the plate's plane
    mb.face([(-6.2, -0.5, -2.2), (6.2, -0.5, -2.2), (6.2, -0.5, 2.2), (-6.2, -0.5, 2.2)], INK, hint=(0, -1, 0))
    # The frame, proud of the plate to y -0.75, a sloped face round it (not touching the box's sides).
    n = (0, -1, 0)
    mb.face([(-7, -0.5, 3), (7, -0.5, 3), (6.6, -0.75, 2.6), (-6.6, -0.75, 2.6)], HI, hint=n)
    mb.face([(-7, -0.5, -3), (-7, -0.5, 3), (-6.6, -0.75, 2.6), (-6.6, -0.75, -2.6)], PALE, hint=n)
    mb.face([(-7, -0.5, -3), (7, -0.5, -3), (6.6, -0.75, -2.6), (-6.6, -0.75, -2.6)], DUSK, hint=n)
    mb.face([(7, -0.5, -3), (7, -0.5, 3), (6.6, -0.75, 2.6), (6.6, -0.75, -2.6)], LOW, hint=n)
    mb.face([(-6.6, -0.75, 2.6), (6.6, -0.75, 2.6), (6.2, -0.75, 2.2), (-6.2, -0.75, 2.2)], GREY, hint=n)
    mb.face([(-6.6, -0.75, -2.6), (6.6, -0.75, -2.6), (6.2, -0.75, -2.2), (-6.2, -0.75, -2.2)], GREY, hint=n)
    mb.face([(-6.6, -0.75, -2.6), (-6.6, -0.75, 2.6), (-6.2, -0.75, 2.2), (-6.2, -0.75, -2.2)], GREY, hint=n)
    mb.face([(6.6, -0.75, -2.6), (6.6, -0.75, 2.6), (6.2, -0.75, 2.2), (6.2, -0.75, -2.2)], GREY, hint=n)
    for a, b, inward in (((-6.2, 2.2), (6.2, 2.2), (0, 0, -1)), ((-6.2, -2.2), (6.2, -2.2), (0, 0, 1)),
                         ((-6.2, -2.2), (-6.2, 2.2), (1, 0, 0)), ((6.2, -2.2), (6.2, 2.2), (-1, 0, 0))):
        mb.face([(a[0], -0.5, a[1]), (b[0], -0.5, b[1]), (b[0], -0.75, b[1]), (a[0], -0.75, a[1])], DEEP, hint=inward)


def part_window(mb):
    """A floating text window on the desktop, far off (70 x 2 x 50). Front -Y."""
    F.b2(mb, -35, 35, -0.6, 1.0, -25, 25, GREY)
    # Title bar, its gradient as bands.
    bands = [ROYAL, BLUE, SKY, PALEBLUE]
    w = 66.0 / len(bands)
    for i, col in enumerate(bands):
        x = -33 + i * w
        mb.face([(x, -0.8, 18), (x + w, -0.8, 18), (x + w, -0.8, 23.5), (x, -0.8, 23.5)], col, hint=(0, -1, 0))
    for x0, x1, z0, z1 in ((-33, 33, 23.5, 23.5), (-33, 33, 18, 18)):
        mb.face([(x0, -0.6, z0), (x1, -0.6, z1), (x1, -0.8, z1), (x0, -0.8, z0)], DEEP, away=(0, 0, 20.5))
    for x in (-33, 33):
        mb.face([(x, -0.6, 18), (x, -0.6, 23.5), (x, -0.8, 23.5), (x, -0.8, 18)], DEEP, away=(0, 0, 20.5))
    # The page, recessed lines of "text" standing on it.
    plate(mb, -33, 29, -23, 15, -0.8, -0.6, WHITE)
    lines = [(52, 12), (44, 9), (56, 6), (30, 3), (48, -1), (40, -4), (54, -7), (22, -10), (46, -14), (36, -17)]
    for ln, z in lines:
        F.b2(mb, -30, -30 + ln, -1.0, -0.8, z, z + 1.1, DUSK, skip=("+y",))
    # The scroll bar.
    plate(mb, 30, 33, -23, 15, -0.8, -0.6, MID)
    F.b2(mb, 30.3, 32.7, -1.0, -0.8, 2, 11, HI, skip=("+y",))
    # Three small buttons.
    for i in range(3):
        cx = 30.5 - i * 4
        F.b2(mb, cx - 1.5, cx + 1.5, -1.0, -0.8, 19.2, 22.3, GREY, skip=("+y",))


def part_folder(mb):
    """A desktop folder icon (16 x 3 x 13), closed all round: it turns slowly."""
    F.b2(mb, -8, 8, -0.9, 1.5, -6.5, 4.0, AMBER)
    F.b2(mb, -8, -1.5, -0.9, 1.5, 4.0, 6.5, GOLD, skip=("-z",))
    # The front flap, a sheet sticking out of the top.
    F.b2(mb, -7.4, 7.4, -1.5, -0.9, -6.0, 2.8, YELLOW, skip=("+y",))
    F.b2(mb, -1.0, 6.8, 0.1, 0.9, 4.0, 5.0, WHITE, skip=("-z",))


def part_disk(mb):
    """A floppy disk icon (14 x 2 x 14), closed all round."""
    F.b2(mb, -7, 7, -0.7, 0.7, -7, 7, BLUE)
    # The metal shutter on top, the paper label below, both faces.
    for s, y0, y1 in ((-1, -1.0, -0.7), (1, 0.7, 1.0)):
        skip = ("+y",) if s < 0 else ("-y",)
        F.b2(mb, -3.5, 3.5, y0, y1, 2.5, 6.6, "#C9CDD2", skip=skip)
        F.b2(mb, -5.2, 5.2, y0, y1, -6.6, 0.6, WHITE, skip=skip)


def part_bin(mb):
    """A wastebasket icon (10 x 10 x 14): an eight-sided tapered tub with ribs, screwed-up paper in it."""
    import math
    n = 8
    ring = lambda r, z: [(r * math.cos(i * math.pi / 4), r * math.sin(i * math.pi / 4), z) for i in range(n)]
    low = ring(3.9, 0.0)
    high = ring(4.7, 11.0)
    lip0 = ring(5.0, 11.0)
    lip1 = ring(5.0, 11.8)
    in1 = ring(4.3, 11.8)
    in0 = ring(4.3, 10.4)
    for i in range(n):
        j = (i + 1) % n
        col = LOW if i % 2 else DUSK
        mb.face([low[i], low[j], high[j], high[i]], col, away=(0, 0, 5.5))
        mb.face([high[i], high[j], lip0[j], lip0[i]], DEEP, hint=(0, 0, -1))
        mb.face([lip0[i], lip0[j], lip1[j], lip1[i]], GREY, away=(0, 0, 11.4))
        mb.face([lip1[i], lip1[j], in1[j], in1[i]], HI, hint=(0, 0, 1))
        mb.face([in1[i], in1[j], in0[j], in0[i]], DEEP, hint=(-math.cos((i + 0.5) * math.pi / 4), -math.sin((i + 0.5) * math.pi / 4), 0))
    mb.face(in0, INK, hint=(0, 0, 1))
    mb.face(low, DEEP, hint=(0, 0, -1))
    # Paper balls sticking out of the top (they set the 14 m).
    for x, y, r, zc in ((-1.3, 0.7, 1.7, 12.3), (1.5, -0.5, 1.5, 12.0)):
        F.b2(mb, x - r, x + r, y - r, y + r, zc - r, zc + r, WHITE, skip=("-z",))


def part_taskbar(mb):
    """The desktop's bar along the horizon (400 x 3 x 10). A start button at its left, a clock box at its right. Front -Y."""
    F.b2(mb, -200, 200, -1.0, 1.5, -5, 5, MID)
    # The lit edge along its top, the shade along its foot.
    F.b2(mb, -200, 200, -1.2, -1.0, 4.2, 5.0, HI, skip=("+y",))
    F.b2(mb, -200, 200, -1.2, -1.0, -5.0, -4.2, DUSK, skip=("+y",))
    # The start button: raised, a green square in it. The clock: sunk.
    F.b2(mb, -196, -166, -1.5, -1.0, -3.6, 3.6, GREY, skip=("+y",))
    for k in range(5):
        x = -160 + k * 40
        F.b2(mb, x, x + 34, -1.3, -1.0, -3.2, 3.2, HI if k == 1 else GREY, skip=("+y",))
    F.b2(mb, 172, 196, -1.3, -1.0, -3.2, 3.2, LOW, skip=("+y",))


def part_disk_details(mb):
    part_disk(mb)
    # On the shutter a dark slot, on the label its lines: these set the raw Y of 2.1.
    F.b2(mb, 0.6, 2.6, -1.1, -1.0, 3.0, 6.0, INK, skip=("+y",))
    for z in (-1.4, -3.2, -5.0):
        F.b2(mb, -4.4, 4.4, -1.1, -1.0, z, z + 0.6, DUSK, skip=("+y",))


def part_taskbar_details(mb):
    part_taskbar(mb)
    # A green square on the start button, three lines for its label.
    F.b2(mb, -193, -186, -1.6, -1.5, -2.2, 2.2, GREEN, skip=("+y",))
    for k in range(3):
        F.b2(mb, -183, -169, -1.6, -1.5, -2.2 + k * 1.8, -1.2 + k * 1.8, DUSK, skip=("+y",))


PARTS = [
    ("MineRetroCell", part_cell, (CELL, CELL, 0.25)),
    ("MineRetroCellOpen", part_cell_open, (CELL, CELL, 0.22)),
    ("MineRetroCellBlown", part_cell_blown, (CELL, CELL, 0.27)),
    ("MineRetroCellFinish", part_cell_finish, (CELL, CELL, 0.22)),
] + [("MineRetroNumber%d" % n, part_number(n), (3.0, 3.8, 0.02)) for n in range(1, 9)] + [
    ("MineRetroSmiley", part_smiley(FACE_SMILE), (10, 2, 10)),
    ("MineRetroSmileyDead", part_smiley(FACE_DEAD), (10, 2, 10)),
    ("MineRetroSmileyCool", part_smiley(FACE_COOL), (10, 2, 10)),
    ("MineRetroCursor", part_cursor, (12, 19, 1.5)),
    ("MineRetroWall", part_wall, (2, 20, 3.5)),
    ("MineRetroCorner", part_corner, (2.3, 2.3, 3.6)),
    ("MineRetroTitleBar", part_title_bar, (80, 1.2, 8)),
    ("MineRetroLcd", part_lcd, (14, 1.5, 6)),
    ("MineRetroWindow", part_window, (70, 2, 50)),
    ("MineRetroIconFolder", part_folder, (16, 3, 13)),
    ("MineRetroIconDisk", part_disk_details, (14, 2.1, 14)),
    ("MineRetroIconBin", part_bin, (10, 10, 14)),
    ("MineRetroTaskbar", part_taskbar_details, (400, 3.1, 10)),
]
TRI_MAX = {"MineRetroWall": 2500}


def main():
    only = os.environ.get("MR_ONLY", "")
    A.new_scene()
    objs = []
    for key, fn, dims in PARTS:
        if only and key not in only.split(","):
            continue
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
        off = [abs(raw[i] - dims[i]) / dims[i] for i in range(3)]
        rep.append({"key": key, "target": list(dims), "raw": [round(v, 3) for v in raw], "tris": tris,
                    "raw_ok": max(off) <= 0.03, "tris_ok": tris <= TRI_MAX.get(key, 1500), "uv_in_cells": uv_ok})
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep}, f, indent=1)
    print("REPORT_WRITTEN", OUT_REPORT)


if __name__ == "__main__":
    main()
