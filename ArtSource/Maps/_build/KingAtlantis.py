# -*- coding: utf-8 -*-
# KRAL ARABASI map 4 - "Batik Atlantis" (docs/MapPlan.md 3.13.4): sunlit shallow underwater ruins. Two temples as castles,
# collapsed colonnades making 3 lanes, a sunken plaza (-3 m) with four ramps and a giant two-faced statue head.
# Usage: blender -b --factory-startup --python ArtSource/Maps/_build/KingAtlantis.py
# Out:   Assets/_Game/Art/Resources/Party/KingAtlantis*.fbx, ArtSource/Maps/KingAtlantis.blend, ArtSource/Maps/_build/KingAtlantis_report.json
# Sizes are (X, Y, Z) = Unity box (x, z, y). A model's front is Blender +Y (ArenaKit turns it to the box's +Z).
# KingCarMode.KingAtlantis.cs places these and owns the colliders: keep the numbers named below in step with it.
import bpy, math, os, sys, json

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402

A = F.A
TAU = 2 * math.pi

MARBLE = ("#D8D1BE", "#BDB5A2", "#B5AD98")
MARBLE2 = "#D8D1BE"
STONE = ("#BDB5A2", "#A89F8C", "#B5AD98", "#9E9E98")
DARK = "#585C54"
MOSS = ("#5F7A6B", "#4E7343", "#6B9E5C")
ALGAE = "#3B5A35"
TEAL = "#4AA58E"
TEAL2 = "#58A6B8"
GOLD = "#D9B226"
SAND = ("#E6D3A8", "#E6D3A8", "#D9C79E", "#EBDDBE")
PINK = "#D64C6B"
ROSE = "#F0B8C0"
ORANGE = "#FF731A"
LILAC = "#9A7FD6"
TERRA = "#C46A45"


def hash01(i, salt=0):
    v = math.sin(i * 12.9898 + salt * 78.233) * 43758.5453
    return v - math.floor(v)


def pick(cols, i, salt=0):
    return cols[int(hash01(i, salt) * len(cols)) % len(cols)]


class Rot:
    """A mesh builder turned k quarters about Z: the same piece on all four sides."""

    def __init__(self, mb, k):
        self.mb, self.k = mb, k

    def r(self, p):
        x, y = p[0], p[1]
        for _ in range(self.k):
            x, y = -y, x
        return (x, y, p[2]) if len(p) > 2 else (x, y)

    def face(self, pts, col, hint=None, away=None):
        return self.mb.face([self.r(p) for p in pts], col, hint=self.r(hint) if hint is not None else None,
                            away=self.r(away) if away is not None else None)


def quad_x(mb, x, y0, y1, z0, z1, col, sign):
    mb.face([(x, y0, z0), (x, y1, z0), (x, y1, z1), (x, y0, z1)], col, hint=(sign, 0, 0))


def quad_y(mb, y, x0, x1, z0, z1, col, sign):
    mb.face([(x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1)], col, hint=(0, sign, 0))


# ---------------------------------------------------------------- the field (hole for the plaza: +-24 m)
def edges(a, b, n):
    return [a + (b - a) * i / n for i in range(n)]


def field_floor(mb):
    """124 x 174, top at the model's top (y = 0 in the arena), a hole +-24 for the plaza. Colours by zone, tiles side by side."""
    xs = edges(-62, -24, 12) + edges(-24, 24, 16) + edges(24, 62, 13)
    ys = edges(-87, -24, 20) + edges(-24, 24, 16) + edges(24, 87, 21)
    for i in range(len(xs) - 1):
        for j in range(len(ys) - 1):
            x0, x1, y0, y1 = xs[i], xs[i + 1], ys[j], ys[j + 1]
            cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
            if abs(cx) < 24 and abs(cy) < 24:
                continue
            h = i * 57 + j
            ax, ay = abs(cx), abs(cy)
            if ax < 20 and ay > 62:  # the temple's court: a chequer of marble
                col = ("#D8D1BE", "#A89F8C")[(i + j) % 2]
            elif ax < 3.2 and ay < 62:  # the processional way's inlay
                col = (TEAL, GOLD, TEAL2)[j % 3]
            elif ax < 8.5 and ay < 62:  # the way's slabs
                col = pick(("#D8D1BE", "#BDB5A2", "#CFC8B6"), h, 1)
            elif ax < 25 and hash01(h, 2) < 0.8:  # the middle lane: old paving, sand drifting over
                col = pick(("#BDB5A2", "#A89F8C", "#B5AD98", "#9DB08A"), h, 3)
            elif 25 <= ax < 28.2 and ay < 56:  # the colonnades' footings
                col = pick(("#A89F8C", "#8A8270"), h, 4)
            elif ax > 34 and ax < 54 and hash01(int(cx / 7) * 13 + int(cy / 7), 5) < 0.3:  # broken paving in the side lanes
                col = pick(("#B5AD98", "#9DB08A", "#A89F8C"), h, 6)
            else:
                col = pick(SAND, h, 7)
            mb.face([(x0, y0, 0), (x1, y0, 0), (x1, y1, 0), (x0, y1, 0)], col, hint=(0, 0, 1))
    # Outer skirts only (the hole's edge is the plaza's wall).
    quad_x(mb, 62, -87, 87, -1, 0, "#8C8578", 1)
    quad_x(mb, -62, -87, 87, -1, 0, "#8C8578", -1)
    quad_y(mb, 87, -62, 62, -1, 0, "#8C8578", 1)
    quad_y(mb, -87, -62, 62, -1, 0, "#8C8578", -1)


# ---------------------------------------------------------------- the sunken plaza
RAMP_TOP, RAMP_BOTTOM, RAMP_HALF = 24.0, 12.0, 6.0  # KingCarMode.KingAtlantis.cs: the same


def ramp_z(y):
    if y <= RAMP_BOTTOM:
        return -3.0
    if y >= RAMP_TOP:
        return 0.0
    return -3.0 * (RAMP_TOP - y) / (RAMP_TOP - RAMP_BOTTOM)


def plaza_side(mb, k):
    """One side (+Y, then turned): the wall with its opening, the rim's balustrade, the ramp and its cheek walls."""
    m = Rot(mb, k)
    # The ramp: rows of slabs, stripes across for the wheels.
    rows, cols = 6, 4
    for r in range(rows):
        ya, yb = RAMP_TOP - r * 2.0, RAMP_TOP - (r + 1) * 2.0
        for c in range(cols):
            xa, xb = -RAMP_HALF + c * 3.0, -RAMP_HALF + (c + 1) * 3.0
            col = TEAL if r % 2 == 1 and c in (1, 2) else pick(MARBLE, r * 7 + c + k * 31, 11)
            m.face([(xa, ya, ramp_z(ya)), (xb, ya, ramp_z(ya)), (xb, yb, ramp_z(yb)), (xa, yb, ramp_z(yb))], col, hint=(0, 0, 1))
    for sx in (-1, 1):
        # The wall below the rim, x from 7 to 24: three courses in 2 m stones, the lowest grown over.
        xs = [7 + 17 * i / 8 for i in range(9)]
        for i in range(8):
            xa, xb = sorted((sx * xs[i], sx * xs[i + 1]))
            for row, (za, zb) in enumerate(((-3, -2.1), (-2.1, -1.0), (-1.0, 0.0))):
                col = pick(MOSS, i * 5 + row + k * 17, 12) if row == 0 else pick(STONE, i * 3 + row * 11 + k * 7, 13)
                quad_y(m, 24.0, xa, xb, za, zb, col, -1)
        # Pilasters on it (standing proud: 30 cm).
        for x in (11.5, 18.0):
            F.b2(m, sx * x - 0.5, sx * x + 0.5, 23.7, 24.0, -3.0, -0.25, MARBLE2, skip=("+y", "-z"))
        # The rim's stone course and the balustrade on it (the collider is 2.4 m, the art 1.2 m).
        xa, xb = sorted((sx * 7.0, sx * 24.0))
        F.b2(m, xa, xb, 24.0, 25.0, 0.0, 0.22, "#CFC8B6", skip=("-z",))
        for a, b in ((7.0, 12.0), (12.8, 19.0), (19.6, 24.0)):
            ra, rb = sorted((sx * a, sx * b))
            F.b2(m, ra, rb, 24.2, 24.8, 0.92, 1.2, MARBLE2)
            n = max(1, int((b - a) / 1.7))
            for q in range(n):
                x = a + (b - a) * (q + 0.5) / n
                F.cyl(m, sx * x, 24.5, 0.22, 0.92, 0.17, 0.12, 6, "#BDB5A2", bottom=False)
        # The cheek wall down the ramp: x 6..7, y 11.5..25, its top 1.2 m over the ramp.
        xa, xb = sorted((sx * 6.0, sx * 7.0))
        inner_sign = -sx
        stations = [(11.5, -1.8), (12.0, -1.8), (16.0, ramp_z(16.0) + 1.2), (20.0, ramp_z(20.0) + 1.2), (24.0, 1.2), (25.0, 1.2)]
        for p, q in zip(stations, stations[1:]):
            lo_p = 0.0 if p[0] >= 24.0 else -3.0
            lo_q = 0.0 if p[0] >= 24.0 else -3.0
            for x, sign in ((sx * 6.0, inner_sign), (sx * 7.0, sx)):
                m.face([(x, p[0], lo_p), (x, q[0], lo_q), (x, q[0], q[1]), (x, p[0], p[1])], "#BDB5A2", hint=(sign, 0, 0))
            m.face([(xa, p[0], p[1]), (xb, p[0], p[1]), (xb, q[0], q[1]), (xa, q[0], q[1])], MARBLE2, hint=(0, 0, 1))
        quad_y(m, 11.5, xa, xb, -3.0, -1.8, "#A89F8C", -1)
        quad_y(m, 25.0, xa, xb, 0.0, 1.2, "#A89F8C", 1)
    # A corner post (x, y 24..25) with a ball on it would pass the top: the post's cap is the model's highest line.
    F.b2(m, 24.0, 25.0, 24.0, 25.0, 0.0, 1.2, "#CFC8B6", top=GOLD, skip=("-z",))


def plaza(mb):
    """50 x 50 x 4.2: z -3 (the plaza's floor) .. +1.2 (the rail). Rests with z 0 on the field's top."""
    n = 24
    for i in range(n):
        for j in range(n):
            x0, x1, y0, y1 = -24 + i * 2, -22 + i * 2, -24 + j * 2, -22 + j * 2
            cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
            r = math.hypot(cx, cy)
            a = math.atan2(cy, cx)
            if r < 8.5:
                col = pick(("#8A8270", "#A89F8C"), i * 31 + j, 21)
            elif r < 11:
                col = GOLD if int((a + math.pi) / TAU * 16) % 2 == 0 else TEAL
            elif r < 15:
                col = pick(("#D8D1BE", "#CFC8B6"), i * 31 + j, 22)
            elif r < 17.5:
                col = TEAL2 if int((a + math.pi) / TAU * 24) % 2 == 0 else "#2F4468"
            else:
                col = pick(("#BDB5A2", "#9DB08A", "#A89F8C"), i * 31 + j, 23)
            mb.face([(x0, y0, -3), (x1, y0, -3), (x1, y1, -3), (x0, y1, -3)], col, hint=(0, 0, 1))
    for k in range(4):
        plaza_side(mb, k)


# ---------------------------------------------------------------- the two-faced head
def head_face(mb):
    """One face, on +Y (the other is the same turned half round): brow, eyes, nose, lips, a curled beard."""
    F.b2(mb, -2.5, -0.35, 3.75, 4.5, 4.55, 5.05, "#CFC8B6")          # brow, left
    F.b2(mb, 0.35, 2.5, 3.75, 4.5, 4.55, 5.05, "#CFC8B6")            # brow, right
    for sx in (-1, 1):
        xa, xb = sorted((sx * 0.55, sx * 2.25))
        F.b2(mb, xa, xb, 3.8, 4.3, 3.98, 4.5, "#1F1F24")             # socket
        xa, xb = sorted((sx * 1.15, sx * 1.75))
        F.b2(mb, xa, xb, 4.2, 4.38, 4.05, 4.42, TEAL2)               # the eye's inlay
    # The nose: a wedge out to the model's limit, y = 4.98.
    tip, bridge = (0, 4.98, 3.15), (0, 4.45, 4.7)
    wl, wr, bl, br = (-0.75, 4.05, 3.05), (0.75, 4.05, 3.05), (-0.35, 4.05, 4.6), (0.35, 4.05, 4.6)
    mb.face([wl, tip, bridge, bl], "#CFC8B6", hint=(-1, 0.4, 0))
    mb.face([tip, wr, br, bridge], "#BDB5A2", hint=(1, 0.4, 0))
    mb.face([wl, wr, tip], "#8A8270", hint=(0, 0.2, -1))
    mb.face([bl, bridge, br], "#CFC8B6", hint=(0, 0.3, 1))
    F.b2(mb, -1.25, 1.25, 3.95, 4.42, 2.62, 2.86, "#9C4F32")          # lips
    F.b2(mb, -1.0, 1.0, 3.95, 4.36, 2.32, 2.6, "#7A2024")
    # The beard's curls.
    for i, (x, z, r) in enumerate(((-2.7, 1.9, 0.72), (-1.5, 1.65, 0.78), (0.0, 1.5, 0.84), (1.5, 1.65, 0.78), (2.7, 1.9, 0.72),
                                   (-2.1, 0.95, 0.66), (-0.72, 0.85, 0.7), (0.72, 0.85, 0.7), (2.1, 0.95, 0.66))):
        F.cyl(mb, x, 3.72, z - 0.45, z + 0.45, r * 0.7, r * 0.6, 6, pick(("#A89F8C", "#BDB5A2", "#8A8270"), i, 31), rot=0.26 * i)


def head(mb):
    """10 x 10 x 8. Sunk in a mound of sand, a face to each temple. Its widest stone is inside the octagon collider (+-4.5 m)."""
    F.cyl(mb, 0, 0, 0, 0.75, 5.0, 4.3, 16, "#E6D3A8", bottom=False)
    rings = [(0.6, 3.55, 3.6), (1.6, 3.85, 3.9), (2.8, 4.0, 4.05), (4.0, 4.1, 4.15), (5.0, 4.0, 4.05), (5.9, 3.55, 3.6), (6.5, 2.8, 2.85)]
    n = 16
    for r in range(len(rings) - 1):
        za, ax, ay = rings[r]
        zb, bx, by = rings[r + 1]
        for i in range(n):
            t0, t1 = TAU * i / n, TAU * (i + 1) / n
            moss = hash01(r * 41 + i, 32) < (0.2 if r < 2 else 0.1)
            col = pick(MOSS, r + i, 33) if moss else pick(("#CFC8B6", "#BDB5A2", "#B5AD98"), r * 17 + i, 34)
            mb.face([(ax * math.cos(t0), ay * math.sin(t0), za), (ax * math.cos(t1), ay * math.sin(t1), za),
                     (bx * math.cos(t1), by * math.sin(t1), zb), (bx * math.cos(t0), by * math.sin(t0), zb)], col,
                    hint=(math.cos((t0 + t1) / 2), math.sin((t0 + t1) / 2), 0.25))
    F.cyl(mb, 0, 0, 6.5, 6.75, 2.8, 2.2, n, "#BDB5A2", top="#A89F8C", bottom=False)
    # The crown: a gold band, a ring of rays; the highest ray tip is the model's top (8 m).
    F.cyl(mb, 0, 0, 5.55, 6.0, 3.85, 3.7, n, GOLD, bottom=False)
    for i in range(10):
        t = TAU * (i + 0.5) / 10
        cx, cy, w = 3.15 * math.cos(t), 3.15 * math.sin(t), 0.5
        tx, ty = -math.sin(t) * w, math.cos(t) * w
        ox, oy = math.cos(t) * 0.26, math.sin(t) * 0.26
        apex = (3.05 * math.cos(t), 3.05 * math.sin(t), 8.0 if i % 2 == 0 else 7.5)
        pts = [(cx - tx - ox, cy - ty - oy, 5.95), (cx + tx - ox, cy + ty - oy, 5.95), (cx + tx + ox, cy + ty + oy, 5.95), (cx - tx + ox, cy - ty + oy, 5.95)]
        col = GOLD if i % 2 == 0 else "#E0B030"
        for a in range(4):
            mb.face([pts[a], pts[(a + 1) % 4], apex], col, away=(cx, cy, 5.5))
    # Ears, out to x = +-4.75.
    for sx in (-1, 1):
        xa, xb = sorted((sx * 3.7, sx * 4.75))
        F.b2(mb, xa, xb, -0.5, 0.5, 3.3, 4.8, "#BDB5A2")
        F.b2(mb, sorted((sx * 4.75, sx * 4.82))[0], sorted((sx * 4.75, sx * 4.82))[1], -0.3, 0.3, 3.55, 4.5, "#8A8270", skip=("+x" if sx < 0 else "-x",))
    for k in (0, 2):
        head_face(Rot(mb, k))
    # Coral has settled on the crown, a little kelp-green round the mound.
    for i, (x, y, z, r, col) in enumerate(((1.6, 1.0, 6.75, 0.45, PINK), (-1.2, -1.2, 6.75, 0.38, ORANGE), (-0.7, 1.4, 6.75, 0.3, LILAC))):
        F.cyl(mb, x, y, z - 0.05, z + 0.55, r, r * 0.5, 6, col, bottom=False)


# ---------------------------------------------------------------- the temple
FRONT, BACK = 59.0, 84.9  # distance from the arena's middle line: model front (tower faces) and back
MID = (FRONT + BACK) / 2


def Y(d):
    return MID - d


def T(mb, x0, x1, d0, d1, z0, z1, col, **kw):
    """A box by distance from the middle line: d0 < d1, its +y face toward the field."""
    F.b2(mb, x0, x1, Y(d1), Y(d0), z0, z1, col, **kw)


def column_on(mb, x, d, z0, z1, r):
    """A round column on the temple: a base, fluted shaft, capital."""
    y = Y(d)
    F.cyl(mb, x, y, z0, z0 + 0.3, r * 1.25, r * 1.12, 10, "#BDB5A2", bottom=False)
    bands = 3
    for i in range(bands):
        za = z0 + 0.3 + (z1 - z0 - 0.9) * i / bands
        zb = z0 + 0.3 + (z1 - z0 - 0.9) * (i + 1) / bands
        F.cyl(mb, x, y, za, zb, r * (1 - 0.05 * i), r * (1 - 0.05 * (i + 1)), 10, pick(MARBLE, i, 41) if i else pick(MOSS, 1, 41), bottom=False)
    F.cyl(mb, x, y, z1 - 0.6, z1, r * 0.85, r * 1.2, 10, MARBLE2, top="#CFC8B6", bottom=False)


def stone_wall(mb, x0, x1, d0, d1, z1, col=None):
    """A wall by courses: bands of stone along it, the lowest grown over. Its bottom is open."""
    courses = [(0.0, 1.2, MOSS[0]), (1.2, 3.2, "#BDB5A2"), (3.2, 5.0, "#CFC8B6"), (5.0, z1, "#B5AD98")]
    for za, zb, c in courses:
        T(mb, x0, x1, d0, d1, za, zb, col or c, skip=("-z", "+z") if zb < z1 else ("-z",))


def temple(mb):
    """46 x 25.9 x 14: a court open to the sky. Its colliders (KingCarMode.KingAtlantis.cs): the walls 1.5 m thick at x = +-20 and
    at d = 62 (x 7 to 20), the towers at (+-20, 62) 6 x 12 x 6, the back wall at d 83.4..84.9, the columns below."""
    for sx in (-1, 1):
        def sxr(a, b):
            return sorted((sx * a, sx * b))
        # Towers: a plinth, a shaft set back, a crown. Open bottoms.
        xa, xb = sxr(17.0, 23.0)
        T(mb, xa, xb, 59.0, 65.0, 0.0, 1.2, "#A89F8C", skip=("-z",))
        xa, xb = sxr(17.3, 22.7)
        T(mb, xa, xb, 59.3, 64.7, 1.2, 4.0, "#CFC8B6", skip=("-z", "+z"))
        xa, xb = sxr(17.5, 22.5)
        T(mb, xa, xb, 59.5, 64.5, 4.0, 10.0, "#BDB5A2", skip=("-z", "+z"))
        xa, xb = sxr(17.0, 23.0)
        T(mb, xa, xb, 59.0, 65.0, 10.0, 11.0, MARBLE2, skip=("-z",))
        xa, xb = sxr(17.9, 22.1)
        T(mb, xa, xb, 59.9, 64.1, 11.0, 12.0, GOLD, skip=("-z",))
        for x in (18.6, 21.4):
            F.cyl(mb, sx * x, Y(59.5), 1.2, 9.9, 0.42, 0.34, 8, MARBLE2, bottom=False)
        xa, xb = sxr(19.0, 21.0)
        # The front wall, gate to tower (x 7..17, d 61.25..62.75).
        xa, xb = sxr(7.0, 17.0)
        stone_wall(mb, xa, xb, 61.25, 62.75, 6.4)
        xa, xb = sxr(6.8, 17.0)
        T(mb, xa, xb, 61.05, 62.95, 6.4, 6.9, MARBLE2, skip=("-z",))
        for x in (11.5, 15.0):
            xa, xb = sxr(x - 0.45, x + 0.45)
            T(mb, xa, xb, 61.0, 61.25, 0.0, 6.1, MARBLE2, skip=("-y", "-z"))
        # The side wall (x 19.25..20.75, d 65..84.9).
        xa, xb = sxr(19.25, 20.75)
        stone_wall(mb, xa, xb, 65.0, 84.9, 6.4)
        xa, xb = sxr(19.05, 20.95)
        T(mb, xa, xb, 65.0, 84.9, 6.4, 6.9, MARBLE2, skip=("-z",))
        for d in (68.0, 74.0, 80.0):
            xa, xb = sxr(19.0, 19.25)
            T(mb, xa, xb, d - 0.4, d + 0.4, 0.0, 6.1, MARBLE2, skip=("-z", "-x") if sx < 0 else ("-z", "+x"))
            # A peristyle along it, inside (column centres at x = +-17).
            column_on(mb, sx * 17.0, d, 0.0, 7.0, 0.8)
        xa, xb = sxr(16.1, 17.9)
        T(mb, xa, xb, 66.6, 81.4, 7.0, 7.9, "#CFC8B6")
        # A portico column each side of the gate (centre x = +-8, d = 60.2; 8 m tall under the beam).
        column_on(mb, sx * 8.0, 60.2, 0.0, 8.0, 0.68)
        # Back wall (d 83.4..84.9).
        xa, xb = sxr(0.0, 19.25)
        stone_wall(mb, xa, xb, 83.4, 84.9, 6.4)
        xa, xb = sxr(0.0, 19.05)
        T(mb, xa, xb, 83.2, 84.9, 6.4, 6.9, MARBLE2, skip=("-z", "+x") if sx < 0 else ("-z", "-x"))
        for x in (7.0, 13.0):
            xa, xb = sxr(x - 0.5, x + 0.5)
            T(mb, xa, xb, 83.15, 83.4, 0.0, 6.1, MARBLE2, skip=("-y", "-z"))
    # The two halves of the back wall meet at x = 0: their end faces lie face to face there, so the wall's middle is one
    # more block round them, standing proud behind the throne (a niche frame).
    T(mb, -4.0, 4.0, 82.9, 83.4, 0.0, 9.0, "#CFC8B6", skip=("-y", "-z"))
    T(mb, -3.0, 3.0, 82.75, 82.9, 0.6, 8.0, TEAL, skip=("-y",))
    T(mb, -4.0, 4.0, 83.4, 84.0, 6.9, 9.0, "#BDB5A2", skip=("-z", "+y"))
    T(mb, -4.3, 4.3, 82.7, 84.9, 9.0, 9.5, GOLD, skip=("-z",))
    # The entablature and pediment over the gate: the opening under it is 14 wide, 8 tall.
    T(mb, -9.5, 9.5, 59.4, 62.95, 8.0, 8.5, "#CFC8B6")
    T(mb, -9.2, 9.2, 59.5, 62.8, 8.5, 9.2, TEAL, skip=("-z",))
    T(mb, -9.6, 9.6, 59.35, 62.95, 9.2, 9.6, MARBLE2, skip=("-z",))
    # Over the walls beside the gate: the gap from the coping to the beam, filled.
    for sx in (-1, 1):
        xa, xb = sorted((sx * 7.0, sx * 9.5))
        T(mb, xa, xb, 61.25, 62.75, 6.9, 8.0, "#BDB5A2", skip=("-z", "+z"))
    yf, yb = Y(59.35), Y(62.95)
    ridge = (0, 14.0)
    for y, sign in ((yf, 1), (yb, -1)):
        mb.face([(-9.6, y, 9.6), (9.6, y, 9.6), (0, y, ridge[1])], MARBLE2 if sign > 0 else "#BDB5A2", hint=(0, sign, 0))
    mb.face([(-9.6, yf, 9.6), (-9.6, yb, 9.6), (0, yb, 14.0), (0, yf, 14.0)], "#4F7FB0", hint=(-0.4, 0, 1))
    mb.face([(9.6, yf, 9.6), (9.6, yb, 9.6), (0, yb, 14.0), (0, yf, 14.0)], "#4F7FB0", hint=(0.4, 0, 1))
    # A gold disc in the pediment (standing 5 cm proud), a trident's silhouette on it.
    T(mb, -1.3, 1.3, 59.3, 59.35, 10.2, 12.0, GOLD, skip=("-y",))
    T(mb, -0.14, 0.14, 59.25, 59.3, 10.3, 11.9, "#1A2E4D", skip=("-y",))
    T(mb, -0.8, 0.8, 59.22, 59.3, 11.35, 11.6, "#1A2E4D", skip=("-y",))


# ---------------------------------------------------------------- walls and columns
def wall(mb):
    """1.5 x 10 x 6, along Y, no end caps (laid end to end at exactly their length): a sea-worn top, fragments of frieze."""
    n = 8
    edge = [-5 + 10 * i / n for i in range(n + 1)]
    tops = [5.6, 5.8, 5.4, 6.0, 5.65, 5.9, 5.45, 5.75]  # both ends meet the next piece at the same height: see below
    tops[0] = tops[-1] = 5.6
    rows = [0.0, 1.0, 2.2, 3.4, 4.6]
    for i in range(n):
        ya, yb = edge[i], edge[i + 1]
        top = tops[i]
        zs = rows + [top]
        for r in range(len(zs) - 1):
            za, zb = zs[r], zs[r + 1]
            if r == 0:
                col = pick(MOSS, i * 3, 51)
            elif r == 1:
                col = ALGAE if hash01(i * 3 + 1, 52) < 0.25 else pick(STONE, i * 7, 53)
            else:
                col = pick(STONE, i * 7 + r * 13, 54)
            quad_x(mb, 0.75, ya, yb, za, zb, col, 1)
            quad_x(mb, -0.75, ya, yb, za, zb, col, -1)
        mb.face([(-0.75, ya, top), (0.75, ya, top), (0.75, yb, top), (-0.75, yb, top)], pick(("#CFC8B6", "#BDB5A2"), i, 55), hint=(0, 0, 1))
        if i + 1 < n and tops[i + 1] != top:
            hi, lo = max(top, tops[i + 1]), min(top, tops[i + 1])
            sign = 1 if top > tops[i + 1] else -1
            quad_y(mb, yb, -0.75, 0.75, lo, hi, "#A89F8C", sign)
    # A pilaster each side at mid-piece, its coral tuft near the foot.
    for sx in (-1, 1):
        F.b2(mb, min(sx * 0.75, sx * 0.9), max(sx * 0.75, sx * 0.9), -0.45, 0.45, 0.0, 4.9, MARBLE2, skip=("-z", "-x" if sx > 0 else "+x"))


def column(mb):
    """2.4 x 2.4 x 9; a capsule collider of radius 1 in the code."""
    F.b2(mb, -1.2, 1.2, -1.2, 1.2, 0.0, 0.35, "#A89F8C", skip=("-z",))
    F.cyl(mb, 0, 0, 0.35, 0.65, 1.1, 0.95, 12, "#BDB5A2", bottom=False)
    bands = [(0.65, 2.2, 0.9, 0.87, MOSS[0]), (2.2, 4.0, 0.87, 0.84, "#BDB5A2"), (4.0, 6.0, 0.84, 0.8, "#CFC8B6"), (6.0, 7.75, 0.8, 0.75, "#D8D1BE")]
    for za, zb, ra, rb, col in bands:
        # Flutes: alternating shades round the shaft.
        n = 12
        for i in range(n):
            t0, t1 = TAU * i / n, TAU * (i + 1) / n
            c = col if i % 2 == 0 else F.shade(col, 0.82)
            mb.face([(ra * math.cos(t0), ra * math.sin(t0), za), (ra * math.cos(t1), ra * math.sin(t1), za),
                     (rb * math.cos(t1), rb * math.sin(t1), zb), (rb * math.cos(t0), rb * math.sin(t0), zb)], c,
                    hint=(math.cos((t0 + t1) / 2), math.sin((t0 + t1) / 2), 0))
    F.cyl(mb, 0, 0, 7.75, 8.2, 0.78, 1.05, 12, "#D8D1BE", bottom=False, top="#CFC8B6")
    F.b2(mb, -1.1, 1.1, -1.1, 1.1, 8.2, 9.0, MARBLE2, skip=("-z",))


def column_broken(mb):
    """2.4 x 2.4 x 3.6: the same footing and collider as the whole one, snapped off: a jagged top."""
    F.b2(mb, -1.2, 1.2, -1.2, 1.2, 0.0, 0.35, "#A89F8C", skip=("-z",))
    F.cyl(mb, 0, 0, 0.35, 0.65, 1.1, 0.95, 12, "#BDB5A2", bottom=False)
    n = 12
    rings = [(0.65, 0.9), (2.0, 0.87)]
    for i in range(n):
        t0, t1 = TAU * i / n, TAU * (i + 1) / n
        c = MOSS[0] if i % 2 == 0 else F.shade(MOSS[0], 0.82)
        mb.face([(0.9 * math.cos(t0), 0.9 * math.sin(t0), 0.65), (0.9 * math.cos(t1), 0.9 * math.sin(t1), 0.65),
                 (0.87 * math.cos(t1), 0.87 * math.sin(t1), 2.0), (0.87 * math.cos(t0), 0.87 * math.sin(t0), 2.0)], c,
                hint=(math.cos((t0 + t1) / 2), math.sin((t0 + t1) / 2), 0))
    heights = [3.1, 3.6, 2.9, 3.3, 2.6, 2.8, 2.5, 2.7, 3.0, 2.6, 3.4, 2.8]
    rim = []
    for i in range(n):
        t0, t1 = TAU * i / n, TAU * (i + 1) / n
        h0, h1 = heights[i], heights[(i + 1) % n]
        rim.append((0.84 * math.cos(t0), 0.84 * math.sin(t0), h0))
        c = "#BDB5A2" if i % 2 == 0 else "#A89F8C"
        mb.face([(0.87 * math.cos(t0), 0.87 * math.sin(t0), 2.0), (0.87 * math.cos(t1), 0.87 * math.sin(t1), 2.0),
                 (0.84 * math.cos(t1), 0.84 * math.sin(t1), h1), (0.84 * math.cos(t0), 0.84 * math.sin(t0), h0)], c,
                hint=(math.cos((t0 + t1) / 2), math.sin((t0 + t1) / 2), 0))
    centre = (0.1, 0.0, 2.75)
    for i in range(n):
        mb.face([rim[i], rim[(i + 1) % n], centre], "#D8D1BE", hint=(0, 0, 1))


def lintel(mb):
    """2 x 8.4 x 1.6, along Y, laid over two whole columns 6 m apart."""
    F.b2(mb, -0.85, 0.85, -4.2, 4.2, 0.0, 0.5, "#BDB5A2")
    F.b2(mb, -0.9, 0.9, -4.2, 4.2, 0.5, 1.1, TEAL2, skip=("-z", "+z"))
    F.b2(mb, -1.0, 1.0, -4.2, 4.2, 1.1, 1.6, MARBLE2, skip=("-z",))


def fallen(mb):
    """2.2 x 10 x 2.2, along Y: a column on its side, drums slipped out of line."""
    y = -5.0
    drums = [(2.6, 0.0, 1.1, "#CFC8B6"), (2.3, 0.05, 1.05, "#BDB5A2"), (2.7, -0.06, 1.08, "#D8D1BE"), (2.4, 0.02, 1.0, MOSS[0])]
    for i, (l, dx, r, col) in enumerate(drums):
        F.cylY(mb, dx, 1.1, y, y + l, r if r <= 1.04 else min(r, 1.1 - abs(dx)), 10, col, cap="#A89F8C")
        y += l


def arch(mb):
    """17 x 3 x 9: two piers (x +-5.5..8.5, the colliders) and a broken arch over 11 m."""
    for sx in (-1, 1):
        xa, xb = sorted((sx * 5.5, sx * 8.5))
        F.b2(mb, xa, xb, -1.5, 1.5, 0.0, 1.0, "#A89F8C", skip=("-z",))
        xa, xb = sorted((sx * 5.7, sx * 8.3))
        F.b2(mb, xa, xb, -1.3, 1.3, 1.0, 5.0, "#CFC8B6", skip=("-z", "+z"))
        xa, xb = sorted((sx * 5.5, sx * 8.5))
        F.b2(mb, xa, xb, -1.5, 1.5, 5.0, 5.6, MARBLE2, skip=("-z",))
    # The voussoirs: an arch of 12, sprung at z 5.6, the third and second from the right fallen; the outer edge to z 9.
    n = 12
    for i in range(n):
        if i in (8, 9):
            continue
        t0, t1 = math.pi * (1 - i / n), math.pi * (1 - (i + 1) / n)
        rx, rz = 5.5, 2.4
        ox, oz = 7.3, 3.4
        a = (rx * math.cos(t0), 5.6 + rz * math.sin(t0))
        b = (rx * math.cos(t1), 5.6 + rz * math.sin(t1))
        c = (ox * math.cos(t1), 5.6 + oz * math.sin(t1))
        d = (ox * math.cos(t0), 5.6 + oz * math.sin(t0))
        col = TEAL if i % 4 == 2 else pick(("#D8D1BE", "#CFC8B6", "#BDB5A2"), i, 61)
        for y, sign in ((1.2, 1), (-1.2, -1)):
            mb.face([(a[0], y, a[1]), (b[0], y, b[1]), (c[0], y, c[1]), (d[0], y, d[1])], col, hint=(0, sign, 0))
        mb.face([(a[0], -1.2, a[1]), (b[0], -1.2, b[1]), (b[0], 1.2, b[1]), (a[0], 1.2, a[1])], "#A89F8C", hint=(-(a[0] + b[0]), 0, -(a[1] + b[1] - 11.2)))
        mb.face([(d[0], -1.2, d[1]), (c[0], -1.2, c[1]), (c[0], 1.2, c[1]), (d[0], 1.2, d[1])], "#BDB5A2", hint=(c[0] + d[0], 0, c[1] + d[1] - 11.2))
        if i + 1 == 8 or i == 10:  # the broken ends
            p, q, s = (b, c, 1) if i + 1 == 8 else (a, d, -1)
            mb.face([(p[0], -1.2, p[1]), (q[0], -1.2, q[1]), (q[0], 1.2, q[1]), (p[0], 1.2, p[1])], "#8A8270", hint=(s, 0, 0.3))
    # A shell-crown keystone so the top line is at 9.0 exactly.
    F.b2(mb, -0.9, 0.9, -0.9, 0.9, 8.6, 9.0, GOLD, skip=("-z",))


# ---------------------------------------------------------------- the living things
def kelp(mb):
    """1.6 x 1.6 x 7: two wavering stalks with blades, its foot at the bottom (it sways about the foot, in the code)."""
    for s, (ox, oy, top, phase, col, col2) in enumerate(((-0.1, 0.05, 6.58, 0.0, "#2F6A32", "#4F8F45"), (0.2, -0.15, 5.2, 1.9, "#3A7A3A", "#6FAE59"))):
        n = 7
        prev = (ox, oy, 0.0)
        for i in range(n):
            z = top * (i + 1) / n
            p = (ox + 0.22 * math.sin(i * 1.3 + phase), oy + 0.22 * math.cos(i * 1.1 + phase), z)
            F.beam(mb, prev, p, 0.12 if i % 2 == 0 else 0.104, col, h=0.09 if i % 2 == 0 else 0.076)
            # A blade each side of each joint.
            sgn = 1 if i % 2 == 0 else -1
            for side in (1, -1):
                tip = (p[0] + side * sgn * 0.58, p[1] + side * 0.2, z + 0.42)
                F.beam(mb, (p[0] + side * sgn * 0.09, p[1] + side * 0.03, z + 0.06), tip, 0.2, col2 if side > 0 else col, h=0.035)
            prev = p
    F.cyl(mb, 0, 0, 0.0, 0.18, 0.34, 0.2, 6, "#5B5146", bottom=False)


def fish(mb):
    """0.5 x 1.3 x 0.7, front +Y: an orange fish with white bands."""
    sections = [(0.65, 0.0, 0.0), (0.45, 0.13, 0.17), (0.15, 0.2, 0.3), (-0.2, 0.17, 0.26), (-0.4, 0.09, 0.14)]
    cols = ["#FF731A", "#F2F2ED", "#FF731A", "#F2F2ED"]
    body(mb, sections, cols)
    tail(mb, -0.4, -0.65, "#FF731A", 0.35)
    fin(mb, 0.15, -0.18, 0.28, "#C9661A")


def fish_b(mb):
    """0.4 x 0.95 x 0.6, front +Y: a yellow and blue reef fish."""
    sections = [(0.47, 0.0, 0.0), (0.3, 0.1, 0.16), (0.08, 0.15, 0.27), (-0.14, 0.12, 0.22), (-0.27, 0.06, 0.12)]
    cols = ["#FAD940", "#3380BF", "#FAD940", "#FAD940"]
    body(mb, sections, cols)
    tail(mb, -0.27, -0.48, "#3380BF", 0.3)
    fin(mb, 0.1, -0.12, 0.25, "#3380BF")


def body(mb, sections, cols):
    n = 6
    for s in range(len(sections) - 1):
        ya, xa, za = sections[s]
        yb, xb, zb = sections[s + 1]
        for i in range(n):
            t0, t1 = TAU * i / n + math.pi / 2, TAU * (i + 1) / n + math.pi / 2
            pa0 = (xa * math.cos(t0), ya, za * math.sin(t0))
            pa1 = (xa * math.cos(t1), ya, za * math.sin(t1))
            pb0 = (xb * math.cos(t0), yb, zb * math.sin(t0))
            pb1 = (xb * math.cos(t1), yb, zb * math.sin(t1))
            hint = (math.cos((t0 + t1) / 2), 0.1, math.sin((t0 + t1) / 2))
            if xa < 1e-5:
                mb.face([pb0, pb1, pa0], cols[s], hint=hint)
            else:
                mb.face([pa0, pa1, pb1, pb0], cols[s], hint=hint)
    # The end of the body, closed.
    ye, xe, ze = sections[-1]
    mb.face([(xe * math.cos(TAU * i / n + math.pi / 2), ye, ze * math.sin(TAU * i / n + math.pi / 2)) for i in range(n)], cols[-1], hint=(0, -1, 0))
    # Eyes.
    yeye = (sections[1][0] + sections[2][0]) / 2
    xeye = (sections[1][1] + sections[2][1]) / 2
    for sx in (-1, 1):
        xa2, xb2 = sorted((sx * (xeye - 0.015), sx * (xeye + 0.02)))
        F.b2(mb, xa2, xb2, yeye - 0.035, yeye + 0.035, 0.03, 0.1, "#121214")


def tail(mb, y0, y1, col, h):
    t = 0.02
    for sgn in (-1, 1):
        mb.face([(sgn * t, y0, 0), (sgn * t, y1, h), (sgn * t, y1, -h)], col, hint=(sgn, 0, 0))
    for za in (h, -h):
        mb.face([(-t, y0, 0), (t, y0, 0), (t, y1, za), (-t, y1, za)], col, hint=(0, -0.2, za))
    mb.face([(-t, y1, h), (t, y1, h), (t, y1, -h), (-t, y1, -h)], col, hint=(0, -1, 0))


def fin(mb, y0, y1, top, col):
    t = 0.015
    base = 0.1
    for sgn in (-1, 1):
        mb.face([(sgn * t, y0, base), (sgn * t, y1, base), (sgn * t, y1, top + 0.07)], col, hint=(sgn, 0, 0))
    mb.face([(-t, y1, base), (t, y1, base), (t, y1, top + 0.07), (-t, y1, top + 0.07)], col, hint=(0, -1, 0))
    mb.face([(-t, y0, base), (t, y0, base), (t, y1, top + 0.07), (-t, y1, top + 0.07)], col, hint=(0, 1, 0.5))


def coral(mb):
    """4 x 4 x 2.4: a coral head: a pink brain dome, an orange branch, lilac fans, on a rock. No collider, by the walls."""
    F.cyl(mb, 0, 0, 0.0, 0.5, 2.0, 1.6, 8, "#8D8478", bottom=False)
    F.revolve(mb, [(1.25, 0.5), (1.15, 1.0), (0.75, 1.5), (0.0, 1.7)], 8, [PINK, ROSE, PINK], cx=-0.6, cy=0.3)
    for i, (x, y, h) in enumerate(((1.0, 0.6, 2.4), (1.25, -0.2, 1.9), (0.6, -0.7, 1.6))):
        F.beam(mb, (x, y, 0.45), (x + 0.1, y - 0.1, h - 0.08), 0.22, ORANGE)
        F.beam(mb, (x + 0.08, y, h * 0.65), (x + 0.42, y + 0.25, h * 0.92), 0.14, "#F28C26")
    for i, (x, y, r) in enumerate(((-1.0, -1.1, 0.55), (0.3, 1.2, 0.5))):
        F.cyl(mb, x, y, 0.45, 1.15, 0.12, r, 8, LILAC, top="#7A4FC9", bottom=False)


def amphora(mb):
    """1.2 x 1.2 x 2: an old clay jar, half full of sand."""
    prof = [(0.32, 0.0), (0.58, 0.55), (0.6, 0.95), (0.42, 1.45), (0.2, 1.68), (0.26, 2.0), (0.0, 2.0)]
    F.revolve(mb, prof, 8, [TERRA, "#C66A3D", TERRA, "#9C4F32", "#C66A3D", "#3A3836"])
    for sx in (-1, 1):
        F.beam(mb, (sx * 0.22, 0, 1.8), (sx * 0.5, 0, 1.55), 0.08, "#9C4F32")
        F.beam(mb, (sx * 0.5, 0, 1.55), (sx * 0.5, 0, 1.2), 0.065, "#9C4F32")


PARTS = [
    ("KingAtlantisFloor", field_floor, (124.0, 174.0, 1.0)),
    ("KingAtlantisPlaza", plaza, (50.0, 50.0, 4.2)),
    ("KingAtlantisHead", head, (10.0, 10.0, 8.0)),
    ("KingAtlantisTemple", temple, (46.0, 25.9, 14.0)),
    ("KingAtlantisWall", wall, (1.8, 10.0, 6.0)),
    ("KingAtlantisColumn", column, (2.4, 2.4, 9.0)),
    ("KingAtlantisColumnBroken", column_broken, (2.4, 2.4, 3.6)),
    ("KingAtlantisLintel", lintel, (2.0, 8.4, 1.6)),
    ("KingAtlantisFallen", fallen, (2.2, 10.0, 2.1)),
    ("KingAtlantisArch", arch, (17.0, 3.0, 9.0)),
    ("KingAtlantisKelp", kelp, (1.95, 1.23, 7.0)),
    ("KingAtlantisFish", fish, (0.37, 1.3, 0.7)),
    ("KingAtlantisFishB", fish_b, (0.29, 0.95, 0.62)),
    ("KingAtlantisCoral", coral, (4.0, 4.0, 2.35)),
    ("KingAtlantisAmphora", amphora, (1.2, 1.2, 2.0)),
]
TRI_MAX = {"KingAtlantisFloor": 9000, "KingAtlantisPlaza": 9000, "KingAtlantisTemple": 9000, "KingAtlantisHead": 3500,
           "KingAtlantisWall": 2500, "KingAtlantisArch": 2500}
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "KingAtlantis.blend")
OUT_REPORT = os.path.join(HERE, "KingAtlantis_report.json")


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
