# -*- coding: utf-8 -*-
# NumberStudio.py - SAYI KAPMACA: "Yarisma Studyosu". A TV quiz show set: four podium quadrants, a big screen, a host, an
# audience on three sides, confetti cannons, a lit truss. The closed hall is seen from inside only.
# Run: blender -b --factory-startup --python ArtSource/Maps/_build/NumberStudio.py
# Writes Assets/_Game/Art/Resources/Party/NumberStudio*.fbx, ArtSource/Maps/NumberStudio.blend, ArtSource/Maps/_build/NumberStudio_report.json
#
# Blender (x, y, z) arrives in Unity as (x, z, height) through ArenaKit's half turn. A model's "front" (what faces the floor
# at yaw 0) is Blender -Y (Unity -Z), the audience's is -X. Where the C# depends on a number it is written in NumberStudio.cs.
import bpy, bmesh, math, os, sys, json, random

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402

A = F.A
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "NumberStudio.blend")
OUT_REPORT = os.path.join(HERE, "NumberStudio_report.json")

UP, DOWN = (0, 0, 1), (0, 0, -1)
NAVY, NAVY2, INK = "#16223A", "#1E2E52", "#121214"
WHITE, SILVER, STEEL, STEEL_D = "#F2F2F7", "#C9CDD2", "#8F979F", "#3A3C41"
GOLD, GOLD_D, RED, ROYAL, ROYAL2 = "#FFCC33", "#B58A20", "#D62828", "#1F47B8", "#2A5FA8"
CYAN, MAGENTA, LAMP, LAMP2 = "#22E6FF", "#F2268C", "#FFF2BF", "#FFE27A"
SKIN = ["#FADBBD", "#C48D55", "#E2CFA3", "#8A6A44"]
SHIRTS = ["#2F4468", "#4AA58E", "#F4ECD8"]   # crowd cards in three tones (ART_BIBLE §7.5)
# Map revision (ART_BIBLE §3, colour = surface): the cells' panels matte navy (Plaster) instead of near-black Plastic,
# the ramps' slope marks chalk chevrons instead of gold stripes (yellow is kept for the game's own lights).
PANEL, PANEL2, CHALK = "#2F4468", "#1A2E4D", "#F4ECD8"


def q(mb, pts, col, normal):
    mb.face(pts, col, hint=normal)


def rect_z(x0, x1, y0, y1, z):
    return [(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)]


def clip_half(poly, a, b, c):
    """The part of a 2D polygon where a*x + b*y <= c."""
    out = []
    n = len(poly)
    for i in range(n):
        p, r = poly[i], poly[(i + 1) % n]
        dp, dr = a * p[0] + b * p[1] - c, a * r[0] + b * r[1] - c
        if dp <= 0:
            out.append(p)
        if (dp < 0 < dr) or (dr < 0 < dp):
            t = dp / (dp - dr)
            out.append((p[0] + (r[0] - p[0]) * t, p[1] + (r[1] - p[1]) * t))
    return out


def flat2(mb, poly, z, col):
    if len(poly) >= 3:
        q(mb, [(p[0], p[1], z) for p in poly], col, UP)


def square_ring_top(mb, r0, r1, z, col):
    """A flat ring between the squares of half-width r0 < r1."""
    for s in (-1, 1):
        q(mb, [(-r1, s * r1, z), (r1, s * r1, z), (r0, s * r0, z), (-r0, s * r0, z)], col, UP)
        q(mb, [(s * r1, -r1, z), (s * r1, r1, z), (s * r0, r0, z), (s * r0, -r0, z)], col, UP)


def square_wall(mb, r, z0, z1, col, inward):
    """Vertical faces all round the square of half-width r; facing in (a groove's far side) or out."""
    for s in (-1, 1):
        k = -s if inward else s
        q(mb, [(-r, s * r, z0), (r, s * r, z0), (r, s * r, z1), (-r, s * r, z1)], col, (0, k, 0))
        q(mb, [(s * r, -r, z0), (s * r, r, z0), (s * r, r, z1), (s * r, -r, z1)], col, (k, 0, 0))


# ---------------------------------------------------------------- the cells
H_CELL, R_CHAMFER, R_FRAME, R_GROOVE = 2.46, 2.41, 2.18, 2.06
Z_TOP, Z_GROOVE, Z_PANEL = 1.0, 0.982, 0.99


def cell_shell(mb, body, frame, rim, lamp):
    """Everything but the panel: lit band on the sides, a frame with corner lamps, a lit groove. The top is at z = 1 (the collider's)."""
    h = H_CELL
    q(mb, rect_z(-h, h, -h, h, 0.0), body, DOWN)
    for z0, z1, c in ((0.0, 0.72, body), (0.72, 0.86, rim), (0.86, 0.96, body)):
        square_wall(mb, h, z0, z1, c, False)
    # the chamfer round the top
    for s in (-1, 1):
        q(mb, [(-h, s * h, 0.96), (h, s * h, 0.96), (R_CHAMFER, s * R_CHAMFER, Z_TOP), (-R_CHAMFER, s * R_CHAMFER, Z_TOP)], frame, (0, s, 1))
        q(mb, [(s * h, -h, 0.96), (s * h, h, 0.96), (s * R_CHAMFER, R_CHAMFER, Z_TOP), (s * R_CHAMFER, -R_CHAMFER, Z_TOP)], frame, (s, 0, 1))
    # the frame: four strips between four lamps
    a, b = R_FRAME, R_CHAMFER
    for s in (-1, 1):
        q(mb, rect_z(-a, a, min(s * a, s * b), max(s * a, s * b), Z_TOP), frame, UP)
        q(mb, rect_z(min(s * a, s * b), max(s * a, s * b), -a, a, Z_TOP), frame, UP)
        for t in (-1, 1):
            q(mb, rect_z(min(s * a, s * b), max(s * a, s * b), min(t * a, t * b), max(t * a, t * b), Z_TOP), lamp, UP)
    square_wall(mb, R_FRAME, Z_GROOVE, Z_TOP, frame, True)
    square_ring_top(mb, R_GROOVE, R_FRAME, Z_GROOVE, rim)
    square_wall(mb, R_GROOVE, Z_GROOVE, Z_PANEL, NAVY, False)


def cell(rim):
    def build(mb):
        cell_shell(mb, NAVY, STEEL_D, rim, LAMP)
        r = R_GROOVE
        # the panel: a darker diamond where the digit sits, and four corners (one plane, no overlap)
        flat2(mb, [(r, 0), (0, r), (-r, 0), (0, -r)], Z_PANEL, PANEL)
        for sx, sy in ((1, 1), (-1, 1), (-1, -1), (1, -1)):
            flat2(mb, [(sx * r, sy * r), (0, sy * r), (sx * r, 0)], Z_PANEL, PANEL2)
    return build


def ramp_cell(mb):
    """White frame, gold light, chevrons pointing up the slope (+Y) at both ends; the middle stays dark for the digit."""
    cell_shell(mb, NAVY, SILVER, GOLD, LAMP2)
    r, m = R_GROOVE, 1.25
    flat2(mb, [(-r, -m), (r, -m), (r, m), (-r, m)], Z_PANEL, PANEL)
    for y0, y1 in ((-r, -m), (m, r)):
        for sx in (-1, 1):
            half = [(0, y0), (sx * r, y0), (sx * r, y1), (0, y1)]
            # chevron lines: y + 0.6 |x| = b
            b = y0
            i = 0
            while b < y1 + 0.6 * r:
                piece = clip_half(half, 0.6 * sx, 1.0, b + 0.28)
                piece = clip_half(piece, -0.6 * sx, -1.0, -b)
                flat2(mb, piece, Z_PANEL, CHALK if i % 3 == 0 else PANEL2)
                b += 0.28
                i += 1


def ramp_corner(mb):
    """The four cells at the very middle slope both ways: the same frame, the stripes on the corners, the hot seat."""
    cell_shell(mb, NAVY, SILVER, GOLD, LAMP2)
    r = R_GROOVE
    flat2(mb, [(r, 0), (0, r), (-r, 0), (0, -r)], Z_PANEL, PANEL)
    for sx, sy in ((1, 1), (-1, 1), (-1, -1), (1, -1)):
        tri = [(sx * r, sy * r), (0, sy * r), (sx * r, 0)]
        s0 = r
        i = 0
        while s0 < 2 * r - 1e-6:
            s1 = min(2 * r, s0 + 0.34)
            piece = clip_half(tri, sx, sy, s1)
            piece = clip_half(piece, -sx, -sy, -s0)
            flat2(mb, piece, Z_PANEL, CHALK if i % 3 == 0 else PANEL2)
            s0 = s1
            i += 1


# ---------------------------------------------------------------- under the cells: the skirt, the lattice, the legs
def rise(u):
    """The height of the slope along one axis: flat, up 0.6 m between -5 and +5, flat. (C#: NumberStudio.LineRise)"""
    return 0.0 if u <= -5 else 0.6 if u >= 5 else (u + 5) * 0.06


SKIRT_KNOTS = [-25.4, -5.0, 0.0, 5.0, 25.4]
Z_FLOOR_TO_ZERO = 9.0


def level_colour(h):
    return CYAN if h < 0.25 else (GOLD if h > 0.95 else MAGENTA)


def base(mb):
    outer, inner = 25.4, 25.0
    lift = Z_FLOOR_TO_ZERO - 0.03
    for axis, sign in (("y", -1), ("y", 1), ("x", -1), ("x", 1)):
        other = 0.6 if sign > 0 else 0.0
        normal = (0, sign, 0) if axis == "y" else (sign, 0, 0)

        def pt(c, u, z):
            return (u, sign * c, z) if axis == "y" else (sign * c, u, z)

        for k in range(len(SKIRT_KNOTS) - 1):
            u0, u1 = SKIRT_KNOTS[k], SKIRT_KNOTS[k + 1]
            t0, t1 = lift + other + rise(u0), lift + other + rise(u1)
            col = level_colour(other + rise((u0 + u1) / 2))
            for d0, d1, c in ((0.0, 0.35, WHITE), (0.35, 0.55, col), (0.55, 0.85, NAVY)):
                q(mb, [pt(outer, u0, t0 - d1), pt(outer, u1, t1 - d1), pt(outer, u1, t1 - d0), pt(outer, u0, t0 - d0)], c, normal)
            # from there to z = 7, level; below it the panels start
            q(mb, [pt(outer, u0, 7.0), pt(outer, u1, 7.0), pt(outer, u1, t1 - 0.85), pt(outer, u0, t0 - 0.85)], NAVY, normal)
            # the rim's top, a few cm under the cells' (its outer corners mitred)
            iu0, iu1 = max(u0, -inner), min(u1, inner)
            q(mb, [pt(inner, iu0, t0), pt(inner, iu1, t1), pt(outer, u1, t1), pt(outer, u0, t0)], WHITE, UP)
            # the inner face, seen from over a hole
            inward = tuple(-n for n in normal)
            q(mb, [pt(inner, iu0, 7.5), pt(inner, iu1, 7.5), pt(inner, iu1, t1), pt(inner, iu0, t0)], STEEL_D, inward)
        # panels down to the floor, bay by bay (no bottom: it stands on the hall's floor)
        n = 10
        for k in range(n):
            u0 = -outer + 2 * outer * k / n
            u1 = u0 + 2 * outer / n
            q(mb, [pt(outer, u0, 0.0), pt(outer, u1, 0.0), pt(outer, u1, 6.8), pt(outer, u0, 6.8)], ROYAL if k % 2 == 0 else ROYAL2, normal)
            q(mb, [pt(outer, u0, 6.8), pt(outer, u1, 6.8), pt(outer, u1, 7.0), pt(outer, u0, 7.0)], GOLD, normal)
    # the lattice under the cells: along X a little higher than along Y, so the tops are never in one plane
    for k in range(1, 10):
        c = -25.0 + 5.0 * k
        F.b2(mb, -24.9, 24.9, c - 0.15, c + 0.15, 7.25, 7.75, STEEL_D, skip=("-x", "+x"))
        F.b2(mb, c - 0.15, c + 0.15, -24.9, 24.9, 7.18, 7.68, STEEL_D, skip=("-y", "+y"))
    # legs under every other crossing, their tops inside the beams
    for i in (1, 3, 5, 7, 9):
        for j in (1, 3, 5, 7, 9):
            x, y = -25.0 + 5.0 * i, -25.0 + 5.0 * j
            F.b2(mb, x - 0.28, x + 0.28, y - 0.28, y + 0.28, 0.0, 7.3, STEEL, skip=("-z", "+z"))


# ---------------------------------------------------------------- the hall, seen from inside
HALL, HALL_H = 62.0, 43.0
LINES = [-62, -56, -48, -40, -32, -24, -16, -8, 0, 8, 16, 24, 32, 40, 48, 56, 62]


def hall(mb):
    # the floor beyond the podium: studio tiles. Under it: a sunburst, bright through every hole in the floor above.
    for i in range(len(LINES) - 1):
        for j in range(len(LINES) - 1):
            x0, x1, y0, y1 = LINES[i], LINES[i + 1], LINES[j], LINES[j + 1]
            if abs(x0 + x1) < 48 and abs(y0 + y1) < 48:
                continue  # inside +-24
            q(mb, rect_z(x0, x1, y0, y1, 0.0), NAVY2 if (i + j) % 2 == 0 else NAVY, UP)
    rim = []
    for k in range(4):
        a = -24 + 12 * k
        rim.append((a, -24))
    for k in range(4):
        a = -24 + 12 * k
        rim.append((24, a))
    for k in range(4):
        a = 24 - 12 * k
        rim.append((a, 24))
    for k in range(4):
        a = 24 - 12 * k
        rim.append((-24, a))
    for k in range(len(rim)):
        p, r = rim[k], rim[(k + 1) % len(rim)]
        q(mb, [(0, 0, 0.0), (p[0], p[1], 0.0), (r[0], r[1], 0.0)], GOLD if k % 2 == 0 else "#E8502A", UP)
    # the walls: a dark base (the pit), broad blue bays, a gold band, dark above; white pilasters between the bays
    for axis, s in (("x", 1), ("x", -1), ("y", 1), ("y", -1)):
        inn = (-s, 0, 0) if axis == "x" else (0, -s, 0)

        def pt(off, u, z):
            return (s * (HALL - off), u, z) if axis == "x" else (u, s * (HALL - off), z)

        for i in range(len(LINES) - 1):
            u0, u1 = LINES[i], LINES[i + 1]
            for z0, z1, c in ((0.0, 8.0, NAVY), (8.0, 9.0, MAGENTA), (9.0, 36.0, ROYAL if i % 2 == 0 else ROYAL2), (36.0, 37.0, GOLD), (37.0, HALL_H, NAVY)):
                q(mb, [pt(0, u0, z0), pt(0, u1, z0), pt(0, u1, z1), pt(0, u0, z1)], c, inn)
        for u in LINES[1:-1]:
            a, b = u - 0.5, u + 0.5
            q(mb, [pt(0.4, a, 9.0), pt(0.4, b, 9.0), pt(0.4, b, 36.0), pt(0.4, a, 36.0)], WHITE, inn)
            for w, d in ((a, -1), (b, 1)):
                side = (0, d, 0) if axis == "x" else (d, 0, 0)
                q(mb, [pt(0.0, w, 9.0), pt(0.4, w, 9.0), pt(0.4, w, 36.0), pt(0.0, w, 36.0)], SILVER, side)
            # a slope at the foot and the head of each pilaster
            q(mb, [pt(0.0, a, 8.6), pt(0.0, b, 8.6), pt(0.4, b, 9.0), pt(0.4, a, 9.0)], SILVER, (inn[0], inn[1], -1))
            q(mb, [pt(0.4, a, 36.0), pt(0.4, b, 36.0), pt(0.0, b, 36.4), pt(0.0, a, 36.4)], SILVER, (inn[0], inn[1], 1))
    # the ceiling: dark panels
    for i in range(len(LINES) - 1):
        for j in range(0, len(LINES) - 1):
            q(mb, rect_z(LINES[i], LINES[i + 1], LINES[j], LINES[j + 1], HALL_H), NAVY if (i + j) % 2 == 0 else INK, DOWN)


# ---------------------------------------------------------------- the big screen (16 x 1 x 9), its front to -Y
def screen(mb):
    w, h, d = 8.0, 4.5, 0.5
    fw, fh = 7.4, 3.9  # the display's half size
    trim = 0.16
    panel_y = -0.35
    F.b2(mb, -w, w, 0.0, d, -h, h, STEEL_D, skip=("-y",))  # the back box
    # the frame's outside, from the front to the box
    for s in (-1, 1):
        q(mb, [(-w, -d, s * h), (w, -d, s * h), (w, 0, s * h), (-w, 0, s * h)], WHITE, (0, 0, s))
        q(mb, [(s * w, -d, -h), (s * w, -d, h), (s * w, 0, h), (s * w, 0, -h)], WHITE, (s, 0, 0))

    def ring(x0, z0, x1, z1, col):
        """The front face between the rectangles (x0, z0) inside (x1, z1)."""
        for s in (-1, 1):
            q(mb, [(-x1, -d, s * z1), (x1, -d, s * z1), (x0, -d, s * z0), (-x0, -d, s * z0)], col, (0, -1, 0))
            q(mb, [(s * x1, -d, -z1), (s * x1, -d, z1), (s * x0, -d, z0), (s * x0, -d, -z0)], col, (0, -1, 0))

    ring(fw, fh, w - trim, h - trim, WHITE)
    ring(w - trim, h - trim, w, h, GOLD)
    # the LED wall: dark panels side by side, a slow checker
    nx, nz = 8, 4
    for i in range(nx):
        for j in range(nz):
            x0, x1 = -fw + 2 * fw * i / nx, -fw + 2 * fw * (i + 1) / nx
            z0, z1 = -fh + 2 * fh * j / nz, -fh + 2 * fh * (j + 1) / nz
            q(mb, [(x0, panel_y, z0), (x1, panel_y, z0), (x1, panel_y, z1), (x0, panel_y, z1)], INK if (i + j) % 2 == 0 else "#18181A", (0, -1, 0))
    # the reveals, from the panel to the frame's inner edge
    for p0, p1, nrm in (((-fw, fh), (fw, fh), (0, 0, -1)), ((-fw, -fh), (fw, -fh), (0, 0, 1)), ((-fw, -fh), (-fw, fh), (1, 0, 0)), ((fw, -fh), (fw, fh), (-1, 0, 0))):
        q(mb, [(p0[0], panel_y, p0[1]), (p1[0], panel_y, p1[1]), (p1[0], -d, p1[1]), (p0[0], -d, p0[1])], STEEL_D, nrm)


# ---------------------------------------------------------------- the host's stage (30 x 14 x 13), its front to -Y
def tube(mb, p0, p1, r, n, col, cap=None):
    from mathutils import Vector
    a, b = Vector(p0), Vector(p1)
    ax = (b - a).normalized()
    ref = Vector((1, 0, 0)) if abs(ax.x) < 0.9 else Vector((0, 1, 0))
    u = ax.cross(ref).normalized()
    v = ax.cross(u).normalized()
    ring0 = [a + (u * math.cos(2 * math.pi * i / n) + v * math.sin(2 * math.pi * i / n)) * r for i in range(n)]
    ring1 = [b + (u * math.cos(2 * math.pi * i / n) + v * math.sin(2 * math.pi * i / n)) * r for i in range(n)]
    c = (a + b) / 2
    for i in range(n):
        j = (i + 1) % n
        mb.face([ring0[i], ring0[j], ring1[j], ring1[i]], col, away=c)
    if cap:
        mb.face(ring1, cap, hint=tuple(ax))
    mb.face(ring0, col, hint=tuple(-ax))


def podium(mb):
    W, D, Z = 15.0, 7.0, Z_FLOOR_TO_ZERO
    # the block under the deck, panels down to the hall's floor
    n = 6
    for k in range(n):
        x0, x1 = -W + 2 * W * k / n, -W + 2 * W * (k + 1) / n
        for s in (-1, 1):
            q(mb, [(x0, s * D, 0), (x1, s * D, 0), (x1, s * D, Z - 1.4), (x0, s * D, Z - 1.4)], ROYAL if k % 2 == 0 else ROYAL2, (0, s, 0))
            q(mb, [(x0, s * D, Z - 1.4), (x1, s * D, Z - 1.4), (x1, s * D, Z - 0.9), (x0, s * D, Z - 0.9)], MAGENTA, (0, s, 0))
            q(mb, [(x0, s * D, Z - 0.9), (x1, s * D, Z - 0.9), (x1, s * D, Z), (x0, s * D, Z)], WHITE, (0, s, 0))
    for s in (-1, 1):
        q(mb, [(s * W, -D, 0), (s * W, D, 0), (s * W, D, Z), (s * W, -D, Z)], ROYAL2, (s, 0, 0))
    # the deck: a white ring, a dark inside with a gold star
    inner = [(-W + 1, -D + 1), (W - 1, -D + 1), (W - 1, D - 1), (-W + 1, D - 1)]
    outer = [(-W, -D), (W, -D), (W, D), (-W, D)]
    for i in range(4):
        j = (i + 1) % 4
        q(mb, [(outer[i][0], outer[i][1], Z), (outer[j][0], outer[j][1], Z), (inner[j][0], inner[j][1], Z), (inner[i][0], inner[i][1], Z)], WHITE, UP)
    q(mb, [(p[0], p[1], Z) for p in inner], NAVY2, UP)
    # the desk: a faceted arc in front of the host, gold front panel, a lit edge, a white top
    dy = -1.5
    arc = [(-5.0, dy + 1.0), (-3.2, dy - 0.4), (-1.2, dy - 1.2), (1.2, dy - 1.2), (3.2, dy - 0.4), (5.0, dy + 1.0), (5.0, dy + 2.2), (3.0, dy + 0.9), (1.0, dy + 0.1), (-1.0, dy + 0.1), (-3.0, dy + 0.9), (-5.0, dy + 2.2)]
    F.pprism(mb, arc, Z, Z + 1.9, NAVY, bottom=False, top=None)
    F.pprism(mb, [(p[0] * 1.03, p[1]) for p in arc], Z + 1.9, Z + 2.1, MAGENTA, bottom=True, top=None)
    F.pprism(mb, [(p[0] * 1.06, p[1]) for p in arc], Z + 2.1, Z + 2.8, WHITE, bottom=True, top=None)
    # a big gold "?" on the desk's front: pixels, proud of the middle facets
    grid = ["0111110", "1100011", "0000011", "0001110", "0001100", "0000000", "0001100"]
    fy = dy - 1.2 - 0.03
    px = 0.2
    for r, row in enumerate(grid):
        for c, on in enumerate(row):
            if on == "1":
                x0 = -0.7 + c * px
                z1 = Z + 1.75 - r * px * 1.05
                F.b2(mb, x0, x0 + px * 0.92, fy, fy + 0.05, z1 - px * 0.95, z1, GOLD, skip=("+y",))
    # two low contestant lecterns on the wings
    for sx in (-1, 1):
        F.cyl(mb, sx * 11.0, -3.0, Z, Z + 1.8, 1.05, 0.85, 8, NAVY, bottom=False, top=WHITE)
        F.cyl(mb, sx * 11.0, -3.0, Z + 1.8, Z + 2.05, 1.1, 1.1, 8, LAMP2, top=CYAN if sx < 0 else MAGENTA)
    # behind the host: a low stepped wall of lights
    for i, (w, h) in enumerate(((13.5, 2.4), (10.5, 3.2), (7.0, 4.0))):
        y0, y1 = 3.6 + 0.8 * i, 4.4 + 0.8 * i
        if y1 > D:
            y1 = D
        F.b2(mb, -w, w, y0, y1, Z, Z + h, ROYAL if i != 1 else WHITE, top=GOLD, skip=("-z",))
    F.b2(mb, -14.6, -13.9, 5.0, 6.8, Z, Z + 3.0, WHITE, top=LAMP, skip=("-z",))
    F.b2(mb, 13.9, 14.6, 5.0, 6.8, Z, Z + 3.0, WHITE, top=LAMP, skip=("-z",))


def host(mb):
    """The quiz master, 4 m with his microphone arm up (seen from far off): navy suit, red bow tie."""
    suit, shirt = NAVY2, WHITE
    for sx in (-1, 1):
        F.b2(mb, sx * 0.3 - 0.2, sx * 0.3 + 0.2, -0.25, 0.25, 0.0, 1.55, suit, skip=("-z",))
        F.b2(mb, sx * 0.3 - 0.23, sx * 0.3 + 0.23, -0.45, 0.28, 0.0, 0.2, "#141417", skip=("-z",))
    F.b2(mb, -0.55, 0.55, -0.3, 0.3, 1.5, 2.85, suit, skip=("-z",))
    # the shirt front and bow tie, proud of the jacket
    F.b2(mb, -0.17, 0.17, -0.33, -0.3, 2.2, 2.82, shirt, skip=("+y",))
    F.b2(mb, -0.2, 0.2, -0.38, -0.33, 2.62, 2.78, RED, skip=("+y",))
    F.b2(mb, -0.16, 0.16, -0.16, 0.16, 2.85, 3.0, SKIN[0], skip=("-z",))
    F.cyl(mb, 0, 0, 3.0, 3.55, 0.3, 0.32, 8, SKIN[0], bottom=False, top=None)
    F.cyl(mb, 0, 0, 3.55, 3.75, 0.34, 0.2, 8, "#2A2A2A", bottom=True, top="#2A2A2A")
    # one arm down, one arm up with a microphone
    F.beam(mb, (-0.6, 0, 2.75), (-1.0, 0.0, 1.75), 0.26, suit)
    F.beam(mb, (0.6, 0, 2.75), (1.0, -0.1, 3.3), 0.26, suit)
    F.beam(mb, (1.0, -0.1, 3.3), (1.0, -0.2, 3.85), 0.1, STEEL_D)
    F.cyl(mb, 1.0, -0.2, 3.82, 4.0, 0.1, 0.1, 6, GOLD, top=GOLD)


# ---------------------------------------------------------------- the audience: tiers rising to +X, a wall behind
def audience(mb):
    rng = random.Random(77)
    X0, X1, Y, ZF, TOP = -6.5, 6.5, 26.0, Z_FLOOR_TO_ZERO, 24.2
    rows, tread, risr = 6, 1.9, 2.2
    # the front wall down to the floor, the LED band at its top
    n = 8
    for k in range(n):
        y0, y1 = -Y + 2 * Y * k / n, -Y + 2 * Y * (k + 1) / n
        q(mb, [(X0, y0, 0), (X0, y1, 0), (X0, y1, ZF - 1.0), (X0, y0, ZF - 1.0)], ROYAL if k % 2 == 0 else ROYAL2, (-1, 0, 0))
        q(mb, [(X0, y0, ZF - 1.0), (X0, y1, ZF - 1.0), (X0, y1, ZF - 0.6), (X0, y0, ZF - 0.6)], CYAN, (-1, 0, 0))
        q(mb, [(X0, y0, ZF - 0.6), (X0, y1, ZF - 0.6), (X0, y1, ZF), (X0, y0, ZF)], WHITE, (-1, 0, 0))
    # steps with people on them
    x = X0
    z_prev = ZF
    for r in range(rows):
        z = ZF + 0.5 + risr * r if r > 0 else ZF
        if r > 0:
            q(mb, [(x, -Y, z_prev), (x, Y, z_prev), (x, Y, z), (x, -Y, z)], "#18181A" if r % 2 else NAVY, (-1, 0, 0))
        x1 = x + tread if r < rows - 1 else X1
        q(mb, rect_z(x, x1, -Y, Y, z), NAVY2 if r % 2 == 0 else NAVY, UP)
        # the ends of the block, stair by stair
        for s in (-1, 1):
            q(mb, [(x, s * Y, 0), (x1, s * Y, 0), (x1, s * Y, z), (x, s * Y, z)], STEEL_D, (0, s, 0))
        yy = -Y + 1.1
        while yy < Y - 0.7:
            cx = x + 0.95 + rng.uniform(-0.12, 0.12)
            cy = yy + rng.uniform(-0.18, 0.18)
            shirt = rng.choice(SHIRTS)
            skin = rng.choice(SKIN)
            top = z + 1.15 + rng.uniform(-0.1, 0.12)
            F.b2(mb, cx - 0.32, cx + 0.32, cy - 0.46, cy + 0.46, z, top, shirt, skip=("-z", "+x"))
            F.b2(mb, cx - 0.25, cx + 0.25, cy - 0.25, cy + 0.25, top, top + 0.55, skin, skip=("-z", "+x"))
            if rng.random() < 0.3:  # arms in the air
                for sa in (-1, 1):
                    F.b2(mb, cx - 0.1, cx + 0.1, cy + sa * 0.52, cy + sa * 0.68, top - 0.4, top + 0.75, skin, skip=("-z", "+x"))
            yy += 1.9
        x = x1
        z_prev = z
    # the wall behind the last row
    q(mb, [(X1, -Y, z_prev), (X1, Y, z_prev), (X1, Y, TOP), (X1, -Y, TOP)], STEEL_D, (-1, 0, 0))
    # the top, seen only when something flies up there, and the ends above the steps
    q(mb, [(X1 - 0.3, -Y, TOP), (X1, -Y, TOP), (X1, Y, TOP), (X1 - 0.3, Y, TOP)], STEEL_D, UP)


# ---------------------------------------------------------------- a confetti cannon on its column; its mouth leans to -Y
def confetti(mb):
    Z = Z_FLOOR_TO_ZERO
    F.b2(mb, -1.8, 1.8, -1.8, 1.8, 0.0, 0.5, STEEL_D, skip=("-z",))
    F.cyl(mb, 0, 0, 0.5, Z, 0.95, 0.75, 8, ROYAL, bottom=False, top=None, rot=math.pi / 8)
    F.cyl(mb, 0, 0, Z - 1.0, Z - 0.6, 0.8, 0.8, 8, GOLD, bottom=True, top=None, rot=math.pi / 8)
    F.cyl(mb, 0, 0, Z, Z + 0.35, 1.5, 1.5, 8, WHITE, top=MAGENTA, rot=math.pi / 8)
    top = (0.0, -1.0, 12.3)
    start = (0.0, 0.0, Z + 0.3)
    tube(mb, start, (0.0, -0.33, Z + 1.3), 0.72, 8, RED)
    tube(mb, (0.0, -0.33, Z + 1.3), (0.0, -0.66, Z + 2.3), 0.72, 8, WHITE)
    tube(mb, (0.0, -0.66, Z + 2.3), top, 0.72, 8, RED, cap=INK)


# ---------------------------------------------------------------- a TV camera on a tall pedestal
def tvcam(mb):
    Z = Z_FLOOR_TO_ZERO
    F.b2(mb, -2.0, 2.0, -2.0, 2.0, 0.0, 0.4, STEEL_D, skip=("-z",))
    F.cyl(mb, 0, 0, 0.4, Z, 0.9, 0.7, 8, NAVY2, bottom=False, top=None, rot=math.pi / 8)
    F.cyl(mb, 0, 0, Z, Z + 0.3, 1.9, 1.9, 8, STEEL_D, top=SILVER, rot=math.pi / 8)
    F.beam(mb, (0, 0, Z + 0.3), (0, 0, Z + 3.9), 0.45, STEEL)
    F.beam(mb, (0, 1.6, Z + 3.1), (0, -1.6, Z + 4.4), 0.32, STEEL)
    F.b2(mb, -0.28, 0.28, 1.6, 2.5, Z + 2.8, Z + 3.5, STEEL_D)  # the counterweight
    # the camera: body, lens hood, red tally lamp, viewfinder
    bx, by0, by1, bz0, bz1 = 0.75, -3.0, -0.7, Z + 4.3, Z + 5.7
    F.b2(mb, -bx, bx, by0, by1, bz0, bz1, "#26262E")
    tube(mb, (0, by0, Z + 5.0), (0, -3.5, Z + 5.0), 0.56, 8, "#121214", cap="#79C3E8")
    F.b2(mb, -0.2, 0.2, -2.4, -2.0, bz1, bz1 + 0.3, RED, skip=("-z",))
    F.b2(mb, -0.5, 0.5, -0.7, -0.2, Z + 4.9, Z + 5.6, "#18181A", skip=("-y",))
    # the operator behind it
    px, py = 0.0, 3.0
    F.b2(mb, px - 0.45, px + 0.45, py - 0.3, py + 0.3, Z + 0.3, Z + 2.0, ROYAL2, skip=("-z",))
    F.cyl(mb, px, py, Z + 2.0, Z + 2.45, 0.27, 0.27, 8, SKIN[0], bottom=False, top="#2A2A2A")
    # keep the model's middle on the pedestal: a stabiliser leg to the back
    F.b2(mb, -0.15, 0.15, 2.0, 3.5, 0.0, 0.2, STEEL_D, skip=("-z",))
    F.b2(mb, -0.15, 0.15, -3.5, -2.0, 0.0, 0.2, STEEL_D, skip=("-z",))
    # the top rung that closes the bbox at 16 m: an aerial on the camera
    F.b2(mb, 0.5, 0.58, -1.3, -1.22, bz1, 16.0, STEEL_D, skip=("-z",))


# ---------------------------------------------------------------- the truss over the set, hung from the ceiling
def truss(mb):
    R, H, W, POST = 48.0, 3.0, 0.8, 0.28
    seg = 8.0
    for sx in (-1, 1):
        for sy in (-1, 1):
            F.b2(mb, sx * R - POST, sx * R + POST, sy * R - POST, sy * R + POST, 0.0, H, STEEL_D)
    chord = 0.14
    for z in (0.15, H - 0.15):
        for sy in (-1, 1):
            F.b2(mb, -R + POST, R - POST, sy * R - W, sy * R - W + 2 * chord, z - chord, z + chord, STEEL, skip=("-x", "+x"))
            F.b2(mb, -R + POST, R - POST, sy * R + W - 2 * chord, sy * R + W, z - chord, z + chord, STEEL, skip=("-x", "+x"))
        for sx in (-1, 1):
            F.b2(mb, sx * R - W, sx * R - W + 2 * chord, -R + POST, R - POST, z - chord + 0.04, z + chord + 0.04, STEEL, skip=("-y", "+y"))
            F.b2(mb, sx * R + W - 2 * chord, sx * R + W, -R + POST, R - POST, z - chord + 0.04, z + chord + 0.04, STEEL, skip=("-y", "+y"))
    n = int(2 * R / seg)
    for k in range(n):
        a = -R + seg * k + 0.4
        b = a + seg - 0.8
        for s in (-1, 1):
            F.beam(mb, (a, s * R, 0.15), (b, s * R, H - 0.15), 0.12, STEEL_D)
            F.beam(mb, (s * R, a, 0.15), (s * R, b, H - 0.15), 0.12, STEEL_D)
    # the hanging rods, their feet inside the top chords' depth, their heads at the ceiling
    for k in range(5):
        a = -R + 2 * R * k / 4
        for s in (-1, 1):
            F.b2(mb, a - 0.09, a + 0.09, s * R - 0.09, s * R + 0.09, H - 0.1, 8.0, STEEL_D, skip=("-z", "+z"))
            if abs(a) < R - 1:
                F.b2(mb, s * R - 0.09, s * R + 0.09, a - 0.09, a + 0.09, H - 0.1, 8.0, STEEL_D, skip=("-z", "+z"))


def lamp(mb):
    """A moving head, its light end at +Z: the pivot in the code aims +Z at the floor."""
    F.cyl(mb, 0, 0, 0.0, 1.4, 0.45, 0.65, 8, "#26262E", rot=math.pi / 8)
    F.cyl(mb, 0, 0, 1.4, 1.8, 0.7, 0.7, 8, "#18181A", top=LAMP, rot=math.pi / 8)
    F.b2(mb, -0.7, -0.6, -0.1, 0.1, 0.0, 0.8, STEEL, skip=())
    F.b2(mb, 0.6, 0.7, -0.1, 0.1, 0.0, 0.8, STEEL, skip=())


def beam_cone(mb):
    """An open cone of light (no caps), narrow at z = 0: drawn glowing by the code."""
    n, L, r0, r1 = 10, 50.0, 0.45, 5.0
    for i in range(n):
        a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        q(mb, [(r0 * math.cos(a0), r0 * math.sin(a0), 0), (r0 * math.cos(a1), r0 * math.sin(a1), 0),
               (r1 * math.cos(a1), r1 * math.sin(a1), L), (r1 * math.cos(a0), r1 * math.sin(a0), L)], "#FFF2BF",
          (math.cos((a0 + a1) / 2), math.sin((a0 + a1) / 2), 0))


# ---------------------------------------------------------------- the applause sign: the board, and its lit letters apart
def applause(mb):
    w, d, h = 4.5, 0.3, 1.1
    F.b2(mb, -w, w, -d + 0.1, d, -h, h, "#18181A")
    for x0, x1, z0, z1 in ((-w, w, h - 0.14, h), (-w, w, -h, -h + 0.14), (-w, -w + 0.14, -h + 0.14, h - 0.14), (w - 0.14, w, -h + 0.14, h - 0.14)):
        F.b2(mb, x0, x1, -d, -d + 0.1, z0, z1, GOLD, skip=("+y",))


FONT = {
    "A": ["01110", "10001", "10001", "11111", "10001", "10001", "10001", "00000", "00000"],
    "L": ["10000", "10000", "10000", "10000", "10000", "10000", "11111", "00000", "00000"],
    "K": ["10001", "10010", "10100", "11000", "10100", "10010", "10001", "00000", "00000"],
    "I": ["111", "010", "010", "010", "010", "010", "111", "000", "000"],
    # (the Turkish S: its cedilla in the last two rows)
    "S": ["01111", "10000", "10000", "01110", "00001", "00001", "11110", "00100", "01000"],
}
APPLAUSE_PITCH, APPLAUSE_DOT, APPLAUSE_T = 0.2, 0.165, 0.05


def applause_text(mb):
    word = "ALKIS"
    cols = sum(len(FONT[c][0]) for c in word) + len(word) - 1
    x = -cols * APPLAUSE_PITCH / 2
    for ch in word:
        rows = FONT[ch]
        for r, row in enumerate(rows):
            for c, on in enumerate(row):
                if on == "1":
                    x0 = x + c * APPLAUSE_PITCH
                    z1 = (len(rows) / 2 - r) * APPLAUSE_PITCH
                    F.b2(mb, x0, x0 + APPLAUSE_DOT, 0.0, APPLAUSE_T, z1 - APPLAUSE_DOT, z1, "#FF2BD6", skip=("+y",))
        x += (len(rows[0]) + 1) * APPLAUSE_PITCH


CELL_DIMS = (4.92, 4.92, 1.0)
PARTS = [
    ("NumberStudioCell", cell(CYAN), CELL_DIMS),
    ("NumberStudioCellMid", cell(MAGENTA), CELL_DIMS),
    ("NumberStudioCellTop", cell(GOLD), CELL_DIMS),
    ("NumberStudioRampCell", ramp_cell, CELL_DIMS),
    ("NumberStudioRampCorner", ramp_corner, CELL_DIMS),
    ("NumberStudioBase", base, (50.8, 50.8, 10.17)),
    ("NumberStudioHall", hall, (124, 124, 43)),
    ("NumberStudioScreen", screen, (16, 1, 9)),
    ("NumberStudioPodium", podium, None),
    ("NumberStudioHost", host, None),
    ("NumberStudioAudience", audience, (13, 52, 24.2)),
    ("NumberStudioConfetti", confetti, None),
    ("NumberStudioTvCam", tvcam, None),
    ("NumberStudioTruss", truss, None),
    ("NumberStudioLamp", lamp, None),
    ("NumberStudioBeam", beam_cone, None),
    ("NumberStudioApplause", applause, None),
    ("NumberStudioApplauseText", applause_text, None),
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
    A.finish(OUT_BLEND)
    F.export_all(objs)
    rep = []
    for key, ob, dims, raw, rc in objs:
        tris, uv_ok = F.check_mesh(ob)
        rep.append({"key": key, "dims": [round(v, 3) for v in dims], "raw": [round(v, 3) for v in raw], "centre": [round(v, 3) for v in rc], "tris": tris, "uv_in_cells": uv_ok})
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep}, f, indent=1)
    print("REPORT_WRITTEN", OUT_REPORT)


if __name__ == "__main__":
    main()
