"""What stands close beside a minefield's lane (PartyMine.py), big enough to be seen over its border: each is draw(b, c, o, t), in axes of its own
(x along the lane, z away from it), and is set down by plan() and stand(). Nobody reaches them: no colliders."""
import math
from SumoPlaces import At, box, loft, panel
from SumoTower import beam
from MineCourse import off_path
from PartyMine import zone, round_bar_at, bags, boards, stone, wire

WOOD, DARK, RUST, IRON, VOID = 'Wood_6a563f', 'Wood_4d3f30', 'Rust_6b5647', 'Metal_35322e', 'Void_14130f'


class Lean(At):
    """A place whose things lean: pitch nose down, roll to the right, in degrees, about the ground."""

    def __init__(self, b, x, y, z, yaw=0.0, pitch=0.0, roll=0.0):
        super().__init__(b, x, y, z, yaw)
        a, r = math.radians(pitch), math.radians(roll)
        self.a, self.r = (math.cos(a), math.sin(a)), (math.cos(r), math.sin(r))

    def p(self, q):
        x, y, z = q
        x, y = x * self.r[0] + y * self.r[1], -x * self.r[1] + y * self.r[0]
        y, z = y * self.a[0] - z * self.a[1], y * self.a[1] + z * self.a[0]
        return super().p((x, y, z))


def leaning(o, x, y, z, yaw=0.0, pitch=0.0, roll=0.0):
    """A leaning place at a spot of another one."""
    q = o.p((x, y, z))
    return Lean(o.b, *q, math.degrees(math.atan2(o.s, o.c)) + yaw, pitch, roll)


def prism(o, part, outline, a, c):
    """An outline of (z, y) drawn out from x = a to x = c."""
    A, B = [[(k, h, e) for e, h in outline] for k in (a, c)]
    n = len(outline)
    o.solid(part, [A, B] + [[A[i], A[(i + 1) % n], B[(i + 1) % n], B[i]] for i in range(n)])


def wheel(o, x, y, z, r, rim=DARK, n=12, spokes=8, wide=0.1):
    for i in range(n):
        a, e = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        ring = [(r * k, q) for k, q in ((1, a), (1, e), (0.86, e), (0.86, a))]
        prism(o, rim, [(z + k * math.cos(q), y + k * math.sin(q)) for k, q in ring], x - wide / 2, x + wide / 2)
    for i in range(spokes):
        a = 2 * math.pi * (i + 0.5) / spokes
        round_bar_at(o, rim, (x, y, z), (x, y + r * 0.9 * math.sin(a), z + r * 0.9 * math.cos(a)), 0.045, 0.035, 4)
    round_bar_at(o, rim, (x - wide, y, z), (x + wide, y, z), 0.13 * r + 0.04, 0.13 * r + 0.04, 7)


def standing(o, part, long, thick, top, holes=(), step=0.5, z=0.0, rnd=None, crumbs=True):
    """A wall that broke: uprights to top(x), open at holes (from, to, sill, lintel), single stones left loose on its crown."""
    n = max(2, round(long / step))
    w = long / n
    for i in range(n):
        x = -long / 2 + (i + 0.5) * w
        h = top(x) * (rnd.uniform(0.94, 1.04) if rnd else 1)
        spans = [(-0.7, h)]
        for a, e, lo, hi in holes:
            if a < x < e:
                arch = hi - 0.9 * (abs(x - (a + e) / 2) / ((e - a) / 2)) ** 2 * (e - a) / 2
                spans = [s for y0, y1 in spans for s in ((y0, min(y1, lo)), (max(y0, arch), y1)) if s[1] - s[0] > 0.05]
        for y0, y1 in spans:
            box(o, part, x, y0, z, w + 0.01, y1 - y0, thick, bottom=y0 > 0)
        if crumbs and rnd and rnd.random() < 0.55 and h > 0.4:
            box(o, part, x + rnd.uniform(-0.1, 0.1), h - 0.01, z + rnd.uniform(-0.12, 0.12) * thick, w * 0.72, rnd.uniform(0.12, 0.28), thick * 0.6, rnd.uniform(-9, 9))


def heap(b, c, o, t, part, count, wide, deep, size=(0.25, 0.7)):
    for _ in range(count):
        q = o.p((b.random.gauss(0, wide / 2.4), 0, b.random.gauss(0, deep / 2.4)))
        r = b.random.uniform(*size)
        stone(b, f'DECO_mark{t}__{part}', q[0], c.y(q[0], q[2]) + r * 0.15, q[2], r, 0.7, 0, 8)


# --- no man's land ------------------------------------------------------------------------------------------------------------------

STONE, BRICK = 'Stone_918b82_runs', 'Brick_6b5046_runs'


def nave_wall(b, c, o, t):
    """The end wall of a chapel: a tall pointed window, one shoulder shot away, two buttresses."""
    rnd = b.random
    part = f'DECO_mark{t}__{STONE}'
    gable = lambda x: min(12.5 - abs(x) * 1.15, 12.5 if x < 1.5 else 11.0 - (x - 1.5) * 2.1 + 0.9 * math.sin(x * 2.3))
    standing(o, part, 11.0, 0.9, lambda x: max(1.2, gable(x)), [(-1.7, 1.7, 3.4, 9.4)], 0.55, 0, rnd)
    for x, h in ((-5.3, 7.5), (-2.6, 5.0), (2.6, 5.0), (5.3, 3.0)):
        box(o, part, x, -0.7, -0.8, 0.9, h + 0.7, 1.0, taper=0.06)
    box(o, f'DECO_mark{t}__Plaster_a8a298', 0, 3.2, 0, 3.9, 0.25, 1.25, bottom=True)
    side = At(b, *o.p((-5.3, 0, 3.4)), math.degrees(math.atan2(o.s, o.c)) + 90)
    standing(side, part, 6.0, 0.8, lambda x: max(0.7, 5.6 + x * 1.5 + 0.7 * math.sin(x * 3)), [(0.2, 1.7, 1.6, 4.2)], 0.55, 0, rnd)
    heap(b, c, o, t, STONE, 16, 11, 5)


def gun(b, c, o, t):
    """A field gun knocked askew, its shield holed, and its limber on its side behind it."""
    wood, iron, green = f'DECO_mark{t}__{DARK}', f'DECO_mark{t}__{IRON}', f'DECO_mark{t}__Metal_5d6150'
    g = leaning(o, -1.6, -0.1, 0, 150, 4, 9)
    for s in (-1, 1):
        wheel(g, s * 0.95, 0.78, 0, 0.78, wood)
    round_bar_at(g, iron, (-1.0, 0.78, 0), (1.0, 0.78, 0), 0.07, 0.07, 6)
    panel(g, green, [(-0.85, 0.5, 0.3), (0.85, 0.5, 0.3), (0.85, 1.75, 0.12), (0.3, 1.95, 0.1), (-0.85, 1.6, 0.14)], 0.05)
    round_bar_at(g, green, (0, 1.1, -0.9), (0, 1.38, 2.6), 0.15, 0.1, 9)
    round_bar_at(g, green, (0, 0.9, -0.7), (0, 1.05, 1.2), 0.11, 0.11, 7)
    for s in (-0.22, 0.22):
        round_bar_at(g, wood, (s, 0.75, 0.1), (s * 0.4, 0.05, -3.2), 0.1, 0.08, 6)
    l = leaning(o, 2.7, 0.55, 0.8, 35, 0, 64)
    box(l, green, 0, 0.5, 0, 1.35, 0.85, 0.95, bottom=True)
    for s in (-1, 1):
        wheel(l, s * 0.95, 0.45, 0, 0.72, wood)
    round_bar_at(l, wood, (0, 0.45, 0), (0, 0.35, 3.2), 0.08, 0.06, 6)
    for i in range(9):
        q = (b.random.uniform(-0.6, 3.6), 0.08, b.random.uniform(-1.8, 2.4))
        a = b.random.uniform(0, 3.1)
        round_bar_at(o, f'DECO_mark{t}__Metal_8a7a4e', q, (q[0] + 0.5 * math.cos(a), 0.1, q[2] + 0.5 * math.sin(a)), 0.07, 0.07, 6)


def parapet(b, c, o, t):
    """A stretch of breastwork seen from its back: planks, sacks piled over them, duckboards, a firing step, a ladder."""
    for k in range(4):
        x = -4.2 + k * 2.8
        u = At(b, *o.p((x, 0, 0.9 * (k % 2))), math.degrees(math.atan2(o.s, o.c)))
        boards(b, u, 2.75, t, 2.0, WOOD, DARK)
        bags(b, At(b, *u.p((0, 2.0 - 0.3 * (k == 2), 0.45)), math.degrees(math.atan2(o.s, o.c))), 2.75, t, 4 - (k == 2))
        bags(b, At(b, *u.p((0, 0.0, 0.55)), math.degrees(math.atan2(o.s, o.c))), 2.75, t, 3)
        box(u, f'DECO_mark{t}__{WOOD}', 0, 0, -0.45, 2.6, 0.45, 0.6)
        for i in range(7):
            box(u, f'DECO_mark{t}__Wood_75654f', -1.2 + i * 0.4, 0.1, -1.35, 0.26, 0.06, 1.0, b.random.uniform(-4, 4))
        for e in (-0.35, 0.35):
            box(u, f'DECO_mark{t}__{DARK}', 0, 0, -1.35 + e, 2.7, 0.1, 0.1)
    for s in (-0.25, 0.25):
        round_bar_at(o, f'DECO_mark{t}__{WOOD}', (2.2 + s, 0, -1.6), (2.2 + s, 3.3, -0.3), 0.06, 0.06, 5)
    for i in range(7):
        y = 0.35 + i * 0.42
        round_bar_at(o, f'DECO_mark{t}__{WOOD}', (1.9, y, -1.6 + y * 0.394), (2.5, y, -1.6 + y * 0.394), 0.045, 0.045, 5)


def barn(b, c, o, t):
    """A barn whose far end fell in: one gable of planks still up, its roof run down to the ground, bare rafters."""
    rnd, wood, dark, tiles = b.random, f'DECO_mark{t}__{WOOD}', f'DECO_mark{t}__{DARK}', f'DECO_mark{t}__Roof_5b4640'
    n = 15
    for i in range(n):
        x = -3.7 + i * 7.4 / (n - 1)
        if i in (6, 7, 8, 12):
            continue
        box(o, wood, x, -0.3, 0, 0.47, (6.7 - abs(x) * 0.85) * rnd.uniform(0.9, 1.0) + 0.3, 0.09, 0)
    for x, h in ((-3.9, 3.5), (3.9, 3.2), (-1.1, 5.4), (1.1, 5.4)):
        box(o, dark, x, -0.4, 0.12, 0.28, h + 0.4, 0.28)
    for p, q in (((-3.9, 3.2, 0.15), (3.9, 3.2, 0.15)), ((-4.2, 3.1, 0.1), (0, 6.9, 0.1)), ((4.2, 3.1, 0.1), (0, 6.9, 0.1)), ((0, 6.8, 0), (0, 0.9, 10.2)), ((-3.9, 3.3, 0), (-4.2, 0.1, 9.5)), ((3.9, 3.1, 0), (4.4, 0.2, 7.0))):
        beam(b, dark, o.p(p), o.p(q), 0.26)
    for s in (-1, 1):
        for i in range(7):
            f = (i + 0.4) / 7
            beam(b, dark, o.p((0, 6.8 - 5.9 * f, 10.2 * f)), o.p((s * (4.3 + 0.2 * f), 3.0 * (1 - f) + 0.1, 9.8 * f + 0.3)), 0.15)
    for a, e, d in ((0.02, 0.45, 1.0), (0.45, 0.8, 0.6), (0.8, 1.0, 1.0)):
        r = lambda f, k: (-(4.5 * k), (6.8 - 5.9 * f) * (1 - k) + (3.0 * (1 - f) + 0.1) * k + 0.16, 10.2 * f + 0.1)
        panel(o, tiles, [r(a, 0), r(e, 0), r(e, d), r(a, d)], 0.13)
    r = lambda f, k: (4.6 * k, (6.8 - 5.9 * f) * (1 - k) + (3.0 * (1 - f) + 0.1) * k + 0.16, 10.2 * f + 0.1)
    panel(o, tiles, [r(0.3, 0), r(0.62, 0), r(0.62, 0.7), r(0.3, 0.5)], 0.13)
    for i in range(14):
        q = (rnd.uniform(-5.5, 5.5), 0.1, rnd.uniform(-2.2, 9))
        box(o, wood, *q, rnd.uniform(1.2, 2.8), 0.07, 0.24, rnd.uniform(0, 180))


def biplane(b, c, o, t):
    """A scout that came down on its nose: torn linen, one pair of wings folded under it."""
    linen, wood, iron = f'DECO_mark{t}__Fabric_8b8570', f'DECO_mark{t}__{DARK}', f'DECO_mark{t}__{IRON}'
    u = leaning(o, 0, 0.75, 0, 62, 24, -9)
    loft(u, linen, [(-5.4, 0.05, 0.22, 1.0), (-4.2, 0.16, 0.26, 0.95), (-1.6, 0.36, 0.42, 0.85), (0.2, 0.42, 0.48, 0.8), (1.1, 0.44, 0.47, 0.78)])
    round_bar_at(u, iron, (0, 0.78, 1.05), (0, 0.78, 1.75), 0.52, 0.46, 12)
    box(u, f'DECO_mark{t}__{VOID}', 0, 1.2, -0.75, 0.5, 0.1, 0.8)
    def wing(x0, x1, y0, y1, z, torn):
        n = 6
        for i in range(n):
            a, e = i / n, (i + 1) / n
            q = lambda f, dz: (x0 + (x1 - x0) * f, y0 + (y1 - y0) * f, z + dz)
            if i < torn:
                panel(u, linen, [q(a, 0.75), q(e, 0.75), q(e, -0.72 if i % 3 != 1 else -0.2), q(a, -0.72)], 0.07)
            round_bar_at(u, wood, q(a, 0.72), q(a, -0.78), 0.035, 0.03, 4)
        for dz in (0.72, -0.35):
            round_bar_at(u, wood, (x0, y0, z + dz), (x1, y1, z + dz), 0.05, 0.05, 5)
    wing(0.3, 4.6, 1.95, 2.25, 0.35, 6)
    wing(0.4, 4.4, 0.42, 0.62, 0.05, 5)
    wing(-0.3, -3.6, 1.95, 0.9, 0.35, 3)
    wing(-0.4, -2.6, 0.42, 0.1, 0.05, 2)
    for s, up in ((1, 1), (-1, 0.45)):
        for dz in (0.55, -0.45):
            round_bar_at(u, wood, (s * 3.2 * (up if s < 0 else 1), 0.55, dz), (s * 3.2 * (up if s < 0 else 1), 2.1 if s > 0 else 1.5, dz + 0.3), 0.05, 0.05, 5)
            round_bar_at(u, wood, (s * 0.35, 1.2, dz), (s * 0.4, 1.95, dz + 0.3), 0.045, 0.045, 5)
    panel(u, linen, [(-1.35, 1.05, -4.5), (1.35, 1.05, -4.5), (1.1, 1.05, -5.5), (-1.1, 1.05, -5.5)], 0.06)
    panel(u, linen, [(0, 1.1, -4.6), (0, 2.0, -5.3), (0, 1.9, -5.95), (0, 0.9, -5.9)], 0.06)
    for s in (-1, 1):
        round_bar_at(u, wood, (s * 0.35, 0.45, 0.6), (s * 0.8, -0.3, 0.75), 0.05, 0.05, 5)
        wheel(u, s * 0.85, -0.35, 0.75, 0.38, iron, 10, 0, 0.12)
    round_bar_at(u, wood, (-0.5, 0.35, 1.85), (0.1, 0.85, 1.82), 0.06, 0.1, 5)


def mill(b, c, o, t):
    """A tower mill with its cap shot open, two of its four sails left."""
    rnd, n, part, wood = b.random, 12, f'DECO_mark{t}__{BRICK}', f'DECO_mark{t}__{DARK}'
    at = lambda i, y: ((2.9 - y * 0.12) * math.cos(2 * math.pi * i / n), y, (2.9 - y * 0.12) * math.sin(2 * math.pi * i / n))
    for i in range(n):
        top = 9.4 if i in (7, 8, 9, 10, 6) else 7.6 - 2.1 * abs(math.sin(i * 1.9)) * (i < 5)
        cuts = [-0.6, top]
        if i in (9,):
            cuts = [-0.6, 0.0, 2.3, top]
        for lo, hi in zip(cuts[::2], cuts[1::2]):
            f = [at(i, lo), at(i + 1, lo), at(i + 1, hi), at(i, hi)]
            g = [(p[0] * 0.84, p[1], p[2] * 0.84) for p in f]
            o.solid(part, [f, g] + [[f[k], f[(k + 1) % 4], g[(k + 1) % 4], g[k]] for k in range(4)])
    box(o, f'DECO_mark{t}__{VOID}', 0, 0, -1.9, 1.5, 2.3, 0.4, bottom=True)
    hub = (0, 8.5, -2.4)
    round_bar_at(o, wood, (0, 8.6, 0.5), hub, 0.22, 0.2, 7)
    for a, long in ((28, 6.6), (118, 2.4), (208, 5.4), (298, 1.2)):
        d, e = math.radians(a), math.radians(a + 90)
        r = lambda m, k: (hub[0] + m * math.cos(d) + k * math.cos(e), hub[1] + m * math.sin(d) + k * math.sin(e), hub[2])
        beam(b, wood, o.p(hub), o.p(r(long, 0)), 0.2)
        if long > 3:
            beam(b, wood, o.p(r(1.3, 1.25)), o.p(r(long, 1.25)), 0.09)
            for i in range(int((long - 1.2) / 0.55)):
                if rnd.random() < 0.85:
                    beam(b, wood, o.p(r(1.3 + i * 0.55, -0.1)), o.p(r(1.3 + i * 0.55, 1.3)), 0.08)
    heap(b, c, o, t, BRICK, 12, 9, 7)


def dugout(b, c, o, t):
    """The mouth of a dugout in a mound: a timber frame, sacks round it, a stove pipe."""
    wood = f'DECO_mark{t}__{DARK}'
    yaw = math.degrees(math.atan2(o.s, o.c))
    z = -2.6
    for s in (-1, 1):
        box(o, wood, s * 1.15, -0.3, z, 0.34, 2.5, 0.4)
        for r in range(2):
            bags(b, At(b, *o.p((s * 2.5, 0.0 + r * 0.62, z + 0.25 + r * 0.45)), yaw), 2.3, t, 3)
    box(o, wood, 0, 2.15, z, 3.3, 0.36, 0.5, bottom=True)
    box(o, f'DECO_mark{t}__{VOID}', 0, -0.2, z + 0.55, 2.2, 2.4, 0.3)
    bags(b, At(b, *o.p((0, 2.5, z + 0.1)), yaw), 3.9, t, 3)
    round_bar_at(o, f'DECO_mark{t}__{IRON}', (1.1, 1.8, 0.3), (1.15, 4.1, 0.3), 0.13, 0.13, 7)
    for i in range(6):
        box(o, f'DECO_mark{t}__Wood_75654f', 0, 0.02, z - 0.5 - i * 0.42, 1.5, 0.07, 0.28, b.random.uniform(-5, 5))


def wagons(b, c, o, t):
    """Two supply wagons run together, one without its wheels."""
    wood, dark = f'DECO_mark{t}__{WOOD}', f'DECO_mark{t}__{DARK}'
    for x, z, yaw, pitch, roll, full in ((-1.9, 0.2, 74, -9, 5, True), (2.3, 0.9, 118, 12, -16, False)):
        u = leaning(o, x, -0.05, z, yaw, pitch, roll)
        box(u, wood, 0, 0.95, 0, 1.7, 0.12, 3.7, bottom=True)
        for s in (-1, 1):
            for k in range(3):
                panel(u, wood, [(s * (0.88 + k * 0.1), 1.08 + k * 0.27, -1.9), (s * (0.88 + k * 0.1), 1.08 + k * 0.27, 1.9), (s * (0.97 + k * 0.1), 1.31 + k * 0.27, 1.9), (s * (0.97 + k * 0.1), 1.31 + k * 0.27, -1.9)], 0.06)
            for e in (-1.25, 1.25):
                if full or (s > 0 and e > 0):
                    wheel(u, s * 1.0, 0.62, e, 0.68 if e < 0 else 0.56, dark)
                beam(b, dark, u.p((s * 0.9, 0.9, e)), u.p((s * 1.25, 2.0, e)), 0.1)
        round_bar_at(u, dark, (0, 0.75, 1.9), (0.3, 0.35, 4.6), 0.08, 0.06, 6)
        for i in range(4 if full else 2):
            box(u, f'DECO_mark{t}__Wood_75654f', -0.4 + (i % 2) * 0.8, 1.07, -1.2 + i * 0.75, 0.7, 0.5, 0.65, b.random.uniform(-9, 9), bottom=True)


def chimney(b, c, o, t):
    """What is left of a cottage: the chimney with its hearths, and corners of the walls."""
    rnd, part = b.random, f'DECO_mark{t}__{BRICK}'
    yaw = math.degrees(math.atan2(o.s, o.c))
    box(o, part, 0, -0.5, 0, 2.3, 4.1, 1.15)
    box(o, part, 0, 3.55, 0, 1.25, 5.0, 0.95, taper=0.04)
    box(o, part, 0, 8.5, 0, 1.5, 0.35, 1.2, bottom=True)
    box(o, f'DECO_mark{t}__{VOID}', 0, 0.1, -0.55, 1.2, 1.25, 0.12)
    box(o, f'DECO_mark{t}__Plaster_a8a298', 0, 1.35, -0.6, 1.7, 0.2, 0.3, bottom=True)
    standing(o, part, 8.5, 0.42, lambda x: max(0.5, 3.2 - abs(abs(x) - 1.5) * 0.9 + 0.5 * math.sin(x * 2.9)), [(-3.1, -2.0, 1.0, 2.5)], 0.45, 0, rnd)
    for s in (-1, 1):
        standing(At(b, *o.p((s * 4.2, 0, -2.6)), yaw + 90), part, 5.0, 0.42, lambda x, s=s: max(0.4, 1.7 + s * x * 0.5 + 0.6 * math.sin(x * 2.1 + s)), (), 0.45, 0, rnd)
    for i in range(4):
        beam(b, f'DECO_mark{t}__{DARK}', o.p((-3 + i * 1.9, 0.1, -4.6 + i * 0.5)), o.p((-2.4 + i * 1.6, 2.6 - i * 0.3, -0.3)), 0.2)
    heap(b, c, o, t, BRICK, 12, 8, 6)


# --- the landing beach --------------------------------------------------------------------------------------------------------------

CONC = 'Concrete_9a968a_runs'


def aground(pitch, roll, turn):
    """A landing craft thrown up beside the lane."""
    def draw(b, c, o, t):
        u = leaning(o, 0, 0.35, 0, turn, pitch, roll)
        grey, dark = f'DECO_mark{t}__Metal_6d7a7c_runs', f'DECO_mark{t}__Metal_4d585a'
        box(u, dark, 0, -0.7, -0.4, 4.3, 0.9, 11.4, bottom=True)
        for e in (-1, 1):
            prism(u, grey, [(-6.2, -0.5), (4.6, -0.7), (6.4, 0.5), (6.4, 2.2), (4.0, 1.9), (-6.2, 1.9)], e * 2.1, e * 2.4)
            box(u, dark, e * 2.28, 1.88, -1.1, 0.5, 0.14, 10.2, bottom=True)
            for i in range(6):
                box(u, dark, e * 2.46, -0.1, -5 + i * 1.8, 0.14, 2.0, 0.16, bottom=True)
        box(u, grey, 0, -0.5, -6.1, 4.6, 2.5, 0.3, bottom=True)
        box(u, grey, 0.5, 0.2, -4.7, 2.2, 2.9, 1.9, bottom=True)
        box(u, f'DECO_mark{t}__{VOID}', 0.5, 2.1, -3.73, 1.5, 0.45, 0.06, bottom=True)
        panel(u, grey, [(-2.05, 0.15, 6.2), (2.05, 0.15, 6.2), (2.05, -0.95, 9.2), (-2.05, -0.95, 9.2)], 0.16)
        for i in range(5):
            f, g = 0.1 + i * 0.18, 0.14 + i * 0.18
            panel(u, dark, [(-1.9, 0.27 - 1.1 * f, 6.2 + 3 * f), (1.9, 0.27 - 1.1 * f, 6.2 + 3 * f), (1.9, 0.27 - 1.1 * g, 6.2 + 3 * g), (-1.9, 0.27 - 1.1 * g, 6.2 + 3 * g)], 0.08)
    return draw


def halftrack(b, c, o, t):
    """A burnt half-track: bonnet open, one front wheel gone."""
    body, dark = f'DECO_mark{t}__Rust_6b5647', f'DECO_mark{t}__{IRON}'
    u = leaning(o, 0, -0.15, 0, 118, 5, 7)
    prism(u, body, [(-3.1, 0.75), (1.1, 0.75), (1.1, 1.65), (0.7, 2.25), (0.45, 2.25), (0.45, 2.0), (-3.1, 2.0)], -1.05, -0.97)
    prism(u, body, [(-3.1, 0.75), (1.1, 0.75), (1.1, 1.65), (0.7, 2.25), (0.45, 2.25), (0.45, 2.0), (-3.1, 2.0)], 0.97, 1.05)
    box(u, body, 0, 0.72, -1.0, 2.1, 0.1, 4.2, bottom=True)
    box(u, body, 0, 0.75, -3.05, 2.0, 1.25, 0.08, bottom=True)
    panel(u, body, [(-1.0, 1.6, 1.1), (1.0, 1.6, 1.1), (1.0, 2.25, 0.68), (-1.0, 2.25, 0.68)], 0.07)
    prism(u, body, [(1.1, 0.7), (2.7, 0.7), (2.7, 1.35), (1.1, 1.6)], -0.62, 0.62)
    panel(u, body, [(-0.6, 1.5, 1.2), (-0.6, 1.4, 2.6), (-0.95, 2.3, 2.5), (-0.95, 2.4, 1.2)], 0.05)
    for s in (-1, 1):
        prism(u, body, [(1.3, 1.05), (1.7, 1.2), (2.3, 1.15), (2.75, 0.8), (2.65, 0.78), (2.2, 1.05), (1.7, 1.1)], s * 0.62, s * 1.08)
        prism(u, dark, [(-2.9, 0.55), (-2.6, 0.15), (-0.5, 0.1), (-0.05, 0.6), (-0.3, 0.85), (-2.6, 0.85)], s * 0.72, s * 1.1)
        for i in range(4):
            round_bar_at(u, body, (s * 1.1, 0.42, -2.3 + i * 0.55), (s * 1.16, 0.42, -2.3 + i * 0.55), 0.22, 0.2, 8)
    round_bar_at(u, dark, (0.75, 0.45, 2.05), (1.08, 0.45, 2.05), 0.46, 0.46, 12)
    for k in range(4):
        round_bar_at(u, dark, (-0.9 + k * 0.6, 2.0, -2.9), (-0.9 + k * 0.6, 2.9 - 0.3 * (k % 2), -2.5), 0.04, 0.04, 4)
    w = leaning(o, -2.6, 0.12, -1.4, 20, 0, 84)
    round_bar_at(w, dark, (-0.16, 0, 0), (0.16, 0, 0), 0.46, 0.46, 12)


def casemate(b, c, o, t):
    """A gun casemate: a deep stepped opening under a thick roof, earth heaped on its back."""
    part = f'DECO_mark{t}__{CONC}'
    for s in (-1, 1):
        box(o, part, s * 4.2, -1.2, 0.6, 3.0, 5.0, 8.4, taper=0.015)
        box(o, part, s * 2.45, -1.2, -1.0, 0.8, 5.0, 3.2)
        box(o, part, s * 1.85, -1.2, 0.1, 0.6, 5.0, 2.2)
    box(o, part, 0, -1.2, 2.2, 6, 5.0, 5.0)
    box(o, part, 0, -1.2, -1.4, 4.4, 2.1, 2.6)
    box(o, f'DECO_mark{t}__{VOID}', 0, 0.8, 0.2, 3.3, 3.0, 1.0)
    box(o, part, 0, 3.75, 0.2, 12.0, 1.5, 9.6, taper=0.03, bottom=True)
    box(o, part, 0, 3.15, -1.5, 5.2, 0.7, 2.4, bottom=True)
    box(o, part, 1.5, 5.2, 1.6, 4.5, 0.8, 4.0, taper=0.1)
    round_bar_at(o, f'DECO_mark{t}__{IRON}', (0, 1.9, 0.4), (0.5, 2.15, -4.9), 0.24, 0.16, 10)
    round_bar_at(o, f'DECO_mark{t}__{IRON}', (0, 1.9, 0.3), (0.16, 1.98, -1.5), 0.4, 0.34, 10)
    heap(b, c, o, t, CONC, 9, 13, 8, (0.3, 0.8))


def sea_wall_piece(b, c, o, t):
    """Lengths of sea wall thrown about by a charge, their bars showing."""
    part = f'DECO_mark{t}__{CONC}'
    for x, z, yaw, pitch, roll, long in ((-2.4, 0.3, 12, -34, 4, 4.4), (2.2, 1.0, -38, 16, -24, 3.4), (4.5, -0.6, 64, 52, 8, 2.2)):
        u = leaning(o, x, 0.5, z, yaw, pitch, roll)
        prism(u, part, [(-1.6, -0.9), (0.6, -0.9), (1.7, 0.6), (1.9, 2.7), (0.9, 3.0), (-0.4, 2.2)], -long / 2, long / 2)
        for i in range(4):
            round_bar_at(u, f'DECO_mark{t}__Rust_6b5344', (long / 2, 0.1 + i * 0.6, 0.1 + i * 0.2), (long / 2 + b.random.uniform(0.5, 1.0), 0.3 + i * 0.6, b.random.uniform(-0.3, 0.7)), 0.045, 0.04, 4)
    heap(b, c, o, t, CONC, 10, 9, 4)


def stakes(b, c, o, t):
    """Three rows of heavy stakes against boats, every third one propped."""
    part = f'DECO_mark{t}__Wood_5d5348'
    for row in range(3):
        for i in range(6):
            x, z = -6 + i * 2.4 + row * 0.8, -1.4 + row * 2.9
            h, a = b.random.uniform(2.4, 3.5), b.random.uniform(-0.25, 0.25)
            q = o.p((x, 0, z))
            y = c.y(q[0], q[2]) - o.o[1]
            round_bar_at(o, part, (x, y - 0.5, z), (x + a, y + h, z - 0.35), 0.19, 0.15, 7)
            if i % 3 == row:
                round_bar_at(o, part, (x + 0.1, y - 0.3, z + 2.0), (x + a * 0.7, y + h * 0.75, z), 0.15, 0.13, 6)


def caisson(b, c, o, t):
    """A piece of floating harbour, stranded on its side."""
    part = f'DECO_mark{t}__{CONC}'
    u = leaning(o, 0, -0.5, 0, 78, 5, 11)
    box(u, part, 0, -0.4, 0, 4.8, 1.0, 11, bottom=True)
    for s in (-1, 1):
        box(u, part, s * 2.2, 0.5, -0.6 * (s > 0), 0.4, 3.9, 11 - 1.2 * (s > 0), bottom=True)
        box(u, part, 0, 0.5, s * 5.3, 4.6, 3.9 if s < 0 else 2.2, 0.4, bottom=True)
        for i in range(4):
            box(u, part, s * 2.5, 0.3, -4.4 + i * 2.7, 0.3, 4.0, 0.4, bottom=True)
    for z in (-1.8, 1.8):
        box(u, part, 0, 0.5, z, 4.4, 3.4, 0.3, bottom=True)
    for s in (-1, 1):
        for z in (-4.2, 3.9):
            round_bar_at(u, f'DECO_mark{t}__{IRON}', (s * 2.2, 4.4, z), (s * 2.2, 4.85, z), 0.16, 0.2, 7)


def lookout(b, c, o, t):
    """A ranging tower of concrete, its slots one above another."""
    part = f'DECO_mark{t}__{CONC}'
    for k, h in enumerate((0.0, 3.1, 6.2)):
        w = 5.4 - k * 0.35
        box(o, part, 0, h - (1.0 if k == 0 else 0), 0, w, 2.0 + (1.0 if k == 0 else 0), 5.4, bottom=True)
        box(o, part, 0, h + 1.9, 0.5, w - 0.3, 0.9, 4.2)
        box(o, f'DECO_mark{t}__{VOID}', 0, h + 1.98, -0.2, w - 0.9, 0.72, 3.4)
        for s in (-1, 1):
            box(o, part, s * (w / 2 - 0.35), h + 1.95, -2.1, 0.6, 0.8, 0.8)
        box(o, part, 0, h + 2.7, -0.3, w + 0.7, 0.42, 6.2, bottom=True)
    box(o, part, 1.0, 9.3, 1.0, 1.8, 1.0, 1.8)


def boat(b, c, o, t):
    """A fishing boat on her side, her planks sprung."""
    hull, dark = f'DECO_mark{t}__Wood_5f6a6c', f'DECO_mark{t}__{DARK}'
    u = leaning(o, 0, 0.6, 0, 68, 2, 31)
    rows = [(-4.0, 0.9, 1.9), (-2.4, 1.45, 1.6), (0.0, 1.6, 1.5), (2.4, 1.15, 1.7), (4.1, 0.12, 2.15)]
    ring = lambda r: [(r[1], r[2], r[0]), (r[1] * 0.92, r[2] * 0.45, r[0]), (r[1] * 0.35, -0.2, r[0]), (-r[1] * 0.35, -0.2, r[0]), (-r[1] * 0.92, r[2] * 0.45, r[0]), (-r[1], r[2], r[0])]
    for p, q in zip(rows, rows[1:]):
        A, B = ring(p), ring(q)
        m = (0, 1.2, (p[0] + q[0]) / 2)
        u.solid(hull, [[A[i], A[i + 1], B[i + 1], B[i]] for i in range(5)], m)
        u.solid(dark, [[(p[1] * 0.97, p[2] - 0.15, p[0]), (q[1] * 0.97, q[2] - 0.15, q[0]), (-q[1] * 0.97, q[2] - 0.15, q[0]), (-p[1] * 0.97, p[2] - 0.15, p[0])]], m)
        for s in (-1, 1):
            beam(b, dark, u.p((s * p[1], p[2] + 0.06, p[0])), u.p((s * q[1], q[2] + 0.06, q[0])), 0.15)
    u.solid(hull, [ring(rows[0])], (0, 1, 0))
    box(u, f'DECO_mark{t}__Plaster_a8a298', 0, 1.35, -1.9, 1.7, 1.8, 1.7, taper=0.05)
    box(u, f'DECO_mark{t}__{VOID}', 0, 2.3, -1.03, 1.2, 0.5, 0.1, bottom=True)
    round_bar_at(u, dark, (0, 1.3, 0.9), (0.1, 6.4, 0.6), 0.12, 0.08, 7)
    round_bar_at(u, dark, (0, 2.3, 0.8), (0.2, 3.6, -2.9), 0.08, 0.06, 6)
    beam(b, dark, u.p((0, -0.35, -3.9)), u.p((0, -0.35, 3.4)), 0.22)


# --- setting them down --------------------------------------------------------------------------------------------------------------

def plan(c, items, first, every, keep=(), lines=()):
    """items: (draw, radius, way or None for the main one), one every so many metres on alternate sides, clear of every way, of keep (x, z, r) and of lines of points."""
    import numpy as np
    out, side, s = [], 1, {}
    for draw, r, way in items:
        w = c.ways[way]
        at = s.get(way, first if way == 0 else w[0, 3] + (w[-1, 3] - w[0, 3]) * 0.28)
        done = False
        for shift in (0, 5, -5, 10, -10, 15, -15, 20):
            for k in (side, -side):
                if done:
                    break
                x, z, yaw = c.at(at + shift, k * (c.half(at + shift, way) + r + 2.0), way)
                if c.d(x, z) < r + 1.2 or any(math.hypot(x - p[0], z - p[1]) < p[2] + r for p in list(keep) + [(m[1], m[2], m[4] + 2) for m in out]) \
                        or any(off_path(np.array([x]), np.array([z]), l)[0] < r + 2 for l in lines):
                    continue
                out.append((draw, x, z, yaw + 90 * k, r))
                side, done = -k, True
        if not done:
            print(f'[Party]   no room for {draw.__name__} at {at:.0f} m')
        s[way] = at + every * (1 if way == 0 else 1.05)
    return out


def stand(b, c, marks):
    for draw, x, z, yaw, r in marks:
        draw(b, c, At(b, x, c.y(x, z), z, yaw), zone(z))


def banks(X, Z, d, pads, seed, size=30, high=6.0):
    """Spoil and dunes beside the lane: long uneven backs, nothing on the lane and little where something stands."""
    import numpy as np
    from MineCourse import rough, ease
    H = np.clip(rough(X, Z, size, seed) + 0.12, 0, 1) ** 1.15 * high * 1.5 * ease(2.5, 13, d)
    H = H + high * 1.3 * ease(26, 60, d) * (1 - ease(95, 170, d)) * np.clip(rough(X, Z, size * 2.1, seed + 5) + 0.30, 0, 1)
    for x, z, r in pads:
        H = H * ease(r, r + 7, np.hypot(X - x, Z - z))
    return H


def levelled(c, height, marks):
    """The same ground with a level place under everything that stands beside the lane."""
    import numpy as np
    from MineCourse import ease
    at = []
    for draw, x, z, _, r in marks:
        if draw is dugout:
            continue
        # the lane is the measure: nothing is left standing on a dune high above it
        a = np.linspace(0, 2 * np.pi, 24, endpoint=False)
        X, Z = np.append(x + (r + 5) * np.cos(a), x), np.append(z + (r + 5) * np.sin(a), z)
        q = c.ask(X, Z)
        H, on = height(X, Z, q), q.d < -1
        at.append((x, z, r, float(min(H[-1], H[on].mean() + 1.0) if on.any() else H[-1])))

    def fitted(X, Z, q):
        H = height(X, Z, q)
        for x, z, r, y in at:
            k = (1 - ease(r * 0.7, r + 3, np.hypot(X - x, Z - z))) * ease(0.6, 3.2, q.d)
            H = H * (1 - k) + y * k
        return H
    return fitted
