# -*- coding: utf-8 -*-
# BOYA SAVASI map 4 - "Cini Avlusu": an Ottoman han courtyard with Iznik tiles at dusk (docs/MapPlan.md 3.16.4).
#   Parts for the code arena PaintTileArena.cs: all of them modelled at the layout's base size (the 32-cell floor, an
#   octagon of apothem 48 m); the arena scales the courtyard's parts uniformly with the floor (k = side / 32).
# Usage: blender -b --factory-startup --python ArtSource/Maps/_build/PaintTile.py
# Out:   Assets/_Game/Art/Resources/Party/PaintTile*.fbx, ArtSource/Maps/PaintTile.blend, ArtSource/Maps/_build/PaintTile_report.json
#
# Facing: Blender +X becomes the part's local +x in Unity, Blender +Y its local +z (ArenaKit.Dress). Rim and Arcade are
# long along Y and show their finished face to +X: the arena turns that side to the courtyard.
import bpy, math, os, sys, json

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402

A = F.A
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "PaintTile.blend")
OUT_REPORT = os.path.join(HERE, "PaintTile_report.json")

# ---------------------------------------------------------------- palette cells
COBALT, COBALT_D, NAVY = "#1F47B8", "#264CB2", "#1A2E4D"
TURQ, TURQ_L = "#4AA58E", "#58A6B8"
CORAL = "#C8403A"
CREAM, CREAM_L = "#F0E6D0", "#F4ECD8"
MARBLE, MARBLE_D, STONE = "#D8D1BE", "#BDB5A2", "#A89F8C"
GOLD, GOLD_D = "#E0B030", "#B58A20"
IRON = "#3A3C41"
LEAD, LEAD_D = "#7C828A", "#5A5F66"
TERRA = "#B5553C"
WATER, LAMP = "#79C3E8", "#FFE27A"
PLUM, PLUM_D, PLUM_L = "#40335A", "#24204F", "#5A4A7A"
SHADOW = "#232428"
BIRD, BIRD_D = "#9E9E98", "#585C54"

T225 = math.tan(math.radians(22.5))
C225 = math.cos(math.radians(22.5))


def oct_pts(apothem, z, cx=0.0, cy=0.0):
    r = apothem / C225
    return [(cx + r * math.cos(math.radians(22.5 + 45 * i)), cy + r * math.sin(math.radians(22.5 + 45 * i)), z) for i in range(8)]


def oct_band(mb, ap0, z0, ap1, z1, col, cx=0.0, cy=0.0):
    """The eight slanted or upright sides between two octagon rings, facing out."""
    a, b = oct_pts(ap0, z0, cx, cy), oct_pts(ap1, z1, cx, cy)
    for i in range(8):
        j = (i + 1) % 8
        mid = math.radians(45 * (i + 1))
        mb.face([a[i], a[j], b[j], b[i]], col, hint=(math.cos(mid) * (z1 - z0 + 1e-3), math.sin(mid) * (z1 - z0 + 1e-3), ap0 - ap1))


def oct_cap(mb, ap, z, col, cx=0.0, cy=0.0, down=False):
    mb.face(oct_pts(ap, z, cx, cy), col, hint=(0, 0, -1 if down else 1))


def arch_curve(y_mid, half_w, z_spring, z_apex, steps=4):
    """A pointed two-centred arch, left spring to right spring."""
    rise = z_apex - z_spring
    R = (half_w * half_w + rise * rise) / (2 * half_w)
    tmax = math.asin(min(1.0, rise / R))
    left = []
    for i in range(steps + 1):
        t = tmax * i / steps
        left.append((y_mid + (R - half_w) - R * math.cos(t), z_spring + R * math.sin(t)))
    right = [(2 * y_mid - p[0], p[1]) for p in reversed(left[:-1])]
    return left + right


# ---------------------------------------------------------------- PaintTileFountain: the sadirvan
def fountain(mb):
    # A marble step, the tiled trough with its marble lip, the water, the drum of taps in the middle, eight slim columns
    # and the wide octagonal lead roof with its gilt finial.
    oct_band(mb, 5.0, 0.0, 5.0, 0.32, MARBLE_D)
    oct_cap(mb, 5.0, 0.32, MARBLE)
    oct_band(mb, 4.65, 0.32, 4.65, 0.92, COBALT)
    # Coral and white tile panels a little proud of the trough's sides.
    for i in range(8):
        a = math.radians(45 * i)
        n = (math.cos(a), math.sin(a))
        t = (-n[1], n[0])
        ap = 4.68
        for wid, z0, z1, col, off in ((1.25, 0.40, 0.84, CREAM_L, 0.0), (0.72, 0.48, 0.76, CORAL, 0.03)):
            o = ap + off
            mb.face([(n[0] * o + t[0] * s * wid, n[1] * o + t[1] * s * wid, z) for s, z in ((-1, z0), (1, z0), (1, z1), (-1, z1))],
                    col, hint=(n[0], n[1], 0))
    # The lip: over the trough's side and round the water.
    oct_band(mb, 4.72, 0.92, 4.72, 1.04, MARBLE)
    under_o, under_i = oct_pts(4.72, 0.92), oct_pts(4.65, 0.92)
    for i in range(8):
        j = (i + 1) % 8
        mb.face([under_o[i], under_o[j], under_i[j], under_i[i]], MARBLE_D, hint=(0, 0, -1))
    outer, inner = oct_pts(4.72, 1.04), oct_pts(4.22, 1.04)
    for i in range(8):
        j = (i + 1) % 8
        mb.face([outer[i], outer[j], inner[j], inner[i]], CREAM_L, hint=(0, 0, 1))
    # The inside of the lip down to the water, and the water.
    oct_band(mb, 4.22, 1.04, 4.22, 0.86, MARBLE_D)
    oct_cap(mb, 4.22, 0.86, WATER)
    # The drum with its taps.
    oct_band(mb, 1.65, 0.86, 1.65, 1.62, TURQ)
    oct_band(mb, 1.65, 1.62, 1.35, 1.82, MARBLE)
    oct_cap(mb, 1.35, 1.82, CREAM)
    for i in range(8):
        a = math.radians(45 * i)
        F.beam(mb, (1.6 * math.cos(a), 1.6 * math.sin(a), 1.32), (1.92 * math.cos(a), 1.92 * math.sin(a), 1.32), 0.1, GOLD)
    # The columns, from the lip to the roof.
    for i in range(8):
        a = math.radians(22.5 + 45 * i)
        cx, cy = 4.84 * math.cos(a), 4.84 * math.sin(a)
        F.revolve(mb, [(0.2, 1.03), (0.13, 1.2), (0.13, 2.48), (0.17, 2.62), (0.2, 2.72)], 6,
                  [MARBLE, CREAM_L, MARBLE, GOLD_D], cx=cx, cy=cy)
    # The roof: a plate over the columns, the wide eaves, up to the finial.
    oct_cap(mb, 4.62, 2.72, TURQ_L, down=True)
    oct_band(mb, 4.62, 2.72, 4.95, 2.86, COBALT)
    oct_band(mb, 4.95, 2.86, 4.95, 2.96, CREAM_L)
    oct_band(mb, 4.95, 2.96, 1.05, 3.5, LEAD)
    oct_band(mb, 1.05, 3.5, 0.55, 3.62, LEAD_D)
    oct_cap(mb, 0.55, 3.62, GOLD_D)
    F.revolve(mb, [(0.22, 3.61), (0.2, 3.72), (0.09, 3.76), (0.15, 3.84), (0.1, 3.92), (0.01, 4.0)], 6,
              [GOLD_D, GOLD, GOLD, GOLD, GOLD])


# ---------------------------------------------------------------- PaintTileArcade: one side of the han
FRONT_AP = 49.2      # the apothem of the arcade's front plane (the rim's back)
ARC_D = 8.0          # how deep it goes
BAYS = 7
BASE_LEN = 2 * FRONT_AP * T225   # 40.76
BAY = BASE_LEN / BAYS
PIER = 0.55
Z_STEP, Z_SPRING, Z_APEX, Z_SPAN, Z_GAL = 0.3, 3.5, 6.1, 6.55, 7.0
U_FLOOR, U_SPRING, U_APEX, U_SPAN, U_TOP = 7.4, 9.0, 11.2, 11.85, 12.6


def half_at(d):
    return (FRONT_AP + d) * T225


class Side:
    """Faces in the arcade's own terms: d = depth behind the front plane, y along the side."""

    def __init__(self, mb):
        self.mb = mb

    def P(self, d, y, z):
        return (ARC_D / 2 - d, y, z)

    def wall(self, d, y0, y1, z0, z1, col, back=False):
        """An upright rectangle, facing the courtyard (+X) or away."""
        lim = half_at(d)
        y0, y1 = max(y0, -lim), min(y1, lim)
        if y1 - y0 < 1e-4:
            return
        self.mb.face([self.P(d, y0, z0), self.P(d, y1, z0), self.P(d, y1, z1), self.P(d, y0, z1)], col, hint=(-1 if back else 1, 0, 0))

    def flat(self, d0, d1, z, col, down=False, y0=None, y1=None):
        """A level plate between two depths, mitred at the ends unless limited."""
        a0, a1 = half_at(d0), half_at(d1)
        l0, r0 = -a0 if y0 is None else y0, a0 if y1 is None else y1
        l1, r1 = -a1 if y0 is None else y0, a1 if y1 is None else y1
        self.mb.face([self.P(d0, l0, z), self.P(d0, r0, z), self.P(d1, r1, z), self.P(d1, l1, z)], col, hint=(0, 0, -1 if down else 1))

    def slope(self, d0, z0, d1, z1, col):
        a0, a1 = half_at(d0), half_at(d1)
        self.mb.face([self.P(d0, -a0, z0), self.P(d0, a0, z0), self.P(d1, a1, z1), self.P(d1, -a1, z1)], col, hint=(z1 - z0 + 1e-3, 0, d1 - d0))

    def band(self, d0, d1, z0, z1, col, top=None):
        """A moulding running the side: its front, underside and top."""
        self.wall(d0, -half_at(d0), half_at(d0), z0, z1, col)
        self.flat(d0, d1, z0, col, down=True)
        self.flat(d0, d1, z1, top or col)


def arcade_bays(s, d_f, d_b, z_foot, z_spring, z_apex, z_span, spandrel, pier_low=None, z_low=0.0, niche=False):
    """A storey of pointed arches between d_f and d_b: real openings, or recessed tiled niches (niche=True)."""
    half = BASE_LEN / 2
    edges = [-half + BAY * i for i in range(BAYS + 1)]
    for i in range(BAYS):
        y0, y1 = edges[i], edges[i + 1]
        yl, yr = y0 + PIER, y1 - PIER
        mid, w = (y0 + y1) / 2, (yr - yl) / 2
        # The piers' halves on both sides of this bay (the outermost reach out to the mitre).
        lo = -half_at(d_f) if i == 0 else y0
        hi = half_at(d_f) if i == BAYS - 1 else y1
        for a, b in ((lo, yl), (yr, hi)):
            if pier_low:
                s.wall(d_f, a, b, z_foot, z_low, pier_low)
                s.wall(d_f, a, b, z_low, z_spring, CREAM)
            else:
                s.wall(d_f, a, b, z_foot, z_spring, CREAM)
            s.wall(d_f, a, b, z_spring, z_span, spandrel)
        curve = arch_curve(mid, w, z_spring, z_apex)
        # The spandrels: strips from the arch up to the band above it.
        for k in range(len(curve) - 1):
            (ya, za), (yb, zb) = curve[k], curve[k + 1]
            s.mb.face([s.P(d_f, ya, za), s.P(d_f, yb, zb), s.P(d_f, yb, z_span), s.P(d_f, ya, z_span)], spandrel, hint=(1, 0, 0))
            # The arch's underside, through the wall's thickness.
            s.mb.face([s.P(d_f, ya, za), s.P(d_f, yb, zb), s.P(d_b, yb, zb), s.P(d_b, ya, za)], CREAM_L, hint=(0, mid - (ya + yb) / 2, -1))
        # The jambs.
        for y, sign in ((yl, 1), (yr, -1)):
            s.mb.face([s.P(d_f, y, z_foot), s.P(d_b, y, z_foot), s.P(d_b, y, z_spring), s.P(d_f, y, z_spring)], CREAM, hint=(0, sign, 0))
        if niche:
            # The niche's back: turquoise tile, a dark window inset in it.
            outline = [s.P(d_b, yl, z_foot), s.P(d_b, yr, z_foot)] + [s.P(d_b, p[0], p[1]) for p in reversed(curve)]
            s.mb.face(outline, TURQ, hint=(1, 0, 0))
            inner = arch_curve(mid, w * 0.55, z_spring + 0.05, z_apex - 0.65)
            pane = [s.P(d_b - 0.03, mid - w * 0.55, z_foot + 0.45), s.P(d_b - 0.03, mid + w * 0.55, z_foot + 0.45)] + \
                   [s.P(d_b - 0.03, p[0], p[1]) for p in reversed(inner)]
            s.mb.face(pane, NAVY, hint=(1, 0, 0))
            s.mb.face([s.P(d_f, yl, z_foot), s.P(d_f, yr, z_foot), s.P(d_b, yr, z_foot), s.P(d_b, yl, z_foot)], MARBLE, hint=(0, 0, 1))
        else:
            # The wall's back through the arch (seen from the gallery).
            for a, b in ((lo, yl), (yr, hi)):
                aa = -half_at(d_b) if i == 0 and a == lo else a
                bb = half_at(d_b) if i == BAYS - 1 and b == hi else b
                s.wall(d_b, aa, bb, z_foot, z_span, CREAM, back=True)
            for k in range(len(curve) - 1):
                (ya, za), (yb, zb) = curve[k], curve[k + 1]
                s.mb.face([s.P(d_b, ya, za), s.P(d_b, yb, zb), s.P(d_b, yb, z_span), s.P(d_b, ya, z_span)], CREAM, hint=(-1, 0, 0))


def arcade(mb):
    s = Side(mb)
    # The stone step in front of the piers (the rim backs on to it) and the gallery's floor.
    s.wall(0.0, -half_at(0.0), half_at(0.0), 0.0, Z_STEP, STONE)
    s.flat(0.0, 0.3, Z_STEP, MARBLE_D)
    # The ground storey: real arches, tiled dado, cobalt spandrels.
    arcade_bays(s, 0.3, 1.3, Z_STEP, Z_SPRING, Z_APEX, Z_SPAN, COBALT, pier_low=TURQ, z_low=1.5)
    # Gold-and-cream band and cornice between the storeys.
    s.wall(0.3, -half_at(0.3), half_at(0.3), Z_SPAN, Z_GAL, CREAM_L)
    s.band(0.0, 0.3, Z_GAL, U_FLOOR, MARBLE, top=MARBLE_D)
    s.wall(1.3, -half_at(1.3), half_at(1.3), Z_SPAN, Z_GAL, CREAM, back=True)
    # The floor of the gallery behind the arches, its ceiling, its back wall with tile panels.
    s.flat(1.3, 7.0, Z_STEP, STONE, y0=None, y1=None)
    # Under the arches themselves.
    half = BASE_LEN / 2
    for i in range(BAYS):
        y0, y1 = -half + BAY * i + PIER, -half + BAY * (i + 1) - PIER
        s.flat(0.3, 1.3, Z_STEP, MARBLE, y0=y0, y1=y1)
    s.flat(1.3, 7.0, Z_GAL, NAVY, down=True)
    s.wall(7.0, -half_at(7.0), half_at(7.0), Z_STEP, 1.9, COBALT_D)
    s.wall(7.0, -half_at(7.0), half_at(7.0), 1.9, 2.2, GOLD_D)
    s.wall(7.0, -half_at(7.0), half_at(7.0), 2.2, Z_GAL, CREAM)
    for i in range(BAYS):
        mid = -half + BAY * (i + 0.5)
        # Tall dark doors and tile panels 3 cm proud of the back wall.
        w = 1.25
        curve = arch_curve(mid, w, 3.7, 5.2, steps=3)
        door = [s.P(6.97, mid - w, Z_STEP), s.P(6.97, mid + w, Z_STEP)] + [s.P(6.97, p[0], p[1]) for p in reversed(curve)]
        mb.face(door, SHADOW if i % 2 == 0 else TURQ_L, hint=(1, 0, 0))
    # The upper storey: recessed tile niches, a band and a cornice.
    arcade_bays(s, 0.3, 0.75, U_FLOOR, U_SPRING, U_APEX, U_SPAN, COBALT_D, niche=True)
    s.wall(0.3, -half_at(0.3), half_at(0.3), U_SPAN, U_TOP, CREAM_L)
    s.band(0.0, 0.3, U_TOP, 13.0, MARBLE, top=MARBLE_D)
    # The roof back from the cornice, terracotta, with the row of lead domes of a han's upper cells.
    s.slope(0.3, 13.0, ARC_D, 13.9, TERRA)
    for i in (0, 2, 3, 4, 6):
        mid = -half + BAY * (i + 0.5)
        x, _, _ = s.P(4.4, 0, 0)
        F.revolve(mb, [(1.95, 13.2), (1.95, 13.75), (1.7, 14.35), (1.15, 14.85), (0.5, 15.1), (0.01, 15.15)], 8,
                  [CREAM, LEAD, LEAD, LEAD_D, LEAD_D], cx=x, cy=mid, rot=math.radians(22.5))
    # The back wall's outside, for whoever sees the han from afar.
    s.wall(ARC_D, -half_at(ARC_D), half_at(ARC_D), 0.0, 13.9, MARBLE_D, back=True)


# ---------------------------------------------------------------- PaintTileRim: the low tiled parapet
def rim(mb):
    L = BASE_LEN
    h = L / 2
    # Marble foot, cream body with tile panels, a marble coping over it: its back and ends are hidden in the han and in
    # its neighbours (no faces there).
    F.b2(mb, 0.40, 0.60, -h, h, 0.0, 0.3, MARBLE_D, skip=("-z", "-x", "+y", "-y"))
    F.b2(mb, 0.38, 0.5, -h, h, 0.3, 1.1, CREAM, skip=("-z", "+z", "-x", "+y", "-y"))
    F.b2(mb, -0.6, 0.6, -h, h, 1.1, 1.4, MARBLE, top=CREAM_L, skip=("-x", "+y", "-y"))
    panels = 11
    w = L / panels
    for i in range(panels):
        y0, y1 = -h + i * w + 0.12, -h + (i + 1) * w - 0.12
        ym = (y0 + y1) / 2
        col = COBALT if i % 2 == 0 else TURQ
        mb.face([(0.53, y0, 0.38), (0.53, y1, 0.38), (0.53, y1, 1.03), (0.53, y0, 1.03)], col, hint=(1, 0, 0))
        # A diamond and its smaller heart.
        for off, r, c in ((0.56, 0.3, CREAM_L), (0.59, 0.15, CORAL)):
            mb.face([(off, ym - r * 2.4, 0.705), (off, ym, 0.705 - r), (off, ym + r * 2.4, 0.705), (off, ym, 0.705 + r)], c, hint=(1, 0, 0))


# ---------------------------------------------------------------- PaintTileColumn: one of the ring's eight
def column(mb):
    F.revolve(mb, [(1.3, 0.0), (1.3, 0.55), (1.08, 0.8), (0.92, 0.88), (0.82, 1.1), (0.82, 2.4), (0.8, 2.5), (0.82, 2.6), (0.82, 4.0),
                   (0.8, 4.1), (0.82, 4.2), (0.82, 5.6), (0.8, 5.7), (0.8, 6.0), (1.1, 6.55), (1.2, 7.0), (1.18, 7.25), (0.95, 7.6),
                   (0.62, 8.2), (0.2, 9.1), (0.01, 9.5)], 8,
              [MARBLE_D, MARBLE, MARBLE, MARBLE, COBALT, GOLD_D, GOLD_D, TURQ, GOLD_D, GOLD_D, COBALT, GOLD_D, CREAM_L, CREAM, MARBLE, GOLD_D,
               COBALT, LEAD, LEAD_D, GOLD], rot=math.radians(22.5))
    # The iron arms under the capital, clear of the shaft: a lantern hangs from the end of one (see PaintTileArena).
    F.beam(mb, (-1.6, 0, 5.32), (1.6, 0, 5.32), 0.1, IRON)
    F.beam(mb, (0, -1.6, 5.4), (0, 1.6, 5.4), 0.1, IRON)


# ---------------------------------------------------------------- PaintTileLantern: brass and glass, hung by its chain
def lantern(mb):
    # Core (the lit glass), six posts, a pierced base and a domed cap, chain up to the top (z = 1.6).
    oct_band(mb, 0.22, 0.2, 0.22, 0.9, LAMP)
    oct_cap(mb, 0.22, 0.9, LAMP)
    oct_band(mb, 0.08, 0.0, 0.3, 0.14, GOLD_D)
    oct_band(mb, 0.3, 0.14, 0.45, 0.2, GOLD)
    oct_cap(mb, 0.08, 0.0, GOLD_D, down=True)
    oct_cap(mb, 0.45, 0.2, IRON)
    for i in range(8):
        a = math.radians(22.5 + 45 * i)
        F.beam(mb, (0.38 * math.cos(a), 0.38 * math.sin(a), 0.19), (0.38 * math.cos(a), 0.38 * math.sin(a), 0.93), 0.04, IRON)
    oct_band(mb, 0.45, 0.92, 0.45, 0.98, GOLD)
    oct_cap(mb, 0.45, 0.92, IRON, down=True)
    oct_band(mb, 0.45, 0.98, 0.15, 1.24, GOLD_D)
    oct_band(mb, 0.15, 1.24, 0.04, 1.34, GOLD)
    oct_cap(mb, 0.04, 1.34, GOLD)
    F.beam(mb, (0, 0, 1.33), (0, 0, 1.6), 0.03, IRON)


# ---------------------------------------------------------------- PaintTileGarland: a string of lamps between two columns
GARLAND_LEN = 2 * 29.76 * math.sin(math.radians(22.5))   # the ring's radius 0.62 * 48


def garland_lamps(mb):
    n = 12
    sag = 1.5
    for i in range(1, n, 2):
        t = i / n
        y = -GARLAND_LEN / 2 + GARLAND_LEN * t
        z = 2.2 - sag * 4 * t * (1 - t)
        col = (GOLD, CORAL, TURQ_L)[(i // 2) % 3]
        oct_band(mb, 0.18, z - 0.5, 0.18, z - 0.38, LAMP, cy=y)
        oct_band(mb, 0.05, z - 0.58, 0.18, z - 0.5, col, cy=y)
        oct_band(mb, 0.18, z - 0.38, 0.05, z - 0.28, col, cy=y)
        oct_cap(mb, 0.05, z - 0.58, col, cy=y, down=True)


def garland(mb):
    n = 12
    sag = 1.5
    pts = []
    for i in range(n + 1):
        t = i / n
        pts.append((0.0, -GARLAND_LEN / 2 + GARLAND_LEN * t, 2.2 - sag * 4 * t * (1 - t)))
    for i in range(n):
        F.beam(mb, pts[i], pts[i + 1], 0.05, IRON)
    for i in range(1, n, 2):
        x, y, z = pts[i]
        F.beam(mb, (x, y, z), (x, y, z - 0.28), 0.025, IRON)
    garland_lamps(mb)


# ---------------------------------------------------------------- PaintTileSkyline: a mosque in silhouette, far off
def skyline(mb):
    # The great dome on its drum, half-domes on the four sides, a square block under them, four minarets.
    F.b2(mb, -36, 36, -36, 36, 0, 42, PLUM_D, top=PLUM, skip=("-z",))
    for sx, sy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        cx, cy = 28 * sx, 28 * sy
        F.revolve(mb, [(16, 41.5), (16, 44), (13, 50), (8, 54.5), (0.01, 56.5)], 12, [PLUM, PLUM_L, PLUM, PLUM_D], cx=cx, cy=cy)
    for sx, sy in ((1, 1), (-1, 1), (1, -1), (-1, -1)):
        F.revolve(mb, [(7, 41.5), (7, 46), (5, 49), (0.01, 52)], 8, [PLUM, PLUM_L, PLUM_D], cx=30 * sx, cy=30 * sy)
    F.revolve(mb, [(25, 41.5), (25, 52), (24, 58), (20, 66), (13, 73), (5, 76.5), (1, 77), (0.8, 84), (0.01, 86)], 16,
              [PLUM_D, PLUM_L, PLUM, PLUM_L, PLUM, PLUM_D, PLUM_D, PLUM_D])
    # Lit arched windows round the drum and along the block's walls.
    for i in range(16):
        a = 2 * math.pi * (i + 0.5) / 16
        n = (math.cos(a), math.sin(a))
        t = (-n[1], n[0])
        r = 24.75
        mb.face([(n[0] * r + t[0] * s, n[1] * r + t[1] * s, z) for s, z in ((-1.3, 44), (1.3, 44), (1.3, 49.5), (-1.3, 49.5))], LAMP, hint=(n[0], n[1], 0))
    for k in range(4):
        a = math.radians(90 * k)
        n, t = (math.cos(a), math.sin(a)), (-math.sin(a), math.cos(a))
        for i in range(6):
            u = -25 + 10 * i
            mb.face([(n[0] * 36.2 + t[0] * (u + s), n[1] * 36.2 + t[1] * (u + s), z) for s, z in ((-1.4, 24), (1.4, 24), (1.4, 31), (-1.4, 31))], LAMP, hint=(n[0], n[1], 0))
    # The minarets, with two balconies each.
    for sx, sy in ((1, 1), (-1, 1), (1, -1), (-1, -1)):
        cx, cy = 54.6 * sx, 54.6 * sy
        F.revolve(mb, [(4.2, 0), (4.2, 8), (3.4, 10), (3.1, 58), (5.4, 60), (5.4, 61.5), (3, 62), (2.9, 86), (5.4, 88), (5.4, 89.5), (2.6, 90),
                       (2.5, 100), (0.01, 120)], 8,
                  [PLUM, PLUM_D, PLUM, PLUM_L, PLUM_D, PLUM, PLUM, PLUM_L, PLUM_D, PLUM, PLUM_L, PLUM_D], cx=cx, cy=cy, rot=math.radians(22.5))


# ---------------------------------------------------------------- PaintTilePigeon: a little bird, flies along its +Y
def pigeon(mb):
    # Body: a long diamond section; wings: thin ridged wedges; tail.
    def ring(y, w, h, z=0.0):
        return [(w, y, z), (0, y, z + h), (-w, y, z), (0, y, z - h)]
    rings = [ring(-0.2, 0.05, 0.03), ring(-0.05, 0.1, 0.07), ring(0.14, 0.07, 0.06, 0.012), ring(0.25, 0.015, 0.012, 0.015)]
    for a, b in zip(rings, rings[1:]):
        c = [(0, (a[0][1] + b[0][1]) / 2, a[0][2])]
        for i in range(4):
            j = (i + 1) % 4
            mb.face([a[i], a[j], b[j], b[i]], BIRD, away=c[0])
    mb.face(rings[-1], BIRD, hint=(0, 1, 0))
    mb.face(rings[0], BIRD, hint=(0, -1, 0))
    for s in (1, -1):
        root_f, root_b = (0.05 * s, 0.1, 0.03), (0.05 * s, -0.1, 0.03)
        tip = (0.55 * s, -0.08, 0.1)
        for z_off, hint, col in ((0.02, 1, BIRD), (-0.02, -1, BIRD_D)):
            ridge = (0.28 * s, 0.02, 0.07 + z_off)
            mb.face([root_f, ridge, root_b], col, hint=(0, 0, hint))
            mb.face([ridge, tip, root_b], col, hint=(0, 0, hint))
            mb.face([root_f, tip, ridge], col, hint=(0, 0, hint))
    for z_off, hint, col in ((0.008, 1, BIRD), (-0.008, -1, BIRD_D)):
        mb.face([(0.03, -0.18, z_off), (-0.03, -0.18, z_off), (-0.09, -0.25, 0.0), (0.09, -0.25, 0.0)], col, hint=(0, 0, hint))


# ---------------------------------------------------------------- build
PARTS = [
    ("PaintTileFountain", fountain, (10.0, 10.0, 4.0), 2500),
    ("PaintTileArcade", arcade, (8.0, 47.39, 15.15), 4200),
    ("PaintTileRim", rim, (1.2, 40.76, 1.4), 600),
    ("PaintTileColumn", column, (3.2, 3.2, 9.5), 800),
    ("PaintTileLantern", lantern, (0.9, 0.9, 1.6), 800),
    ("PaintTileGarland", garland, (0.36, 22.79, 2.06), 1000),
    ("PaintTileSkyline", skyline, (119.18, 119.18, 120.0), 2500),
    ("PaintTilePigeon", pigeon, (1.1, 0.5, 0.17), 120),
]


def main():
    A.new_scene()
    objs, rep = [], []
    for key, fn, dims, budget in PARTS:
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
    for (key, ob, dims, raw, rc), part in zip(objs, PARTS):
        tris, uv_ok = F.check_mesh(ob)
        rep.append({"key": key, "target": list(dims), "raw": [round(v, 3) for v in raw], "tris": tris, "tris_ok": tris <= part[3], "uv_in_cells": uv_ok})
        print("PART", key, "raw", [round(v, 3) for v in raw], "dims", dims, "tris", tris, "uv", uv_ok)
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep}, f, indent=1)
    print("REPORT_WRITTEN", OUT_REPORT)


if __name__ == "__main__":
    main()
