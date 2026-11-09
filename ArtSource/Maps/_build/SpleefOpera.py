# -*- coding: utf-8 -*-
# SpleefOpera.py - COKEN ZEMIN: "Opera Sahnesi" (parts for the code-built arena, SpleefMode.Arena.Opera.cs).
# An empty opera house at night: red velvet, gold balconies, a chandelier, one spotlight.
#
# Run:  blender -b --factory-startup --python ArtSource/Maps/_build/SpleefOpera.py
# Out:  Assets/_Game/Art/Resources/Party/SpleefOpera<Part>.fbx, ArtSource/Maps/SpleefOpera.blend,
#       ArtSource/Maps/_build/spleefopera_report.json
#
# Conventions: dims = (X, Y, Z) in Blender = (Unity x, z, height). In Unity (ArenaKit.Dress) Blender +Y is the shape's
# local +Z, so every part below that has a front builds it towards +Y.
import bpy, math, os, sys, json, random

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402
A = F.A

OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "SpleefOpera.blend")
OUT_REPORT = os.path.join(HERE, "spleefopera_report.json")

# Palette cells (see the brief): colours chosen for their surface.
PLANK = ["#9E7A4C", "#997040", "#A06A3A", "#B07A45", "#8A6A2E", "#7A5A3C"]
SEAM = "#221E19"
JOIST = "#45331F"
EDGE = "#5A4332"
HINGE = "#2A2A2E"
TAPE = "#E8E4D4"
GOLD = "#E0B030"
GOLD_L = "#F5CC1A"
GOLD_D = "#B58A20"
BRONZE = "#8A6A2E"
VELVET = ["#A82A22", "#963028", "#B83A3A"]
VELVET_D = ["#7A2024", "#6E2330"]
VELVET_DD = "#5A1618"
WALL = "#6E2330"
DARK = "#2C2E33"
CREAM = "#F0E6D0"
CRYSTAL = "#BFF3FF"
CRYSTAL_L = "#D2FCFF"
LAMP = "#FFE27A"
LAMP_L = "#FFF2BF"
IRON = "#26262E"
STEEL = "#4A4E54"


def J(seed):
    r = random.Random(seed)
    return lambda a, b: r.uniform(a, b)


def ring_section(mb, r, z, w, h, n, col, top=None, rot=0.0):
    """A closed hoop of rectangular section (radius r to its middle), open to nothing."""
    prof = [(r - w, z - h), (r + w, z - h), (r + w, z + h), (r - w, z + h), (r - w, z - h)]
    F.revolve(mb, prof, n, [col, col, top or col, col], rot=rot)


def drop(mb, x, y, z, r, h, col):
    """A hanging crystal: a four-sided double point, its top at z."""
    mid = z - h * 0.35
    low = z - h
    ring = [(x + r, y), (x, y + r), (x - r, y), (x, y - r)]
    c = (x, y, mid)
    for i in range(4):
        a, b = ring[i], ring[(i + 1) % 4]
        mb.face([(a[0], a[1], mid), (b[0], b[1], mid), (x, y, z)], col, away=c)
        mb.face([(a[0], a[1], mid), (b[0], b[1], mid), (x, y, low)], CRYSTAL_L if i % 2 else col, away=c)


# ====================================================================== CELL 8 x 8 x 1: stage planks, running along Y
def cell(mb):
    j = J(1907)
    groove = 0.035
    deck = 0.965   # top of the plate under the planks: the grooves' floor
    n = 8
    w = 8.0 / n
    # The plate and its joists (seen from below once the floor starts falling).
    F.b2(mb, -4, 4, -4, 4, 0.3, deck, EDGE, top=SEAM, bot=JOIST)
    for y in (-3.0, 0.0, 3.0):
        F.b2(mb, -4, 4, y - 0.22, y + 0.22, 0.0, 0.3, JOIST, skip=("+z",))
    # The planks: each in two or three lengths with butt joints.
    for i in range(n):
        x0 = -4 + i * w + (groove / 2 if i else 0.0)
        x1 = -4 + (i + 1) * w - (groove / 2 if i < n - 1 else 0.0)
        cuts = [-4.0]
        y = -4.0 + j(1.6, 3.4)
        while y < 3.0:
            cuts.append(y)
            y += j(2.6, 4.2)
        cuts.append(4.0)
        for s in range(len(cuts) - 1):
            y0 = cuts[s] + (groove / 2 if s else 0.0)
            y1 = cuts[s + 1] - (groove / 2 if s < len(cuts) - 2 else 0.0)
            col = PLANK[int(j(0, len(PLANK) - 0.001))]
            F.b2(mb, x0, x1, y0, y1, deck, 1.0, col, skip=("-z",))
    # A trapdoor's hinges and its pull ring, a spike mark of tape: what a stage floor has, and what says "trapdoor".
    for y in (-2.2, 2.2):
        F.b2(mb, -3.9, -3.25, y - 0.22, y + 0.22, 1.0, 1.008, HINGE, skip=("-z",))
    F.b2(mb, 3.2, 3.5, -0.3, 0.3, 1.0, 1.008, HINGE, skip=("-z",))
    # Tape: a small cross on one plank-and-a-bit, clear of the nails' heights by its own height.
    F.b2(mb, 0.9, 1.9, -2.6, -2.48, 1.0, 1.004, TAPE, skip=("-z",))
    F.b2(mb, 1.34, 1.46, -3.05, -2.03, 1.0065, 1.0105, TAPE, skip=("-z",))


# ====================================================================== CHANDELIER 8 dia x 6
def chandelier(mb):
    # The spindle (top: the hook's eye at z = 6, bottom: the finial at z = 0).
    prof = [(0.0001, 0.0), (0.14, 0.14), (0.26, 0.5), (0.16, 0.8), (0.42, 1.05), (0.56, 1.4), (0.32, 1.75), (0.22, 2.2),
            (0.5, 2.5), (0.62, 2.85), (0.34, 3.2), (0.2, 3.7), (0.42, 4.05), (0.5, 4.4), (0.2, 4.75), (0.13, 5.3), (0.26, 5.6), (0.0001, 5.72)]
    cols = [GOLD_D, GOLD, GOLD_D, GOLD, GOLD_L, GOLD_D, GOLD, GOLD, GOLD_L, GOLD_D, GOLD, GOLD, GOLD_L, GOLD_D, GOLD, GOLD_D, GOLD]
    F.revolve(mb, prof, 8, cols, rot=math.pi / 8)
    # The hook's eye: a small square hoop standing on the top (touches z = 6).
    F.b2(mb, -0.2, 0.2, -0.05, 0.05, 5.68, 5.78, GOLD_D)
    F.b2(mb, -0.2, -0.12, -0.05, 0.05, 5.78, 5.92, GOLD_D, skip=("-z",))
    F.b2(mb, 0.12, 0.2, -0.05, 0.05, 5.78, 5.92, GOLD_D, skip=("-z",))
    F.b2(mb, -0.2, 0.2, -0.05, 0.05, 5.92, 6.0, GOLD_D, skip=("-z",))

    # Three tiers, the widest lowest: hoop radius (outer reach exactly 4 at the lowest), arms, candles, drops.
    tiers = [(3.8, 1.5, 12, 0.14, 0.10), (2.7, 2.75, 8, 0.11, 0.08), (1.6, 3.95, 6, 0.09, 0.07)]
    for t, (r, z, arms, w, h) in enumerate(tiers):
        ring_section(mb, r, z, w, h, 24, GOLD, top=GOLD_L)
        for a in range(arms):
            ang = 2 * math.pi * (a + 0.5 * (t % 2)) / arms
            c, s = math.cos(ang), math.sin(ang)
            inner = 0.34 + (0.1 if t == 1 else 0.0)
            # The arm: rising from the spindle to the hoop in two pieces.
            elbow = (c * (inner + (r - inner) * 0.55), s * (inner + (r - inner) * 0.55), z - 0.42)
            F.beam(mb, (c * inner, s * inner, z - 0.2), elbow, 0.1, GOLD_D)
            F.beam(mb, elbow, (c * r, s * r, z + 0.02), 0.09, GOLD)
            # Candle cup, candle, flame: on the hoop.
            F.cyl(mb, c * r, s * r, z + h, z + h + 0.1, 0.09, 0.2, 6, GOLD_L, rot=ang, bottom=False)
            F.cyl(mb, c * r, s * r, z + h + 0.1, z + h + 0.42, 0.075, 0.075, 5, CREAM, rot=ang, bottom=False, top=CREAM)
            F.cyl(mb, c * r, s * r, z + h + 0.42, z + h + 0.68, 0.085, 0.0, 4, LAMP_L, rot=ang, bottom=False)
            # A long drop under the hoop at each arm.
            drop(mb, c * r, s * r, z - h, 0.1, 0.5 if t == 0 else 0.4, CRYSTAL)
        # Short drops between the arms, and swags of beads from hoop to spindle on the two lower tiers.
        for a in range(arms):
            ang = 2 * math.pi * (a + 0.5 + 0.5 * (t % 2)) / arms
            c, s = math.cos(ang), math.sin(ang)
            drop(mb, c * r, s * r, z - h, 0.07, 0.3, CRYSTAL_L)
            if t < 2:
                for b in range(1, 4):
                    q = r - (r - 0.6) * b / 4.0
                    sag = 0.34 * math.sin(math.pi * b / 4.0)
                    drop(mb, c * q, s * q, z - 0.3 - sag, 0.05, 0.16, CRYSTAL)
    # A last big drop under the finial's collar: the lowest point stays the finial's at z = 0.
    for k in range(4):
        ang = math.pi / 2 * k + math.pi / 4
        drop(mb, math.cos(ang) * 0.34, math.sin(ang) * 0.34, 0.95, 0.09, 0.55, CRYSTAL_L)


# ====================================================================== CURTAIN 224 x 6 x 100 (front +Y; the backdrop)
def curtain(mb):
    W = 112.0
    n = 64                  # folds across
    dx = 2 * W / n
    amp = 2.1
    hem = 0.0
    band0, band1 = 26.0, 28.5      # the gold band, just under the stage's level when set at y -28
    body_top = 92.0
    # A flat dark sheet behind it all: what shows through at the top and fixes the back of the box at y = -3.
    mb.face([(-W, -3, 0), (W, -3, 0), (W, -3, 100), (-W, -3, 100)], VELVET_DD, hint=(0, 1, 0))

    def fy(i):
        return amp if i % 2 else -amp

    def xat(i):
        return -W + i * dx

    # The folds: three runs up the height, narrower at the bottom so the cloth seems to hang in weight.
    heights = [hem, band0, band1, body_top]
    for r in range(len(heights) - 1):
        z0, z1 = heights[r], heights[r + 1]
        for i in range(n):
            if i == n // 2 - 1 or i == n // 2:
                pass
            lit = i % 2 == 0   # rising towards +Y on the +X side: this side catches the stage's light
            if r == 1:
                col = GOLD if lit else GOLD_D
            else:
                col = VELVET[i // 2 % len(VELVET)] if lit else VELVET_D[i // 2 % len(VELVET_D)]
            mb.face([(xat(i), fy(i), z0), (xat(i + 1), fy(i + 1), z0), (xat(i + 1), fy(i + 1), z1), (xat(i), fy(i), z1)], col, hint=(0, 1, 0))
    # The valance on top: scalloped swags standing proud, a gold fringe under each, a pelmet over them.
    swags = 16
    sw = 2 * W / swags
    for s in range(swags):
        x0 = -W + s * sw
        x1 = x0 + sw
        steps = 6
        pts_top = []
        pts_low = []
        pts_fringe = []
        for q in range(steps + 1):
            t = q / steps
            x = x0 + (x1 - x0) * t
            d = math.sin(math.pi * t)
            pts_top.append((x, 92.0))
            pts_low.append((x, 92.0 - 7.0 * d))
            pts_fringe.append((x, 92.0 - 8.4 * d))
        for q in range(steps):
            mid = math.sin(math.pi * (q + 0.5) / steps)
            yf = 2.5 + 0.2 * mid
            # velvet: two tones by the swag's fold
            col = VELVET[0] if q % 2 else VELVET_D[0]
            mb.face([(pts_low[q][0], 2.5, pts_low[q][1]), (pts_low[q + 1][0], 2.5, pts_low[q + 1][1]),
                     (pts_top[q + 1][0], 2.5, 92.0), (pts_top[q][0], 2.5, 92.0)], col, hint=(0, 1, 0))
            # the fringe: a hair in front and lower
            mb.face([(pts_fringe[q][0], 2.62, pts_fringe[q][1]), (pts_fringe[q + 1][0], 2.62, pts_fringe[q + 1][1]),
                     (pts_low[q + 1][0], 2.62, pts_low[q + 1][1] + 0.5), (pts_low[q][0], 2.62, pts_low[q][1] + 0.5)],
                    GOLD if q % 2 else GOLD_L, hint=(0, 1, 0))
            # the swag's underside back to the folds
            mb.face([(pts_low[q][0], 2.5, pts_low[q][1]), (pts_low[q + 1][0], 2.5, pts_low[q + 1][1]),
                     (pts_low[q + 1][0], -3.0 + 0.02, pts_low[q + 1][1]), (pts_low[q][0], -3.0 + 0.02, pts_low[q][1])],
                    VELVET_DD, hint=(0, 0, -1))
        # a gold rosette where two swags meet, in front of everything
        F.cyl(mb, x1 if s < swags - 1 else x0, 2.7, 84.0, 91.0, 0.3, 0.3, 6, GOLD, top=GOLD_L, bottom=True)
    # The pelmet: gold, a box along the very top, three tiers. It reaches the box's front at y = 3.
    F.b2(mb, -W, W, 1.6, 3.0, 96.0, 100.0, GOLD_D, top=GOLD_D, bot=GOLD_D)
    F.b2(mb, -W, W, 1.9, 2.75, 92.0, 96.0, VELVET_DD, skip=("+z",))


# ====================================================================== BALCONY 40 x 8 x 12 (front +Y; two boxes of a tier)
def _box_bay(mb, cx, half):
    """One opera box, centred at x = cx, half wide: the dark opening, gold arch, velvet drapes, a bowed parapet, its corbels."""
    back = -3.7
    # The opening's dark inside: a panel a little in front of the wall.
    open_h = 9.4
    for k in range(2):
        pass
    mb.face([(cx - half + 1.0, back, 3.0), (cx + half - 1.0, back, 3.0), (cx + half - 1.0, back, open_h), (cx - half + 1.0, back, open_h)],
            DARK, hint=(0, 1, 0))
    # The arch over it: a stepped gold band, its blocks standing out from the wall.
    F.b2(mb, cx - half + 0.5, cx - half + 1.0, -3.95, -3.3, 3.0, open_h + 0.5, GOLD_D, skip=("-y",), top=GOLD)
    F.b2(mb, cx + half - 1.0, cx + half - 0.5, -3.95, -3.3, 3.0, open_h + 0.5, GOLD_D, skip=("-y",), top=GOLD)
    F.b2(mb, cx - half + 1.0, cx + half - 1.0, -3.95, -3.3, open_h, open_h + 0.5, GOLD, skip=("-y",), bot=GOLD_D)
    # A keystone.
    F.b2(mb, cx - 0.7, cx + 0.7, -3.95, -3.1, open_h - 0.25, open_h + 0.95, GOLD_L, skip=("-y",))
    # The drapes either side of the opening, tied back: a thin fold prism, narrowing to the tie.
    for s in (-1, 1):
        x_out = cx + s * (half - 1.05)
        x_in = cx + s * (half - 3.4)
        x_tie = cx + s * (half - 1.9)
        y0, y1 = -3.6, -3.25
        mb.face([(x_out, y1, 5.9), (x_tie, y1, 5.9), (x_in, y1, open_h - 0.05), (x_out, y1, open_h - 0.05)], VELVET[0], hint=(0, 1, 0))
        mb.face([(x_out, y1, 3.05), (x_tie - s * 0.2, y1, 3.05), (x_tie, y1, 5.6), (x_out, y1, 5.6)], VELVET[1], hint=(0, 1, 0))
        mb.face([(x_out, y1 + 0.02, 5.6), (x_tie, y1 + 0.02, 5.6), (x_tie, y1 + 0.02, 5.9), (x_out, y1 + 0.02, 5.9)], GOLD_L, hint=(0, 1, 0))
        mb.face([(x_in, y1, open_h - 0.05), (x_tie, y1, 5.9), (x_tie, y0, 5.9), (x_in, y0, open_h - 0.05)], VELVET_D[0],
                hint=(s * -1, 0, 0))
    # The bowed parapet: a plan like a shallow arc from the wall out to y = 4.
    N = 8
    pts = []
    for i in range(N + 1):
        t = i / N
        x = cx - half + 0.5 + (2 * half - 1.0) * t
        y = -2.3 + 6.3 * math.sin(math.pi * t) ** 0.7
        pts.append((x, y))
    Zs = [0.3, 0.75, 2.2, 2.75, 3.15]
    Cs = [GOLD_D, GOLD, VELVET_DD, GOLD, None]
    for r in range(len(Zs) - 2 + 1):
        for i in range(N):
            a, b = pts[i], pts[i + 1]
            col = Cs[r] or GOLD_L
            mb.face([(a[0], a[1], Zs[r]), (b[0], b[1], Zs[r]), (b[0], b[1], Zs[r + 1]), (a[0], a[1], Zs[r + 1])], col,
                    hint=(b[1] - a[1] if False else 0, 1, 0))
    # Gold ribs up the parapet's face.
    for i in range(1, N, 2):
        a = pts[i]
        F.b2(mb, a[0] - 0.14, a[0] + 0.14, a[1] - 0.05, a[1] + 0.09, 0.75, 2.2, GOLD_L, skip=("-y",), top=GOLD, bot=GOLD_D)
    # The rail's top: velvet, a strip following the bow; the floor of the box under it is a fan from the wall.
    inner = [(p[0], p[1] - 0.5) for p in pts]
    for i in range(N):
        a, b, c, d = pts[i], pts[i + 1], inner[i + 1], inner[i]
        mb.face([(a[0], a[1], 3.15), (b[0], b[1], 3.15), (c[0], c[1], 3.15), (d[0], d[1], 3.15)], VELVET[0], hint=(0, 0, 1))
        # Inner face of the parapet, from the rail down.
        mb.face([(c[0], c[1], 3.15), (d[0], d[1], 3.15), (d[0], d[1], 1.7), (c[0], c[1], 1.7)], VELVET_D[1], hint=(0, -1, 0))
    # The box's floor (seen from the side), carpet.
    for i in range(N):
        a, b = inner[i], inner[i + 1]
        mb.face([(a[0], a[1], 1.7), (b[0], b[1], 1.7), (b[0], -3.3, 1.7), (a[0], -3.3, 1.7)], VELVET_D[1], hint=(0, 0, 1))
    # The underside: bracket panel from the parapet's foot back to the wall, gold corbel at the bow's peak.
    for i in range(N):
        a, b = pts[i], pts[i + 1]
        mb.face([(a[0], a[1], 0.3), (b[0], b[1], 0.3), (b[0], -3.3, 0.0 + 0.05), (a[0], -3.3, 0.0 + 0.05)], GOLD_D, hint=(0, 0, -1))
    # A lamp at the middle of each box's rail, on a small gold stalk.
    top = pts[N // 2]
    F.cyl(mb, top[0], top[1] - 0.25, 3.15, 3.5, 0.06, 0.06, 5, GOLD_D, bottom=False, top=GOLD_D)
    F.cyl(mb, top[0], top[1] - 0.25, 3.5, 3.95, 0.22, 0.14, 6, LAMP, bottom=True, bcol=GOLD_D, top=LAMP_L)


def balcony(mb):
    w, d, h = 20.0, 4.0, 12.0
    # The wall behind: flat dark red, the cornice and base in gold; a back sheet fixes the box at y = -4.
    mb.face([(-w, -4, 0), (w, -4, 0), (w, -4, h), (-w, -4, h)], WALL, hint=(0, 1, 0))
    # The cornice at the top, a dentil band under it.
    F.b2(mb, -w, w, -4.0, -3.35, 11.05, 12.0, GOLD_D, skip=("-y", "+x", "-x"), top=GOLD)
    for i in range(20):
        x = -w + (i + 0.5) * 2.0
        F.b2(mb, x - 0.32, x + 0.32, -3.35, -3.1, 10.55, 11.05, GOLD_L, skip=("-y",))
    # Two boxes.
    _box_bay(mb, -10.0, 8.6)
    _box_bay(mb, 10.0, 8.6)
    # Pilasters between and at the ends (half at the ends: bays stack into one tier).
    for x, half_w in ((0.0, 1.4), (-w + 0.7, 0.7), (w - 0.7, 0.7)):
        x0, x1 = x - half_w, x + half_w
        F.b2(mb, x0, x1, -3.95, -3.0, 0.0, 10.55, GOLD_D, skip=("-y",), top=GOLD)
        F.b2(mb, x0 + 0.25, x1 - 0.25, -3.0, -2.75, 0.8, 9.6, GOLD, skip=("-y",), top=GOLD_L, bot=GOLD_L)
        # A sconce on the pilaster's face.
        F.b2(mb, x - 0.32, x + 0.32, -2.75, -2.3, 6.4, 6.8, GOLD_L, skip=("-y",))
        F.cyl(mb, x, -2.5, 6.8, 7.55, 0.18, 0.32, 6, LAMP_L, bottom=False, top=LAMP)


# ====================================================================== FOOTLIGHT 1.6 x 0.7 x 0.7 (front +Y: lights the stage)
def footlight(mb):
    # Hood from the audience's side: a stepped shell open to +Y, no bottom (it sits on a ledge).
    x0, x1 = -0.8, 0.8
    pr = [(-0.35, 0.0), (-0.35, 0.34), (-0.2, 0.6), (0.02, 0.7), (0.2, 0.66)]
    for i in range(len(pr) - 1):
        a, b = pr[i], pr[i + 1]
        mb.face([(x0, a[0], a[1]), (x1, a[0], a[1]), (x1, b[0], b[1]), (x0, b[0], b[1])], GOLD if i == 1 else BRONZE, hint=(0, -1, 0.4))
    inner = [(p[0] + 0.05, p[1] - 0.05) for p in pr]
    # The hood's end caps and the inside of it, dark.
    for sx in (x0, x1):
        mb.face([(sx, p[0], p[1]) for p in pr] + [(sx, pr[-1][0], 0.0)], BRONZE, hint=(sx, 0, 0))
    mb.face([(x0 + 0.02, 0.18, 0.04), (x1 - 0.02, 0.18, 0.04), (x1 - 0.02, -0.28, 0.5), (x0 + 0.02, -0.28, 0.5)], LAMP, hint=(0, 1, 1))
    # The base tray, its lip in front; bulbs along it.
    F.b2(mb, x0, x1, 0.2, 0.35, 0.0, 0.14, GOLD_D, skip=("-z",), top=GOLD)
    for x in (-0.5, 0.0, 0.5):
        F.cyl(mb, x, 0.0, 0.2, 0.44, 0.11, 0.06, 6, LAMP_L, bottom=True, bcol=LAMP, top=LAMP_L)
    _ = inner


# ====================================================================== ARCH 260 x 11.2 x 100: the proscenium, both faces alike
def arch(mb):
    W, O = 130.0, 110.0     # outer half width, opening half width
    H, T = 100.0, 83.0      # top, opening's top
    D = 3.2                 # main face's half depth
    # Piers.
    for s in (-1, 1):
        a, b = sorted((s * O, s * W))
        F.b2(mb, a, b, -D, D, 0.0, T, GOLD_D, skip=("-z", "+z"))
        # A fluted column on each face of each pier: a many-sided half column, standing proud.
        for fy in (-1, 1):
            cx = s * (O + W) / 2
            N = 10
            for i in range(N):
                t0 = math.pi * i / N
                t1 = math.pi * (i + 1) / N
                r = 6.6
                x0, y0 = cx - r * math.cos(t0), fy * (D + 0.8 * math.sin(t0))
                x1, y1 = cx - r * math.cos(t1), fy * (D + 0.8 * math.sin(t1))
                col = GOLD_L if i % 2 else GOLD
                mb.face([(x0, y0, 8.0), (x1, y1, 8.0), (x1, y1, 66.0), (x0, y0, 66.0)], col, hint=(0, fy, 0))
            # Base and capital: blocks past the flutes.
            F.b2(mb, cx - 8.2, cx + 8.2, min(fy * D, fy * (D + 1.4)), max(fy * D, fy * (D + 1.4)), 2.0, 8.0, GOLD,
                 top=GOLD_L, skip=("+y" if fy < 0 else "-y",))
            F.b2(mb, cx - 8.8, cx + 8.8, min(fy * D, fy * (D + 1.6)), max(fy * D, fy * (D + 1.6)), 66.0, 72.0, GOLD,
                 top=GOLD_L, bot=GOLD_D, skip=("+y" if fy < 0 else "-y",))
            # A lamp bracket on the capital.
            F.cyl(mb, cx, fy * (D + 1.1), 72.0, 75.0, 0.9, 1.5, 6, LAMP, top=LAMP_L, bcol=GOLD_D)
    # The header: a wide band over the opening, moulded: three steps of gold with a deep red frieze between.
    F.b2(mb, -W, W, -D, D, T, H, GOLD_D, top=GOLD_D, bot=GOLD, skip=())
    for fy in (-1, 1):
        y0, y1 = sorted((fy * D, fy * (D + 0.5)))
        F.b2(mb, -W, W, y0, y1, T, T + 2.0, GOLD, skip=("+y" if fy < 0 else "-y",), top=GOLD_L, bot=GOLD_D)
        F.b2(mb, -W, W, y0, y1, H - 2.2, H, GOLD, skip=("+y" if fy < 0 else "-y",), top=GOLD_L, bot=GOLD_D)
        y2, y3 = sorted((fy * (D + 0.3), fy * (D + 0.35)))
        F.b2(mb, -W + 2, W - 2, y2, y3, T + 2.6, H - 2.8, VELVET_DD, skip=("+y" if fy < 0 else "-y",))
        # The crest: a sunburst of gold over the middle, standing proud of the frieze.
        cy = fy * (D + 0.8)
        y4, y5 = sorted((fy * (D + 0.35), cy))
        F.b2(mb, -7.0, 7.0, y4, y5, T + 3.0, T + 13.5, GOLD, skip=("+y" if fy < 0 else "-y",), top=GOLD_L, bot=GOLD_D)
        for i in range(-6, 7):
            if i == 0:
                continue
            ang = math.pi / 2 - i * 0.22
            for q in (9.0,):
                x = math.cos(ang) * q
                z = T + 8 + math.sin(ang) * q * 0.4
                ry = cy + fy * 0.012 * (i + 7)   # each ray in its own plane: they overlap at the root
                F.beam(mb, (x, ry, T + 8.4), (x * 1.6, ry, min(H - 3.0, z + 1.4)), 1.0, GOLD_L, h=0.5)
        # Medallions along the frieze.
        for x in (-110, -86, -62, -38, 38, 62, 86, 110):
            yy0, yy1 = sorted((fy * (D + 0.35), fy * (D + 0.75)))
            F.b2(mb, x - 3.5, x + 3.5, yy0, yy1, T + 5.0, T + 11.5, GOLD, skip=("+y" if fy < 0 else "-y",), top=GOLD_L, bot=GOLD_D)
    # The reveal: the piers' inner top, dressed by the header's underside. Depth to the bounding box: the outer lips.
    for s in (-1, 1):
        for fy in (-1, 1):
            y0, y1 = sorted((fy * (D + 0.05), fy * 4.0))
            a, b = sorted((s * (W - 1.2), s * W))
            F.b2(mb, a, b, y0, y1, 0.0, 1.2, GOLD_D, skip=("-z", "+y" if fy < 0 else "-y"))


# ====================================================================== SEATS 60 x 29.5 x 8: a raked block of red velvet (faces +Y)
def seats(mb):
    W, D, H = 30.0, 15.0, 8.0
    rows, cols = 8, 14
    rd = 2 * D / rows
    sw = 2 * W / cols
    for r in range(rows):
        y0 = D - (r + 1) * rd     # the first row is at the +Y end, the back rows climb towards -Y
        y1 = D - r * rd
        z = (H - 1.6) * r / (rows - 1)
        # The step of the rake under the row: from the floor up to z.
        if z > 0:
            F.b2(mb, -W, W, y0, y1, 0.0, z, DARK, top=VELVET_DD, skip=("-z",))
        for c in range(cols):
            x0 = -W + c * sw + 0.35
            x1 = -W + (c + 1) * sw - 0.35
            yb = y0 + 0.5          # back of the seat
            col = VELVET[(r + c) % len(VELVET)]
            # cushion
            F.b2(mb, x0, x1, yb, y1 - 0.5, z + 0.003, z + 0.8, VELVET_D[(r + c) % 2], top=col, skip=("-z",))
            # backrest: tall, its top rail gold
            F.b2(mb, x0, x1, yb - 0.35, yb, z + 0.003, z + 1.52, col, skip=("-z",))
            F.b2(mb, x0, x1, yb - 0.35, yb, z + 1.52, z + 1.6, GOLD_D, skip=("-z",))


# ====================================================================== LAMP 2 x 4 x 2.04: a follow spot (front +Y)
def lamp(mb):
    F.cylY(mb, 0.0, 0.0, -1.5, 1.2, 0.72, 10, IRON, cap=STEEL)
    F.cylY(mb, 0.0, 0.0, 1.2, 1.7, 0.92, 10, STEEL, cap=IRON)
    F.cylY(mb, 0.0, 0.0, 1.7, 2.0, 1.0, 10, IRON, cap=LAMP_L)
    F.b2(mb, -0.36, 0.36, -2.0, -1.5, -0.46, 0.46, STEEL, skip=("+y",))
    # Barn doors above and below (a hood) and a yoke.
    F.b2(mb, -0.9, 0.9, 1.0, 2.0, 1.0, 1.04, IRON)
    F.b2(mb, -0.9, 0.9, 1.0, 2.0, -1.04 + 0.04, -1.0 + 0.04, IRON)
    F.b2(mb, -1.0, -0.82, -0.2, 0.2, -0.2, 0.2, STEEL, skip=("+x",))
    F.b2(mb, 0.82, 1.0, -0.2, 0.2, -0.2, 0.2, STEEL, skip=("-x",))
    # What the box is measured from: ±1 in x, ±1 in z.
    F.b2(mb, -0.1, 0.1, -0.1, 0.1, 0.72, 1.0, STEEL, skip=("-z", "+z"))


PARTS = [
    ("SpleefOperaCell", cell, (8, 8, 1)),
    ("SpleefOperaChandelier", chandelier, (8, 8, 6)),
    ("SpleefOperaCurtain", curtain, (224, 6, 100)),
    ("SpleefOperaBalcony", balcony, (40, 8, 12)),
    ("SpleefOperaFootlight", footlight, (1.6, 0.7, 0.7)),
    ("SpleefOperaArch", arch, (260, 11.2, 100)),
    ("SpleefOperaSeats", seats, (60, 29.5, 8)),
    ("SpleefOperaLamp", lamp, (2, 4, 2.04)),
]
TRI_MAX = {"SpleefOperaCell": 500, "SpleefOperaChandelier": 5000, "SpleefOperaCurtain": 2500, "SpleefOperaBalcony": 2500,
           "SpleefOperaFootlight": 200, "SpleefOperaArch": 2500, "SpleefOperaSeats": 3500, "SpleefOperaLamp": 400}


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
                    "tris": tris, "tris_ok": tris <= TRI_MAX.get(key, 3000), "uv_in_cells": uv_ok})
    with open(OUT_REPORT, "w", encoding="utf-8") as fh:
        json.dump({"parts": rep}, fh, indent=1)
    for r in rep:
        print("OPERA_PART", r["key"], r["raw"], r["dev_pct"], r["tris"], r["tris_ok"], r["uv_in_cells"])


if __name__ == "__main__":
    main()
