# -*- coding: utf-8 -*-
# SAYI KAPMACA map 2 - "Bataklik Nilüferleri" (docs/MapPlan.md 3.9.2): a misty bayou at dusk. Bald cypresses standing in
# the water, Spanish moss, a giant cypress with a lit tree house (the set piece), a stilt shack with its dock, a pirogue,
# fireflies, duckweed. The rafts, lilies and frogs are the old pond's (NumberRaftCell, NumberPondLily, NumberPondFrog).
# Usage: blender -b --factory-startup --python ArtSource/Maps/_build/NumberBayou.py
# Out:   Assets/_Game/Art/Resources/Party/NumberBayou*.fbx, ArtSource/Maps/NumberBayou.blend, ArtSource/Maps/_build/NumberBayou_report.json
# Sizes are (X, Y, Z) = Unity box (x, z, y). A model's front is Blender +Y (ArenaKit turns it to the box's +Z), its +X
# stays the box's +X. The report's "anchors" (moss hooks, box-bottom-centred) are copied into NumberBayouRig.cs's table.
import bpy, math, os, sys, json

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402
from mathutils import Vector  # noqa: E402

A = F.A
TAU = 2 * math.pi
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "NumberBayou.blend")
OUT_REPORT = os.path.join(HERE, "NumberBayou_report.json")

BARK = ("#6A4A28", "#7A5A30", "#6A4A28", "#59401F")
BARK_D = "#59401F"
BARK_L = "#8A6A38"
SOAK = "#211F14"          # the tide mark on a trunk
LEAF = ("#2F4A2B", "#3B5A35", "#335C29", "#2E5C29", "#4C5A3A", "#2F6A32")
LEAF_L = ("#4E7343", "#557A48", "#4C5A3A", "#4F7A44")
MOSS = ("#9DB08A", "#5F7A6B", "#8D8770", "#525C4C", "#7C7F76", "#6B9E5C")
MUD = "#403326"
MUD2 = "#2B261F"
BOARD = ("#5E4A36", "#6B4A2E", "#5A4332", "#7A5A3C")
BOARD_D = "#45331F"
TIN = ("#69391C", "#8A4A24", "#62666C", "#7A5A3A")
GLASS = "#3B4F60"
LIT = "#FFE27A"
ROPE = "#B8A56A"
IRON = "#2A2A2E"
DUCK = ("#579940", "#4A7838", "#6FA84A", "#3F7A3A", "#8FC35A")


def hash01(i, salt=0):
    v = math.sin(i * 12.9898 + salt * 78.233) * 43758.5453
    return v - math.floor(v)


def pick(cols, i, salt=0):
    return cols[int(hash01(i, salt) * len(cols)) % len(cols)]


# ---------------- Shape helpers ----------------

def tube(mb, path, radii, n, cols, cap=True, salt=0, flute=0.0, lobes=5, rot=0.0):
    """A bent limb through the points of path, a ring of radius radii[k] at each. flute: ribs running down it."""
    path = [Vector(p) for p in path]
    whole = path[-1] - path[0]
    ref = Vector((1, 0, 0.13)) if abs(whole.normalized().z) > 0.7 else Vector((0, 0, 1))
    rings = []
    for k, p in enumerate(path):
        d = path[min(k + 1, len(path) - 1)] - path[max(k - 1, 0)]
        d.normalize()
        u = d.cross(ref).normalized()
        v = d.cross(u).normalized()
        ring = []
        for i in range(n):
            a = rot + TAU * i / n
            r = radii[k] * (1 + (flute[k] if isinstance(flute, (list, tuple)) else flute) * math.cos(a * lobes + salt))
            r *= 1 + 0.06 * (hash01(i * 7 + k * 13, salt + 2) - 0.5)
            ring.append(p + u * (r * math.cos(a)) + v * (r * math.sin(a)))
        rings.append(ring)
    for k in range(len(rings) - 1):
        mid = (path[k] + path[k + 1]) / 2
        for i in range(n):
            j = (i + 1) % n
            col = cols[k] if isinstance(cols, (list, tuple)) and len(cols) == len(rings) - 1 else pick(cols, i * 3 + k * 5, salt + 4)
            mb.face([tuple(rings[k][i]), tuple(rings[k][j]), tuple(rings[k + 1][j]), tuple(rings[k + 1][i])], col, away=tuple(mid))
    if cap:
        d = (path[-1] - path[-2]).normalized()
        mb.face([tuple(p) for p in rings[-1]], BARK_L if isinstance(cols, (list, tuple)) else cols, hint=tuple(d))


def blob(mb, c, rx, ry, rz, salt, cols, n=7, m=3, under=None):
    """A lump of foliage, its underside flatter: never a flat plane another lump's could share."""
    c = Vector(c)
    rows = []
    for k in range(1, m + 1):
        t = math.pi * k / (m + 1)
        s, h = math.sin(t), math.cos(t)
        h = h if h > 0 else h * 0.55
        ring = []
        for i in range(n):
            a = TAU * (i + 0.5 * (k % 2)) / n + salt
            w = 1 + 0.26 * (hash01(i * 11 + k * 3, salt) - 0.5)
            ring.append((c.x + rx * s * w * math.cos(a), c.y + ry * s * w * math.sin(a), c.z + rz * h * (1 + 0.2 * (hash01(i + k * 17, salt + 1) - 0.5))))
        rows.append(ring)
    top = (c.x + 0.1 * rx * (hash01(salt, 3) - 0.5), c.y, c.z + rz * 1.02)
    bot = (c.x, c.y + 0.1 * ry * (hash01(salt, 5) - 0.5), c.z - rz * 0.55)
    for i in range(n):
        j = (i + 1) % n
        mb.face([top, rows[0][i], rows[0][j]], pick(cols, i, salt), away=tuple(c))
        mb.face([bot, rows[-1][j], rows[-1][i]], under or pick(cols, i + 9, salt), away=tuple(c))
        for k in range(m - 1):
            mb.face([rows[k][i], rows[k + 1][i], rows[k + 1][j], rows[k][j]], pick(cols, i * 2 + k * 7, salt + 3), away=tuple(c))


def strand(mb, x, y, ztop, length, w, col, salt=0):
    """A hanging wisp: three-sided, tapering to nothing, kinked twice."""
    pts = [(x, y, ztop)]
    for k in (1, 2):
        pts.append((x + 0.22 * w * 4 * (hash01(k, salt) - 0.5), y + 0.22 * w * 4 * (hash01(k, salt + 1) - 0.5), ztop - length * k / 3))
    tip = (x + 0.2 * (hash01(3, salt) - 0.5), y + 0.2 * (hash01(4, salt) - 0.5), ztop - length)
    rad = (w, w * 0.72, w * 0.4)
    rings = []
    for p, r in zip(pts, rad):
        rings.append([(p[0] + r * math.cos(salt + TAU * i / 3), p[1] + r * math.sin(salt + TAU * i / 3), p[2]) for i in range(3)])
    for k in range(2):
        mid = ((pts[k][0] + pts[k + 1][0]) / 2, (pts[k][1] + pts[k + 1][1]) / 2, (pts[k][2] + pts[k + 1][2]) / 2)
        for i in range(3):
            j = (i + 1) % 3
            mb.face([rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]], col, away=mid)
    for i in range(3):
        j = (i + 1) % 3
        mb.face([rings[2][i], rings[2][j], tip], col, away=pts[2])


def proud(mb, side, a0, a1, z0, z1, plane, depth, col):
    """A panel standing proud of a wall. side: '+x','-x','+y','-y'; plane: the wall's coordinate; a: along it."""
    if side == "+x":
        F.b2(mb, plane, plane + depth, a0, a1, z0, z1, col, skip=("-x",))
    elif side == "-x":
        F.b2(mb, plane - depth, plane, a0, a1, z0, z1, col, skip=("+x",))
    elif side == "+y":
        F.b2(mb, a0, a1, plane, plane + depth, z0, z1, col, skip=("-y",))
    else:
        F.b2(mb, a0, a1, plane - depth, plane, z0, z1, col, skip=("+y",))


def window(mb, side, a, z0, z1, plane, width=1.0, lit=True):
    proud(mb, side, a - width / 2, a + width / 2, z0, z1, plane, 0.05, BOARD_D)
    sign = 1 if side[0] == "+" else -1
    proud(mb, side, a - width / 2 + 0.1, a + width / 2 - 0.1, z0 + 0.1, z1 - 0.1, plane + sign * 0.05, 0.03, LIT if lit else GLASS)


def gable(mb, x0, x1, y0, y1, z0, z1, cols, over=0.35):
    """A pitched roof, ridge along Y, thin sheets over the walls; the ends closed under the sheets."""
    xm = (x0 + x1) / 2
    ya, yb = y0 - over, y1 + over
    n = 5
    for s, (xa, xb) in enumerate(((x0 - over, xm), (x1 + over, xm))):
        za = z0 - over * (z1 - z0) / (xm - x0)
        for i in range(n):
            y2, y3 = ya + (yb - ya) * i / n, ya + (yb - ya) * (i + 1) / n
            pts = [(xa, y2, za), (xa, y3, za), (xb, y3, z1), (xb, y2, z1)]
            mb.face(pts, pick(cols, i * 3 + s, 7), hint=(-1 if s == 0 else 1, 0, 1))
        # the sheet's underside, a little lower
        mb.face([(xa, ya, za - 0.08), (xa, yb, za - 0.08), (xb, yb, z1 - 0.08), (xb, ya, z1 - 0.08)], BOARD_D, hint=(1 if s == 0 else -1, 0, -1))
    for y, sign in ((y0, -1), (y1, 1)):
        mb.face([(x0, y, z0), (x1, y, z0), (xm, y, z1 - 0.1)], BOARD[1], hint=(0, sign, 0))


def bare_arm(mb, base, az, length, rise, r0, salt, cols=BARK, fork=True):
    d = Vector((math.cos(az), math.sin(az), 0))
    a = Vector(base)
    b = a + d * (length * 0.5) + Vector((0, 0, rise * 0.65))
    c = a + d * length + Vector((0.3 * math.sin(az), -0.3 * math.cos(az), rise))
    tube(mb, [a, b, c], [r0, r0 * 0.62, r0 * 0.28], 5, cols, salt=salt)
    if fork:
        e = b + Vector((math.cos(az + 0.9), math.sin(az + 0.9), 0.15)) * (length * 0.42)
        tube(mb, [b, (b + e) / 2 + Vector((0, 0, 0.2)), e], [r0 * 0.42, r0 * 0.3, r0 * 0.12], 4, cols, salt=salt + 1, cap=True)
    return b, c


# ---------------- Trees ----------------

def trunk(mb, heights, radii, flutes, lean=(0, 0), salt=0, n=10, top=None):
    H = heights[-1]
    path = [(lean[0] * (z / H) ** 1.5, lean[1] * (z / H) ** 1.5, z) for z in heights]
    cols = [SOAK if z < heights[1] else pick(BARK, k, salt) for k, z in enumerate(heights[:-1])]
    # A horizontal ring at each height: the flare stays level with the water.
    rings = []
    for k, z in enumerate(heights):
        ring = []
        for i in range(n):
            a = TAU * i / n
            r = radii[k] * (1 + flutes[k] * math.cos(a * 5 + salt)) * (1 + 0.08 * (hash01(i * 3 + k, salt) - 0.5))
            ring.append((path[k][0] + r * math.cos(a), path[k][1] + r * math.sin(a), z))
        rings.append(ring)
    for k in range(len(heights) - 1):
        mid = ((path[k][0] + path[k + 1][0]) / 2, (path[k][1] + path[k + 1][1]) / 2, (heights[k] + heights[k + 1]) / 2)
        for i in range(n):
            j = (i + 1) % n
            col = cols[k] if k < 2 else pick(BARK, i * 5 + k, salt + 6)
            mb.face([rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]], col, away=mid)
    mb.face(rings[-1], top or BARK_L, hint=(0, 0, 1))
    return path


def knees(mb, spots, salt=0):
    for k, (x, y, h, r) in enumerate(spots):
        F.cyl(mb, x, y, 0.0, h * 0.7, r, r * 0.5, 6, pick(BARK, k, salt), rot=k, bottom=False, top=BARK_D)
        F.cyl(mb, x, y, h * 0.7, h, r * 0.5, 0.0 + r * 0.14, 6, BARK_L, rot=k, bottom=False)


def crown(mb, tops, salt, moss_at, moss_n=2, moss_len=3.4):
    """Arms from the trunk, each ending in a flat cloud of needles, with moss from the arm. Returns the hooks for swaying moss."""
    hooks = []
    for k, (p, az, length, rise, r0, cr) in enumerate(tops):
        b, c = bare_arm(mb, p, az, length, rise, r0, salt + k, fork=False)
        blob(mb, c + Vector((0, 0, 0.5)), cr, cr * 0.9, cr * 0.34, salt + k * 3 + 1, LEAF, under=LEAF[0])
        blob(mb, c + Vector((-0.6 * math.sin(az), 0.6 * math.cos(az), 1.25)), cr * 0.56, cr * 0.5, cr * 0.26, salt + k * 3 + 2, LEAF_L)
        hook = (b * 0.35 + c * 0.65)
        hooks.append((round(hook.x, 2), round(hook.y, 2), round(hook.z - 0.15, 2)))
        for s in range(moss_at):
            t = 0.35 + 0.55 * s / max(1, moss_at - 1)
            q = b * (1 - t) + c * t
            strand(mb, q.x, q.y, q.z - 0.05, moss_len * (0.7 + 0.6 * hash01(s + k, salt)), 0.13, pick(MOSS, s + k * 2, salt), salt + s + k)
    return hooks


def cypress(mb):
    # 13 x 13 x 25: a bald cypress standing in the water. z=0 is 0.6 m under the surface (see the arena).
    hs = [0.0, 0.9, 1.7, 3.0, 4.8, 8.0, 12.5, 17.0, 21.0]
    p = trunk(mb, hs, [2.7, 2.1, 1.45, 1.02, 0.8, 0.68, 0.54, 0.38, 0.22], [0.26, 0.26, 0.24, 0.18, 0.1, 0.05, 0.03, 0.0, 0.0], salt=1)
    knees(mb, [(3.9, 1.5, 1.7, 0.34), (-3.4, 2.7, 1.3, 0.3), (0.6, -4.3, 1.9, 0.36), (-2.6, -3.2, 1.1, 0.26), (4.1, -2.1, 1.2, 0.26)], 1)
    tops = [((0, 0, 10.5), 0.3, 4.6, 1.6, 0.34, 2.6), ((0, 0, 12.0), 2.1, 4.8, 1.4, 0.32, 2.7), ((0, 0, 11.0), 3.9, 4.4, 1.8, 0.32, 2.5),
            ((0, 0, 13.5), 5.3, 4.5, 1.8, 0.3, 2.5), ((0, 0, 16.0), 1.0, 3.6, 1.8, 0.24, 2.3), ((0, 0, 17.0), 3.1, 3.5, 1.7, 0.22, 2.3),
            ((0, 0, 18.5), 4.9, 2.9, 1.6, 0.2, 2.0)]
    hooks = crown(mb, tops, 3, 3)
    blob(mb, (0, 0, 22.5), 2.7, 2.4, 1.2, 19, LEAF)
    return hooks[:4]


def cypress_lean(mb):
    # 14 x 12 x 22: an older one, leaning, wider and lower, heavier with moss.
    hs = [0.0, 0.8, 1.5, 2.8, 4.6, 7.5, 11.0, 14.5, 18.0]
    lean = (3.0, -1.0)
    trunk(mb, hs, [2.6, 2.05, 1.5, 1.08, 0.86, 0.72, 0.56, 0.4, 0.24], [0.28, 0.28, 0.24, 0.16, 0.08, 0.04, 0.02, 0.0, 0.0], lean=lean, salt=4)
    knees(mb, [(-3.6, -1.8, 1.5, 0.32), (-1.2, 3.9, 1.2, 0.3), (3.8, 2.3, 1.7, 0.33), (1.1, -4.1, 1.0, 0.25)], 4)

    def at(z):
        return (lean[0] * (z / 18.0) ** 1.5, lean[1] * (z / 18.0) ** 1.5, z)

    tops = [(at(8.5), 2.8, 5.2, 1.4, 0.36, 2.9), (at(10.0), 0.2, 3.9, 1.3, 0.32, 2.5), (at(11.0), 4.5, 4.4, 1.5, 0.3, 2.6),
            (at(12.5), 1.6, 4.0, 1.6, 0.28, 2.4), (at(14.5), 3.5, 3.6, 1.2, 0.24, 2.2), (at(15.5), 5.7, 3.0, 1.4, 0.2, 2.0)]
    hooks = crown(mb, tops, 11, 4, moss_len=4.2)
    blob(mb, Vector(at(18)) + Vector((0, 0, 1.3)), 2.5, 2.2, 1.0, 29, LEAF)
    return hooks[:4]


def snag(mb):
    # 8 x 8 x 16: a dead cypress, bare and silver, strung with moss.
    hs = [0.0, 0.8, 1.6, 3.0, 5.5, 9.0, 12.5, 15.5]
    trunk(mb, hs, [1.9, 1.5, 1.05, 0.72, 0.56, 0.42, 0.26, 0.08], [0.24, 0.24, 0.2, 0.1, 0.05, 0.02, 0.0, 0.0], salt=7, top=BARK_D)
    grey = ("#7A5A30", "#6A4A28", "#59401F")
    k = 0
    for z, az, ln, rise in ((6.5, 0.6, 3.2, 1.3), (8.0, 2.8, 3.4, 1.6), (9.6, 4.7, 3.0, 1.7), (11.5, 1.7, 2.5, 1.5), (12.8, 3.7, 2.0, 1.4)):
        b, c = bare_arm(mb, (0, 0, z), az, ln, rise, 0.2, 40 + k, grey)
        for s in range(3):
            q = b * (1 - s / 3) + c * (s / 3)
            strand(mb, q.x, q.y, q.z - 0.02, 2.3 + 1.2 * hash01(s, k), 0.11, pick(MOSS, s + k, 13), 41 + s + k)
        k += 1
    knees(mb, [(2.6, 1.4, 1.2, 0.26), (-2.3, 2.0, 1.0, 0.24), (0.7, -2.9, 1.4, 0.28)], 7)
    # the frame stays square and the trunk near its middle
    F.cyl(mb, 3.3, -3.0, 0.0, 0.5, 0.2, 0.08, 5, BARK_D, bottom=False, top=BARK_D)
    F.cyl(mb, -3.3, 3.0, 0.0, 0.5, 0.2, 0.08, 5, BARK_D, bottom=False, top=BARK_D)


def giant(mb):
    # 34 x 34 x 50: the old king of the swamp with a lit tree house round its trunk at z=16. The set piece: lamp windows
    # and a stair round the trunk. z=0 is 1 m under the surface.
    hs = [0.0, 1.6, 3.2, 5.5, 8.5, 12.0, 16.0, 22.0, 28.0, 34.0, 40.0]
    trunk(mb, hs, [11.0, 8.6, 6.4, 4.8, 3.9, 3.5, 3.25, 2.9, 2.5, 1.9, 1.1], [0.32, 0.32, 0.3, 0.24, 0.14, 0.08, 0.05, 0.03, 0.02, 0.0, 0.0], salt=2, n=20)
    tops = [((0, 0, 23.0), 0.2, 11.0, 3.4, 0.95, 5.2), ((0, 0, 24.5), 1.45, 11.0, 3.2, 0.9, 5.2), ((0, 0, 23.5), 2.6, 11.0, 3.6, 0.95, 5.2),
            ((0, 0, 25.0), 3.7, 11.0, 3.2, 0.9, 5.3), ((0, 0, 24.0), 4.8, 10.8, 3.4, 0.9, 5.0), ((0, 0, 26.0), 5.9, 10.6, 3.2, 0.85, 5.0),
            ((0, 0, 31.0), 0.9, 8.2, 3.6, 0.7, 4.6), ((0, 0, 32.0), 2.9, 8.4, 3.4, 0.7, 4.6), ((0, 0, 31.5), 4.9, 8.2, 3.6, 0.7, 4.6),
            ((0, 0, 36.5), 1.9, 5.2, 3.0, 0.5, 4.0), ((0, 0, 37.0), 4.1, 5.0, 3.0, 0.5, 4.0)]
    hooks = crown(mb, tops, 37, 5, moss_len=6.0)
    blob(mb, (0, 0, 44.0), 6.2, 5.6, 2.4, 51, LEAF)
    blob(mb, (0.8, -0.6, 46.6), 3.6, 3.2, 1.4, 53, LEAF_L)
    # The deck round the trunk (a ring of boards; its middle lies in the trunk).
    R = 9.0
    zd = 16.0
    n = 12
    F.cyl(mb, 0, 0, zd - 0.45, zd - 0.12, R - 0.2, R - 0.2, n, BOARD_D, top=BOARD_D, bottom=True)
    # planks on top, wedge by wedge
    for i in range(n):
        a0, a1 = TAU * i / n, TAU * (i + 1) / n
        r0 = 2.6
        mb.face([(r0 * math.cos(a0), r0 * math.sin(a0), zd), (R * math.cos(a0), R * math.sin(a0), zd),
                 (R * math.cos(a1), R * math.sin(a1), zd), (r0 * math.cos(a1), r0 * math.sin(a1), zd)], BOARD[i % 4], hint=(0, 0, 1))
        p0, p1 = (R * math.cos(a0), R * math.sin(a0)), (R * math.cos(a1), R * math.sin(a1))
        mb.face([(p0[0], p0[1], zd - 0.12), (p1[0], p1[1], zd - 0.12), (p1[0], p1[1], zd), (p0[0], p0[1], zd)], BOARD_D, away=(0, 0, zd))
        # rail: a post at each corner, the rail between
        F.beam(mb, (p0[0] * 0.985, p0[1] * 0.985, zd - 0.02), (p0[0] * 0.985, p0[1] * 0.985, zd + 1.15), 0.16, BOARD[(i + 1) % 4])
        q0, q1 = (p0[0] * 0.985, p0[1] * 0.985), (p1[0] * 0.985, p1[1] * 0.985)
        F.beam(mb, (q0[0], q0[1], zd + 1.1 + 0.008 * i), (q1[0], q1[1], zd + 1.1 + 0.008 * (i + 1)), 0.12, BOARD[(i + 2) % 4])
        # a strut down to the trunk
        F.beam(mb, (p0[0] * 0.8, p0[1] * 0.8, zd - 0.4), (p0[0] * 0.36, p0[1] * 0.36, zd - 6.0), 0.3, BARK_D)
        # a bulb on a string under the rail, lit
        m = ((p0[0] + p1[0]) * 0.5 * 0.985, (p0[1] + p1[1]) * 0.5 * 0.985)
        F.cyl(mb, m[0], m[1], zd + 0.72, zd + 0.98, 0.14, 0.05, 6, LIT, rot=i * 0.4, top=LIT)
    # The hut on the deck, on the front (+Y) side.
    x0, x1, y0, y1 = -3.6, 3.6, 1.6, 6.8
    z0, z1 = zd - 0.03, zd + 3.3
    F.b2(mb, x0, x1, y0, y1, z0, z1, BOARD[0], skip=("+z", "-z"))
    for i, z in enumerate((zd + 0.9, zd + 1.9, zd + 2.8)):  # boards standing proud in courses
        proud(mb, "+y", x0 - 0.02, x1 + 0.02, z - 0.16, z + 0.16, y1, 0.04, BOARD[(i + 1) % 4])
    window(mb, "+y", -2.15, zd + 1.1, zd + 2.4, y1 + 0.04, 1.3)
    window(mb, "+y", 2.15, zd + 1.1, zd + 2.4, y1 + 0.04, 1.3)
    proud(mb, "+y", -0.65, 0.65, zd + 0.02, zd + 2.45, y1 + 0.04, 0.06, BOARD_D)
    proud(mb, "+y", -0.4, 0.4, zd + 1.3, zd + 2.1, y1 + 0.1, 0.03, LIT)
    window(mb, "+x", 4.2, zd + 1.1, zd + 2.4, x1, 1.2)
    window(mb, "-x", 4.2, zd + 1.1, zd + 2.4, x0, 1.2)
    gable(mb, x0 - 0.02, x1 + 0.02, y0, y1, z1, z1 + 2.1, TIN)
    F.cyl(mb, 2.3, 3.2, z1 + 0.9, z1 + 3.1, 0.22, 0.2, 8, IRON, top=SOAK, bottom=False)
    # The stair winding round the trunk from the water to the deck.
    steps = 34
    for i in range(steps):
        t = i / (steps - 1)
        z = 1.6 + (zd - 1.7) * t
        a = -0.6 + 1.5 * TAU * t
        rin = (8.0 - 4.2 * min(1, t * 2.2)) if t < 0.45 else 3.6
        p = (rin * math.cos(a), rin * math.sin(a), z + i * 0.0007)
        q = ((rin + 1.8) * math.cos(a), (rin + 1.8) * math.sin(a), z + i * 0.0007)
        F.beam(mb, p, q, 0.7, BOARD[i % 4], h=0.1)
        if i % 3 == 0:
            F.beam(mb, (q[0], q[1], z - 0.22), (q[0], q[1], z + 1.0), 0.1, BOARD_D)
    # moss curtains from the deck's edge
    for i in range(16):
        a = TAU * (i + 0.3) / 16
        strand(mb, (R - 0.5) * math.cos(a), (R - 0.5) * math.sin(a), zd - 0.46, 2.0 + 2.0 * hash01(i, 61), 0.11, pick(MOSS, i, 62), 63 + i)
    return hooks


# ---------------- Other parts ----------------

def moss(mb):
    # 3.2 x 1.0 x 5.6: a curtain of Spanish moss, hung by its top edge (it sways about it in the arena).
    F.beam(mb, (-1.55, 0, 5.46), (1.55, 0, 5.46), 0.16, MOSS[3], h=0.28)
    for i in range(18):
        x = -1.45 + 2.9 * i / 17
        y = 0.34 * (hash01(i, 71) * 2 - 1)
        ln = (3.3 + 2.1 * hash01(i, 72)) * (1.0 - 0.32 * abs(x) / 1.45)
        strand(mb, x, y, 5.5, ln, 0.1, pick(MOSS, i, 73), 74 + i)
    strand(mb, 0.1, 0.15, 5.5, 5.5, 0.1, MOSS[0], 99)
    strand(mb, -1.5, -0.42, 5.6, 1.6, 0.06, MOSS[1], 100)
    strand(mb, 1.5, 0.42, 5.6, 1.5, 0.06, MOSS[5], 101)


def knee_cluster(mb):
    # 4 x 4 x 2: cypress knees round a little mud hump, in the shallows. z=0 is under the surface.
    knees(mb, [(-1.35, -0.9, 1.7, 0.42), (0.2, -1.25, 2.0, 0.46), (1.3, -0.1, 1.5, 0.4), (-0.4, 0.5, 1.9, 0.5), (0.9, 1.3, 1.2, 0.36), (-1.4, 1.2, 1.1, 0.34)], 21)
    F.cyl(mb, 0, 0, 0.0, 0.5, 1.98, 1.1, 10, MUD, top=MUD2, bottom=False, rot=0.2)


def lantern(mb):
    # 0.72 x 0.72 x 1.2: a lantern cage (the arena puts its glowing core inside), hung from the ring on top.
    r = 0.34
    F.cyl(mb, 0, 0, 0.0, 0.08, r + 0.02, r + 0.02, 8, IRON, rot=TAU / 16, top=IRON)
    F.cyl(mb, 0, 0, 0.72, 0.8, r + 0.02, r, 8, IRON, rot=TAU / 16, top=IRON, bottom=True)
    F.cyl(mb, 0, 0, 0.8, 0.98, r, 0.07, 8, BOARD_D, rot=TAU / 16, bottom=False, top=IRON)
    for i in range(4):
        a = TAU * (i + 0.5) / 4
        x, y = (r - 0.05) * math.cos(a), (r - 0.05) * math.sin(a)
        F.beam(mb, (x, y, 0.05), (x, y, 0.75), 0.045, IRON)
    F.beam(mb, (-0.09, -0.02, 1.0), (0, -0.02, 1.2), 0.03, IRON)
    F.beam(mb, (0.09, 0.02, 1.0), (0, 0.02, 1.2), 0.03, IRON)


def post(mb):
    # 2.0 x 0.6 x 7: a mooring pole, leaning a little, rope wrapped, an arm at the top to hang a lantern from (+X end).
    z = 7.0
    tube(mb, [(-0.16, 0, 0), (-0.1, 0.03, 2.5), (-0.03, 0, 5.0), (0, 0, z - 0.35)], [0.28, 0.25, 0.22, 0.18], 7, BOARD, salt=31)
    for i, zz in enumerate((1.5, 1.72, 1.94, 3.9, 4.15)):
        F.cyl(mb, -0.1 + 0.02 * zz / 2, 0.0, zz, zz + 0.12, 0.29, 0.29, 8, ROPE, rot=i, bottom=True)
    F.beam(mb, (-0.12, 0, z - 0.75), (1.0, 0, z - 0.6), 0.14, BOARD[3])
    F.beam(mb, (-0.05, 0, z - 1.45), (0.55, 0, z - 0.72), 0.09, BOARD[0])
    F.beam(mb, (0.92, 0, z - 0.66), (0.92, 0, z - 0.84), 0.04, IRON)
    F.beam(mb, (-1.0, 0.0, 0.0), (-0.88, 0.0, 0.02), 0.02, MUD2)  # keeps the frame's middle at the arm's root


def log(mb):
    # 14 x 3.4 x 2.2: a fallen trunk half sunk, stubs, moss on its back, shelf fungus. z=0 is under the surface.
    path = [(-6.6, -0.3, 0.8), (-3, 0.1, 1.05), (1, -0.15, 1.12), (4.5, 0.2, 0.92), (6.8, 0.0, 0.62)]
    tube(mb, path, [0.82, 0.92, 0.86, 0.72, 0.52], 8, BARK, salt=3)
    F.cyl(mb, -6.75, -0.3, 0.0, 0.0001 + 0.8, 0.5, 0.6, 7, BARK_D, bottom=False, rot=0.3, top=BARK_L)
    for k, (x, az, ln) in enumerate(((-2.2, 1.0, 1.5), (0.8, 2.3, 1.2), (3.2, 0.7, 1.0))):
        tube(mb, [(x, 0, 1.3), (x + 0.2, ln * math.cos(az), 1.3 + ln * 0.7 * math.sin(az))], [0.24, 0.08], 5, BARK, salt=k + 9)
    for k, (x, y, rx) in enumerate(((-3.8, 0.2, 1.3), (-0.6, -0.2, 1.5), (2.6, 0.2, 1.1))):
        blob(mb, (x, y, 1.82 - 0.03 * k), rx, 0.72, 0.28, 81 + k, ("#3F7A3A", "#4C7A38", "#35402F", "#3F4D33"), n=7, m=2)
    for k, (x, a) in enumerate(((-4.8, 2.2), (1.8, -1.2), (4.3, 1.4))):
        F.cyl(mb, x, 0.68 * math.cos(a), 0.92 + 0.2 * k, 1.02 + 0.2 * k, 0.1, 0.36, 7, "#D8C68A", top="#C8B88C", rot=a, bottom=True)
    for k, (x, y) in enumerate(((-6.6, 1.5), (6.6, -1.6))):  # low stumps, the frame kept
        F.cyl(mb, x, y, 0.0, 0.9, 0.34, 0.2, 6, BARK_D, top=BARK_L, bottom=False, rot=k)


def bank(mb):
    # 46 x 30 x 5: a low mud island, grass on its back. Open underneath; its rim goes under the water.
    nx, ny = 18, 12
    W, D, H = 23.0, 15.0, 5.0

    def h(i, j):
        x, y = -1 + 2 * i / nx, -1 + 2 * j / ny
        r = math.hypot(x, y) * (1 + 0.12 * math.sin(math.atan2(y, x) * 3 + 1.2))
        v = max(0.0, 1 - r)
        z = v ** 0.7 * (0.86 + 0.28 * hash01(i * 19 + j, 91))
        return min(H, z * H)

    def pos(i, j):
        return (-W + 2 * W * i / nx + 0.6 * (hash01(i + j * 21, 92) - 0.5), -D + 2 * D * j / ny + 0.6 * (hash01(i * 17 + j, 93) - 0.5), h(i, j))

    grass = ("#35402F", "#3F4D33", "#2F3A27", "#4C4729", "#3F4D33")
    for i in range(nx):
        for j in range(ny):
            p = [pos(i, j), pos(i + 1, j), pos(i + 1, j + 1), pos(i, j + 1)]
            if max(q[2] for q in p) <= 0.0:
                continue
            for k, tri in enumerate(((p[0], p[1], p[2]), (p[0], p[2], p[3]))):
                z = sum(q[2] for q in tri) / 3
                col = MUD2 if z < 1.2 else MUD if z < 1.8 else pick(grass, i * 7 + j * 3 + k, 94)
                mb.face(list(tri), col, hint=(0, 0, 1))
    # the very ends, so the frame is the island's size
    for sx in (-1, 1):
        F.cyl(mb, sx * (W - 0.3), 0.0, 0.0, 0.25, 0.3, 0.05, 5, MUD2, bottom=False)
    for sy in (-1, 1):
        F.cyl(mb, 0.0, sy * (D - 0.3), 0.0, 0.25, 0.3, 0.05, 5, MUD2, bottom=False)


def weed(mb):
    # 12 x 9 x 0.12: a raft of duckweed and little pads on the water. Each pad at its own height: they overlap.
    n = 44
    for i in range(n):
        x = -5.6 + 11.2 * hash01(i, 101)
        y = -4.1 + 8.2 * hash01(i, 102)
        if (x / 6.0) ** 2 + (y / 4.5) ** 2 > 1.0:
            x *= 0.6
            y *= 0.6
        r = 0.25 + 0.75 * hash01(i, 103) ** 1.6
        z = 0.01 + i * 0.0026
        sides = 6 if r < 0.55 else 9
        rot = hash01(i, 104) * TAU
        pts = [(x + r * math.cos(rot + TAU * k / sides), y + r * math.sin(rot + TAU * k / sides), z) for k in range(sides)]
        mb.face(pts, pick(DUCK, i, 105), hint=(0, 0, 1))
    mb.face([(-6.0, 0.0, 0.0), (-5.99, -0.01, 0.0), (-5.99, 0.01, 0.0)], DUCK[0], hint=(0, 0, 1))
    mb.face([(6.0, 0.0, 0.0), (5.99, 0.01, 0.0), (5.99, -0.01, 0.0)], DUCK[0], hint=(0, 0, 1))
    mb.face([(0.0, 4.5, 0.0), (-0.01, 4.49, 0.0), (0.01, 4.49, 0.0)], DUCK[0], hint=(0, 0, 1))
    mb.face([(0.0, -4.5, 0.0), (0.01, -4.49, 0.0), (-0.01, -4.49, 0.0)], DUCK[0], hint=(0, 0, 1))


def ripple(mb):
    # 2 x 2 x 0.02: two thin rings; the arena grows and fades them on the water.
    for r0, r1, z0, z1 in ((0.88, 1.0, 0.0, 0.02), (0.5, 0.58, 0.0, 0.02)):
        n = 22
        for i in range(n):
            a0, a1 = TAU * i / n, TAU * (i + 1) / n
            mb.face([(r0 * math.cos(a0), r0 * math.sin(a0), z0), (r1 * math.cos(a0), r1 * math.sin(a0), z1),
                     (r1 * math.cos(a1), r1 * math.sin(a1), z1), (r0 * math.cos(a1), r0 * math.sin(a1), z0)], "#D8C68A", hint=(0, 0, 1))


def firefly(mb):
    # 0.3 x 0.3 x 0.3: a spark, painted glowing in the arena.
    r = 0.15
    top, bot = (0, 0, r), (0, 0, -r)
    ring = [(r * math.cos(TAU * i / 4), r * math.sin(TAU * i / 4), 0) for i in range(4)]
    for i in range(4):
        j = (i + 1) % 4
        mb.face([top, ring[i], ring[j]], LIT, away=(0, 0, 0))
        mb.face([bot, ring[j], ring[i]], LIT, away=(0, 0, 0))


def pirogue(mb):
    # 1.5 x 6.2 x 0.9: a flat-bottomed pirogue, bow +Y. z=0 is under the surface.
    stations = [(-3.1, 0.08, 0.86), (-2.5, 0.42, 0.68), (-1.2, 0.68, 0.6), (0.4, 0.72, 0.6), (1.6, 0.62, 0.62), (2.6, 0.3, 0.72), (3.1, 0.06, 0.9)]
    for k in range(len(stations) - 1):
        (y0, w0, z0), (y1, w1, z1) = stations[k], stations[k + 1]
        for sx in (-1, 1):
            b0, b1 = sx * w0 * 0.55, sx * w1 * 0.55
            mb.face([(b0, y0, 0.05), (b1, y1, 0.05), (sx * w1, y1, z1), (sx * w0, y0, z0)], BOARD[(k + (sx > 0)) % 4], hint=(sx, 0, 0.1))
            mb.face([(sx * w0 * 0.86, y0, z0 - 0.02), (sx * w1 * 0.86, y1, z1 - 0.02), (b1 * 0.8, y1, 0.14), (b0 * 0.8, y0, 0.14)], BOARD_D, hint=(-sx, 0, 0.4))
            mb.face([(sx * w0 * 0.86, y0, z0 - 0.02), (sx * w0, y0, z0), (sx * w1, y1, z1), (sx * w1 * 0.86, y1, z1 - 0.02)], BOARD[3], hint=(0, 0, 1))
        mb.face([(-w0 * 0.55, y0, 0.05), (w0 * 0.55, y0, 0.05), (w1 * 0.55, y1, 0.05), (-w1 * 0.55, y1, 0.05)], BOARD_D, hint=(0, 0, -1))
        mb.face([(-w0 * 0.44, y0, 0.14), (w0 * 0.44, y0, 0.14), (w1 * 0.44, y1, 0.14), (-w1 * 0.44, y1, 0.14)], BOARD[1], hint=(0, 0, 1))
    F.b2(mb, -0.6, 0.6, -1.5, -1.2, 0.42, 0.5, BOARD[2])
    F.b2(mb, -0.62, 0.62, 0.9, 1.2, 0.42, 0.5, BOARD[2])
    F.beam(mb, (0.2, -1.0, 0.2), (-0.2, 2.2, 0.72), 0.06, BOARD[3])
    F.cyl(mb, 0.15, 0.1, 0.14, 0.5, 0.2, 0.2, 7, "#8C8578", top=BOARD_D, bottom=False, rot=0.3)


def shack(mb):
    # 15 x 27 x 10: a fisherman's stilt shack at the back (-Y), its dock running out to the front (+Y).
    # z=0 is 0.5 m under the surface, the floors at z=2.6.
    fl = 2.6
    x0, x1, y0, y1 = -4.5, 4.5, -13.0, -5.5
    # stilts
    for x in (x0 + 0.3, 0.0, x1 - 0.3):
        for y in (y0 + 0.3, (y0 + y1) / 2, y1 - 0.3, y1 + 2.4):
            F.cyl(mb, x, y, 0.0, fl - 0.05, 0.24, 0.2, 7, BARK_D if y < 0 else BOARD_D, top=BOARD_D, bottom=False, rot=x)
    F.beam(mb, (x0 + 0.3, y0 + 0.3, 0.7), (x1 - 0.3, y1 - 0.3, fl - 0.4), 0.14, BOARD_D)
    F.beam(mb, (x1 - 0.3, y0 + 0.3, 0.8), (x0 + 0.3, y1 - 0.3, fl - 0.3), 0.14, BOARD_D)
    # floor with a porch to the front, boards across
    n = 12
    ya, yb = y0 - 0.5, y1 + 3.0
    for i in range(n):
        y2, y3 = ya + (yb - ya) * i / n, ya + (yb - ya) * (i + 1) / n - 0.03
        F.b2(mb, x0 - 0.5, x1 + 0.5, y2, y3, fl - 0.2, fl, BOARD[i % 4], skip=("-z",))
    F.b2(mb, x0 - 0.45, x1 + 0.45, ya + 0.05, yb - 0.05, fl - 0.42, fl - 0.24, BOARD_D)
    # walls
    z1 = fl + 3.5
    F.b2(mb, x0, x1, y0, y1, fl - 0.02, z1, BOARD[0], skip=("+z", "-z"))
    for i in range(7):  # boards standing proud in courses all round
        z = fl + 0.3 + i * 0.48
        c = BOARD[(i + 1) % 4]
        proud(mb, "+y", x0 + 0.03, x1 - 0.03, z - 0.13, z + 0.13, y1, 0.04, c)
        proud(mb, "-y", x0 + 0.03, x1 - 0.03, z - 0.13, z + 0.13, y0, 0.04, c)
        proud(mb, "+x", y0 + 0.03, y1 - 0.03, z - 0.13, z + 0.13, x1, 0.04, c)
        proud(mb, "-x", y0 + 0.03, y1 - 0.03, z - 0.13, z + 0.13, x0, 0.04, c)
    W = 0.05
    window(mb, "+y", -2.6, fl + 1.2, fl + 2.6, y1 + W, 1.5)
    window(mb, "+y", 2.6, fl + 1.2, fl + 2.6, y1 + W, 1.5)
    proud(mb, "+y", -0.75, 0.75, fl + 0.01, fl + 2.7, y1 + W, 0.06, BOARD_D)
    proud(mb, "+y", -0.5, 0.5, fl + 1.55, fl + 2.35, y1 + W + 0.06, 0.03, LIT)
    window(mb, "+x", (y0 + y1) / 2, fl + 1.2, fl + 2.6, x1 + W, 1.6)
    window(mb, "-x", (y0 + y1) / 2, fl + 1.2, fl + 2.6, x0 - W, 1.6, lit=False)
    gable(mb, x0 - 0.06, x1 + 0.06, y0 - 0.06, y1 + 0.06, z1, z1 + 2.4, TIN, over=0.5)
    # porch roof on two posts
    for x in (x0 + 0.15, x1 - 0.15):
        F.beam(mb, (x, y1 + 2.5, fl), (x, y1 + 2.5, z1 - 0.8), 0.18, BOARD[2])
    mb.face([(x0 - 0.2, y1 + 0.12, z1 - 0.3), (x1 + 0.2, y1 + 0.12, z1 - 0.3), (x1 + 0.2, y1 + 2.8, z1 - 0.82), (x0 - 0.2, y1 + 2.8, z1 - 0.82)], TIN[1], hint=(0, 0.2, 1))
    mb.face([(x0 - 0.2, y1 + 0.12, z1 - 0.38), (x0 - 0.2, y1 + 2.8, z1 - 0.9), (x1 + 0.2, y1 + 2.8, z1 - 0.9), (x1 + 0.2, y1 + 0.12, z1 - 0.38)], BOARD_D, hint=(0, -0.2, -1))
    F.cyl(mb, -2.6, (y0 + y1) / 2, z1 + 0.8, z1 + 3.3, 0.24, 0.2, 8, IRON, top=SOAK, bottom=False)
    # a barrel, a crate, a hung net
    F.cyl(mb, 3.6, y1 + 1.4, fl - 0.01, fl + 0.5, 0.42, 0.46, 9, BOARD[1], bottom=False, top=BOARD[2])
    F.cyl(mb, 3.6, y1 + 1.4, fl + 0.5, fl + 1.02, 0.46, 0.4, 9, BOARD[3], bottom=False, top=BOARD[0])
    F.b2(mb, -4.0, -3.1, y1 + 0.7, y1 + 1.6, fl - 0.01, fl + 0.8, BOARD[1], skip=("-z",))
    for i in range(6):
        strand(mb, 4.6 + 0.02 * i, y0 + 0.9 + i * 0.55, fl + 3.2, 1.6 + 0.3 * (i % 3), 0.05, ROPE, 110 + i)
    # the dock: posts, boards across, running forward to its end at Y=+13.5
    dy0, dy1 = y1 + 3.0 - 0.04, 13.5
    w = 1.5
    nb = 40
    for i in range(nb):
        y2 = dy0 + (dy1 - dy0) * i / nb + 0.015
        y3 = dy0 + (dy1 - dy0) * (i + 1) / nb - 0.015
        off = 0.05 * (hash01(i, 121) - 0.5)
        F.b2(mb, -w + off, w + off, y2, y3, fl - 0.5 - 0.14, fl - 0.5, BOARD[int(hash01(i, 122) * 4)], skip=("-z",))
    for sx in (-1, 1):
        F.b2(mb, sx * (w - 0.25) - 0.09, sx * (w - 0.25) + 0.09, dy0 + 0.05, dy1 - 0.05, fl - 0.5 - 0.34, fl - 0.5 - 0.16, BOARD_D)
        for k in range(6):
            y = dy0 + 1.2 + k * 3.0
            F.cyl(mb, sx * (w - 0.1), y, 0.0, fl + 0.45 if k % 2 == 0 else fl - 0.5 - 0.02, 0.17, 0.15, 7, BOARD_D, top=BOARD[3], bottom=False, rot=k)
    # a lean from the shack's floor down to the dock
    F.beam(mb, (-1.2, y1 + 2.8, fl - 0.12), (-1.2, dy0 + 0.4, fl - 0.57), 0.2, BOARD_D)
    F.beam(mb, (1.2, y1 + 2.8, fl - 0.12), (1.2, dy0 + 0.4, fl - 0.57), 0.2, BOARD_D)


PARTS = [
    ("NumberBayouCypress", cypress, (12.7, 12.9, 23.7)),
    ("NumberBayouCypressLean", cypress_lean, (13.7, 12.7, 20.3)),
    ("NumberBayouSnag", snag, (7.0, 6.4, 15.5)),
    ("NumberBayouGiant", giant, (31.4, 29.7, 48.0)),
    ("NumberBayouShack", shack, (10.1, 27.4, 9.4)),
    ("NumberBayouMoss", moss, (3.12, 1.0, 5.6)),
    ("NumberBayouKnees", knee_cluster, (3.9, 3.9, 2.0)),
    ("NumberBayouLantern", lantern, (0.67, 0.67, 1.2)),
    ("NumberBayouPost", post, (2.0, 0.58, 6.66)),
    ("NumberBayouLog", log, (14.3, 3.7, 2.24)),
    ("NumberBayouBank", bank, (46.3, 30.5, 4.9)),
    ("NumberBayouWeed", weed, (12.0, 9.0, 0.12)),
    ("NumberBayouRipple", ripple, (2.0, 2.0, 0.02)),
    ("NumberBayouFirefly", firefly, (0.3, 0.3, 0.3)),
    ("NumberBayouPirogue", pirogue, (1.44, 6.2, 0.85)),
]
TRI_MAX = {"NumberBayouGiant": 7000, "NumberBayouShack": 3500, "NumberBayouCypress": 1500, "NumberBayouCypressLean": 1500, "NumberBayouBank": 900}
ANCHORS = {}


def main():
    A.new_scene()
    objs = []
    for key, fn, dims in PARTS:
        mb = A.MB()
        hooks = fn(mb)
        ob = mb.build(key)
        raw, rc = F.fit(ob, dims)
        objs.append((key, ob, dims, raw, rc))
        if hooks:
            s = [dims[i] / raw[i] for i in range(3)]
            bottom = rc[2] - raw[2] / 2
            ANCHORS[key] = {"trunk": [round(-rc[0] * s[0], 2), round(-rc[1] * s[1], 2)],
                            "hooks": [[round((h[0] - rc[0]) * s[0], 2), round((h[1] - rc[1]) * s[1], 2), round((h[2] - bottom) * s[2], 2)] for h in hooks]}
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
        rep.append({"key": key, "target": list(dims), "raw": [round(v, 2) for v in raw], "centre": [round(v, 2) for v in rc], "tris": tris,
                    "tris_ok": tris <= TRI_MAX.get(key, 1500), "uv_in_cells": uv_ok})
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep, "anchors": ANCHORS}, f, indent=1)
    print("REPORT_WRITTEN", OUT_REPORT)


if __name__ == "__main__":
    main()
