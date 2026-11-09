# -*- coding: utf-8 -*-
# SpleefPuzzle.py - COKEN ZEMIN: "Dev Yapboz". A giant jigsaw on a wooden table under a banker's lamp.
# Run: blender -b --factory-startup --python ArtSource/Maps/_build/SpleefPuzzle.py
# Writes Assets/_Game/Art/Resources/Party/SpleefPuzzle*.fbx, ArtSource/Maps/SpleefPuzzle.blend, ArtSource/Maps/_build/SpleefPuzzle_report.json
#
# The pieces truly interlock. One model has knobs on +-X and sockets on +-Y (bbox symmetric, so its pivot is the cell's
# centre); the code gives every other cell a quarter turn, so each knob sits in its neighbour's socket with a 4.5 cm gap.
# A knob never lies on or against a neighbour's face, so there is nothing coplanar to skip: where a neighbour has gone,
# the knob and the socket simply show in the hole's edge.
#
# Dims (X, Y, Z) = Unity (x, z, height). Blender (x, y, z) arrives in Unity as (x, z, y) through ArenaKit's half turn.
# The top of a piece is the collider's top (z = +0.5); body 0.47, picture decals on rungs 0.485 and 0.5.
import bpy, bmesh, math, os, sys, json, random

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402

A = F.A
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "SpleefPuzzle.blend")
OUT_REPORT = os.path.join(HERE, "SpleefPuzzle_report.json")

UP = (0, 0, 1)

# ---------------------------------------------------------------- the piece
H = 3.96       # half the body (a cell is 8 m, 7.92 m of it body: the game's own cell gap)
GAP = 0.045    # socket larger than knob, all round
ROOT_K, ROOT_S = 0.62, 0.60
PROF = [(0.12, 0.52), (0.40, 0.78), (0.85, 0.92), (1.18, 0.50)]
TIP = 1.26
REACH = 4.0 + TIP


def outline():
    c = 0.14
    p = [(-H + c, -H)]
    # south edge, going +x: socket, inward
    p.append((-ROOT_S, -H))
    p += [(-(w + GAP), -4 + d + GAP) for d, w in PROF]
    p.append((0.0, -4 + TIP + GAP))
    p += [(w + GAP, -4 + d + GAP) for d, w in reversed(PROF)]
    p.append((ROOT_S, -H))
    p += [(H - c, -H), (H, -H + c)]
    # east edge, going +y: knob, outward
    p.append((H, -ROOT_K))
    p += [(4 + d, -w) for d, w in PROF]
    p.append((REACH, 0.0))
    p += [(4 + d, w) for d, w in reversed(PROF)]
    p.append((H, ROOT_K))
    p += [(H, H - c), (H - c, H)]
    # north edge, going -x: socket
    p.append((ROOT_S, H))
    p += [(w + GAP, 4 - d - GAP) for d, w in PROF]
    p.append((0.0, 4 - TIP - GAP))
    p += [(-(w + GAP), 4 - d - GAP) for d, w in reversed(PROF)]
    p.append((-ROOT_S, H))
    p += [(-H + c, H), (-H, H - c)]
    # west edge, going -y: knob
    p.append((-H, ROOT_K))
    p += [(-4 - d, w) for d, w in PROF]
    p.append((-REACH, 0.0))
    p += [(-4 - d, -w) for d, w in reversed(PROF)]
    p.append((-H, -ROOT_K))
    p.append((-H, -H + c))
    return p


def inset(pts, by):
    """Every vertex moved inward (left of a CCW outline) along its bisector, the miter limited."""
    n = len(pts)
    out = []
    for i in range(n):
        ax, ay = pts[i - 1]
        bx, by_ = pts[i]
        cx, cy = pts[(i + 1) % n]
        e0 = (bx - ax, by_ - ay)
        e1 = (cx - bx, cy - by_)
        l0 = math.hypot(*e0)
        l1 = math.hypot(*e1)
        n0 = (-e0[1] / l0, e0[0] / l0)
        n1 = (-e1[1] / l1, e1[0] / l1)
        mx, my = n0[0] + n1[0], n0[1] + n1[1]
        m = math.hypot(mx, my)
        mx, my = mx / m, my / m
        k = by / max(0.5, mx * n0[0] + my * n0[1])
        out.append((bx + mx * k, by_ + my * k))
    return out


def disc(cx, cy, r, n=10, rot=0.0):
    return [(cx + r * math.cos(rot + 2 * math.pi * i / n), cy + r * math.sin(rot + 2 * math.pi * i / n)) for i in range(n)]


def blob(cx, cy, r, lobes=5, amp=0.22, n=14, rot=0.3):
    return [(cx + r * (1 + amp * math.sin(lobes * (rot + 2 * math.pi * i / n))) * math.cos(rot + 2 * math.pi * i / n),
             cy + r * (1 + amp * math.sin(lobes * (rot + 2 * math.pi * i / n))) * math.sin(rot + 2 * math.pi * i / n)) for i in range(n)]


def lens(cx, cy, length, width):
    return [(cx - length, cy), (cx - length * 0.4, cy - width), (cx + length * 0.4, cy - width),
            (cx + length, cy), (cx + length * 0.4, cy + width), (cx - length * 0.4, cy + width)]


def diamond(r):
    return [(r, 0), (0, r), (-r, 0), (0, -r)]


CARD_SIDE = "#C8B88C"
CARD_UNDER = "#8D8770"

# name -> (picture colour, decals on rung 1, decals on rung 2)
PAINTS = {
    # the bare back of a piece: the picture is not done here yet
    "": ("#B5A784", [(disc(0, 0, 1.0, 8), "#8D8770")], [(disc(0, 0, 0.45, 8), "#CFC8B6")]),
    "Sky": ("#8CBFE6", [(blob(-1.5, 1.2, 0.95), "#F0ECE0"), (blob(1.6, -1.4, 0.75, rot=1.1), "#F0ECE0")], []),
    "Cloud": ("#A8D0FF", [(blob(0, 0, 2.2, 6, 0.2, 18), "#F4ECD8")], [(blob(0.3, 0.2, 1.1, 5, 0.2), "#F2F2F7")]),
    "Sun": ("#A8D0FF", [(disc(0, 0, 2.55, 14), "#F3E3A0")], [(disc(0, 0, 1.7, 12), "#FAD940")]),
    "Peak": ("#6F7F95", [([(-3.0, -2.2), (3.0, -2.2), (0.0, 2.4)], "#3D5485")], [([(-1.0, 0.87), (1.0, 0.87), (0.0, 2.4)], "#F4ECD8")]),
    "Forest": ("#3E8A48",
               [(blob(x, y, r, 5, 0.18, 10), "#4E5E48") for x, y, r in ((-1.8, -1.5, 1.0), (1.7, -1.7, 0.9), (0.0, 0.1, 1.15), (-2.0, 1.7, 0.85), (1.9, 1.6, 0.95))],
               [(disc(x + 0.15, y + 0.15, r * 0.38, 6), "#5B9040") for x, y, r in ((-1.8, -1.5, 1.0), (1.7, -1.7, 0.9), (0.0, 0.1, 1.15), (-2.0, 1.7, 0.85), (1.9, 1.6, 0.95))]),
    "Meadow": ("#8FC35A", [(blob(-1.0, 0.8, 1.7, 4, 0.24), "#C8D88A"), (blob(1.8, -1.6, 0.9, 5, 0.2), "#6FAD4D")], []),
    "Flower": ("#8FC35A",
               [(disc(x, y, 0.32, 6), c) for x, y, c in ((-2.2, -2.0, "#D62828"), (-0.9, -1.3, "#F2F2ED"), (0.8, -2.2, "#FAD940"), (2.3, -1.2, "#F0B8C0"),
                                                          (-2.4, 0.3, "#FAD940"), (-0.6, 0.6, "#D62828"), (1.2, 0.3, "#F2F2ED"), (2.4, 1.3, "#D62828"),
                                                          (-1.7, 2.2, "#F0B8C0"), (0.6, 2.1, "#D62828"))], []),
    "Lake": ("#3380BF", [(lens(-1.4, 1.4, 1.5, 0.16), "#8CBFE6"), (lens(1.3, 0.2, 1.7, 0.18), "#8CBFE6"), (lens(-1.1, -1.5, 1.6, 0.16), "#4F7FB0"),
                         (lens(1.7, -2.2, 0.9, 0.12), "#8CBFE6"), (lens(1.6, 2.2, 1.0, 0.12), "#4F7FB0")], []),
    # a bridge piece, red and white: it must read from far off as the way across
    "Bridge": ("#C8403A", [(diamond(2.45), "#F2F2ED")], [(diamond(1.55), "#F28C26")]),
}


def piece(paint):
    base, rung1, rung2 = PAINTS[paint]

    def build(mb):
        out = outline()
        top = inset(out, 0.07)
        n = len(out)
        zs, zr, zt = -0.5, 0.42, 0.47
        for i in range(n):
            a, b = out[i], out[(i + 1) % n]
            hint = (b[1] - a[1], a[0] - b[0], 0)
            mb.face([(a[0], a[1], zs), (b[0], b[1], zs), (b[0], b[1], zr), (a[0], a[1], zr)], CARD_SIDE, hint=hint)
            c, d = top[i], top[(i + 1) % n]
            mb.face([(a[0], a[1], zr), (b[0], b[1], zr), (d[0], d[1], zt), (c[0], c[1], zt)], base, hint=UP)
        mb.face([(p[0], p[1], zt) for p in top], base, hint=UP)
        for pts, col in rung1:
            mb.face([(p[0], p[1], 0.485) for p in pts], col, hint=UP)
        for pts, col in rung2:
            mb.face([(p[0], p[1], 0.5) for p in pts], col, hint=UP)
        # Every piece reaches z = 0.5 exactly, so all fit alike: a rung-2 fleck where the paint has none, in its own colour.
        if not rung2:
            mb.face([(p[0], p[1], 0.5) for p in disc(-3.0, 3.0, 0.3, 6)], base, hint=UP)
    return build


# ---------------------------------------------------------------- the table
def table(mb):
    rng = random.Random(5)
    woods = ["#997040", "#9E7A4C", "#A06A3A", "#8A6A2E", "#997040", "#9E7A4C"]
    w = 40.0
    for i in range(18):
        x0 = -360 + i * w
        col = woods[rng.randrange(len(woods))]
        F.b2(mb, x0 + 0.25, x0 + w - 0.25, -360, 360, -12, -0.05, col, skip=("-z",))
        if i < 17:
            mb.face([(x0 + w - 0.25, -360, -0.7), (x0 + w + 0.25, -360, -0.7), (x0 + w + 0.25, 360, -0.7), (x0 + w - 0.25, 360, -0.7)], "#38261A", hint=UP)
        # grain and knots, on this plank only (well inside its edges, in a line along it: never overlapping)
        y = -350.0
        while y < 280:
            cx = x0 + rng.uniform(8, w - 8)
            length = rng.uniform(16, 34)
            mb.face([(p[1] + cx, p[0] + y + length, 0.0) for p in lens(0, 0, length, rng.uniform(0.5, 1.1))], "#6E4A2A", hint=UP)
            y += 2 * length + rng.uniform(16, 60)
    mb.face([(-360, -360, -12), (360, -360, -12), (360, 360, -12), (-360, 360, -12)], "#5E4A36", hint=(0, 0, -1))
    # apron, legs and stretchers, going down into the dark
    for s in (-1, 1):
        F.b2(mb, min(s * 322, s * 338), max(s * 322, s * 338), -301, 301, -36, -12.5, "#6E4A2A", skip=("+z", ))
        F.b2(mb, -301, 301, min(s * 322, s * 338), max(s * 322, s * 338), -36, -12.5, "#6E4A2A", skip=("+z", ))
        F.b2(mb, min(s * 324, s * 336), max(s * 324, s * 336), -301, 301, -178, -162, "#5E4A36")
        F.b2(mb, -301, 301, min(s * 324, s * 336), max(s * 324, s * 336), -178, -162, "#5E4A36")
        for t in (-1, 1):
            F.b2(mb, min(s * 300, s * 346), max(s * 300, s * 346), min(t * 300, t * 346), max(t * 300, t * 346), -240, -12.5, "#734C2E", skip=("+z", ))


# ---------------------------------------------------------------- the box lid, leaning on its strut, facing -Y
LEAN = math.radians(20)
LW, LH, LT = 170.0, 124.0, 10.0


def lid_at(u, v, n):
    """u across, v up the slope, n out of the picture. Bottom front edge on the origin, leaning back toward +Y."""
    return (u, math.sin(LEAN) * v - math.cos(LEAN) * n, math.cos(LEAN) * v + math.sin(LEAN) * n)


def lid_normal():
    return (0, -math.cos(LEAN), math.sin(LEAN))


def lid_poly(mb, pts, n, col):
    mb.face([lid_at(u, v, n) for u, v in pts], col, hint=lid_normal())


def lid_rect(mb, u0, u1, v0, v1, n, col):
    lid_poly(mb, [(u0, v0), (u1, v0), (u1, v1), (u0, v1)], n, col)


def puzzle_box(mb):
    hw = LW / 2
    # the card: frame on n=0, the rim back to -LT, a plain back
    red, gold, card = "#C8403A", "#E0B030", "#C8B88C"
    corners = [(-hw, 0), (hw, 0), (hw, LH), (-hw, LH)]
    for i in range(4):
        a, b = corners[i], corners[(i + 1) % 4]
        q = [lid_at(a[0], a[1], -LT), lid_at(b[0], b[1], -LT), lid_at(b[0], b[1], 0), lid_at(a[0], a[1], 0)]
        cx = lid_at(0, LH / 2, -LT / 2)
        mb.face(q, red if i != 0 else "#A82A22", away=cx)
    back = [lid_at(u, v, -LT) for u, v in corners]
    mb.face(back, card, hint=(0, math.cos(LEAN), -math.sin(LEAN)))
    # the front's four frame strips, all on n=0, none overlapping (the picture and the title band sit in the opening)
    m, title = 7.0, 22.0
    lid_rect(mb, -hw, hw, 0, m, 0, red)
    lid_rect(mb, -hw, hw, LH - m, LH, 0, red)
    lid_rect(mb, -hw, -hw + m, m, LH - m, 0, red)
    lid_rect(mb, hw - m, hw, m, LH - m, 0, red)
    u0, u1, v0 = -hw + m, hw - m, m
    v1 = LH - m - title
    # title band (ArenaKit.Label writes on it in code)
    lid_rect(mb, u0, u1, v1, LH - m, 0.1, "#1F47B8")
    lid_rect(mb, u0 + 2, u1 - 2, v1 + 2, v1 + 3, 0.5, gold)
    lid_rect(mb, u0 + 2, u1 - 2, LH - m - 3, LH - m - 2, 0.5, gold)
    # the picture: the same world as the floor. Bands side by side on n=0.1, things on them on 0.4 and 0.7
    span = v1 - v0
    sky0, lake0, shore = v0 + span * 0.46, v0 + span * 0.2, v0 + span * 0.32
    lid_rect(mb, u0, u1, sky0, v1, 0.1, "#8CBFE6")
    lid_rect(mb, u0, u1, shore, sky0, 0.1, "#3E8A48")
    lid_rect(mb, u0, u1, lake0, shore, 0.1, "#3380BF")
    lid_rect(mb, u0, u1, v0, lake0, 0.1, "#8FC35A")
    # mountains, standing on the treeline, snow on them
    for cu, wid, hei in ((-46, 40, 30), (2, 54, 40), (48, 36, 26)):
        lid_poly(mb, [(cu - wid / 2, sky0), (cu + wid / 2, sky0), (cu, sky0 + hei)], 0.4, "#3D5485")
        k = 0.32
        lid_poly(mb, [(cu - wid / 2 * k, sky0 + hei * (1 - k)), (cu + wid / 2 * k, sky0 + hei * (1 - k)), (cu, sky0 + hei)], 0.7, "#F4ECD8")
    # sun and clouds up in the corners, clear of the peaks
    for u, v, r, c in ((-66, v1 - 8, 5.0, "#F0ECE0"), (24, v1 - 6, 4.2, "#F0ECE0")):
        lid_poly(mb, blob(u, v, r), 0.4, c)
    lid_poly(mb, disc(62, v1 - 9, 6.5, 14), 0.4, "#FAD940")
    # lake glints, flowers, trees
    for u, v, l in ((-52, lake0 + 6, 9), (-14, lake0 + 9, 12), (30, lake0 + 4, 8), (58, lake0 + 8, 10)):
        lid_poly(mb, lens(u, v, l, 0.5), 0.4, "#8CBFE6")
    rng = random.Random(9)
    for i in range(14):
        lid_poly(mb, blob(-72 + i * 11 + rng.uniform(-2, 2), shore + span * 0.07 + rng.uniform(-1.5, 1.5), 2.6, 5, 0.18, 8), 0.4, "#4E5E48")
    for i in range(16):
        lid_poly(mb, disc(-72 + i * 9.6, v0 + 3 + (i * 7 % 10) * 0.8, 0.8, 6), 0.4, ("#D62828", "#F2F2ED", "#FAD940", "#F0B8C0")[i % 4])
    # the piece lines over the picture, the verticals over the horizontals (no two on one plane where they cross)
    for k in range(1, 8):
        u = u0 + (u1 - u0) * k / 8
        lid_rect(mb, u - 0.3, u + 0.3, v0, v1, 1.3, "#40335A")
    for k in range(1, 5):
        v = v0 + span * k / 5
        lid_rect(mb, u0, u1, v - 0.3, v + 0.3, 1.0, "#40335A")
    # the strut, from the lid's back to the table, a triangle of two beams
    for u in (-44, 44):
        top = lid_at(u, 74, -LT)
        foot = (u, top[1] + 40.0, 0.0)
        F.beam(mb, top, foot, 6, card, 3)


# ---------------------------------------------------------------- the banker's lamp (the head toward +X)
def lamp(mb):
    # the foot at x 0, the shade and the bulb at x 105, the arm between; open below, green outside, glowing inside
    brass, brass_l, green, glow, bulb = "#B58A20", "#D9B226", "#337342", "#FFE27A", "#FFF2BF"
    F.revolve(mb, [(26, 0), (26, 5), (22, 8), (10, 11), (5, 14), (0, 14)], 20, [brass, brass_l, brass, brass_l, brass])
    F.cyl(mb, 15, 12, 7, 10.5, 3, 2.4, 8, "#1F1F24", bottom=False)
    for y in (-3.0, 3.0):
        F.beam(mb, (0, y, 12), (30, y, 85), 4, brass_l)
        F.beam(mb, (30, y, 85), (105, y, 151), 3.4, brass_l)
    F.cylY(mb, 30, 85, -6, 6, 6.5, 10, brass)
    F.revolve(mb, [(34.6, 117), (34.6, 119), (30, 124), (14, 148), (8, 154), (0, 156)], 20, [brass_l, green, green, green, brass], cx=105.0)
    F.revolve(mb, [(0, 146), (12, 146), (30, 121), (33, 117.6), (34.6, 117)], 20, [glow, glow, glow, brass], cx=105.0)
    F.revolve(mb, [(0, 120), (6, 122), (9, 128), (6, 134), (2, 137), (2, 146.5)], 12, [bulb, bulb, bulb, bulb, "#8F979F"], cx=105.0)


# ---------------------------------------------------------------- a steaming Turkish tea glass on its saucer
def tea(mb):
    red, gold, teac, glass, rim = "#C8403A", "#E0B030", "#963028", "#79C3E8", "#E8E4D4"
    F.revolve(mb, [(20, 0), (36, 4.2), (34, 5.2), (15, 2.8), (0, 2.8)], 16, [red, gold, red, red])
    F.revolve(mb, [(13, 2.9), (16, 6), (19, 16), (15, 34), (14, 42), (18, 60), (22, 72), (20.5, 72), (19, 66), (0, 66)], 14,
              [teac, teac, teac, teac, teac, glass, rim, glass, "#6A3A1C"])
    # the spoon, on the saucer
    F.beam(mb, (24, -6, 6.5), (20, -26, 8.5), 1.6, "#C9CDD2", 0.6)
    F.cyl(mb, 26, -3, 5.6, 6.8, 2.6, 2.2, 8, "#C9CDD2", bottom=False)


# ---------------------------------------------------------------- a pencil, lying along X with a flat side down
def pencil(mb):
    r = 7.0
    n = 6
    ring = [(r * math.cos(2 * math.pi * i / n), r * math.sin(2 * math.pi * i / n)) for i in range(n)]
    stations = [(-75, "#F0B8C0", 1.0), (-66, "#B6BDC4", 1.0), (-58, None, 1.0), (52, "#C48D55", 1.0), (70, "#1F1F24", 0.26), (75, None, 0.0)]
    for k in range(len(stations) - 1):
        x0, col, s0 = stations[k]
        x1, _, s1 = stations[k + 1]
        for i in range(n):
            j = (i + 1) % n
            c = col or ("#F5CC1A" if i % 2 == 0 else "#E0B030")
            if s1 > 0:
                pts = [(x0, ring[i][0] * s0, ring[i][1] * s0), (x1, ring[i][0] * s1, ring[i][1] * s1), (x1, ring[j][0] * s1, ring[j][1] * s1), (x0, ring[j][0] * s0, ring[j][1] * s0)]
            else:
                pts = [(x0, ring[i][0] * s0, ring[i][1] * s0), (x1, 0, 0), (x0, ring[j][0] * s0, ring[j][1] * s0)]
            mid = ((x0 + x1) / 2, 0, 0)
            mb.face(pts, c, away=mid)
    mb.face([(-75, p[0], p[1]) for p in ring], "#F0B8C0", hint=(-1, 0, 0))


# ---------------------------------------------------------------- the parts
CELL = (2 * REACH, 2 * H, 1.0)
PARTS = [("SpleefPuzzleCell" + name, piece(name), CELL) for name in PAINTS]
PARTS += [
    ("SpleefPuzzleTable", table, (720, 720, 240)),
    ("SpleefPuzzleBox", puzzle_box, None),
    ("SpleefPuzzleLamp", lamp, None),
    ("SpleefPuzzleTea", tea, (72, 72, 72)),
    ("SpleefPuzzlePencil", pencil, (150, 14, 12.124)),
]


def triangulate(ob):
    """Concave n-gons (the puzzle outline) cut here, with the palette UVs kept, not by whatever imports them."""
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
