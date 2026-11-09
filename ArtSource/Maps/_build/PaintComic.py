# BOYA SAVAŞI map 3: "Çizgi Roman" - the floor is a comic book page, the panels' gutter walls are the chokepoints.
# Parts for PaintComicArena.cs (Unity places them, stretched to their boxes):
#   PaintComicGutter 3 x 10 x 3.2    the gutter wall module: paper white, ink kick and cap, halftone dots; no end caps
#   PaintComicPost   3.6 x 3.6 x 3.8 the wall's end at a gap (and, stretched, the hub in the middle of the page)
#   PaintComicRim    1.2 x 10 x 1.4  the page's edge: stacked sheets outside (+X), ink frame inside; no end caps
#   PaintComicCorner 1.6 x 1.6 x 1.8 the rim's corner
#   PaintComicPow    20 x 3 x 15     the signature: a red and yellow POW! burst, readable from both sides
#   PaintComicBam    14 x 2 x 10     BAM! burst (blue), both sides
#   PaintComicPat    14 x 2 x 10     PAT! burst (pink), both sides
#   PaintComicBubble 14 x 1.6 x 9    speech bubble BOYA!, tail down, both sides
#   PaintComicHey    10 x 1.6 x 8    speech bubble HEY!, tail down, both sides
#   PaintComicCloud  30 x 4 x 12     flat inked cloud (backdrop, drifts)
#   PaintComicCity   70 x 70 x 60    a block of flat inked towers (the skyline below and round the page)
#   PaintComicHero   8 x 12 x 4      a flying caped car (front +Y), circling far off
# Blender (x, y, z) ends up as Unity box-local (x, z, y): text drawn with x to the right reads from -Y (Unity -Z, looking
# along +Z); the +Y side has its own mirrored copy so it reads from there too.
# Usage: blender -b --factory-startup --python PaintComic.py
# Out: Assets/_Game/Art/Resources/Party/PaintComic*.fbx, ArtSource/Maps/PaintComic.blend, ArtSource/Maps/_build/PaintComic_report.json
import bpy, math, os, sys, json, random
from mathutils import Vector
from mathutils.geometry import tessellate_polygon

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402

A = F.A
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "PaintComic.blend")
OUT_REPORT = os.path.join(HERE, "PaintComic_report.json")

# Palette cells: flat comic colours on smooth surfaces (plastic / painted metal / plaster), never wood or dirt.
INK = "#121214"
PAPER = "#F2F2ED"
CREAM = "#F4ECD8"
SHEET = "#E8E4D4"
RED = "#E63326"
DRED = "#A82A22"
YEL = "#FAD940"
ORA = "#F28C26"
BLU = "#2A5FA8"
SKY = "#8FB4D9"
CYAN = "#58A6B8"
PINK = "#F0B8C0"
MAG = "#D64C6B"
GRN = "#3E8A48"
LAMP = "#FFE27A"


# ---------------------------------------------------------------- shapes standing in the XZ plane, extruded along Y
def signed_area(loop):
    s = 0.0
    for i in range(len(loop)):
        a, b = loop[i], loop[(i + 1) % len(loop)]
        s += a[0] * b[1] - b[0] * a[1]
    return s * 0.5


def y_cap(mb, loops, y, col, ny):
    """The flat face of a shape (outer loop first, then its holes) at this y, facing ny (+1 / -1)."""
    vecs = [[Vector((p[0], p[1], 0.0)) for p in lp] for lp in loops]
    flat = [p for lp in loops for p in lp]
    for tri in tessellate_polygon(vecs):
        mb.face([(flat[i][0], y, flat[i][1]) for i in tri], col, hint=(0, ny, 0))


def y_walls(mb, loop, y0, y1, col, hole=False):
    """The side walls of one loop between y0 and y1, facing out of the solid."""
    lp = list(loop)
    if (signed_area(lp) < 0) != hole:
        lp.reverse()
    for i in range(len(lp)):
        a, b = lp[i], lp[(i + 1) % len(lp)]
        # Counter-clockwise in (x, z): the solid on the left, so (dz, -dx) points out of it.
        mb.face([(a[0], y0, a[1]), (b[0], y0, b[1]), (b[0], y1, b[1]), (a[0], y1, a[1])], col,
                hint=(b[1] - a[1], 0, a[0] - b[0]))


def layer(mb, loops, ybase, ytop, col, wall=None):
    """A slab of this shape on both sides of the model: from +-ybase out to +-ytop, its outer face at +-ytop."""
    for s in (-1, 1):
        y_cap(mb, loops, s * ytop, col, s)
        y_walls(mb, loops[0], s * ybase, s * ytop, wall or col)
        for h in loops[1:]:
            y_walls(mb, h, s * ybase, s * ytop, wall or col, hole=True)


def core(mb, loop, yh, col):
    """The middle slab, both faces and its walls."""
    y_cap(mb, [loop], -yh, col, -1)
    y_cap(mb, [loop], yh, col, 1)
    y_walls(mb, loop, -yh, yh, col)


def burst(rx, rz, n, inner, seed):
    """A jagged comic star, its extremes exactly at +-rx, +-rz."""
    rng = random.Random(seed)
    pts = []
    for i in range(n * 2):
        a = math.pi * 2 * i / (n * 2) + math.pi / (n * 2)
        r = (rng.uniform(0.86, 1.0) if i % 2 == 0 else inner * rng.uniform(0.92, 1.08))
        pts.append((math.cos(a) * r, math.sin(a) * r))
    mnx, mxx = min(p[0] for p in pts), max(p[0] for p in pts)
    mnz, mxz = min(p[1] for p in pts), max(p[1] for p in pts)
    return [(-rx + (p[0] - mnx) / (mxx - mnx) * 2 * rx, -rz + (p[1] - mnz) / (mxz - mnz) * 2 * rz) for p in pts]


def scaled(loop, f):
    return [(p[0] * f, p[1] * f) for p in loop]


# ---------------------------------------------------------------- block letters: (width, [outer, hole...], ...), 1.2 tall
GLYPHS = {
    "P": (1.0, [[[(0, 0), (.3, 0), (.3, .42), (.85, .42), (1, .57), (1, 1.05), (.85, 1.2), (0, 1.2)],
                 [(.3, .68), (.3, .94), (.7, .94), (.7, .68)]]]),
    "O": (1.0, [[[(.2, 0), (.8, 0), (1, .2), (1, 1), (.8, 1.2), (.2, 1.2), (0, 1), (0, .2)],
                 [(.3, .3), (.7, .3), (.7, .9), (.3, .9)]]]),
    "W": (1.3, [[[(0, 1.2), (.18, 0), (.46, 0), (.65, .62), (.84, 0), (1.12, 0), (1.3, 1.2), (1.02, 1.2), (.94, .52),
                  (.77, 1.1), (.53, 1.1), (.36, .52), (.28, 1.2)]]]),
    "!": (.36, [[[(.03, .35), (.33, .35), (.36, 1.2), (0, 1.2)]], [[(.03, 0), (.33, 0), (.33, .22), (.03, .22)]]]),
    "B": (1.0, [[[(0, 0), (.8, 0), (1, .15), (1, .5), (.88, .6), (1, .7), (1, 1.05), (.8, 1.2), (0, 1.2)],
                 [(.3, .24), (.3, .48), (.7, .48), (.7, .24)], [(.3, .72), (.3, .96), (.7, .96), (.7, .72)]]]),
    "A": (1.1, [[[(0, 0), (.3, 0), (.37, .26), (.73, .26), (.8, 0), (1.1, 0), (.72, 1.2), (.38, 1.2)],
                 [(.44, .5), (.66, .5), (.55, .9)]]]),
    "M": (1.24, [[[(0, 0), (.28, 0), (.28, .72), (.52, .24), (.72, .24), (.96, .72), (.96, 0), (1.24, 0), (1.24, 1.2),
                   (.98, 1.2), (.62, .6), (.26, 1.2), (0, 1.2)]]]),
    "T": (1.02, [[[(.36, 0), (.66, 0), (.66, .92), (1.02, .92), (1.02, 1.2), (0, 1.2), (0, .92), (.36, .92)]]]),
    "Y": (1.02, [[[(.36, 0), (.66, 0), (.66, .48), (1.02, 1.2), (.7, 1.2), (.51, .76), (.32, 1.2), (0, 1.2), (.36, .48)]]]),
    "H": (1.0, [[[(0, 0), (.3, 0), (.3, .46), (.7, .46), (.7, 0), (1, 0), (1, 1.2), (.7, 1.2), (.7, .74), (.3, .74),
                  (.3, 1.2), (0, 1.2)]]]),
    "E": (.95, [[[(0, 0), (.95, 0), (.95, .26), (.3, .26), (.3, .48), (.8, .48), (.8, .72), (.3, .72), (.3, .94),
                  (.95, .94), (.95, 1.2), (0, 1.2)]]]),
}
SPACE = 0.13
SLANT = 0.14  # comic italics


def word_shapes(word, cx, cz, height, mirror, hop=0.05):
    """The word's shapes as [outer, holes...] loops in (x, z), centred on (cx, cz); mirror for the +Y side."""
    k = height / 1.2
    total = sum(GLYPHS[c][0] for c in word) + SPACE * (len(word) - 1)
    x = -total / 2
    out = []
    for i, c in enumerate(word):
        w, shapes = GLYPHS[c]
        lift = hop * (1 if i % 2 else -1)
        for shape in shapes:
            loops = []
            for lp in shape:
                pts = []
                for p in lp:
                    px = (x + p[0] + (p[1] - .6) * SLANT) * k
                    pz = (p[1] - .6 + lift) * k
                    pts.append((cx + (-px if mirror else px), cz + pz))
                loops.append(pts)
            out.append(loops)
        x += w + SPACE
    return out


def lettering(mb, word, cx, cz, height, ybase, ymid, ytop, face, shadow=INK, drop=0.2):
    """The word on both sides: an ink drop shadow slab, then the letters' face on it. No back faces: both rest on a slab."""
    for s, mirror in ((-1, False), (1, True)):
        # Seen from its own side, the shadow drops to the right and down (mirrored x on the +Y side: -x there).
        sh = word_shapes(word, cx + (-drop if mirror else drop), cz - drop, height, mirror)
        for loops in sh:
            y_cap(mb, loops, s * ymid, shadow, s)
            y_walls(mb, loops[0], s * ybase, s * ymid, shadow)
            for h in loops[1:]:
                y_walls(mb, h, s * ybase, s * ymid, shadow, hole=True)
        for loops in word_shapes(word, cx, cz, height, mirror):
            y_cap(mb, loops, s * ytop, face, s)
            y_walls(mb, loops[0], s * ymid, s * ytop, face)
            for h in loops[1:]:
                y_walls(mb, h, s * ymid, s * ytop, face, hole=True)


# ---------------------------------------------------------------- gutter wall
def dots_on_x(mb, x, sgn, y0, y1, z0, z1, col, pitch=1.15, r=0.3):
    """Halftone: raised discs on a wall's side (sgn = its outward x), the dots shrinking toward the top."""
    row = 0
    z = z0 + pitch / 2
    while z < z1 - r:
        y = y0 + pitch * (0.5 if row % 2 else 0.25)
        rr = r * (1.0 - 0.55 * (z - z0) / (z1 - z0))
        while y < y1 - rr:
            pts = [(x + sgn * 0.025, y + rr * math.cos(2 * math.pi * i / 6), z + rr * math.sin(2 * math.pi * i / 6)) for i in range(6)]
            mb.face(pts, col, hint=(sgn, 0, 0))
            for i in range(6):
                a, b = pts[i], pts[(i + 1) % 6]
                mb.face([(x, a[1], a[2]), (x, b[1], b[2]), b, a], col, hint=(sgn * 0.2, a[1] + b[1] - 2 * y, a[2] + b[2] - 2 * z))
            y += pitch
        z += pitch
        row += 1


def gutter(mb):
    # The ends are open (the modules follow on, the posts hide the last ones), no bottom (it stands on the floor).
    ends = ("+y", "-y")
    F.b2(mb, -1.5, 1.5, 0, 10, 0, 0.28, INK, skip=ends + ("-z", "+z"))  # ink kick
    # The kick's top, as the ledge round the body only.
    for s in (-1, 1):
        x0, x1 = sorted((s * 1.42, s * 1.5))
        mb.face([(x0, 0, 0.28), (x1, 0, 0.28), (x1, 10, 0.28), (x0, 10, 0.28)], INK, hint=(0, 0, 1))
    F.b2(mb, -1.42, 1.42, 0, 10, 0.28, 2.8, PAPER, skip=ends + ("-z", "+z"))
    # The ink cap, a little overhang, with a yellow stripe let into its top.
    F.b2(mb, -1.5, 1.5, 0, 10, 2.8, 3.14, INK, skip=ends + ("+z",))
    for s in (-1, 1):
        x0, x1 = sorted((s * 0.85, s * 1.5))
        mb.face([(x0, 0, 3.14), (x1, 0, 3.14), (x1, 10, 3.14), (x0, 10, 3.14)], INK, hint=(0, 0, 1))
    F.b2(mb, -0.85, 0.85, 0, 10, 3.14, 3.2, YEL, skip=ends + ("-z",))
    # An ink line along the middle of the paper, the dots under it: red on one side, blue on the other.
    for s, col in ((1, RED), (-1, BLU)):
        dots_on_x(mb, s * 1.42, s, 0, 10, 0.34, 2.72, col)


def post(mb):
    r = 1.8 / math.cos(math.pi / 8)  # flats exactly at +-1.8
    oc = F.octagon(0, 0, r, 8, math.pi / 8)
    ocm = F.octagon(0, 0, r * 0.93, 8, math.pi / 8)
    F.pprism(mb, oc, 0, 0.35, INK, bottom=False, top=INK)
    F.pprism(mb, ocm, 0.35, 3.0, YEL, bottom=False, top=YEL)
    F.pprism(mb, oc, 3.0, 3.42, INK, top=RED)
    # A low red pyramid on top, ink ring under it.
    top = F.octagon(0, 0, r * 0.62, 8, math.pi / 8)
    F.pprism(mb, top, 3.42, 3.5, DRED, bottom=False)
    for i in range(8):
        a, b = top[i], top[(i + 1) % 8]
        mb.face([(a[0], a[1], 3.5), (b[0], b[1], 3.5), (0, 0, 3.8)], RED, hint=(a[0] + b[0], a[1] + b[1], 1))
    # Comic stars (diamonds) on the four flats, standing 2 cm proud.
    d = r * 0.93 * math.cos(math.pi / 8) + 0.02
    for (ax, ay) in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        tx, ty = -ay, ax
        cz = 1.68
        w, h = 0.56, 1.05
        mb.face([(ax * d + tx * w, ay * d + ty * w, cz), (ax * d, ay * d, cz + h), (ax * d - tx * w, ay * d - ty * w, cz),
                 (ax * d, ay * d, cz - h)], RED, hint=(ax, ay, 0))
        # Its thin side, so it never looks like a sticker from the edge.
        ip = [(ax * (d - 0.02) + tx * 0.56, ay * (d - 0.02) + ty * 0.56, cz), (ax * (d - 0.02), ay * (d - 0.02), cz + 1.05),
              (ax * (d - 0.02) - tx * 0.56, ay * (d - 0.02) - ty * 0.56, cz), (ax * (d - 0.02), ay * (d - 0.02), cz - 1.05)]
        op = [(ax * d + tx * 0.56, ay * d + ty * 0.56, cz), (ax * d, ay * d, cz + 1.05),
              (ax * d - tx * 0.56, ay * d - ty * 0.56, cz), (ax * d, ay * d, cz - 1.05)]
        for i in range(4):
            j = (i + 1) % 4
            mid = ((ip[i][0] + ip[j][0]) / 2, (ip[i][1] + ip[j][1]) / 2, (ip[i][2] + ip[j][2]) / 2)
            mb.face([ip[i], ip[j], op[j], op[i]], DRED, hint=(mid[0] - ax * d, mid[1] - ay * d, mid[2] - cz))


def rim(mb):
    ends = ("+y", "-y")
    # Inner side (-X): ink frame. Outer side (+X): the stack of sheets, each a hair proud of the last.
    F.b2(mb, -0.6, -0.1, 0, 10, 0, 1.4, INK, skip=ends + ("-z", "+x"))
    z = 0.0
    n = 0
    while z < 1.399:
        z1 = min(1.4, z + 0.2)
        x1 = 0.6 - (0.02 if n % 2 else 0.0)
        F.b2(mb, -0.1, x1, 0, 10, z, z1, SHEET if n % 2 else CREAM, skip=ends + ("-z", "+z", "-x"))
        if n % 2 == 0 and z1 < 1.399:
            # The little ledge where the next (inset) sheet starts.
            mb.face([(0.58, 0, z1), (0.6, 0, z1), (0.6, 10, z1), (0.58, 10, z1)], CREAM, hint=(0, 0, 1))
        elif n % 2 and z1 < 1.399:
            mb.face([(0.58, 0, z1), (0.6, 0, z1), (0.6, 10, z1), (0.58, 10, z1)], CREAM, hint=(0, 0, -1))
        z = z1
        n += 1
    # The top sheet: paper, an ink margin along the inner side (that side's box has its own top).
    x1 = 0.6 - (0.02 if (n - 1) % 2 else 0.0)
    mb.face([(-0.1, 0, 1.4), (x1, 0, 1.4), (x1, 10, 1.4), (-0.1, 10, 1.4)], PAPER, hint=(0, 0, 1))


def corner(mb):
    F.b2(mb, -0.8, 0.8, -0.8, 0.8, 0, 1.5, INK, skip=("-z",), top=YEL)
    F.b2(mb, -0.5, 0.5, -0.5, 0.5, 1.5, 1.8, RED, skip=("-z",))


# ---------------------------------------------------------------- the bursts and bubbles
def pow_burst(mb):
    ink = burst(10, 7.5, 13, 0.66, 11)
    red = burst(9.1, 6.7, 13, 0.68, 11)
    yel = burst(7.9, 5.7, 13, 0.70, 11)
    core(mb, ink, 0.6, INK)
    layer(mb, [red], 0.6, 0.85, RED)
    layer(mb, [yel], 0.85, 1.1, YEL)
    lettering(mb, "POW!", -0.1, 0.05, 4.2, 1.1, 1.3, 1.5, RED, drop=0.24)


def small_burst(word, a, b, seed):
    def build(mb):
        ink = burst(7, 5, 11, 0.68, seed)
        mid = burst(6.3, 4.4, 11, 0.70, seed)
        core(mb, ink, 0.4, INK)
        layer(mb, [mid], 0.4, 0.65, a)
        lettering(mb, word, 0, 0, 3.0, 0.65, 0.82, 1.0, b, drop=0.17)
    return build


def bubble_shape(rx, rz, tail_w, tail_len, tail_x, grow=0.0):
    """A rounded bubble with its tail down, the body a 28-gon, the tail spliced in at the bottom."""
    n = 28
    pts = []
    for i in range(n):
        a = math.pi * 2 * i / n - math.pi / 2  # starts at the bottom, goes round counter-clockwise in (x, z)
        pts.append(((rx + grow) * math.cos(a), (rz + grow) * math.sin(a)))
    # Keep the points outside the tail's mouth, splice the tip in the gap.
    left, right = tail_x - tail_w / 2 - grow, tail_x + tail_w / 2 + grow
    keep = [p for p in pts if not (left < p[0] < right and p[1] < 0)]
    # The loop now starts just right of the mouth (bottom, going up the right side) and ends just left of it.
    i0 = min(range(len(keep)), key=lambda i: (keep[i][0] - right) ** 2 + (keep[i][1] + rz) ** 2 if keep[i][1] < 0 and keep[i][0] >= right else 1e9)
    keep = keep[i0:] + keep[:i0]
    tip = (tail_x - tail_w * 0.9, -rz - tail_len - grow * 1.6)
    return keep + [tip]


def bubble(word, rx, rz, tail_len, text_h, y_ink, y_white, y_mid, y_top):
    def build(mb):
        tx = rx * 0.34
        ink = bubble_shape(rx - 0.32, rz, 2.2, tail_len, tx, grow=0.32)
        white = bubble_shape(rx - 0.32, rz, 2.2, tail_len - 0.32, tx, grow=0.0)
        core(mb, ink, y_ink, INK)
        layer(mb, [white], y_ink, y_white, PAPER)
        lettering(mb, word, 0, 0, text_h, y_white, y_mid, y_top, RED, shadow=INK, drop=0.11)
    return build


# ---------------------------------------------------------------- backdrop
def cloud(mb):
    def lumpy(rx, rz):
        pts = []
        n = 34
        for i in range(n):
            a = math.pi * 2 * i / n
            k = 1.0 + 0.13 * abs(math.sin(a * 3.5))
            pts.append((math.cos(a) * rx * k, math.sin(a) * rz * k))
        mnx, mxx = min(p[0] for p in pts), max(p[0] for p in pts)
        mnz, mxz = min(p[1] for p in pts), max(p[1] for p in pts)
        return [(-rx + (p[0] - mnx) / (mxx - mnx) * 2 * rx, -rz + (p[1] - mnz) / (mxz - mnz) * 2 * rz) for p in pts]
    core(mb, lumpy(15, 6), 1.5, INK)
    layer(mb, [lumpy(14, 5.3)], 1.5, 2.0, PAPER)


def tower(mb, rng, cx, cy, w, d, h, col, base):
    x0, x1, y0, y1 = cx - w / 2, cx + w / 2, cy - d / 2, cy + d / 2
    F.b2(mb, x0, x1, y0, y1, base, base + h, col, skip=("-z",), top=INK)
    # Ink corners standing a little proud of the faces.
    t = 0.45
    for (ax, ay) in ((x0, y0), (x1, y0), (x1, y1), (x0, y1)):
        F.b2(mb, ax - t, ax + t, ay - t, ay + t, base, base + h + 0.5, INK, skip=("-z",))
    # An ink roof band.
    for (a, b, c, e) in ((x0 - .25, x1 + .25, y0 - .25, y0 + .25), (x0 - .25, x1 + .25, y1 - .25, y1 + .25),
                         (x0 + .25, x0 + .3, y0 + .25, y1 - .25), (x1 - .3, x1 - .25, y0 + .25, y1 - .25)):
        F.b2(mb, a, b, c, e, base + h - 1.1, base + h + 0.3, INK, skip=("-z",))
    # Windows, flat panes 4 cm off the walls: a few lit.
    z = base + 3.0
    while z < base + h - 3.5:
        for (fx, fy, tx, ty, span) in ((x0 - .04, None, 0, 1, d), (x1 + .04, None, 0, 1, d), (None, y0 - .04, 1, 0, w), (None, y1 + .04, 1, 0, w)):
            n = max(1, int(span / 3.6))
            for i in range(n):
                s = -span / 2 + (i + 0.5) * span / n
                col2 = LAMP if rng.random() < 0.28 else INK
                px = fx if fx is not None else cx + s
                py = fy if fy is not None else cy + s
                hw = 0.8
                hint = ((1 if fx == x1 + .04 else -1) if fx is not None else 0, (1 if fy == y1 + .04 else -1) if fy is not None else 0, 0)
                mb.face([(px - tx * hw, py - ty * hw, z), (px + tx * hw, py + ty * hw, z), (px + tx * hw, py + ty * hw, z + 1.7),
                         (px - tx * hw, py - ty * hw, z + 1.7)], col2, hint=hint)
        z += 4.2


def city(mb):
    rng = random.Random(23)
    # The pavement: fills the part's box.
    F.b2(mb, -35, 35, -35, 35, 0, 1.0, "#E0B030", skip=("-z",))
    cols = [RED, YEL, CYAN, PINK, BLU, ORA, SKY, GRN, MAG]
    hs = [34, 46, 22, 50, 56, 40, 28, 38, 18]
    k = 0
    for iy in range(3):
        for ix in range(3):
            cx = -22.5 + 22.5 * ix
            cy = -22.5 + 22.5 * iy
            tower(mb, rng, cx + rng.uniform(-1, 1), cy + rng.uniform(-1, 1), rng.uniform(14, 17), rng.uniform(14, 17), hs[k], cols[k], 1.0)
            k += 1
    # Water tank and mast on the tall ones (the tallest's mast reaches the box's top).
    F.cyl(mb, 0.5, 0.5, 57.0, 58.6, 2, 2, 8, INK, bottom=False)
    F.b2(mb, -22, -21.5, 0, 0.5, 50, 56, INK, skip=("-z",))
    F.beam(mb, (0.5, 0.5, 58.6), (0.5, 0.5, 60.0), 0.35, INK)


def hero(mb):
    # A cartoon car in flight, its nose +Y, its cape trailing to -Y. The chassis first.
    F.b2(mb, -2.2, 2.2, -2, 4.6, -0.55, 0.45, RED, top=RED)
    F.b2(mb, -2.2, 2.2, 4.6, 6, -0.55, 0.15, DRED, skip=("-y",))
    F.b2(mb, -1.7, 1.7, -1.4, 2.0, 0.45, 1.5, BLU, top=SKY, skip=("-z",))
    # A yellow shield on the bonnet, standing 2 cm proud.
    mb.face([(0, 3.55, 0.47), (0.8, 3.15, 0.47), (0.6, 2.4, 0.47), (0, 2.05, 0.47), (-0.6, 2.4, 0.47), (-0.8, 3.15, 0.47)], YEL, hint=(0, 0, 1))
    for (x, y) in ((-2.45, -0.5), (2.45, -0.5), (-2.45, 3.4), (2.45, 3.4)):
        cx0, cx1 = (x - 0.45, x + 0.45)
        pts = F.octagon(y, -0.55, 1.05)
        for i in range(8):
            a, b = pts[i], pts[(i + 1) % 8]
            mb.face([(cx0, a[0], a[1]), (cx1, a[0], a[1]), (cx1, b[0], b[1]), (cx0, b[0], b[1])], INK, hint=(0, a[0] + b[0] - 2 * y, a[1] + b[1] + 1.1))
        for xx, s in ((cx0, -1), (cx1, 1)):
            mb.face([(xx, p[0], p[1]) for p in pts], INK, hint=(s, 0, 0))
    # The cape: from the roof's back, billowing behind in three zigzag bays (two sided, the panels offset).
    prof = [(-1.4, 1.2, 1.7), (-3.0, 0.1, 2.2), (-4.2, 0.9, 2.5), (-5.1, -0.2, 3.3), (-6.0, 0.4, 4.0)]
    for i in range(len(prof) - 1):
        (y0, z0, w0), (y1, z1, w1) = prof[i], prof[i + 1]
        mb.face([(-w0, y0, z0), (w0, y0, z0), (w1, y1, z1), (-w1, y1, z1)], RED, hint=(0, 0, 1))
        mb.face([(-w0, y0, z0 - 0.08), (w0, y0, z0 - 0.08), (w1, y1, z1 - 0.08), (-w1, y1, z1 - 0.08)], DRED, hint=(0, 0, -1))
    # Fill the box down to its underside: wheels reach -1.6; the top: cape's first fold over the roof.
    F.b2(mb, -0.2, 0.2, -1.4, -1.0, 1.5, 2.4, RED, skip=("-z",))


PARTS = [
    ("PaintComicGutter", gutter, (3, 10, 3.2)),
    ("PaintComicPost", post, (3.6, 3.6, 3.8)),
    ("PaintComicRim", rim, (1.2, 10, 1.4)),
    ("PaintComicCorner", corner, (1.6, 1.6, 1.8)),
    ("PaintComicPow", pow_burst, (20, 3, 15)),
    ("PaintComicBam", small_burst("BAM!", SKY, RED, 31), (14, 2, 10)),
    ("PaintComicPat", small_burst("PAT!", PINK, BLU, 47), (14, 2, 10)),
    ("PaintComicBubble", bubble("BOYA!", 7, 3.2, 1.77, 2.5, 0.25, 0.4, 0.6, 0.8), (14, 1.6, 9)),
    ("PaintComicHey", bubble("HEY!", 5, 3.1, 0.97, 2.3, 0.25, 0.4, 0.6, 0.8), (10, 1.6, 8)),
    ("PaintComicCloud", cloud, (30, 4, 12)),
    ("PaintComicCity", city, (70, 70, 60)),
    ("PaintComicHero", hero, (8, 12, 4)),
]
TRI_MAX = {"PaintComicGutter": 2500, "PaintComicCity": 9000}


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
        rep.append({"key": key, "target": list(dims), "raw": [round(v, 2) for v in raw], "tris": tris,
                    "tris_ok": tris <= TRI_MAX.get(key, 1500), "uv_in_cells": uv_ok})
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep}, f, indent=1)
    print("REPORT_WRITTEN", OUT_REPORT)


if __name__ == "__main__":
    main()
