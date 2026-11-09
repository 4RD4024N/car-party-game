# -*- coding: utf-8 -*-
# BAYRAK KAPMA map "Golf Kulubu" (docs/MapPlan.md 3.11.1): the reference 140 x 76 field as a golf course on a sunny afternoon.
# Parts for the code-built arena (Assets/_Game/Scripts/Runtime/Modes/Party/CaptureTheFlagMode.CtfGolf.cs).
# Usage: blender -b --factory-startup --python ArtSource/Maps/_build/CtfGolf.py
# Out: Assets/_Game/Art/Resources/Party/CtfGolf*.fbx, ArtSource/Maps/CtfGolf.blend, ArtSource/Maps/_build/CtfGolf_report.json
# dims (X, Y, Z) = Unity (x, z, y). Blender +X = Unity +X and Blender +Y = Unity +Z once ArenaKit has turned the model.
# BUNKERS, the floor's holes and CourseHeight are the same numbers as in the C# file: change them together.
import bpy, math, os, sys, json, random
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402

A = F.A
b2, cyl, pprism = F.b2, F.cyl, F.pprism

# ---- palette cells
FAIR_A, FAIR_B, ROUGH_A, ROUGH_B = "6fa84a", "579940", "4c7a38", "3f7a3a"
PUTT_A, PUTT_B, FRINGE = "c8d88a", "8fc35a", "6ead4d"
SOD_A, SOD_B, TUFT = "38853d", "4a7838", "b8a56a"
HEDGE_D, HEDGE, HEDGE_L, HEDGE_XL = "2f6a32", "3a7a3a", "4f8f45", "5c9e4d"
BARK = "6a4a28"
STONE_A, STONE_B, STONE_D, COPING = "9e9e98", "b5ad98", "8a8a85", "d8d1be"
SAND, RAKE_A, RAKE_B, SAND_D = "e6d3a8", "ebddbe", "d9c79e", "be9c70"
WHITE, CREAM, CREAM_D = "f0ece0", "f4ecd8", "cfc8b6"
ROOF, ROOF_D, ROOF_L = "9c4f32", "7a2024", "c46a45"
WOOD, WOOD_D, WOOD_L, PLANK_A, PLANK_B = "6e4a2a", "4b3524", "997040", "9e7a4c", "8a6a2e"
GLASS, IRON, IRON_L = "3b4f60", "2b2d33", "8e949b"
GREEN_P, GREEN_D = "337342", "1a5c28"
CART_W, SEAT, RUBBER, HUB, CANOPY = "f2f2f7", "c8b88c", "1a1a1c", "9aa0a8", "f2f2ed"
TEAM_RED, TEAM_BLUE, YELLOW = "d62828", "2a5fa8", "f5cc1a"
STRIPE_R, STRIPE_W = "c8403a", "efefea"
WATER, WATER_D, SPRAY = "3380bf", "4f7fb0", "79c3e8"
CONC, DIRT, LAMP = "c8c7c0", "5c452e", "fff2bf"

# ---- the field's bunkers (x, z), point-symmetric. Each is 8 x 6, its bed 0.3 down and 5.6 x 3.6.
BUNKERS = [(-56.0, 20.0), (-56.0, -20.0), (56.0, 20.0), (56.0, -20.0),
           (-36.0, 0.0), (36.0, 0.0),
           (-34.0, 28.0), (34.0, -28.0),
           (0.0, 17.0), (0.0, -17.0)]
BX, BY, BDEPTH, BLIP = 4.0, 3.0, 0.3, 1.2


def tube(mb, p0, p1, w, col):
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    if d.length < 1e-6:
        return
    dn = d.normalized()
    ref = Vector((0, 0, 1)) if abs(dn.z) < 0.9 else Vector((1, 0, 0))
    a = dn.cross(ref).normalized() * (w / 2)
    b = dn.cross(a).normalized() * (w / 2)
    c = (p0 + p1) / 2
    q0 = [p0 + a + b, p0 - a + b, p0 - a - b, p0 + a - b]
    q1 = [p1 + a + b, p1 - a + b, p1 - a - b, p1 + a - b]
    for i in range(4):
        j = (i + 1) % 4
        mb.face([q0[i], q0[j], q1[j], q1[i]], col, away=c)


def blob(mb, cx, cy, cz, rx, ry, rz, col, n=7, lat=3, seed=0, rough=0.0, col2=None):
    r = random.Random(seed)
    rows = []
    for k in range(1, lat + 1):
        t = -math.pi / 2 + math.pi * k / (lat + 1)
        rows.append([(cx + rx * math.cos(t) * math.cos(2 * math.pi * i / n + k * 0.4) * (1 + r.uniform(-rough, rough)),
                      cy + ry * math.cos(t) * math.sin(2 * math.pi * i / n + k * 0.4) * (1 + r.uniform(-rough, rough)),
                      cz + rz * math.sin(t)) for i in range(n)])
    S, N = (cx, cy, cz - rz), (cx, cy, cz + rz)
    c = (cx, cy, cz)
    for i in range(n):
        j = (i + 1) % n
        mb.face([S, rows[0][j], rows[0][i]], col, away=c)
        mb.face([N, rows[-1][i], rows[-1][j]], col2 or col, away=c)
        for k in range(lat - 1):
            mb.face([rows[k][i], rows[k][j], rows[k + 1][j], rows[k + 1][i]], (col2 or col) if k >= lat // 2 else col, away=c)


def wheel_x(mb, x0, x1, cy, cz, r, col, cap):
    n = 10
    pts = [(cy + r * math.cos(2 * math.pi * i / n), cz + r * math.sin(2 * math.pi * i / n)) for i in range(n)]
    c = ((x0 + x1) / 2, cy, cz)
    for i in range(n):
        j = (i + 1) % n
        mb.face([(x0, *pts[i]), (x0, *pts[j]), (x1, *pts[j]), (x1, *pts[i])], col, away=c)
    side = x1 if abs(x1) > abs(x0) else x0
    mb.face([(side, *p) for p in pts], cap, hint=(1 if side > x0 or side > x1 else -1, 0, 0))


def clip_y(poly, y0, y1):
    """The polygon (x, y) between two lines y = const."""
    def cut(ps, keep):
        out = []
        for i in range(len(ps)):
            p, q = ps[i], ps[(i + 1) % len(ps)]
            sp, sq = keep(p), keep(q)
            if sp >= 0:
                out.append(p)
            if (sp >= 0) != (sq >= 0):
                t = sp / (sp - sq)
                out.append((p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t))
        return out
    return cut(cut(poly, lambda p: p[1] - y0), lambda p: y1 - p[1])


def chamfered(hx, hy, c):
    return [(-hx + c, -hy), (hx - c, -hy), (hx, -hy + c), (hx, hy - c), (hx - c, hy), (-hx + c, hy), (-hx, hy - c), (-hx, -hy + c)]


# ================= The field =================

def in_bunker(x, y):
    return any(abs(x - bx) < BX and abs(y - by) < BY for bx, by in BUNKERS)


def floor(mb):
    """140 x 76, top at z = 0, the mown stripes running across; a rectangular hole for every bunker tile."""
    xs = {-70.0, 70.0}
    x = -70.0
    while x < 70:
        xs.add(round(x, 3))
        x += 10.0
    ys = {-38.0, -30.0, 30.0, 38.0, 0.0}
    for bx, by in BUNKERS:
        xs |= {bx - BX, bx + BX}
        ys |= {by - BY, by + BY}
    xs, ys = sorted(xs), sorted(ys)
    for i in range(len(xs) - 1):
        for j in range(len(ys) - 1):
            x0, x1, y0, y1 = xs[i], xs[i + 1], ys[j], ys[j + 1]
            cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
            if in_bunker(cx, cy):
                continue
            band = int((cx + 70) // 10)
            if abs(cy) > 30:
                col = ROUGH_A if band % 2 else ROUGH_B
            else:
                col = FAIR_A if band % 2 else FAIR_B
            mb.face([(x0, y0, 0), (x1, y0, 0), (x1, y1, 0), (x0, y1, 0)], col, hint=(0, 0, 1))
    # the skirt, for the bounds: under the walls
    for a, b in (((-70, -38), (70, -38)), ((70, -38), (70, 38)), ((70, 38), (-70, 38)), ((-70, 38), (-70, -38))):
        mb.face([(a[0], a[1], 0), (b[0], b[1], 0), (b[0], b[1], -1), (a[0], a[1], -1)], DIRT, away=(0, 0, -0.5))
    # the half-way line: white dashes 1.5 cm up, not over the kiosk or the two middle bunkers
    y = -36.0
    while y < 36.0:
        if not (abs(y + 1.0) < 8.5 or in_bunker(0, y) or in_bunker(0, y + 2.0)):
            b2(mb, -0.18, 0.18, y, y + 2.0, 0.0, 0.015, COPING, skip=("-z",))
        y += 4.0


def bunker(mb):
    """The tile that fills a hole in the floor: its rim on the floor's level, the sand down to 0.3 m, raked."""
    rim = chamfered(BX, BY, 1.0)
    bed = chamfered(BX - BLIP, BY - BLIP, 0.7)
    for i in range(8):
        j = (i + 1) % 8
        mb.face([(*rim[i], 0.0), (*rim[j], 0.0), (*bed[j], -BDEPTH), (*bed[i], -BDEPTH)], SAND if i % 2 == 0 else RAKE_B, hint=(0, 0, 1))
    # the corners outside the rim: turf
    for sx, sy in ((1, 1), (1, -1), (-1, 1), (-1, -1)):
        mb.face([(sx * BX, sy * BY, 0.0), (sx * BX, sy * (BY - 1.0), 0.0), (sx * (BX - 1.0), sy * BY, 0.0)], FAIR_B, hint=(0, 0, 1))
    n = 6
    h = BY - BLIP
    for k in range(n):
        y0, y1 = -h + 2 * h * k / n, -h + 2 * h * (k + 1) / n
        strip = clip_y(bed, y0, y1)
        if len(strip) >= 3:
            mb.face([(p[0], p[1], -BDEPTH) for p in strip], RAKE_A if k % 2 else SAND, hint=(0, 0, 1))


def green(team):
    """The base: a putting green 16 m across inside its team ring (the capture radius), the fringe round it."""
    def f(mb):
        n = 32
        def ring(r0, z0, r1, z1, col):
            for i in range(n):
                a, b = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
                p = [(r0 * math.cos(a), r0 * math.sin(a), z0), (r0 * math.cos(b), r0 * math.sin(b), z0),
                     (r1 * math.cos(b), r1 * math.sin(b), z1), (r1 * math.cos(a), r1 * math.sin(a), z1)]
                mb.face(p, col(i) if callable(col) else col, hint=(0, 0, 1))
        cc = [(0.0, PUTT_A), (2.0, PUTT_B), (4.0, PUTT_A), (6.0, PUTT_B)]
        for i, (r, col) in enumerate(cc):
            r1 = cc[i + 1][0] if i + 1 < len(cc) else 7.7
            if r == 0.0:
                mb.face([(r1 * math.cos(2 * math.pi * k / n), r1 * math.sin(2 * math.pi * k / n), 0.05) for k in range(n)], col, hint=(0, 0, 1))
            else:
                ring(r, 0.05, r1, 0.05, col)
        # the team ring: a band 1 cm proud of the green and its fringe, its edges closed
        t = TEAM_RED if team == "Red" else TEAM_BLUE
        ring(7.7, 0.06, 8.3, 0.06, lambda i: t if i % 2 == 0 else (STRIPE_R if team == "Red" else "2f5e9e"))
        ring(7.7, 0.05, 7.7, 0.06, t)
        ring(8.3, 0.05, 8.3, 0.06, t)
        # the fringe, down into the fairway
        ring(8.3, 0.05, 11.8, -0.01, FRINGE)
        ring(11.8, -0.01, 12.0, -0.06, FAIR_B)
        # the cup
        cyl(mb, 0, 0, 0.05, 0.07, 0.4, 0.4, 10, IRON, top=RUBBER, bottom=False)
    return f


def flag(col, col2):
    """A golf pin, its foot at the origin, the pole on the origin (the mode spins it about there)."""
    def f(mb):
        cyl(mb, 0, 0, 0.0, 5.0, 0.08, 0.06, 8, CART_W, bottom=False, top=CART_W)
        cyl(mb, 0, 0, 5.0, 5.14, 0.06, 0.14, 8, YELLOW, top=YELLOW, bottom=False)
        # the pennant, a thin wedge
        t = 0.04
        y0, y1, z0, z1 = 0.07, 2.2, 3.7, 5.0
        pts = [(y0, z0), (y1, (z0 + z1) / 2), (y0, z1)]
        mb.face([(t, *p) for p in pts], col, hint=(1, 0, 0))
        mb.face([(-t, *p) for p in pts], col, hint=(-1, 0, 0))
        c = (0, (y0 + y1) / 2, (z0 + z1) / 2)
        for i in range(3):
            a, b = pts[i], pts[(i + 1) % 3]
            mb.face([(t, *a), (t, *b), (-t, *b), (-t, *a)], col2, away=c)
        # a white band low on the pole
        cyl(mb, 0, 0, 1.2, 1.5, 0.095, 0.095, 8, col2, top=col2, bottom=True)
    return f


def wall(mb):
    """10 m, along Y, no end caps (laid end to end at exactly its length): a stone wall with a clipped hedge on it."""
    r = random.Random(5)
    # stone: three courses of blocks on both faces
    rows = [(0.0, 0.42), (0.42, 0.8), (0.8, 1.12)]
    for k, (z0, z1) in enumerate(rows):
        n = 8
        off = 0.5 if k % 2 else 0.0
        cuts = [-5.0] + [-5.0 + 10.0 * (i + off) / n for i in range(1, n)] + [5.0]
        for i in range(len(cuts) - 1):
            col = r.choice((STONE_A, STONE_B, STONE_A, STONE_D))
            for s in (-1, 1):
                mb.face([(s * 0.46, cuts[i], z0), (s * 0.46, cuts[i + 1], z0), (s * 0.46, cuts[i + 1], z1), (s * 0.46, cuts[i], z1)], col, hint=(s, 0, 0))
    # coping, proud of the stone
    b2(mb, -0.5, 0.5, -5, 5, 1.12, 1.25, COPING, skip=("+y", "-y", "-z"))
    # the hedge: a loft along Y, its end sections the same so the pieces meet. Its top touches 3.0 at the middle.
    tops = [2.86, 2.94, 2.82, 2.97, 3.0, 2.84, 2.95, 2.88, 2.86]
    wide = [0.42, 0.46, 0.40, 0.45, 0.43, 0.46, 0.41, 0.45, 0.42]
    sec = []
    for i in range(9):
        y = -5.0 + 10.0 * i / 8
        w, t = wide[i], tops[i]
        sec.append([(-w + 0.04, y, 1.25), (-w, y, 1.9), (-w * 0.9, y, t - 0.3), (-w * 0.5, y, t), (w * 0.5, y, t), (w * 0.9, y, t - 0.3), (w, y, 1.9), (w - 0.04, y, 1.25)])
    for i in range(8):
        for k in range(7):
            col = (HEDGE_L if k in (2, 4) else HEDGE_XL) if k in (2, 3, 4) else (HEDGE if (i + k) % 2 else HEDGE_D)
            c = (0, sec[i][0][1] + 0.6, 1.2)
            mb.face([sec[i][k], sec[i][k + 1], sec[i + 1][k + 1], sec[i + 1][k]], col, away=c)


def post(mb):
    b2(mb, -0.8, 0.8, -0.8, 0.8, 0.0, 0.5, STONE_D, skip=("-z",))
    b2(mb, -0.72, 0.72, -0.72, 0.72, 0.5, 2.9, STONE_A, skip=("-z",), top=STONE_A)
    b2(mb, -0.8, 0.8, -0.8, 0.8, 2.9, 3.05, COPING, skip=("-z",))
    cyl(mb, 0, 0, 3.05, 3.15, 0.3, 0.2, 8, IRON, bottom=False, top=IRON)
    blob(mb, 0, 0, 3.42, 0.28, 0.28, 0.28, LAMP, n=8, lat=3)


def middle(mb):
    """The half-way house: a timber kiosk filling its 8 x 14 x 3 box."""
    b2(mb, -4, 4, -7, 7, 0.0, 0.36, STONE_D, skip=("-z",), top=COPING)
    b2(mb, -3.5, 3.5, -6.5, 6.5, 0.36, 2.2, WOOD_L, skip=("-z", "+z"))
    # serving hatches and doors, 3 cm proud of the wall
    for s in (-1, 1):
        x = s * 3.5
        for y0, y1 in ((-5.6, -3.4), (-2.2, 2.2), (3.4, 5.6)):
            mb.face([(x + s * 0.03, y0, 1.15), (x + s * 0.03, y1, 1.15), (x + s * 0.03, y1, 1.95), (x + s * 0.03, y0, 1.95)], GLASS, hint=(s, 0, 0))
            for a, b in (((y0, 1.15), (y1, 1.15)), ((y1, 1.15), (y1, 1.95)), ((y1, 1.95), (y0, 1.95)), ((y0, 1.95), (y0, 1.15))):
                mb.face([(x, a[0], a[1]), (x, b[0], b[1]), (x + s * 0.03, b[0], b[1]), (x + s * 0.03, a[0], a[1])], WOOD_D, away=(x - s, 0, 1.5))
        # the counter under the middle hatch
        b2(mb, min(x, x + s * 0.34), max(x, x + s * 0.34), -2.4, 2.4, 0.95, 1.08, WOOD, skip=("+x" if s < 0 else "-x",))
        # the striped awning over it, from the wall out to the eaves' line
        for i in range(8):
            y0, y1 = -2.6 + i * 5.2 / 8, -2.6 + (i + 1) * 5.2 / 8
            mb.face([(x, y0, 2.14), (x, y1, 2.14), (x + s * 0.46, y1, 1.86), (x + s * 0.46, y0, 1.86)], STRIPE_R if i % 2 else STRIPE_W, hint=(s, 0, 1))
    for s in (-1, 1):
        y = s * 6.5
        mb.face([(-1.0, y + s * 0.03, 0.36), (1.0, y + s * 0.03, 0.36), (1.0, y + s * 0.03, 2.0), (-1.0, y + s * 0.03, 2.0)], GREEN_P, hint=(0, s, 0))
        for a, b in (((-1.0, 0.36), (-1.0, 2.0)), ((-1.0, 2.0), (1.0, 2.0)), ((1.0, 2.0), (1.0, 0.36))):
            mb.face([(a[0], y, a[1]), (b[0], y, b[1]), (b[0], y + s * 0.03, b[1]), (a[0], y + s * 0.03, a[1])], WOOD_D, away=(0, y - s, 1.0))
    # the hip roof, overhanging to the box's edge
    e = (-4.0, 4.0, -7.0, 7.0, 2.1)
    ridge = 3.0
    rx, ry = 0.0, 3.6
    p = [(e[0], e[2], e[4]), (e[1], e[2], e[4]), (e[1], e[3], e[4]), (e[0], e[3], e[4])]
    a, b = (rx, -ry, ridge), (rx, ry, ridge)
    c = (0, 0, 2.0)
    mb.face([p[0], p[1], a], ROOF_L, away=c)
    mb.face([p[2], p[3], b], ROOF_L, away=c)
    mb.face([p[1], p[2], b, a], ROOF, away=c)
    mb.face([p[3], p[0], a, b], ROOF, away=c)
    # the eaves' soffit
    mb.face([(e[0], e[2], e[4]), (e[1], e[2], e[4]), (e[1], e[3], e[4]), (e[0], e[3], e[4])], WOOD_D, hint=(0, 0, -1))


def flank_long(mb):
    """A sod-wall bunker face: turf courses stepping back, reeds along the top."""
    n = 9
    h = 2.7 / n
    for k in range(n):
        d = 0.06 * k
        z0, z1 = k * h, (k + 1) * h
        b2(mb, -7 + d, 7 - d, -2 + d, 2 - d, z0, z1, SOD_A if k % 2 else SOD_B, skip=("-z",), top=(FRINGE if k == n - 1 else SOD_B))
    r = random.Random(11)
    top = 2.7
    w, d = 7 - 0.06 * (n - 1), 2 - 0.06 * (n - 1)
    for i in range(16):
        x = -w + 0.5 + (2 * w - 1.0) * i / 15
        y = r.uniform(-d + 0.3, d - 0.3)
        hh = 3.0 if i == 7 else top + r.uniform(0.14, 0.26)
        cyl(mb, x, y, top, hh, 0.22, 0.0, 5, TUFT, bottom=False, rot=r.uniform(0, 3))


def flank_short(mb):
    """A clipped hedge on a stone plinth with three topiary balls: 4 x 10 x 3."""
    b2(mb, -2, 2, -5, 5, 0.0, 0.5, STONE_A, skip=("-z",), top=COPING)
    pts = [(-1.8, -4.8), (1.8, -4.8), (1.8, 4.8), (-1.8, 4.8)]
    in_ = [(-1.3, -4.3), (1.3, -4.3), (1.3, 4.3), (-1.3, 4.3)]
    for i in range(4):
        j = (i + 1) % 4
        c = (0, 0, 1)
        mb.face([(*pts[i], 0.5), (*pts[j], 0.5), (*pts[j], 1.95), (*pts[i], 1.95)], HEDGE if i % 2 else HEDGE_D, away=c)
        mb.face([(*pts[i], 1.95), (*pts[j], 1.95), (*in_[j], 2.25), (*in_[i], 2.25)], HEDGE_L, away=c)
    mb.face([(*p, 2.25) for p in in_], HEDGE_XL, hint=(0, 0, 1))
    for y, seed in ((-3.0, 1), (0.0, 2), (3.0, 3)):
        blob(mb, 0, y, 2.53, 0.65, 0.65, 0.47, HEDGE_L, n=8, lat=3, seed=seed, col2=HEDGE_XL)


def ramp(mb):
    """The slab of a timber cart bridge, 10 x 8 x 0.5 (tilted by the box). Planks across, kerb beams along its sides."""
    n = 14
    for i in range(n):
        x0, x1 = -5 + 10 * i / n, -5 + 10 * (i + 1) / n
        mb.face([(x0, -3.7, 0.25), (x1, -3.7, 0.25), (x1, 3.7, 0.25), (x0, 3.7, 0.25)], PLANK_A if i % 2 else PLANK_B, hint=(0, 0, 1))
    for s in (-1, 1):
        mb.face([(-5, s * 3.7, 0.25), (5, s * 3.7, 0.25), (5, s * 4, 0.25), (-5, s * 4, 0.25)], WOOD_D, hint=(0, 0, 1))
        mb.face([(-5, s * 4, 0.25), (5, s * 4, 0.25), (5, s * 4, -0.25), (-5, s * 4, -0.25)], WOOD, hint=(0, s, 0))
    for s in (-1, 1):
        mb.face([(s * 5, -4, 0.25), (s * 5, 4, 0.25), (s * 5, 4, -0.25), (s * 5, -4, -0.25)], WOOD, hint=(s, 0, 0))


def ramp_base(mb):
    """What fills under the ramp's high end: a stone abutment. High end at -X; no top (the slab) and no bottom."""
    L, W, H = 6.57, 3.95, 1.396
    x0, x1 = -L / 2, L / 2
    rows = 4
    for k in range(rows):
        z0, z1 = H * k / rows, H * (k + 1) / rows
        col = STONE_A if k % 2 else STONE_D
        mb.face([(x0, -W, z0), (x0, W, z0), (x0, W, z1), (x0, -W, z1)], col, hint=(-1, 0, 0))
        xa = x1 - L * z0 / H
        xb = x1 - L * z1 / H
        for s in (-1, 1):
            mb.face([(x0, s * W, z0), (xa, s * W, z0), (xb, s * W, z1), (x0, s * W, z1)], col, hint=(0, s, 0))


def cart(mb):
    """A golf cart, 1.6 x 3.2 x 2.1, front on +Y."""
    w = 0.8
    for x0, x1 in ((-w, -w + 0.2), (w - 0.2, w)):
        for y in (-1.05, 1.08):
            wheel_x(mb, x0, x1, y, 0.26, 0.26, RUBBER, HUB)
    b2(mb, -0.72, 0.72, -1.6, 1.6, 0.26, 0.48, IRON, skip=("-z",))
    # the tub and its hood, a wedge to the front
    prof = [(-1.45, 0.48), (1.55, 0.48), (1.55, 0.76), (1.05, 1.02), (0.55, 1.02), (0.55, 0.72), (-0.9, 0.72), (-0.9, 1.0), (-1.45, 1.0)]
    xs = (-0.76, 0.76)
    for s, x in ((-1, xs[0]), (1, xs[1])):
        for poly in ([(-1.45, 0.48), (1.55, 0.48), (1.55, 0.72), (-1.45, 0.72)],
                     [(0.55, 0.72), (1.55, 0.72), (1.55, 0.76), (1.05, 1.02), (0.55, 1.02)],
                     [(-1.45, 0.72), (-0.9, 0.72), (-0.9, 1.0), (-1.45, 1.0)]):
            mb.face([(x, *p) for p in poly], CART_W, hint=(s, 0, 0))
    for i in range(1, len(prof)):
        a, b = prof[i], prof[(i + 1) % len(prof)]
        col = GREEN_P if i in (1, 2) else CART_W
        mb.face([(xs[0], *a), (xs[1], *a), (xs[1], *b), (xs[0], *b)], col, away=(0, 0.1, 0.3))
    # the seat and back
    b2(mb, -0.66, 0.66, -0.75, -0.1, 0.72, 0.94, SEAT, skip=("-z",))
    b2(mb, -0.66, 0.66, -0.88, -0.72, 0.94, 1.45, SEAT, skip=("-z",))
    # steering wheel
    tube(mb, (0.35, 0.55, 1.02), (0.35, 0.28, 1.3), 0.05, IRON)
    cyl(mb, 0.35, 0.25, 1.3, 1.34, 0.17, 0.17, 8, IRON, bottom=True, top=IRON)
    # the bag at the back, clubs sticking out
    cyl(mb, 0.28, -1.2, 1.0, 1.75, 0.17, 0.2, 8, STRIPE_R, bottom=False, top=IRON)
    cyl(mb, -0.28, -1.2, 1.0, 1.75, 0.17, 0.2, 8, TEAM_BLUE, bottom=False, top=IRON)
    for x, y in ((0.2, -1.25), (0.34, -1.14), (-0.22, -1.15), (-0.34, -1.25)):
        tube(mb, (x, y, 1.75), (x, y, 1.9), 0.035, IRON_L)
    # posts and canopy
    for x, y0, y1 in ((-0.66, 0.7, 0.72), (0.66, 0.7, 0.72), (-0.66, -0.95, -0.95), (0.66, -0.95, -0.95)):
        tube(mb, (x, y0, 0.99), (x, y1, 1.99), 0.05, IRON)
    b2(mb, -0.78, 0.78, -1.15, 0.95, 1.99, 2.1, CANOPY, top=CANOPY, bot=CREAM_D)


# ================= The backdrop =================

def clubhouse(mb):
    """The club's house, 48 x 18 x 14, its veranda toward the field (-Y)."""
    b2(mb, -24, 24, -9, 9, 0.0, 1.0, STONE_D, skip=("-z",), top=PLANK_A)
    b2(mb, -22, 22, -7.5, 7.5, 1.0, 6.5, CREAM, skip=("-z", "+z"))
    # windows: raised panes, each with a sill
    for x in (-19, -15, -11, 11, 15, 19):
        b2(mb, x - 1.1, x + 1.1, -7.56, -7.5, 1.8, 4.3, GLASS, skip=("+y", "-z"))
        b2(mb, x - 1.3, x + 1.3, -7.68, -7.5, 1.66, 1.8, COPING, skip=("+y", "-z"))
        b2(mb, x - 1.1, x + 1.1, 7.5, 7.56, 1.8, 4.3, GLASS, skip=("-y", "-z"))
    for x in (-5.6, 5.6):
        b2(mb, x - 1.0, x + 1.0, -7.56, -7.5, 1.8, 4.3, GLASS, skip=("+y", "-z"))
    b2(mb, -2.2, 2.2, -7.58, -7.5, 1.0, 4.4, WOOD_D, skip=("+y", "-z"))
    b2(mb, -1.9, 1.9, -7.62, -7.58, 1.0, 4.1, GLASS, skip=("+y", "-z"))
    # the veranda: columns, a beam, a striped awning from the wall
    xcol = [-22.5 + 45.0 * i / 10 for i in range(11)]
    for x in xcol:
        cyl(mb, x, -8.5, 1.0, 3.95, 0.24, 0.2, 8, WHITE, top=WHITE, bottom=False)
    b2(mb, -23, 23, -8.8, -8.2, 3.9, 4.15, WHITE, skip=())
    for i in range(24):
        x0, x1 = -22.0 + 44.0 * i / 24, -22.0 + 44.0 * (i + 1) / 24
        mb.face([(x0, -7.5, 5.1), (x1, -7.5, 5.1), (x1, -8.75, 4.16), (x0, -8.75, 4.16)], GREEN_P if i % 2 else STRIPE_W, hint=(0, -1, 1))
    # the name board (the mode writes on it): above the awning
    b2(mb, -7, 7, -7.62, -7.5, 5.2, 6.35, GREEN_D, skip=("+y", "-z"))
    # the hip roof
    e = (-23.4, 23.4, -8.7, 8.7, 6.5)
    p = [(e[0], e[2], e[4]), (e[1], e[2], e[4]), (e[1], e[3], e[4]), (e[0], e[3], e[4])]
    a, b = (-15.0, 0.0, 10.2), (15.0, 0.0, 10.2)
    c = (0, 0, 5)
    mb.face([p[0], p[1], b, a], ROOF, away=c)
    mb.face([p[2], p[3], a, b], ROOF, away=c)
    mb.face([p[1], p[2], b], ROOF_L, away=c)
    mb.face([p[3], p[0], a], ROOF_L, away=c)
    mb.face(p, WOOD_D, hint=(0, 0, -1))
    # dormers on the front slope
    for x in (-14, -7.5, 7.5, 14):
        y0, y1 = -5.6, -3.1
        z_low = 6.5 + (y0 + 8.7) / 8.7 * 3.7
        z_h = z_low + 1.6
        b2(mb, x - 1.2, x + 1.2, y0, y1, z_low - 1.2, z_h - 0.5, WHITE, skip=("-z", "+z", "+y"))
        b2(mb, x - 0.8, x + 0.8, y0 - 0.04, y0, z_low - 0.3, z_h - 0.8, GLASS, skip=("+y", "-z"))
        # its gable
        g = [(x - 1.45, y0 - 0.15, z_h - 0.55), (x + 1.45, y0 - 0.15, z_h - 0.55), (x, y0 - 0.15, z_h + 0.2)]
        g2 = [(x - 1.45, y1, z_h - 0.55), (x + 1.45, y1, z_h - 0.55), (x, y1, z_h + 0.2)]
        mb.face(g, WHITE, hint=(0, -1, 0))
        mb.face([g[0], g2[0], g2[2], g[2]], ROOF_D, hint=(-1, 0, 1))
        mb.face([g[1], g2[1], g2[2], g[2]], ROOF_D, hint=(1, 0, 1))
    # the clock tower through the ridge
    b2(mb, -3.2, 3.2, -3.2, 3.2, 8.0, 11.4, WHITE, skip=("-z", "+z"))
    n = 12
    clock = [(1.35 * math.cos(2 * math.pi * i / n), -3.25, 9.7 + 1.35 * math.sin(2 * math.pi * i / n)) for i in range(n)]
    mb.face(clock, COPING, hint=(0, -1, 0))
    tube(mb, (0, -3.28, 9.7), (0, -3.28, 10.7), 0.1, IRON)
    tube(mb, (0, -3.38, 9.7), (0.7, -3.38, 9.7), 0.06, IRON)
    h = 3.5
    p = [(-h, -h, 11.4), (h, -h, 11.4), (h, h, 11.4), (-h, h, 11.4)]
    t = (0, 0, 13.6)
    for i in range(4):
        mb.face([p[i], p[(i + 1) % 4], t], ROOF_D if i % 2 else ROOF, away=(0, 0, 11))
    mb.face(p, WOOD_D, hint=(0, 0, -1))
    tube(mb, (0, 0, 13.5), (0, 0, 14.0), 0.1, IRON)
    # chimneys
    for x, y in ((-18.0, 2.2), (18.0, 2.2)):
        z = 6.5 + (8.7 - abs(y)) / 8.7 * 3.7 - 1.0
        b2(mb, x - 0.7, x + 0.7, y - 0.7, y + 0.7, z, 11.0, "b5553c", skip=("-z",), top=IRON)


def course(mb):
    """The course round the field: a ring of rolling ground (no field under it, nothing to collide with), its inner
    lip inside the wall; a concrete cart path round the wall, fairways, ponds; hills to the horizon. CourseHeight in the C#
    file is the same function."""
    xs = {-70.0, -72.0, 70.0, 72.0, 80.0, -80.0, 84.0, -84.0, 0.0, -20.0, 20.0, -40.0, 40.0, -60.0, 60.0}
    ys = {-38.0, -40.0, 38.0, 40.0, 48.0, -48.0, 52.0, -52.0, 0.0, -15.0, 15.0, -30.0, 30.0}
    v = 84.0
    step = 16.0
    while v < 450.0:
        v = min(450.0, v + step)
        step = min(26.0, step * 1.12)
        xs |= {v, -v}
    v = 52.0
    step = 12.0
    while v < 430.0:
        v = min(430.0, v + step)
        step = min(26.0, step * 1.14)
        ys |= {v, -v}
    xs, ys = sorted(xs), sorted(ys)

    fairways = [((-300, 150), (-110, 95)), ((120, 150), (340, 240)), ((-330, -120), (-120, -180)), ((130, -130), (320, -60))]

    def fair(x, y):
        best = 1e9
        for a, b in fairways:
            dx, dy = b[0] - a[0], b[1] - a[1]
            t = max(0.0, min(1.0, ((x - a[0]) * dx + (y - a[1]) * dy) / (dx * dx + dy * dy)))
            best = min(best, math.hypot(x - a[0] - t * dx, y - a[1] - t * dy))
        return best < 26.0

    for i in range(len(xs) - 1):
        for j in range(len(ys) - 1):
            x0, x1, y0, y1 = xs[i], xs[i + 1], ys[j], ys[j + 1]
            cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
            if abs(cx) < 70 and abs(cy) < 38:
                continue
            path = max(abs(cx), 0) <= 84 and abs(cy) <= 52 and ((80 <= abs(cx) <= 84) or (48 <= abs(cy) <= 52))
            if path:
                col = CONC
            elif fair(cx, cy):
                col = FAIR_A if (i + j) % 2 else FAIR_B
            else:
                col = ROUGH_A if (i + j) % 3 else ROUGH_B
            p = [(x0, y0, H(x0, y0)), (x1, y0, H(x1, y0)), (x1, y1, H(x1, y1)), (x0, y1, H(x0, y1))]
            mb.face([p[0], p[1], p[2]], col, hint=(0, 0, 1))
            mb.face([p[0], p[2], p[3]], col, hint=(0, 0, 1))
    # the ponds: flat water, the ground dipping below it inside its shore
    for px, py, r in PONDS:
        n = 18
        R = r * 1.45
        mb.face([(px + R * math.cos(2 * math.pi * k / n), py + R * math.sin(2 * math.pi * k / n), -0.4) for k in range(n)], WATER, hint=(0, 0, 1))
    # the skirt at the outer edge, for looks from nowhere and for the bounds
    for a, b in (((-450, -430), (450, -430)), ((450, -430), (450, 430)), ((450, 430), (-450, 430)), ((-450, 430), (-450, -430))):
        mb.face([(a[0], a[1], H(*a)), (b[0], b[1], H(*b)), (b[0], b[1], -6), (a[0], a[1], -6)], DIRT, away=(0, 0, 0))


PONDS = [(-128.0, 74.0, 22.0), (136.0, -86.0, 26.0), (150.0, 92.0, 18.0), (-140.0, -96.0, 20.0)]


def smooth(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def H(x, y):
    """The course's height, in metres above the field's floor."""
    dx, dy = max(abs(x) - 70.0, 0.0), max(abs(y) - 38.0, 0.0)
    d = math.hypot(dx, dy)
    if d <= 0.0:
        return 0.05
    roll = 7.0 + 5.0 * math.sin(x * 0.017 + 1.0) + 4.0 * math.sin(y * 0.021 + 2.0) + 2.5 * math.sin((x + y) * 0.041)
    h = -0.12 + smooth(45.0, 240.0, d) * roll + smooth(200.0, 400.0, d) * 18.0
    for px, py, r in PONDS:
        q = math.hypot(x - px, y - py)
        h = -1.2 + (h + 1.2) * smooth(r, r * 1.5, q) if q < r * 1.5 else h
    return h


def tree(mb):
    """An oak, 9 x 9 x 10."""
    cyl(mb, 0, 0, 0.0, 3.6, 0.55, 0.34, 7, BARK, bottom=False, top=BARK)
    blob(mb, 0, 0, 6.4, 4.1, 4.1, 3.6, HEDGE, n=8, lat=3, seed=1, rough=0.06, col2=HEDGE_L)
    blob(mb, 1.6, -1.2, 4.6, 2.7, 2.7, 2.1, HEDGE_D, n=7, lat=2, seed=2, rough=0.05, col2=HEDGE)
    blob(mb, -1.7, 1.0, 4.7, 2.7, 2.7, 2.2, HEDGE_D, n=7, lat=2, seed=3, rough=0.05, col2=HEDGE)
    blob(mb, 0.4, 0.5, 8.3, 2.3, 2.3, 1.7, HEDGE_XL, n=7, lat=2, seed=4, rough=0.05)
    # the bounds touch the 9 m wide, 10 m high box
    mb.face([(-4.5, 0.0, 6.4), (-4.05, 0.3, 6.1), (-4.05, -0.3, 6.1)], HEDGE, away=(0, 0, 6))
    mb.face([(4.5, 0.0, 6.4), (4.05, 0.3, 6.1), (4.05, -0.3, 6.1)], HEDGE, away=(0, 0, 6))
    mb.face([(0.0, -4.5, 6.4), (0.3, -4.05, 6.1), (-0.3, -4.05, 6.1)], HEDGE, away=(0, 0, 6))
    mb.face([(0.0, 4.5, 6.4), (0.3, 4.05, 6.1), (-0.3, 4.05, 6.1)], HEDGE, away=(0, 0, 6))


def poplar(mb):
    """A tall poplar, 3.6 x 3.6 x 12."""
    cyl(mb, 0, 0, 0.0, 1.4, 0.3, 0.22, 6, BARK, bottom=False, top=BARK)
    rows = [(1.0, 0.95), (3.0, 1.8), (6.0, 1.55), (9.0, 1.0), (12.0, 0.0)]
    n = 8
    for k in range(len(rows) - 1):
        z0, r0 = rows[k]
        z1, r1 = rows[k + 1]
        for i in range(n):
            a, b = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
            p = [(r0 * math.cos(a), r0 * math.sin(a), z0), (r0 * math.cos(b), r0 * math.sin(b), z0)]
            col = HEDGE_D if k == 0 else (HEDGE if (i + k) % 2 else HEDGE_L)
            if r1 > 0:
                mb.face(p + [(r1 * math.cos(b), r1 * math.sin(b), z1), (r1 * math.cos(a), r1 * math.sin(a), z1)], col, away=(0, 0, (z0 + z1) / 2))
            else:
                mb.face(p + [(0, 0, z1)], col, away=(0, 0, (z0 + z1) / 2))
    r0 = 0.95
    mb.face([(r0 * math.cos(2 * math.pi * i / n), r0 * math.sin(2 * math.pi * i / n), 1.0) for i in range(n)], HEDGE_D, hint=(0, 0, -1))


def big_ball(mb):
    """The giant golf ball on its tee: 14 m, faceted dimples in two whites, a red band."""
    R = 7.0
    n, lat = 18, 11
    rows = []
    for k in range(lat + 1):
        t = -math.pi / 2 + math.pi * k / lat
        rows.append([(R * math.cos(t) * math.cos(2 * math.pi * (i + 0.5 * (k % 2)) / n), R * math.cos(t) * math.sin(2 * math.pi * (i + 0.5 * (k % 2)) / n), R * math.sin(t)) for i in range(n)])
    c = (0, 0, 0)
    for k in range(lat):
        for i in range(n):
            j = (i + 1) % n
            shift = 1 if k % 2 == 0 else 0
            a, b, d, e = rows[k][i], rows[k][j], rows[k + 1][i], rows[k + 1][j]
            band = k in (5,)
            col1 = STRIPE_R if band else (CART_W if (i + k) % 2 else COPING)
            col2 = STRIPE_R if band else (COPING if (i + k) % 2 else CART_W)
            if k == 0:
                mb.face([a, e, d], col1, away=c)
            elif k == lat - 1:
                mb.face([a, b, d], col1, away=c)
            elif shift:
                mb.face([a, b, d], col1, away=c)
                mb.face([b, e, d], col2, away=c)
            else:
                mb.face([a, b, e], col1, away=c)
                mb.face([a, e, d], col2, away=c)


def big_tee(mb):
    """The tee under it: 6 x 6 x 6, a peg flaring to a dish."""
    cyl(mb, 0, 0, 0.0, 3.8, 0.9, 1.1, 12, STRIPE_R, bottom=False, top=STRIPE_R)
    cyl(mb, 0, 0, 3.8, 5.6, 1.1, 2.8, 12, STRIPE_R, bottom=False, top=STRIPE_W)
    cyl(mb, 0, 0, 5.6, 6.0, 2.8, 3.0, 12, STRIPE_W, bottom=False, top=STRIPE_R)


def pin(mb):
    """A hole's flag out on the course."""
    cyl(mb, 0, 0, 0.0, 3.6, 0.06, 0.05, 6, CART_W, bottom=False, top=CART_W)
    t = 0.03
    pts = [(0.05, 2.5), (1.5, 3.05), (0.05, 3.6)]
    mb.face([(t, *p) for p in pts], YELLOW, hint=(1, 0, 0))
    mb.face([(-t, *p) for p in pts], YELLOW, hint=(-1, 0, 0))
    c = (0, 0.5, 3.05)
    for i in range(3):
        a, b = pts[i], pts[(i + 1) % 3]
        mb.face([(t, *a), (t, *b), (-t, *b), (-t, *a)], WOOD_L, away=c)
    # the bounds, symmetric about the pole: a little stone foot
    b2(mb, -0.2, 0.2, -1.5, -1.3, 0.0, 0.1, COPING, skip=("-z",))


def far_green(mb):
    """A hole's green on the course, 14 across, a low dome."""
    n = 16
    r0, r1 = 7.0, 5.0
    for i in range(n):
        a, b = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        mb.face([(r0 * math.cos(a), r0 * math.sin(a), 0.0), (r0 * math.cos(b), r0 * math.sin(b), 0.0),
                 (r1 * math.cos(b), r1 * math.sin(b), 0.3), (r1 * math.cos(a), r1 * math.sin(a), 0.3)], FRINGE, hint=(0, 0, 1))
    mb.face([(r1 * math.cos(2 * math.pi * k / n), r1 * math.sin(2 * math.pi * k / n), 0.3) for k in range(n)], PUTT_A, hint=(0, 0, 1))


def sprinkler(mb):
    """A sprinkler head with two arcs of water, turning about its middle (the origin): 20 x 0.5 x 4.5."""
    cyl(mb, 0, 0, 0.0, 0.8, 0.12, 0.08, 6, IRON, bottom=False, top=IRON, rot=0.45)
    for s in (-1, 1):
        steps = 10
        last = None
        for k in range(steps + 1):
            t = k / steps
            p = (s * (0.14 + 9.86 * t), 0.0, 0.8 + 3.7 * 4 * t * (1 - t))
            if last is not None:
                tube(mb, last, p, 0.16 + 0.1 * t, SPRAY)
            last = p
        # the drops at its end
        for off, h in ((-0.25, 0.5), (0.25, 0.35)):
            tube(mb, (s * 9.2, off, 0.2 + h), (s * 9.5, off, h - 0.1), 0.1, SPRAY)


def bird(mb):
    """A white bird gliding, nose on +Y, span along X: 2.2 x 1.0 x 0.3."""
    mb.face([(-1.1, -0.05, 0.28), (-0.12, 0.3, 0.1), (-0.12, -0.2, 0.1)], WHITE, hint=(0, 0, 1))
    mb.face([(1.1, -0.05, 0.28), (0.12, -0.2, 0.1), (0.12, 0.3, 0.1)], WHITE, hint=(0, 0, 1))
    mb.face([(-1.1, -0.05, 0.28), (-0.12, -0.2, 0.1), (-0.12, 0.3, 0.1)], CREAM_D, hint=(0, 0, -1))
    mb.face([(1.1, -0.05, 0.28), (0.12, 0.3, 0.1), (0.12, -0.2, 0.1)], CREAM_D, hint=(0, 0, -1))
    b = [(-0.12, 0.3, 0.1), (0.12, 0.3, 0.1), (0.12, -0.3, 0.1), (-0.12, -0.3, 0.1)]
    t = (0, 0.5, 0.06)
    tl = (0, -0.5, 0.02)
    und = (0, 0.0, 0.0)
    for i in range(4):
        j = (i + 1) % 4
        tip = t if i == 0 else (tl if i == 2 else und)
        mb.face([b[i], b[j], tip], WHITE, away=(0, 0, 0.3))
    mb.face(b, WHITE, hint=(0, 0, 1))


PIVOTED = {"CtfGolfFlag_Red", "CtfGolfFlag_Blue"}

PARTS = [
    ("CtfGolfFloor", floor, (140, 76, 1.015), 3000),
    ("CtfGolfBunker", bunker, (8, 6, 0.3), 200),
    ("CtfGolfGreenRed", green("Red"), (24, 24, 0.13), 900),
    ("CtfGolfGreenBlue", green("Blue"), (24, 24, 0.13), 900),
    ("CtfGolfFlag_Red", flag(TEAM_RED, STRIPE_W), (2.34, 2.34, 5.14), 200),
    ("CtfGolfFlag_Blue", flag(TEAM_BLUE, STRIPE_W), (2.34, 2.34, 5.14), 200),
    ("CtfGolfWall", wall, (1, 10, 3), 500),
    ("CtfGolfPost", post, (1.6, 1.6, 3.7), 300),
    ("CtfGolfMiddle", middle, (8, 14, 3), 600),
    ("CtfGolfFlankLong", flank_long, (14, 4, 3), 500),
    ("CtfGolfFlankShort", flank_short, (4, 10, 3), 500),
    ("CtfGolfRamp", ramp, (10, 8, 0.5), 100),
    ("CtfGolfRampBase", ramp_base, (6.57, 7.9, 1.396), 100),
    ("CtfGolfCart", cart, (1.6, 3.2, 2.09), 900),
    ("CtfGolfClubhouse", clubhouse, (48, 18, 14), 3000),
    ("CtfGolfCourse", course, (900, 860, 0), 9000),
    ("CtfGolfTree", tree, (9, 9, 10), 700),
    ("CtfGolfPoplar", poplar, (3.6, 3.6, 12), 150),
    ("CtfGolfBigBall", big_ball, (14, 14, 14), 500),
    ("CtfGolfBigTee", big_tee, (6, 6, 6), 150),
    ("CtfGolfPin", pin, (0.4, 3.0, 3.6), 80),
    ("CtfGolfFarGreen", far_green, (14, 14, 0.3), 70),
    ("CtfGolfSprinkler", sprinkler, (20.2, 0.6, 4.6), 400),
    ("CtfGolfBird", bird, (2.2, 1.0, 0.28), 30),
]

OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "CtfGolf.blend")
OUT_REPORT = os.path.join(HERE, "CtfGolf_report.json")


def main():
    A.new_scene()
    objs = []
    for key, fn, dims, _ in PARTS:
        mb = A.MB()
        fn(mb)
        ob = mb.build(key)
        me = ob.data
        lo = [min(v.co[i] for v in me.vertices) for i in range(3)]
        hi = [max(v.co[i] for v in me.vertices) for i in range(3)]
        real = [hi[i] - lo[i] for i in range(3)]
        if key == "CtfGolfCourse":
            dims = (dims[0], dims[1], real[2])   # as tall as its hills come out: the C# has the number from the report
        if key in PIVOTED:
            # At its own size, the origin at the pole's foot.
            raw, rc = real, [(hi[i] + lo[i]) / 2 for i in range(3)]
            dims = tuple(real)
        else:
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
    limits = {p[0]: p[3] for p in PARTS}
    bad = 0
    for key, ob, dims, raw, rc in objs:
        tris, uv_ok = F.check_mesh(ob)
        off = max(abs(raw[i] - dims[i]) / max(dims[i], 1e-6) for i in range(3))
        flag_ = "" if off <= 0.03 and tris <= limits[key] and uv_ok else " <<<"
        bad += 1 if flag_ else 0
        rep.append({"key": key, "target": [round(v, 3) for v in dims], "raw": [round(v, 3) for v in raw], "center": [round(v, 3) for v in rc], "tris": tris,
                    "tris_ok": tris <= limits[key], "uv_in_cells": uv_ok})
        print("PART", key, "raw", [round(v, 2) for v in raw], "dims", [round(v, 2) for v in dims], "tris", tris, flag_, flush=True)
    print("PARTS_FLAGGED", bad, flush=True)
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep}, f, indent=1)


if __name__ == "__main__":
    main()
