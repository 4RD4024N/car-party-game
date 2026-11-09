# -*- coding: utf-8 -*-
# TRAFIKTE SAKLAMBAC map 2 - "Istanbul Mahallesi" (docs/MapPlan.md 3.19.2). Parts for the code arena TrafficIstCity.cs.
# Usage: blender -b --factory-startup --python ArtSource/Maps/_build/TrafficIst.py
# Out:   Assets/_Game/Art/Resources/Party/TrafficIst*.fbx, ArtSource/Maps/TrafficIst.blend, ArtSource/Maps/_build/TrafficIst_report.json
#
# Facing: Blender +X = the part's local +x in Unity, Blender +Y = its local +z (ArenaKit.Dress), fronts look along +Y.
# Long parts (tram, wall, rail, ferry) run along Y. Nothing has a bottom face where it stands on the ground.
import bpy, math, os, sys, json

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402

A = F.A
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "TrafficIst.blend")
OUT_REPORT = os.path.join(HERE, "TrafficIst_report.json")

# ---------------------------------------------------------------- palette cells
STONE, STONE_D, MARBLE, MARBLE_D = "#A89F8C", "#7C7F76", "#D8D1BE", "#BDB5A2"
BRICK, BRICK_D = "#B5553C", "#7A3E30"
WOOD_DK, WOOD_MD, WOOD_LT, WOOD_RED = "#4B3524", "#6E4A2A", "#9E7A4C", "#9E402E"
CREAM, CREAM_L, SAGE, TEAL = "#EBDDBE", "#F4ECD8", "#5F7A6B", "#4F7FB0"
TILE, TILE_D = "#C46A45", "#9C4F32"
GLASS, LAMP, IRON, IRON_L = "#3B4F60", "#FFE27A", "#2A2A2E", "#4A4E54"
RED, RED_D = "#CC1F1A", "#9E2E24"
LEAD, LEAD_D, GOLD = "#8E949B", "#5A5F66", "#E0B030"
HAZE_A, HAZE_B, HAZE_C, HAZE_D = "#5A4A7A", "#6F7F95", "#8D8770", "#40335A"
SIMIT, SIMIT_D = "#C48D55", "#8A4A22"
RUBBER = "#1A1A1C"
WHITE, NAVY, FUNNEL = "#F2F2F7", "#172438", "#F5CC1A"
AWN_A, AWN_B = "#C8403A", "#EFEFEA"
POT = "#5E9B4F"


def box(mb, x0, x1, y0, y1, z0, z1, col, skip=("-z",), top=None):
    F.b2(mb, x0, x1, y0, y1, z0, z1, col, top=top, skip=skip)


def win_front(mb, x, y, z, w, h, frame, glass=GLASS, out=0.05):
    """A window on a wall facing +Y at plane y: a frame slab and a glass slab proud of it, a mullion."""
    box(mb, x - w / 2 - 0.09, x + w / 2 + 0.09, y, y + out, z - 0.09, z + h + 0.09, frame, skip=("-y",))
    box(mb, x - w / 2, x + w / 2, y + out, y + out + 0.02, z, z + h, glass, skip=("-y",))


def win_side(mb, x, y, z, w, h, sign, frame, glass=GLASS, out=0.05):
    """The same on a wall facing +X (sign 1) or -X (sign -1) at plane x."""
    if sign > 0:
        box(mb, x, x + out, y - w / 2 - 0.09, y + w / 2 + 0.09, z - 0.09, z + h + 0.09, frame, skip=("-x",))
        box(mb, x + out, x + out + 0.02, y - w / 2, y + w / 2, z, z + h, glass, skip=("-x",))
    else:
        box(mb, x - out, x, y - w / 2 - 0.09, y + w / 2 + 0.09, z - 0.09, z + h + 0.09, frame, skip=("+x",))
        box(mb, x - out - 0.02, x - out, y - w / 2, y + w / 2, z, z + h, glass, skip=("+x",))


def hip_roof(mb, x0, x1, y0, y1, z0, z1, col, soffit, ridge=None):
    """A hipped roof over a rectangle: four slopes to a ridge along the longer side, a soffit under its overhang."""
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    hx, hy = (x1 - x0) / 2, (y1 - y0) / 2
    c = (cx, cy, z0 - 0.5)
    if hx >= hy:
        r0, r1 = (x0 + hy * 0.8, cy, z1), (x1 - hy * 0.8, cy, z1)
        mb.face([(x0, y0, z0), (x1, y0, z0), r1, r0], col, away=c)
        mb.face([(x1, y1, z0), (x0, y1, z0), r0, r1], col, away=c)
        mb.face([(x0, y1, z0), (x0, y0, z0), r0], col, away=c)
        mb.face([(x1, y0, z0), (x1, y1, z0), r1], col, away=c)
    else:
        r0, r1 = (cx, y0 + hx * 0.8, z1), (cx, y1 - hx * 0.8, z1)
        mb.face([(x0, y0, z0), (x1, y0, z0), r0], col, away=c)
        mb.face([(x1, y1, z0), (x0, y1, z0), r1], col, away=c)
        mb.face([(x0, y1, z0), (x0, y0, z0), r0, r1], col, away=c)
        mb.face([(x1, y0, z0), (x1, y1, z0), r1, r0], col, away=c)
    mb.face([(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)], soffit, hint=(0, 0, -1))


def house(w, d, h, floors, wall, trim, roof, base, bay_w, shop=False, sides=True):
    """Wooden Ottoman house: a stone ground floor, jettied bay windows (cumba) on the upper floors, deep eaves."""

    def make(mb):
        xw = w / 2 - 0.35
        y0, y1 = -d / 2 + 0.2, d / 2 - 1.0
        g = 3.0                     # ground floor's height
        eave = h - min(2.0, w * 0.17)
        fh = (eave - g) / floors
        # Ground floor in stone, the wood above it standing a little over it.
        box(mb, -xw, xw, y0, y1, 0, g, base)
        box(mb, -xw - 0.08, xw + 0.08, y0 - 0.08, y1 + 0.08, g, eave, wall, skip=("+z",))
        # The floor bands round the house (planks over the joists).
        for k in range(floors):
            z = g + k * fh
            box(mb, -xw - 0.14, xw + 0.14, y0 - 0.14, y1 + 0.14, z + 0.02, z + 0.2, trim, skip=())
        # Corner posts.
        for sx in (-1, 1):
            box(mb, sx * xw - 0.2, sx * xw + 0.2, y1 - 0.06, y1 + 0.17, g + 0.2, eave, trim, skip=("-z", "+z", "-y"))
        # The bay: a box over the street on sloped brackets, windows all along it.
        bx = bay_w / 2
        by1 = d / 2 - 0.04
        z0 = g + 0.75
        z1 = eave - 0.25
        wallf = y1 + 0.08
        box(mb, -bx, bx, wallf, by1, z0, z1, wall, skip=("-z", "-y"))
        c = (0, wallf - 0.2, z0 + 0.3)
        mb.face([(-bx, by1, z0), (bx, by1, z0), (bx * 0.8, wallf, z0 - 0.7), (-bx * 0.8, wallf, z0 - 0.7)], trim, away=c)
        mb.face([(-bx, wallf, z0), (-bx, by1, z0), (-bx * 0.8, wallf, z0 - 0.7)], trim, away=c)
        mb.face([(bx, by1, z0), (bx, wallf, z0), (bx * 0.8, wallf, z0 - 0.7)], trim, away=c)
        count = max(2, int(bay_w / 1.7))
        for k in range(floors):
            zb = g + k * fh + 0.95
            wh = min(1.7, fh - 1.1)
            for n in range(count):
                x = -bx + (n + 0.5) * bay_w / count
                win_front(mb, x, by1, zb, 0.85, wh, trim)
            win_side(mb, bx, (wallf + by1) / 2, zb, 0.5, wh, 1, trim, out=0.03)
            win_side(mb, -bx, (wallf + by1) / 2, zb, 0.5, wh, -1, trim, out=0.03)
            # Beside the bay.
            for sx in (-1, 1):
                x = sx * (bx + (xw - bx) / 2)
                if xw - bx > 1.1:
                    win_front(mb, x, wallf, zb, 0.7, wh, trim)
            if sides:
                for sx in (-1, 1):
                    win_side(mb, sx * (xw + 0.08), y1 - 2.2, zb, 1.0, wh, sx, trim)
                    win_side(mb, sx * (xw + 0.08), y0 + 2.6, zb, 1.0, wh, sx, trim)
        # The street front of the ground floor.
        yf = y1
        if shop:
            box(mb, -xw + 0.5, xw - 0.5, yf, yf + 0.1, 0.5, 2.4, trim, skip=("-y", "-z"))
            box(mb, -xw + 0.65, -0.75, yf + 0.1, yf + 0.13, 0.65, 2.25, GLASS, skip=("-y", "-z"))
            box(mb, 0.75, xw - 0.65, yf + 0.1, yf + 0.13, 0.65, 2.25, GLASS, skip=("-y", "-z"))
            box(mb, -0.6, 0.6, yf + 0.1, yf + 0.14, 0.02, 2.25, WOOD_DK, skip=("-y", "-z"))
            # A striped awning.
            n = int((2 * xw - 0.6) / 0.8)
            ax = (2 * xw - 0.6) / n
            for k in range(n):
                xa, xb = -xw + 0.3 + k * ax, -xw + 0.3 + (k + 1) * ax
                col = AWN_A if k % 2 == 0 else AWN_B
                mb.face([(xa, yf + 0.3, 2.85), (xb, yf + 0.3, 2.85), (xb, yf + 0.98, 2.4), (xa, yf + 0.98, 2.4)], col, hint=(0, 0.5, 1))
        else:
            box(mb, -0.8, 0.8, yf, yf + 0.09, 0.0, 2.4, trim, skip=("-y", "-z"))
            box(mb, -0.6, 0.6, yf + 0.09, yf + 0.12, 0.0, 2.25, WOOD_DK, skip=("-y", "-z"))
            for sx in (-1, 1):
                x = sx * (xw * 0.6 + 0.3)
                win_front(mb, x, yf, 1.0, 1.0, 1.4, trim)
        # Eaves and tile roof to the part's full size.
        hip_roof(mb, -w / 2, w / 2, -d / 2, d / 2, eave, h - 0.0, roof, WOOD_DK)
        # A chimney through the slope.
        box(mb, xw * 0.45, xw * 0.45 + 0.7, -d * 0.2, -d * 0.2 + 0.7, eave + 0.2, h - 0.15, BRICK_D, skip=("-z",))
        box(mb, xw * 0.45 - 0.08, xw * 0.45 + 0.78, -d * 0.2 - 0.08, -d * 0.2 + 0.78, h - 0.15, h, STONE_D, skip=("-z",))

    return make


# ---------------------------------------------------------------- the tram
def tram(mb):
    hw, hl = 1.25, 6.3
    # Under frame and bogies.
    box(mb, -1.05, 1.05, -hl + 0.2, hl - 0.2, 0.42, 0.62, IRON, skip=())
    for by in (-3.9, 3.9):
        box(mb, -1.0, 1.0, by - 1.0, by + 1.0, 0.16, 0.42, IRON_L, skip=("+z", "-z"))
        for wy in (-0.7, 0.7):
            for sx in (-1, 1):
                x0, x1 = (sx * 0.7, sx * 0.95) if sx > 0 else (sx * 0.95, sx * 0.7)
                n = 8
                pts = [(by + wy + 0.34 * math.cos(2 * math.pi * i / n), 0.36 + 0.34 * math.sin(2 * math.pi * i / n)) for i in range(n)]
                for i in range(n):
                    a, b = pts[i], pts[(i + 1) % n]
                    xo = x1 if sx > 0 else x0
                    xi = x0 if sx > 0 else x1
                    mb.face([(xo, a[0], a[1]), (xo, b[0], b[1]), (xi, b[0], b[1]), (xi, a[0], a[1])], RUBBER, away=(sx * 0.82, by + wy, 0.36))
                mb.face([(xo, p[0], p[1]) for p in pts], IRON_L, hint=(sx, 0, 0))
    # Lower body red, the upper cream, a gold line between.
    box(mb, -hw, hw, -hl, hl, 0.62, 1.58, RED, skip=("-z", "+z"))
    box(mb, -hw - 0.02, hw + 0.02, -hl - 0.02, hl + 0.02, 1.58, 1.68, GOLD, skip=("-z", "+z"))
    box(mb, -hw, hw, -hl, hl, 1.68, 2.78, CREAM_L, skip=("-z", "+z"))
    # Floor closes the underside of the body.
    mb.face([(-hw, -hl, 0.62), (hw, -hl, 0.62), (hw, hl, 0.62), (-hw, hl, 0.62)], RED_D, hint=(0, 0, -1))
    # Windows along each side, doors at the quarter points.
    for sx in (-1, 1):
        for k in range(-4, 5):
            y = k * 1.28
            if abs(k) == 3:
                # A door: dark with a tall pane.
                if sx > 0:
                    box(mb, hw, hw + 0.03, y - 0.5, y + 0.5, 0.72, 2.6, WOOD_DK, skip=("-x", "-z"))
                    box(mb, hw + 0.03, hw + 0.05, y - 0.38, y + 0.38, 1.2, 2.5, GLASS, skip=("-x", "-z"))
                else:
                    box(mb, -hw - 0.03, -hw, y - 0.5, y + 0.5, 0.72, 2.6, WOOD_DK, skip=("+x", "-z"))
                    box(mb, -hw - 0.05, -hw - 0.03, y - 0.38, y + 0.38, 1.2, 2.5, GLASS, skip=("+x", "-z"))
                continue
            if sx > 0:
                box(mb, hw, hw + 0.04, y - 0.5, y + 0.5, 1.82, 2.6, GLASS, skip=("-x", "-z"))
            else:
                box(mb, -hw - 0.04, -hw, y - 0.5, y + 0.5, 1.82, 2.6, GLASS, skip=("+x", "-z"))
    # Both ends alike: a windscreen, a lamp, a number board, a bumper.
    for sy in (-1, 1):
        y = sy * hl
        y0, y1 = (y, y + 0.04) if sy > 0 else (y - 0.04, y)
        out = "-y" if sy > 0 else "+y"
        box(mb, -0.85, 0.85, y0, y1, 1.82, 2.62, GLASS, skip=(out, "-z"))
        y0, y1 = (y, y + 0.05) if sy > 0 else (y - 0.05, y)
        box(mb, -0.28, 0.28, y0, y1, 1.0, 1.4, LAMP, skip=(out, "-z"))
        by0, by1 = (hl, hl + 0.2) if sy > 0 else (-hl - 0.2, -hl)
        box(mb, -1.1, 1.1, by0, by1, 0.42, 0.62, IRON, skip=(out,))
    # The roof, its overhang the part's full width and length, a lantern on it, the trolley pole.
    rx, ry = 1.3, 6.5
    mb.face([(-rx, -ry, 2.78), (rx, -ry, 2.78), (rx, ry, 2.78), (-rx, ry, 2.78)], WOOD_DK, hint=(0, 0, -1))
    c = (0, 0, 2.2)
    mb.face([(-rx, -ry, 2.78), (rx, -ry, 2.78), (0.75, -ry + 0.9, 3.14), (-0.75, -ry + 0.9, 3.14)], CREAM, away=c)
    mb.face([(rx, ry, 2.78), (-rx, ry, 2.78), (-0.75, ry - 0.9, 3.14), (0.75, ry - 0.9, 3.14)], CREAM, away=c)
    mb.face([(rx, -ry, 2.78), (rx, ry, 2.78), (0.75, ry - 0.9, 3.14), (0.75, -ry + 0.9, 3.14)], CREAM, away=c)
    mb.face([(-rx, ry, 2.78), (-rx, -ry, 2.78), (-0.75, -ry + 0.9, 3.14), (-0.75, ry - 0.9, 3.14)], CREAM, away=c)
    mb.face([(-0.75, -ry + 0.9, 3.14), (0.75, -ry + 0.9, 3.14), (0.75, ry - 0.9, 3.14), (-0.75, ry - 0.9, 3.14)], LEAD, hint=(0, 0, 1))
    box(mb, -0.3, 0.3, -2.6, 2.6, 3.14, 3.3, LEAD_D, skip=("-z",))
    box(mb, -0.2, 0.2, -0.3, 0.3, 3.3, 3.44, IRON, skip=("-z",))
    F.beam(mb, (0, 0, 3.4), (0, 2.8, 3.86), 0.07, IRON)
    F.beam(mb, (-0.22, 2.8, 3.86), (0.22, 2.8, 3.86), 0.06, IRON_L)
    # The bottom of the part: track guards reach the rail.
    box(mb, -0.9, 0.9, -5.6, -5.4, 0.0, 0.42, IRON, skip=("+z",))
    box(mb, -0.9, 0.9, 5.4, 5.6, 0.0, 0.42, IRON, skip=("+z",))


# ---------------------------------------------------------------- the simit cart
def ring(mb, cx, cy, z, r=0.13, t=0.04):
    n = 6
    prof = [(r - t, z), (r, z - t), (r + t, z), (r, z + t), (r - t, z)]
    F.revolve(mb, list(reversed(prof)), n, [SIMIT, SIMIT_D, SIMIT_D, SIMIT], cx=cx, cy=cy)


def simit(mb):
    # 2.06 long (X), 1.48 wide with its parasol, 2.4 high. Two wheels at +X end, a handle at -X.
    box(mb, -0.75, 0.55, -0.42, 0.42, 0.55, 0.95, RED, skip=())
    box(mb, -0.8, 0.6, -0.46, 0.46, 0.95, 1.0, CREAM, skip=())
    # Glass case with rings on two shelves, four posts.
    for sx, sy in ((-1, -1), (-1, 1), (1, -1), (1, 1)):
        x = -0.1 + sx * 0.62
        y = sy * 0.4
        box(mb, x - 0.025, x + 0.025, y - 0.025, y + 0.025, 1.0, 1.68, IRON_L, skip=("-z", "+z"))
    box(mb, -0.76, 0.56, -0.44, 0.44, 1.68, 1.73, RED_D, skip=())
    box(mb, -0.6, 0.4, -0.28, 0.28, 1.28, 1.31, CREAM_L, skip=())
    for k, (x, y, z) in enumerate(((-0.42, -0.14, 1.06), (-0.42, 0.14, 1.06), (-0.1, -0.14, 1.06), (-0.1, 0.14, 1.06), (0.22, -0.14, 1.06), (0.22, 0.14, 1.06),
                                   (-0.32, 0.0, 1.38), (0.0, 0.0, 1.38), (0.28, 0.0, 1.38))):
        ring(mb, x, y, z)
    # Glass panes (front and back), slightly set in.
    mb.face([(-0.62, 0.38, 1.0), (0.42, 0.38, 1.0), (0.42, 0.38, 1.68), (-0.62, 0.38, 1.68)], GLASS, hint=(0, 1, 0))
    mb.face([(0.42, -0.38, 1.0), (-0.62, -0.38, 1.0), (-0.62, -0.38, 1.68), (0.42, -0.38, 1.68)], GLASS, hint=(0, -1, 0))
    # Wheels along Y.
    for sy, (a, b) in ((1, (0.46, 0.56)), (-1, (-0.56, -0.46))):
        F.cylY(mb, 0.3, 0.32, a, b, 0.32, 10, RUBBER, cap=IRON_L)
    F.beam(mb, (0.3, -0.5, 0.32), (0.3, 0.5, 0.32), 0.05, IRON)
    # Legs at the handle's end.
    for sy in (-1, 1):
        F.beam(mb, (-0.65, sy * 0.36, 0.55), (-0.68, sy * 0.36, 0.0), 0.05, IRON)
    # The handle.
    F.beam(mb, (-0.75, -0.36, 0.86), (-1.05, -0.36, 0.95), 0.05, IRON_L)
    F.beam(mb, (-0.75, 0.36, 0.86), (-1.05, 0.36, 0.95), 0.05, IRON_L)
    F.beam(mb, (-1.05, -0.38, 0.95), (-1.05, 0.38, 0.95), 0.05, IRON)
    # The parasol: to the part's top and full width.
    F.beam(mb, (0.45, 0.0, 1.0), (0.45, 0.0, 2.38), 0.05, IRON_L)
    n = 8
    rim = [(0.25 + 0.8 * math.cos(2 * math.pi * i / n + math.pi / 8), 0.8 * math.sin(2 * math.pi * i / n + math.pi / 8)) for i in range(n)]
    for i in range(n):
        a, b = rim[i], rim[(i + 1) % n]
        mb.face([(a[0], a[1], 2.0), (b[0], b[1], 2.0), (0.25, 0.0, 2.4)], AWN_A if i % 2 else AWN_B, away=(0.25, 0, 1.9))
    mb.face([(p[0], p[1], 2.0) for p in rim], IRON_L, hint=(0, 0, -1))


# ---------------------------------------------------------------- domes and minarets
def dome(mb, cx, cy, z, r, col, n=12, finial=True):
    prof = [(r, z)]
    for k in range(1, 5):
        a = k / 4 * math.pi / 2
        prof.append((max(r * math.cos(a), 0.0), z + r * math.sin(a)))
    F.revolve(mb, list(reversed(prof)), n, [col] * 4, cx=cx, cy=cy)
    if finial:
        F.cyl(mb, cx, cy, z + r - 0.05 * r, z + r * 1.22, 0.04 * r + 0.03, 0.01, 4, GOLD, bottom=False)


def minaret(mb, cx, cy, h, r, col, cap, n=8, tiers=2):
    F.cyl(mb, cx, cy, 0.0, h * 0.12, r * 1.25, r * 1.25, n, col, bottom=False)
    z = h * 0.12
    F.cyl(mb, cx, cy, z, h * 0.72, r * 1.05, r * 0.82, n, col, bottom=False)
    for t in range(tiers):
        # Balconies: a ring wider than the shaft.
        zb = h * (0.46 + 0.26 * t + (0.0 if tiers > 1 else 0.26))
        F.cyl(mb, cx, cy, zb - h * 0.012, zb + h * 0.012, r * 1.35, r * 1.35, n, col)
    F.cyl(mb, cx, cy, h * 0.72, h * 0.82, r * 0.82, r * 0.68, n, col, bottom=False)
    F.cyl(mb, cx, cy, h * 0.82, h, r * 0.72, 0.0, n, cap, bottom=False)


def mosque(mb):
    # 36 x 36 x 44: a stepped mass of domes, four minarets on the corners of a stone court.
    box(mb, -18, 18, -18, 18, 0, 0.55, MARBLE_D)
    b = 11.0
    box(mb, -b, b, -b, b, 0.55, 12.0, MARBLE, skip=("-z",))
    # Arched window panels on all four sides.
    for s in (-1, 1):
        for k in (-2, -1, 0, 1, 2):
            if s > 0 and k == 0:
                continue
            x = k * 3.8
            box(mb, x - 0.8, x + 0.8, (b if s > 0 else -b - 0.06), (b + 0.06 if s > 0 else -b), 3.0, 8.2, STONE, skip=("-y" if s > 0 else "+y", "-z"))
            box(mb, x - 0.5, x + 0.5, (b + 0.06 if s > 0 else -b - 0.09), (b + 0.09 if s > 0 else -b - 0.06), 3.3, 7.6, GLASS, skip=("-y" if s > 0 else "+y", "-z"))
            y = k * 3.8
            box(mb, (b if s > 0 else -b - 0.06), (b + 0.06 if s > 0 else -b), y - 0.8, y + 0.8, 3.0, 8.2, STONE, skip=("-x" if s > 0 else "+x", "-z"))
            box(mb, (b + 0.06 if s > 0 else -b - 0.09), (b + 0.09 if s > 0 else -b - 0.06), y - 0.5, y + 0.5, 3.3, 7.6, GLASS, skip=("-x" if s > 0 else "+x", "-z"))
    # The portal.
    box(mb, -2.8, 2.8, b, b + 0.8, 0.55, 10.5, MARBLE_D, skip=("-y", "-z"))
    box(mb, -1.8, 1.8, b + 0.8, b + 0.86, 0.55, 8.0, WOOD_DK, skip=("-y", "-z"))
    # Four half domes on drums and small corner domes, the great dome over a drum of windows.
    for sx, sy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        dome(mb, sx * 6.8, sy * 6.8, 12.0, 4.2, LEAD, n=10, finial=False)
    for sx, sy in ((1, 1), (-1, 1), (1, -1), (-1, -1)):
        F.cyl(mb, sx * 8.2, sy * 8.2, 12.0, 13.2, 2.1, 2.1, 8, MARBLE, bottom=False)
        dome(mb, sx * 8.2, sy * 8.2, 13.2, 2.1, LEAD, n=8)
    F.cyl(mb, 0, 0, 12.0, 17.4, 8.6, 8.2, 16, MARBLE, bottom=False, top=MARBLE)
    for k in range(8):
        a = k * math.pi / 4 + math.pi / 8
        x, y = math.cos(a), math.sin(a)
        F.beam(mb, (x * 8.42, y * 8.42, 13.2), (x * 8.42, y * 8.42, 16.4), 0.9, GLASS, 0.06)
    dome(mb, 0, 0, 17.4, 8.2, LEAD, n=16)
    # Minarets to the part's corners and top.
    for sx, sy in ((1, 1), (-1, 1), (1, -1), (-1, -1)):
        px, py = sx * 16.6, sy * 16.6
        # Stands from the court up; the shaft's base is drawn from z 0 inside the court slab.
        minaret(mb, px, py, 44.0, 1.1, MARBLE, LEAD_D, n=10)


# ---------------------------------------------------------------- the far skyline
def skyline(mb):
    # 320 x 37.3 x 90: hills of houses in three hazy layers with mosques and minarets on them.
    def hill(y, col, base, heights):
        n = len(heights) - 1
        for k in range(n):
            xa, xb = -160 + 320 * k / n, -160 + 320 * (k + 1) / n
            mb.face([(xa, y, 0), (xb, y, 0), (xb, y, base + heights[k + 1]), (xa, y, base + heights[k])], col, hint=(0, 1, 0))

    back = [8, 14, 22, 26, 30, 28, 20, 16, 22, 30, 34, 30, 24, 18, 14, 12, 10]
    hill(-14, HAZE_D, 6, back)
    mid = [6, 10, 12, 18, 16, 12, 10, 16, 22, 24, 20, 15, 12, 16, 20, 14, 8]
    hill(-2, HAZE_A, 3, mid)
    # A row of roofs in front.
    x = -158.0
    k = 0
    while x < 156.0:
        w = 5.0 + (k * 7 % 5)
        h = 6.0 + (k * 11 % 7)
        y = 8.0 + (k * 3 % 4)
        box(mb, x, x + w, y, y + 5.0, 0, h, HAZE_B if k % 3 else HAZE_C, skip=("-z",))
        k += 1
        x += w + 0.4

    def great_mosque(cx, y, z, s, minarets):
        box(mb, cx - 11 * s, cx + 11 * s, y - 8 * s, y + 8 * s, z, z + 9 * s, HAZE_C, skip=("-z",))
        F.cyl(mb, cx, y, z + 9 * s, z + 12 * s, 6.4 * s, 6.0 * s, 12, HAZE_C, bottom=False)
        dome(mb, cx, y, z + 12 * s, 6.0 * s, HAZE_B, n=12)
        for dx in (-8.5, 8.5):
            dome(mb, cx + dx * s, y, z + 9 * s, 3.2 * s, HAZE_B, n=8, finial=False)
        for mx in minarets:
            h = 31 * s
            px = cx + mx * s
            F.cyl(mb, px, y + 9 * s, z, z + h * 0.8, 0.95 * s, 0.7 * s, 6, HAZE_C, bottom=False)
            F.cyl(mb, px, y + 9 * s, z + h * 0.55, z + h * 0.58, 1.35 * s, 1.35 * s, 6, HAZE_C)
            F.cyl(mb, px, y + 9 * s, z + h * 0.8, z + h, 0.7 * s, 0.0, 6, HAZE_B, bottom=False)

    great_mosque(-104, -2, 21, 1.45, (-13, 13))
    great_mosque(-22, -6, 26, 1.8, (-14, 14, -21, 21))
    great_mosque(78, -2, 24, 1.5, (-13, 13))
    great_mosque(136, -6, 14, 1.0, (-12, 12))
    # A round stone tower on the crest (for the Galata feel).
    F.cyl(mb, 32, -4, 20, 52, 4.8, 4.3, 10, HAZE_C, bottom=False)
    F.cyl(mb, 32, -4, 52, 55, 5.0, 5.0, 10, HAZE_B)
    F.cyl(mb, 32, -4, 55, 66, 4.9, 0.0, 10, HAZE_D, bottom=False)
    # Lone minarets and cypresses over the roofs, the tallest setting the part's height.
    for x, y, z, h in ((-150, 2, 10, 34), (-60, 6, 16, 30), (8, 7, 12, 30), (118, 7, 14, 38), (-136, 7, 5, 30)):
        F.cyl(mb, x, y, z, z + h * 0.8, 0.9, 0.65, 6, HAZE_C, bottom=False)
        F.cyl(mb, x, y, z + h * 0.55, z + h * 0.58, 1.3, 1.3, 6, HAZE_C)
        F.cyl(mb, x, y, z + h * 0.8, z + h, 0.65, 0.0, 6, HAZE_B, bottom=False)
    F.cyl(mb, -22 + 21 * 1.8, -6 + 9 * 1.8, 26 + 31 * 1.8, 90.0, 0.2, 0.0, 4, HAZE_D, bottom=False)
    # The part's full depth: a low sea wall along the front, the back hill's back edge.
    box(mb, -160, 160, 16.2, 16.9, 0, 1.2, HAZE_D, skip=("-z",))
    box(mb, -160, -150, -15, -13, 0, 8, HAZE_D, skip=("-z",))


# ---------------------------------------------------------------- street furniture
def tram_stop(mb):
    # 3 x 16 x 3.2: a low platform on the tramway, a canopy on two rows of posts, a bench, a sign.
    box(mb, -1.5, 1.5, -8, 8, 0, 0.3, MARBLE_D)
    box(mb, -1.5, 1.5, -8.0, -7.7, 0.3, 0.32, STONE_D, skip=("-z",))
    box(mb, -1.5, 1.5, 7.7, 8.0, 0.3, 0.32, STONE_D, skip=("-z",))
    for y in (-4.5, -1.5, 1.5, 4.5):
        box(mb, -0.1, 0.1, y - 0.1, y + 0.1, 0.3, 2.9, RED_D, skip=("-z",))
    # The canopy: two slopes to a ridge.
    c = (0, 0, 2.5)
    mb.face([(-1.4, -6, 2.9), (0, -6, 3.2), (0, 6, 3.2), (-1.4, 6, 2.9)], WOOD_LT, away=c)
    mb.face([(0, -6, 3.2), (1.4, -6, 2.9), (1.4, 6, 2.9), (0, 6, 3.2)], WOOD_LT, away=c)
    mb.face([(-1.4, -6, 2.9), (0, -6, 3.2), (1.4, -6, 2.9)], RED_D, away=c)
    mb.face([(1.4, 6, 2.9), (0, 6, 3.2), (-1.4, 6, 2.9)], RED_D, away=c)
    mb.face([(-1.4, -6, 2.9), (1.4, -6, 2.9), (1.4, 6, 2.9), (-1.4, 6, 2.9)], WOOD_DK, hint=(0, 0, -1))
    # Benches.
    for y in (-3, 3):
        box(mb, -0.28, 0.28, y - 1.2, y + 1.2, 0.72, 0.8, WOOD_MD, skip=())
        for yy in (y - 1, y + 1):
            box(mb, -0.2, 0.2, yy - 0.05, yy + 0.05, 0.3, 0.72, IRON, skip=("-z", "+z"))
    # The sign at one end, a lamp at the other.
    box(mb, -0.05, 0.05, -7.4, -7.3, 0.3, 2.5, IRON, skip=("-z",))
    box(mb, -0.55, 0.55, -7.42, -7.28, 2.2, 2.8, TEAL, skip=())
    box(mb, -0.05, 0.05, 7.3, 7.4, 0.3, 2.6, IRON, skip=("-z",))
    box(mb, -0.14, 0.14, 7.21, 7.49, 2.6, 2.86, LAMP, skip=())


def wall(mb):
    # 2.43 x 20 x 9: the old land walls, stone with brick courses, merlons on top, a square tower in the middle.
    hw = 0.95
    z = 0.0
    k = 0
    while z < 7.2:
        h = 1.5 if k % 2 == 0 else 0.42
        col = (STONE if k % 4 == 0 else "#8C8578") if k % 2 == 0 else BRICK_D
        out = 0.0 if k % 2 == 0 else 0.05
        box(mb, -hw - out, hw + out, -10, 10, z, min(z + h, 7.2), col, skip=("-z", "+z"))
        z += h
        k += 1
    mb.face([(-hw, -10, 7.2), (hw, -10, 7.2), (hw, 10, 7.2), (-hw, 10, 7.2)], "#8C8578", hint=(0, 0, 1))
    n = 11
    for i in range(n):
        y = -10 + (i + 0.5) * 20.0 / n
        for sx in (-1, 1):
            x0, x1 = (hw - 0.4, hw) if sx > 0 else (-hw, -hw + 0.4)
            box(mb, x0, x1, y - 0.42, y + 0.42, 7.2, 8.05, STONE, skip=("-z",))
    # The tower: wider than the wall, to the part's full thickness and height.
    box(mb, -1.2, 1.2, -3.0, 3.0, 0.0, 8.5, "#8C8578", skip=("-z", "+z"))
    mb.face([(-1.2, -3, 8.5), (1.2, -3, 8.5), (1.2, 3, 8.5), (-1.2, 3, 8.5)], STONE_D, hint=(0, 0, 1))
    for sx in (-1, 1):
        for y in (-2.2, 0.0, 2.2):
            x0, x1 = (0.75, 1.2) if sx > 0 else (-1.2, -0.75)
            box(mb, x0, x1, y - 0.42, y + 0.42, 8.5, 9.0, STONE, skip=("-z",))
        for y in (-1.0, 1.0):
            if sx > 0:
                box(mb, 1.2, 1.215, y - 0.3, y + 0.3, 5.0, 6.4, GLASS, skip=("-x", "-z"))
            else:
                box(mb, -1.215, -1.2, y - 0.3, y + 0.3, 5.0, 6.4, GLASS, skip=("+x", "-z"))


def sea_rail(mb):
    # 0.25 x 6 x 1.1: an iron promenade rail, three posts, two bars.
    for y in (-2.9, 0.0, 2.9):
        box(mb, -0.05, 0.05, y - 0.05, y + 0.05, 0.0, 1.02, IRON, skip=("-z", "+z"))
        box(mb, -0.125, 0.125, y - 0.1, y + 0.1, 1.02, 1.1, IRON_L, skip=())
    box(mb, -0.03, 0.03, -3, 3, 0.86, 0.92, IRON, skip=())
    box(mb, -0.03, 0.03, -3, 3, 0.45, 0.5, IRON, skip=())


def ferry(mb):
    # 9 x 40 x 13: a white city ferry, dark hull, a yellow funnel with a black top. Pointed both ways, like the real ones.
    hw, hl = 4.5, 20.0
    hull = [(-hw * 0.3, -hl), (hw * 0.3, -hl), (hw, -hl * 0.55), (hw, hl * 0.55), (hw * 0.3, hl), (-hw * 0.3, hl), (-hw, hl * 0.55), (-hw, -hl * 0.55)]
    F.pprism(mb, hull, 0.0, 3.0, NAVY, top=CREAM, bottom=False)
    cabin = [(-hw * 0.72, -hl * 0.55), (hw * 0.72, -hl * 0.55), (hw * 0.72, hl * 0.55), (-hw * 0.72, hl * 0.55)]
    F.pprism(mb, cabin, 3.0, 5.6, WHITE, top=CREAM_L, bottom=False)
    roof = [(-hw * 0.6, -hl * 0.42), (hw * 0.6, -hl * 0.42), (hw * 0.6, hl * 0.42), (-hw * 0.6, hl * 0.42)]
    F.pprism(mb, roof, 5.6, 7.6, WHITE, top=LEAD, bottom=False)
    for s in (-1, 1):
        for k in range(-5, 6):
            y = k * 3.0
            x0, x1 = (hw * 0.72, hw * 0.72 + 0.04) if s > 0 else (-hw * 0.72 - 0.04, -hw * 0.72)
            box(mb, x0, x1, y - 1.0, y + 1.0, 3.8, 5.0, GLASS, skip=("-x" if s > 0 else "+x", "-z"))
        for k in range(-3, 4):
            y = k * 2.2
            x0, x1 = (hw * 0.6, hw * 0.6 + 0.04) if s > 0 else (-hw * 0.6 - 0.04, -hw * 0.6)
            box(mb, x0, x1, y - 0.8, y + 0.8, 6.2, 7.2, GLASS, skip=("-x" if s > 0 else "+x", "-z"))
    # Funnel and bridges.
    F.cyl(mb, 0, 0, 7.6, 11.4, 1.5, 1.4, 10, FUNNEL, bottom=False, top=RUBBER)
    F.cyl(mb, 0, 0, 11.4, 12.2, 1.4, 1.4, 10, RUBBER, bottom=False)
    F.beam(mb, (0, 5.5, 7.6), (0, 5.5, 13.0), 0.2, IRON)
    for s in (-1, 1):
        box(mb, -1.6, 1.6, s * 7.6 - 1.2, s * 7.6 + 1.2, 7.6, 9.2, WHITE, skip=("-z",), top=LEAD_D)


PARTS = [
    ("TrafficIstHouse", house(12.0, 11.0, 13.5, 3, WOOD_LT, WOOD_DK, TILE, STONE, 7.0), (12.0, 11.0, 13.5), 1100),
    ("TrafficIstHouseB", house(9.0, 11.0, 16.0, 4, CREAM, WOOD_MD, TILE_D, STONE_D, 5.2), (9.0, 11.0, 16.0), 1200),
    ("TrafficIstHouseC", house(12.0, 11.0, 11.0, 2, WOOD_RED, CREAM, TILE, MARBLE_D, 7.6, shop=True), (12.0, 11.0, 11.0), 1000),
    ("TrafficIstHouseD", house(10.0, 11.0, 14.0, 3, SAGE, CREAM_L, TILE_D, STONE, 6.2, shop=True), (10.0, 11.0, 14.0), 1100),
    ("TrafficIstTram", tram, (2.6, 13.0, 3.9), 1500),
    ("TrafficIstSimit", simit, (2.06, 1.48, 2.4), 1500),
    ("TrafficIstSkyline", skyline, (320.0, 37.3, 90.0), 9000),
    ("TrafficIstMosque", mosque, (36.0, 36.0, 44.0), 4000),
    ("TrafficIstTramStop", tram_stop, (3.0, 16.0, 3.2), 800),
    ("TrafficIstWall", wall, (2.43, 20.0, 9.0), 1000),
    ("TrafficIstSeaRail", sea_rail, (0.25, 6.0, 1.1), 300),
    ("TrafficIstFerry", ferry, (9.0, 40.0, 13.0), 1500),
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
        rep.append({"key": key, "target": list(dims), "raw": [round(v, 3) for v in raw], "tris": tris, "tris_ok": tris <= part[3], "uv_ok": uv_ok})
        print("PART", key, "raw", [round(v, 3) for v in raw], "dims", dims, "tris", tris, "budget", part[3], "uv", uv_ok)
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep}, f, indent=1)
    print("REPORT_WRITTEN", OUT_REPORT)


if __name__ == "__main__":
    main()
