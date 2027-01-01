"""The minefields: real places crossed along a course of MineCourse.py (ways, branches, mined stretches, ground), each with its own ground, borders and
landmarks. Points: start, rest (places behind the finish). The game's side: MineCourse.cs."""
import math
import numpy as np
from MineCourse import Course, rough, wave, ease, bowl, kicker, off_path
from SumoPlaces import At, box, loft, panel, sea
from SumoTower import beam
from SumoKit import walk
from PartyKit import bars


# --- things that stand on and round a minefield -------------------------------------------------------------------------------------

def zone(z):
    """Parts are cut into 110 m lengths, so that what is far behind is not drawn."""
    return int((z + 385) // 110)


def round_bar(b, part, p, q, r0, r1, n=6):
    """A trunk, a log, a barrel: round, from p to q."""
    d = [q[i] - p[i] for i in range(3)]
    k = math.sqrt(sum(e * e for e in d))
    d = [e / k for e in d]
    u = (d[2], 0, -d[0]) if abs(d[1]) < 0.9 else (1, 0, 0)
    m = math.sqrt(sum(e * e for e in u))
    u = [e / m for e in u]
    v = [d[1] * u[2] - d[2] * u[1], d[2] * u[0] - d[0] * u[2], d[0] * u[1] - d[1] * u[0]]
    ring = lambda c, r: [tuple(c[i] + (u[i] * math.cos(2 * math.pi * a / n) + v[i] * math.sin(2 * math.pi * a / n)) * r for i in range(3)) for a in range(n)]
    A, B = ring(p, r0), ring(q, r1)
    b.solid(part, [[A[i], A[(i + 1) % n], B[(i + 1) % n], B[i]] for i in range(n)] + [A, B])


def bag(o, part, x, y, z, long, yaw=0.0, wide=0.46, high=0.27, near=False):
    """A filled sack: fat in the middle, flat where it lies, its ends drawn in. near: one the cars pass close by."""
    c, s = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))
    face = ((0.72, -0.9), (1, -0.1), (0.62, 0.86), (-0.62, 0.86), (-1, -0.1), (-0.72, -0.9)) if near else ((1, -0.45), (0.62, 0.92), (-0.62, 0.92), (-1, -0.45))
    def ring(e, k, h):
        return [(x + e * c + a * k * wide / 2 * s, y + high / 2 + u * h * high / 2, z - e * s + a * k * wide / 2 * c) for a, u in face]
    R = [ring(-long / 2, 0.45, 0.5), ring(-long * 0.36, 0.95, 0.96), ring(long * 0.36, 0.95, 0.96), ring(long / 2, 0.45, 0.5)] if near else [ring(-long / 2, 0.6, 0.62), ring(0, 1.08, 1.06), ring(long / 2, 0.6, 0.62)]
    m, n = (x, y + high / 2, z), len(face)
    for A, B in zip(R, R[1:]):
        o.solid(part, [[A[i], A[i + 1], B[i + 1], B[i]] for i in range(n - 1)], m)
    if near:
        for q in (R[0], R[-1]):
            o.solid(part, [q], m)


def bags(b, o, w, t, rows=3, colour='Fabric_82796a', other='Fabric_756d60', near=False):
    """Courses of sacks laid like bricks, a few turned end on."""
    n = max(1, round(w / (0.66 if near else 0.85)))
    for r in range(rows):
        for i in range(n):
            x = (i + 0.5 + (0.5 if r % 2 else 0)) * w / n - w / 2
            bag(o, f'DECO_bags_smooth_{t}__{other if (i * 7 + r * 3) % 4 == 0 else colour}', x, r * 0.225 - 0.05 + b.random.uniform(-0.015, 0.015), 0.09 * (r % 2) + b.random.uniform(-0.05, 0.05), w / n * 1.06, b.random.uniform(-8, 8), near=near)


def stone(b, part, x, y, z, size, squash=0.75, seed=0.0, n=11):
    """A broken rock: the hull of points thrown on an egg, so its faces are flat and uneven."""
    import bmesh
    rnd = b.random
    bm = bmesh.new()
    turn, long = rnd.uniform(0, 6.28), rnd.uniform(1.0, 1.35)
    for i in range(n):
        up = 1 - 2 * (i + 0.5) / n
        a, r = i * 2.4 + rnd.uniform(-0.45, 0.45), math.sqrt(1 - up * up)
        k = size * rnd.uniform(0.8, 1.1)
        e, f = math.cos(a) * r * k * long, math.sin(a) * r * k / long
        bm.verts.new((x + e * math.cos(turn) - f * math.sin(turn), y + up * k * squash, z + e * math.sin(turn) + f * math.cos(turn)))
    hull = bmesh.ops.convex_hull(bm, input=bm.verts)
    b.solid(part, [[tuple(v.co) for v in f.verts] for f in bm.faces], (x, y, z))
    bm.free()


def fir(b, x, y, z, high, colour='Turf_33483a', bark='Bark_4a3b30', snow=None):
    """A fir: five skirts of boughs, each ragged at its rim and hanging; snow lies on them."""
    rnd, t = b.random, zone(z)
    wide, a0 = high * rnd.uniform(0.19, 0.24), rnd.uniform(0, 6)
    round_bar(b, f'DECO_firtrunks{t}__{bark}', (x, y - 0.5, z), (x, y + high * 0.3, z), 0.028 * high, 0.02 * high, 5)
    rows, n = 5, 9
    for k in range(rows):
        f = k / rows
        lo, hi, r = y + high * (0.13 + 0.78 * f), y + high * (0.13 + 0.78 * f + 0.30 - 0.06 * f), wide * (1 - f) ** 0.85 + 0.12
        rim = []
        for i in range(n * 2):
            a = a0 + k * 0.7 + math.pi * i / n
            q = r * (1.0 if i % 2 else 0.66) * rnd.uniform(0.88, 1.12)
            rim.append((x + q * math.cos(a), lo + (-0.035 * high * (1 - f) if i % 2 else 0.02 * high), z + q * math.sin(a)))
        for i in range(n * 2):
            # the boughs' upper side; every other pair carries the snow
            part = snow if snow and (i // 2 + k) % 2 else colour
            b.solid(f'DECO_firs{t}__{part}', [[rim[i], rim[(i + 1) % (n * 2)], (x, hi, z)]], (x, lo - high * 0.1, z))


def tuft(b, x, y, z, size, part):
    """Stiff grass: a few blades out of one root."""
    rnd = b.random
    for i in range(6):
        a, lean, h = i * 1.05 + rnd.uniform(-0.3, 0.3), size * rnd.uniform(0.2, 0.55), size * rnd.uniform(0.6, 1.1)
        c, s, w = math.cos(a), math.sin(a), 0.07 * size + 0.02
        foot = [(x + c * 0.05 - s * w, y - 0.05, z + s * 0.05 + c * w), (x + c * 0.05 + s * w, y - 0.05, z + s * 0.05 - c * w), (x + c * (0.05 + w), y - 0.05, z + s * (0.05 + w))]
        tip = (x + c * lean, y + h, z + s * lean)
        b.solid(f'DECO_tufts{zone(z)}__{part}', [[foot[k], foot[(k + 1) % 3], tip] for k in range(3)])


def sown(c, rnd, count, where, gap, lo=3.0, hi=90.0):
    """Places beside the course where where(x, z, d) holds, never closer than gap to each other."""
    spots = []
    for _ in range(count * 25):
        if len(spots) >= count:
            break
        x, z, _ = c.at(rnd.uniform(0, c.long), rnd.choice((-1, 1)) * rnd.uniform(12, 16 + hi))
        d = c.d(x, z)
        if lo < d < hi and where(x, z, d) and not any(math.hypot(x - p[0], z - p[1]) < gap for p in spots):
            spots.append((x, z))
    return spots


def hulk(b, x, y, z, yaw, tilt=0.0, body='Rust_6b5647', dark='Metal_35322e', solid='SOLID'):
    """A burnt-out tank: wheels behind what is left of a track, a sloped hull, the turret knocked round, its gun hanging."""
    o, t = At(b, x, y, z, yaw), zone(z)
    lean = lambda e, h: h + e * math.tan(math.radians(tilt))
    def prism(part, prof, a, c):
        A, B = [[(k, lean(e, h), e) for e, h in prof] for k in (a, c)]
        n = len(prof)
        o.solid(part, [A, B] + [[A[i], A[(i + 1) % n], B[(i + 1) % n], B[i]] for i in range(n)])
    for s in (-1, 1):
        prism(f'{solid}_hulk{t}__{dark}', [(-2.9, 0.55), (-2.4, 0.05), (2.3, 0.05), (3.0, 0.7), (2.7, 1.0), (-2.7, 1.0)], s * 1.0, s * 1.5)
        for i in range(5):
            e = -1.95 + i * 0.95
            round_bar_at(o, f'DECO_hulk{t}__{body}', (s * 1.5, lean(e, 0.44), e), (s * 1.6, lean(e, 0.44), e), 0.39, 0.34, 10)
        prism(f'DECO_hulk{t}__{body}', [(-3.0, 1.02), (2.6, 1.02), (2.9, 0.96), (2.9, 1.04), (2.6, 1.1), (-3.0, 1.1)], s * 0.95, s * 1.62)
    prism(f'{solid}_hulk{t}__{body}', [(-2.9, 0.6), (-2.6, 0.35), (2.5, 0.35), (3.0, 0.75), (1.7, 1.5), (-2.5, 1.5), (-2.95, 1.1)], -1.02, 1.02)
    u = At(b, *o.p((0, lean(-0.2, 1.48), -0.2)), yaw + 24)
    ring = lambda r, h, k: [(r * k * math.cos(2 * math.pi * i / 8 + 0.39), h, r * 1.18 * math.sin(2 * math.pi * i / 8 + 0.39) - 0.1) for i in range(8)]
    for A, B in ((ring(1.12, 0.0, 1), ring(1.06, 0.34, 1)), (ring(1.06, 0.34, 1), ring(0.72, 0.78, 1))):
        u.solid(f'{solid}_hulk{t}__{body}', [[A[i], A[(i + 1) % 8], B[(i + 1) % 8], B[i]] for i in range(8)] + [B, A])
    box(u, f'DECO_hulk{t}__{dark}', 0, 0.12, 1.15, 0.8, 0.5, 0.5, bottom=True)
    round_bar_at(u, f'DECO_hulk{t}__{dark}', (0, 0.4, 1.2), (0, 0.16, 3.9), 0.11, 0.09, 8)
    round_bar_at(u, f'DECO_hulk{t}__{dark}', (0.36, 0.74, -0.35), (0.36, 0.95, -0.35), 0.34, 0.34, 9)


def barbed(b, o, w, t, colour='Rust_6b5344', stake='Wood_5a4a38', seed=0):
    """Crossed stakes with a coil of wire drawn through them."""
    for e in (-1, 1):
        tilt = 0.55
        round_bar_at(o, f'DECO_stakes{t}__{stake}', (w / 2 - 0.1, -0.1, -tilt * e), (w / 2 - 0.1 + b.random.uniform(-0.1, 0.1), 1.25, tilt * e), 0.075, 0.06, 5)
    n, turns = 6, max(2, round(w / 0.9))
    rows = []
    for i in range(n * turns + 1):
        a = 2 * math.pi * i / n + seed
        r = 0.46 + 0.04 * math.sin(i * 1.7)
        rows.append((-w / 2 + w * i / (n * turns), 0.5 + r * math.sin(a), r * math.cos(a)))
    wire(o, f'DECO_wire{t}__{colour}', rows, 0.034)
    for up in (0.95,):
        wire(o, f'DECO_wire{t}__{colour}', [(-w / 2, up, 0.3 - up * 0.3), (0, up - 0.06, 0.3 - up * 0.3), (w / 2, up, 0.3 - up * 0.3)], 0.034)


def round_bar_at(o, part, p, q, r0, r1, n=6):
    round_bar(o.b, part, o.p(p), o.p(q), r0, r1, n)


def wire(o, part, points, t):
    """A strand: three sided, so it is seen from everywhere."""
    for p, q in zip(points, points[1:]):
        tri = [(0, t * 0.6, 0), (t * 0.52, -t * 0.3, t * 0.1), (-t * 0.52, -t * 0.3, -t * 0.1)]
        A, B = [tuple(p[i] + e[i] for i in range(3)) for e in tri], [tuple(q[i] + e[i] for i in range(3)) for e in tri]
        o.solid(part, [[A[i], A[(i + 1) % 3], B[(i + 1) % 3], B[i]] for i in range(3)])


def boards(b, o, w, t, high=1.15, colour='Wood_6a563f', post='Wood_4d3f30', lean=0.0):
    """A wall of old planks held by posts."""
    n = max(2, round(high / 0.27))
    for r in range(n):
        box(o, f'DECO_boards{t}__{colour}', b.random.uniform(-0.05, 0.05), -0.12 + r * 0.27, b.random.uniform(-0.03, 0.03) + lean * r, w * b.random.uniform(0.97, 1.05), 0.25, 0.07, b.random.uniform(-1.2, 1.2))
    round_bar_at(o, f'DECO_posts{t}__{post}', (w / 2, -0.4, -0.1), (w / 2 + b.random.uniform(-0.05, 0.05), high + b.random.uniform(0.1, 0.4), -0.1 + lean * n), 0.09, 0.08, 6)


def hedgehog(b, x, y, z, size=1.5, yaw=0.0, colour='Rust_5c4a41', solid=True):
    """Three steel beams crossed."""
    o, k = At(b, x, y + size * 0.52, z, yaw), size / math.sqrt(3)
    for d in ((1, 1, 1), (-1, 1, 1), (1, 1, -1)):
        beam(b, f"{'SOLID' if solid else 'DECO'}_hedgehogs{zone(z)}__{colour}", o.p([-e * k for e in d]), o.p([e * k for e in d]), 0.17 * size / 1.5)


def sign(b, c, x, z, yaw):
    """Mines: a stout stake with a three cornered plate, its rim red, a black blot in it."""
    o, t = At(b, x, c.y(x, z), z, yaw), zone(z)
    o.y = 0
    round_bar_at(o, f'DECO_posts{t}__Wood_4d3f30', (0, -0.4, 0.06), (b.random.uniform(-0.08, 0.08), 1.75, 0.06), 0.085, 0.07, 6)
    for part, r, d in (('Paint_a8402f', 0.62, 0.0), ('Paint_d8d0ba', 0.46, -0.025), ('Paint_2b2926', 0.17, -0.05)):
        n = 3 if r > 0.2 else 7
        f = [(r * math.sin(2 * math.pi * i / n + math.pi), 1.5 + r * math.cos(2 * math.pi * i / n + math.pi) * (1 if n == 3 else 1) + (0 if n == 3 else 0.06), d) for i in range(n)]
        g = [(p[0], p[1], d + 0.05) for p in f]
        o.solid(f'DECO_signs{t}__{part}', [f, g] + [[f[i], f[(i + 1) % n], g[(i + 1) % n], g[i]] for i in range(n)])


def dead_tree(b, x, y, z, high, seed, colour='Bark_4a4038'):
    """What shell fire left of a tree: a split trunk and the stubs of its boughs."""
    rnd, t = b.random, zone(z)
    lean, a = rnd.uniform(0.02, 0.14) * high, rnd.uniform(0, 6.28)
    top = (x + lean * math.cos(a), y + high, z + lean * math.sin(a))
    mid = (x + lean * 0.3 * math.cos(a), y + high * 0.5, z + lean * 0.3 * math.sin(a))
    r = 0.07 * high ** 0.8
    round_bar(b, f'DECO_trees{t}__{colour}', (x, y - 0.4, z), mid, r * 1.25, r * 0.8, 7)
    round_bar(b, f'DECO_trees{t}__{colour}', mid, top, r * 0.8, r * 0.28, 7)
    for i in range(rnd.randint(2, 4)):
        f, d = rnd.uniform(0.45, 0.9), rnd.uniform(0, 6.28)
        p = tuple(mid[k] + (top[k] - mid[k]) * (f - 0.45) * 1.7 for k in range(3))
        long = rnd.uniform(0.12, 0.28) * high
        round_bar(b, f'DECO_trees{t}__{colour}', p, (p[0] + long * math.cos(d), p[1] + long * rnd.uniform(0.3, 0.9), p[2] + long * math.sin(d)), r * 0.42, r * 0.12, 5)


def ruin(b, x, y, z, w, d, high, yaw, body, seed=0, trim=None, solid='SOLID', thick=0.5, low=0.25):
    """Four walls a shell went through: cut into uprights of uneven height with holes where windows were."""
    o, t, rnd = At(b, x, y, z, yaw), zone(z), b.random
    for side, (long, place) in enumerate(((w, lambda a: (a, -d / 2, 0)), (d, lambda a: (w / 2, a, 90)), (w, lambda a: (a, d / 2, 0)), (d, lambda a: (-w / 2, a, 90)))):
        n = max(2, round(long / 1.25))
        for i in range(n):
            a = (i + 0.5) * long / n - long / 2
            px, pz, turn = place(a)
            edge = min(i, n - 1 - i) / (n / 2)
            h = high * max(low, 1 - 1.15 * edge * abs(math.sin(seed * 1.7 + side * 2.1 + 0.6)) + 0.18 * math.sin(i * 2.7 + seed + side)) * rnd.uniform(0.9, 1.06)
            wide = long / n + 0.02
            if i % 3 == 1 and h > 2.6 and n > 3:
                box(o, f'{solid}_ruin{t}__{body}', px, -0.5, pz, wide, 1.5, thick, turn)
                box(o, f'{solid}_ruin{t}__{body}', px, 2.3, pz, wide, h - 2.3, thick, turn, bottom=True)
                if trim:
                    box(o, f'DECO_ruintrim{t}__{trim}', px, 0.96, pz, wide + 0.25, 0.14, thick + 0.2, turn, bottom=True)
                    box(o, f'DECO_ruintrim{t}__{trim}', px, 2.14, pz, wide + 0.25, 0.2, thick + 0.1, turn, bottom=True)
            else:
                box(o, f'{solid}_ruin{t}__{body}', px, -0.5, pz, wide, h + 0.5, thick, turn)
    for i in range(int(w * d / 7)):
        px, pz = rnd.uniform(-w * 0.62, w * 0.62), rnd.uniform(-d * 0.62, d * 0.62)
        q = o.p((px, 0, pz))
        b.box(f'DECO_rubble{t}__{body}', q[0], y - 0.15, q[2], rnd.uniform(0.3, 0.9), rnd.uniform(0.25, 0.6), rnd.uniform(0.3, 0.7), rnd.uniform(0, 90), 0.1)


def bunker(b, x, y, z, yaw, w=9.0, d=7.0, body='Concrete_8c8a80_runs', dark='Void_14130f'):
    """A pillbox: a slot between a thick roof and its sill, dark inside."""
    o, t = At(b, x, y, z, yaw), zone(z)
    box(o, f'SOLID_bunker{t}__{body}', 0, -1.5, 0, w, 2.7, d, taper=0.02)
    for a in (-1, 1):
        box(o, f'SOLID_bunker{t}__{body}', a * (w / 2 - 0.8), 1.15, 0, 1.6, 0.75, d - 0.1)
    box(o, f'SOLID_bunker{t}__{body}', 0, 1.15, 1.2, w - 0.3, 0.75, d - 2.6)
    box(o, f'DECO_bunker{t}__{dark}', 0, 1.18, 0.05, w - 3.2, 0.7, 1.4)
    box(o, f'SOLID_bunker{t}__{body}', 0, 1.85, 0, w + 0.9, 1.0, d + 0.9, taper=0.05, bottom=True)
    box(o, f'DECO_bunker{t}__{body}', 0, 2.8, 0.4, w * 0.5, 0.5, d * 0.5, taper=0.1)
    round_bar_at(o, f'DECO_bunkergun{t}__Metal_3a3d3e', (0, 1.5, 0.3), (0, 1.56, -d / 2 - 1.1), 0.13, 0.1, 8)


def bridge(b, c, x, z, yaw, long, wide=5.0, plank='Wood_75654f', under='Wood_4d3f30'):
    """Planks over a ditch, from bank to bank: no mine lies under them."""
    a = math.radians(yaw)
    ends = [(x + e * long / 2 * math.sin(a), z + e * long / 2 * math.cos(a)) for e in (-1, 1)]
    lo, hi = (c.y(*p) for p in ends)
    t, n = zone(z), round(long / 0.62)
    o = At(b, x, 0, z, yaw)
    up = lambda e: lo + (hi - lo) * (e / long + 0.5) + 0.10 - 0.16 * max(0, abs(e) / (long / 2) - 0.86) / 0.14
    for i in range(n):
        e = (i + 0.5) * long / n - long / 2
        j, k = b.random.uniform(-0.12, 0.12), b.random.uniform(-0.014, 0.014)
        f = [(s * wide / 2 + j, up(e + q * 0.28) + k, e + q * 0.28) for s, q in ((-1, -1), (-1, 1), (1, 1), (1, -1))]
        g = [(p[0], p[1] - 0.09, p[2]) for p in f]
        o.solid(f'DECO_planks{t}__{plank}', [f] + [[f[m], f[(m + 1) % 4], g[(m + 1) % 4], g[m]] for m in range(4)])
    stops = [-long / 2, -long * 0.43, 0, long * 0.43, long / 2]
    b_rows = [[o.p((s * wide / 2, up(e) + 0.0, e)) for e in stops] for s in (-1, 1)]
    for i in range(len(stops) - 1):
        f = [b_rows[0][i], b_rows[0][i + 1], b_rows[1][i + 1], b_rows[1][i]]
        b.solid(f'FLOOR_Wood_planks{t}__{under}', [[(p[0], p[1] - 0.012, p[2]) for p in f]], (x, -500, z))
    for s in (-1, 0, 1):
        for p, q in zip(stops, stops[1:]):
            round_bar(b, f'DECO_beams{t}__{under}', o.p((s * (wide / 2 - 0.3), up(p) - 0.24, p)), o.p((s * (wide / 2 - 0.3), up(q) - 0.24, q)), 0.13, 0.13, 6)
    c.calm(x, z, long / 2 + 2.2)


def jump(b, c, x, z, yaw, wide, long, plank='Wood_75654f'):
    """Planks laid up the back of a kicker of earth (see its height in the ground)."""
    o, t = At(b, x, 0, z, yaw), zone(z)
    n = round(long / 0.56)
    height = lambda e: max(c.y(*[o.p((u * wide / 2, 0, e))[k] for k in (0, 2)]) for u in (-1, 0, 1)) + 0.05
    for k in range(n):
        e0, e1 = -long + long * k / n + 0.1, -long + long * (k + 1) / n + 0.1
        ys, j = (height(e0), height(e1)), b.random.uniform(-0.1, 0.1)
        f = [(-wide / 2 + j, ys[0], e0 + 0.02), (-wide / 2 + j, ys[1], e1 - 0.03), (wide / 2 + j, ys[1], e1 - 0.03), (wide / 2 + j, ys[0], e0 + 0.02)]
        g = [(u[0], u[1] - 0.10, u[2]) for u in f]
        shade = plank if k % 5 != 2 else 'Wood_6e5c44'
        o.solid(f'DECO_planks{t}__{shade}', [f] + [[f[i], f[(i + 1) % 4], g[(i + 1) % 4], g[i]] for i in range(4)])
        w = [o.p((u, h - 0.012, e)) for u, h, e in ((-wide / 2, ys[0], e0), (-wide / 2, ys[1], e1), (wide / 2, ys[1], e1), (wide / 2, ys[0], e0))]
        b.solid(f'FLOOR_Wood_kicker{t}__Wood_4d3f30', [w], (x, -500, z))
    for u in (-1, 1):
        for p, q in ((-long + 0.2, -long * 0.5), (-long * 0.5, 0.0)):
            round_bar_at(o, f'DECO_beams{t}__Wood_4d3f30', (u * (wide / 2 - 0.25), height(p) - 0.2, p), (u * (wide / 2 - 0.25), height(q) - 0.2, q), 0.13, 0.13, 6)
    for e in range(3):
        m = o.p((0, 0, -long + 0.1 + e * long / 2))
        c.calm(m[0], m[2], wide / 2 + 1.5)


def border(b, c, style, level=0.5, step=3.1, wall=1.7):
    """Pieces all along the course's edge: style(x, z, s, island, k, d2) gives a function (o, w, t) that draws one, in its own axes (x along, z outwards), or None."""
    for n, loop in enumerate(c.borders(level, step)):
        mid = [((p[0] + q[0]) / 2, (p[1] + q[1]) / 2) for p, q in zip(loop, loop[1:] + loop[:1])]
        q = c.ask([m[0] for m in mid], [m[1] for m in mid])
        for k, ((x, z), p, r) in enumerate(zip(mid, loop, loop[1:] + loop[:1])):
            yaw, w = math.degrees(math.atan2(-(r[1] - p[1]), r[0] - p[0])), math.dist(p, r)
            a = math.radians(yaw)
            if c.d(x + 1.5 * math.sin(a), z + 1.5 * math.cos(a)) < c.d(x - 1.5 * math.sin(a), z - 1.5 * math.cos(a)):
                yaw += 180
            draw = style(x, z, float(q.s[k]), n > 0, k, yaw)
            if draw:
                draw(At(b, x, c.y(x, z), z, yaw), w, zone(z))
    for loop in c.borders(wall, 7.0):
        for x, z, yaw, w in bars(loop + loop[:1]):
            b.box('COL_shut__none', x, c.y(x, z) - 3, z, w + 0.5, 15, 0.5, yaw)


def signs(b, c, every=34.0, level=0.9):
    for loop in c.borders(level, every):
        for p in loop:
            s = c.ask([p[0]], [p[1]])
            if 30 < s.s[0] < c.end + 4:
                # it looks back at who comes
                sign(b, c, p[0], p[1], float(s.yaw[0]) + b.random.uniform(-12, 12))


def strewn(b, c, kinds, every=27.0, keep=()):
    """Things to steer round in the wide stretches, now left and now right of the middle: kinds are (radius, draw(x, z, yaw)); mines keep off them."""
    s, k, rnd = c.start + 24, 0, b.random
    while s < c.end - 12:
        half = c.half(s)
        r, draw = kinds[k % len(kinds)]
        x, z, yaw = c.at(s, (1 if k % 2 else -1) * half * rnd.uniform(0.22, 0.42))
        if half > r + 8 and not any(math.hypot(x - p[0], z - p[1]) < p[2] + r for p in list(keep) + [(q[0], q[1], q[2] + 8) for q in c.blocked] + c.quiet):
            draw(x, z, yaw + rnd.uniform(-25, 25))
            c.solid(x, z, r)
            k += 1
        s += every * rnd.uniform(0.8, 1.2)


def trio(b, c, size=1.5, colour='Rust_5c4a41'):
    """Three hedgehogs close together."""
    def draw(x, z, yaw):
        for a, e in ((-1.0, -0.5), (1.1, -0.3), (0.1, 1.2)):
            q = At(b, x, 0, z, yaw).p((a, 0, e))
            hedgehog(b, q[0], c.y(q[0], q[2]), q[2], size, yaw + a * 50, colour)
    return 2.2, draw


def nest(b, c, colour='Fabric_82796a', other='Fabric_756d60'):
    """A half ring of sandbags nobody lies behind any more."""
    def draw(x, z, yaw):
        for a in (-62, 0, 62):
            q = At(b, x, 0, z, yaw + a).p((0, 0, -1.7))
            o = At(b, q[0], c.y(q[0], q[2]), q[2], yaw + a)
            bags(b, o, 1.95, zone(z), 4, colour, other, True)
            box(o, 'COL_nest__none', 0, -0.3, 0, 1.95, 1.25, 0.6)
    return 2.3, draw


def boulders(b, c, part, low=1.0, high=1.7):
    def draw(x, z, yaw):
        for a, e, k in ((-0.9, 0, 1), (1.0, 0.5, 0.8), (0.3, -1.1, 0.55)):
            q = At(b, x, 0, z, yaw).p((a, 0, e))
            r = b.random.uniform(low, high) * k
            stone(b, f'SOLID_boulders{zone(z)}__{part}', q[0], c.y(q[0], q[2]) + r * 0.25, q[2], r, 0.85)
    return 2.5, draw


def stub(b, c, part, high=2.4):
    """A corner of a wall that still stands: its crown broken stone by stone, a window's edge, what fell lying round it."""
    def draw(x, z, yaw):
        from MineMarks import standing
        rnd, t = b.random, zone(z)
        y, k = c.y(x, z), rnd.uniform(0, 6)
        long = At(b, x, y, z, yaw)
        standing(long, f'SOLID_stub{t}__{part}', 3.3, 0.46, lambda u: max(0.35, high * (0.62 - u * 0.30) + 0.22 * math.sin(u * 4.1 + k)), (), 0.3, -0.7, rnd)
        standing(At(b, *long.p((-1.42, 0, 0.62)), yaw + 90), f'SOLID_stub{t}__{part}', 2.2, 0.46, lambda u: max(0.3, high * (0.66 + u * 0.36) + 0.16 * math.sin(u * 5.3 + k)), (), 0.3, 0, rnd)
        for i in range(16):
            q = long.p((rnd.uniform(-2.0, 2.0), 0, rnd.uniform(-1.9, 1.7)))
            o = At(b, q[0], c.y(q[0], q[2]), q[2], rnd.uniform(0, 180))
            box(o, f'DECO_rubble{t}__{part}', 0, -0.05, 0, rnd.uniform(0.24, 0.5), rnd.uniform(0.14, 0.3), rnd.uniform(0.18, 0.3), 0, rnd.uniform(0.02, 0.14))
    return 2.3, draw


def shell_holes(c, rnd, count, inside=(2.4, 3.8, 0.45), outside=(2.5, 6.5, 1.5), reach=46, keep=()):
    """Old holes: shallow on the course, deep beside it. (x, z, r, deep, seed)"""
    out = []
    for _ in range(count * 30):
        if len(out) >= count:
            break
        s = rnd.uniform(8, c.long - 8)
        x, z, _ = c.at(s, rnd.uniform(-1, 1) * reach)
        q = c.ask([x], [z])
        d = float(q.d[0])
        on = d < 1
        r = rnd.uniform(*(inside if on else outside)[:2])
        if on and (d > -r * 0.7 or not c.start + 8 < q.s[0] < c.end - 8) or not on and d < r * 0.9 or any(math.hypot(x - h[0], z - h[1]) < (r + h[2]) * 0.85 for h in out) \
                or any(math.hypot(x - k[0], z - k[1]) < k[2] + r for k in keep):
            continue
        out.append((x, z, r, inside[2] * rnd.uniform(0.7, 1.2) if on else r * rnd.uniform(0.24, 0.34), rnd.uniform(0, 6)))
    return out


def dug(X, Z, holes):
    """What the holes change in the height, and how near their bottoms a place is (0..1)."""
    H, W = np.zeros(np.shape(X)), np.zeros(np.shape(X))
    for x, z, r, deep, seed in holes:
        near = np.hypot(X - x, Z - z) < r * 1.9
        if near.any():
            h, w = bowl(X[near], Z[near], x, z, r, deep, 0.16, seed)
            H[near] += h
            W[near] = np.maximum(W[near], w * min(1, deep))
    return H, W


# --- no man's land ------------------------------------------------------------------------------------------------------------------

def tank(b, x, y, z, yaw, tilt=0.0):
    """A rhomboid tank of the first war, sunk and left: two track frames, the hull between them, a gun box on either side."""
    o, t = At(b, x, y, z, yaw), zone(z)
    body, dark, plate = 'Rust_6a5a48', 'Metal_3d3a35', 'Metal_57524a'
    up = lambda e, h: h + e * math.tan(math.radians(tilt))
    prof = [(-4.1, 0.9), (-3.0, 0.0), (2.0, 0.0), (3.9, 1.3), (4.1, 2.1), (3.2, 2.6), (-2.9, 2.35), (-4.1, 1.7)]
    for s in (-1, 1):
        for part, grow, a, c in ((f'SOLID_tank{t}__{body}', 0.0, 0.86, 1.5), (f'SOLID_tank{t}__{dark}', 0.1, 0.98, 1.38)):
            A, B = [[(s * k, up(e * (1 + grow / 4), h * (1 + grow / 2) - grow * 0.5), e * (1 + grow / 4)) for e, h in prof] for k in (a, c)]
            n = len(prof)
            o.solid(part, [A, B] + [[A[i], A[(i + 1) % n], B[(i + 1) % n], B[i]] for i in range(n)])
        for i in range(13):
            e = -3.2 + i * 0.5
            f = 2.42 + (e + 2.9) / 6.1 * 0.25
            box(o, f'DECO_tank{t}__{plate}', s * 1.18, up(e, f + 0.03), e, 0.5, 0.09, 0.26, bottom=True)
        box(o, f'SOLID_tank{t}__{body}', s * 1.75, up(-0.2, 0.75), -0.2, 0.75, 1.15, 2.3, bottom=True)
        round_bar_at(o, f'DECO_tank{t}__{dark}', (s * 1.95, up(0.8, 1.35), 0.8), (s * 2.1, up(2.3, 1.4), 2.3), 0.11, 0.09, 8)
    box(o, f'SOLID_tank{t}__{body}', 0, up(0, 0.45), 0, 1.75, 1.95, 6.2, bottom=True)
    box(o, f'SOLID_tank{t}__{body}', 0, up(1.9, 2.3), 1.9, 1.5, 0.75, 1.3, bottom=True)
    for s in (-0.4, 0.4):
        box(o, f'DECO_tank{t}__Void_14130f', s, up(2.56, 2.65), 2.56, 0.4, 0.14, 0.04, bottom=True)


def church(b, c, x, z, yaw):
    y, body, trim = c.y(x, z), 'Stone_918b82_runs', 'Plaster_a8a298'
    ruin(b, x, y, z, 10, 20, 7.0, yaw, body, 3, trim, thick=0.8, low=0.35)
    o, t = At(b, x, y, z, yaw), zone(z)
    for k, h in enumerate((9.0, 15.5, 12.5, 17.0)):
        a, e = (k % 2) * 2 - 1, (k // 2) * 2 - 1
        box(o, f'SOLID_tower{t}__{body}', a * 2.1, -0.5, -12.6 + e * 2.1, 1.7, h, 1.7, taper=0.02)
    for a, e, turn, h in ((0, -14.9, 0, 8), (-2.3, -12.6, 90, 11), (2.3, -12.6, 90, 14), (0, -10.3, 0, 12.5)):
        box(o, f'SOLID_tower{t}__{body}', a, 3.6, e, 2.8, h - 3.6, 0.7, turn, bottom=True)
    for up in (5.2, 9.6):
        for s in (-1, 1):
            box(o, f'DECO_tower{t}__{trim}', s * 2.1, up, -14.75, 1.95, 0.3, 1.95, bottom=True)
    box(o, f'DECO_tower{t}__Void_1b1815', 2.66, 9.9, -12.6, 0.1, 2.6, 1.1, bottom=True)
    for i in range(26):
        stone(b, f'DECO_rubble{t}__{body}', *o.p((b.random.uniform(-7, 7), 0.0, b.random.uniform(-18, 11))), b.random.uniform(0.3, 0.85), 0.7, i, 6)


def front(b):
    """A muddy no man's land at dawn: out over the home trench, by the great mine crater or round the farm, past a dead tank, over the far trench, into what is left of a village."""
    c = Course('mine_front', (-96, -208), (6, 13), [(-34, -183, 17), (-34, -150, 17), (-30, -122, 14), (-6, -96, 15), (26, -78, 17), (54, -58, 14), (76, -26, 11), (68, 4, 10.5), (78, 34, 11), (58, 62, 12),
                                                    (24, 68, 16), (-8, 82, 13), (-26, 104, 11), (-24, 130, 15), (-10, 156, 17), (-8, 184, 17)], seed=3)
    c.branch([(26, -78, 9), (16, -44, 8.5), (2, -12, 7.5), (-4, 20, 8), (4, 48, 8.5), (24, 66, 10)])
    L = c.long
    home = [(-120, -128), (-96, -122), (-84, -130), (-66, -122), (-50, -131), (-34, -124), (-18, -133), (-2, -126), (16, -134), (34, -127), (56, -136), (80, -128), (120, -134)]
    far = [(-120, 112), (-92, 118), (-74, 111), (-56, 119), (-40, 112), (-24, 119), (-8, 112), (10, 120), (30, 113), (52, 121), (78, 113), (120, 118)]
    c.mined(0, 0, L, 0.30)
    s = c.near
    c.mined(0, s(26, -78), s(24, 66), 0.20)
    c.mined(0, s(-8, 82), s(-24, 108), 0.36)
    c.mined(1, 0, L, 0.44)
    c.mined(0, s(-6, -96), s(26, -78), 0.36)
    big = (30, 2, 17)
    kx, kz, kyaw = c.at(s(-8, 84) - 16, 0)
    import MineMarks as M
    houses = [(44, 30, 9), (37, 44, 7), (-44, 176, 9), (-48, 150, 8), (24, 178, 9), (28, 156, 8), (42, 168, 15), (46, 92, 6), (-58, 30, 6)]
    marks = M.plan(c, [(M.gun, 3.6, 0), (M.nave_wall, 5.6, 0), (M.parapet, 5.6, 0), (M.biplane, 5.6, 0), (M.barn, 6.0, 0), (M.wagons, 4.2, 0), (M.mill, 5.0, 0), (M.chimney, 5.4, 0),
                       (M.dugout, 5.0, 1), (M.gun, 3.6, 1), (M.chimney, 5.0, 1)], 34, 52, houses + [big], (home, far))
    pads = [(x, z, r) for _, x, z, _, r in marks] + houses + [(big[0], big[1], 16)]
    mounds = [(x, z) for draw, x, z, _, _ in marks if draw is M.dugout]
    lanes = [[(float(p[0]), float(p[1])) for p in w[::6]] for w in c.ways]
    holes = shell_holes(c, b.random, 100, keep=[big, (kx, kz, 10)] + [(x, z, r) for _, x, z, _, r in marks])

    def height(X, Z, q):
        d, live = q.d, ease(30, 52, q.s) * (1 - ease(c.end - 6, c.end + 8, q.s))
        H = 2.6 * rough(X, Z, 95, 1) + 1.0 * live * rough(X, Z, 34, 31) + (0.55 * rough(X, Z, 21, 2) + 0.20 * rough(X, Z, 7.5, 4) + 0.07 * wave(X, Z, 2.6, 5)) * (0.15 + 0.85 * np.maximum(live, ease(0, 3, d)))
        H += 0.95 * ease(-0.4, 2.6, d) * (0.8 + 0.5 * rough(X, Z, 9, 6)) + 2.2 * ease(6, 50, d) * (0.5 + 0.8 * rough(X, Z, 46, 8))
        H += 24 * ease(70, 330, d) * (0.55 + 0.8 * rough(X, Z, 190, 9))
        H += M.banks(X, Z, d, pads, 41, 27, 8.0) * ease(7, 13, np.minimum(off_path(X, Z, home), off_path(X, Z, far)))
        for x, z in mounds:
            H += 3.0 * (1 - ease(0.35, 1.0, np.hypot(X - x, Z - z) / 5.6)) * ease(0.5, 3, d)
        H += dug(X, Z, holes)[0]
        h, _ = bowl(X, Z, *big, 7.0, 0.1, 1.3)
        H += h * ease(-1, 2.5, d)
        # the trenches: steep and deep beside the course, fallen in where it crosses them
        for path in (home, far):
            e = off_path(X, Z, path)
            fade = 1 - ease(8, 14, d)
            H -= np.where(d > 0.4, 2.0 * (1 - ease(0.85, 1.5, e)) * fade, 1.15 * (1 - ease(0.9, 4.6, e)))
            H += 0.5 * ease(0, 2, d) * fade * np.exp(-((e - 2.8) / 0.9) ** 2)
        return H + kicker(X, Z, kx, kz, kyaw, 6.0, 8.5, 1.25) * (1 - ease(-2, 0, d))

    def cover(X, Z, q):
        bottom = dug(X, Z, holes)[1]
        trench = np.minimum(off_path(X, Z, home), off_path(X, Z, far))
        # driven to a paler paste down the middle, dark and wet to both sides
        off = np.minimum.reduce([off_path(X, Z, l) for l in lanes]) + 2.0 * rough(X, Z, 14, 33)
        track = (1 - ease(4.0, 7.5, off)) * ease(-1, 3, -q.d + 1)
        churned = 0.26 + 0.74 * track - 0.06 * ease(1, 16, q.d) + 0.5 * bottom + 0.4 * (1 - ease(1, 5, trench))
        water = np.maximum(np.where(q.d > 0, ease(0.45, 0.8, bottom), 0.75 * ease(0.34, 0.5, bottom)), 0.36 * (1 - ease(0.5, 2.4, trench)))
        water = np.maximum(water * (1 - 0.5 * track), 0.43 + 0.30 * rough(X, Z, 11, 12) - 0.3 * ease(0, 2, q.d) - 0.30 * track)
        return churned, 0.16 + 0.25 * rough(X, Z, 17, 11), water

    c.ground(M.levelled(c, height, marks), cover)
    bags3 = lambda o, w, t: bags(b, o, w, t)
    low = lambda o, w, t: bags(b, o, w, t, 2)
    coil = lambda o, w, t: barbed(b, o, w, t)
    plank = lambda o, w, t: boards(b, o, w, t)

    def style(x, z, s, island, k, yaw):
        if s < c.start + 2 or s > c.end + 4:
            return bags3
        if min(off_path(np.array([x]), np.array([z]), p)[0] for p in (home, far)) < 2.2:
            return None
        part = int(s // 27 + (3 if island else 0) + (x > c.at(s)[0]) * 2) % 5
        return plank if part == 2 else low if part == 4 else coil
    border(b, c, style)
    signs(b, c)
    for path, ends in ((home, (-34, 9)), (far, (-24, 9))):
        for i, (p, q) in enumerate(zip(path, path[1:])):
            n = max(1, round(math.dist(p, q) / 2.6))
            yaw = math.degrees(math.atan2(-(q[1] - p[1]), q[0] - p[0]))
            for k in range(n):
                f = (k + 0.5) / n
                x, z = p[0] + (q[0] - p[0]) * f, p[1] + (q[1] - p[1]) * f
                if not 0.6 < c.d(x, z) < 7:
                    continue
                y = c.y(x, z)
                for turn in (0, 180):
                    o = At(b, x, y, z, yaw + turn)
                    o = At(b, *o.p((0, 0, 1.12)), yaw + turn)
                    boards(b, o, math.dist(p, q) / n, zone(z), 1.8)
                    if c.d(x, z) > 2.5:
                        bags(b, At(b, *o.p((0, 2.05, 0.5)), yaw + turn), math.dist(p, q) / n, zone(z), 2)
                b.box(f'DECO_planks{zone(z)}__Wood_75654f', x, y + 0.06, z, math.dist(p, q) / n * 0.97, 0.08, 1.0, yaw)
    for path, where in ((home, ((-40, 0), (-25, 0))), (far, ((-31, 0), (-17, 0)))):
        for x, _ in where:
            p, q = next((p, q) for p, q in zip(path, path[1:]) if p[0] <= x < q[0])
            z = p[1] + (q[1] - p[1]) * (x - p[0]) / (q[0] - p[0])
            bridge(b, c, x, z, c.at(c.near(x, z))[2], 10.5, 4.6)
    jump(b, c, kx, kz, kyaw, 5.4, 8.5)
    # the tank in the narrows, others far off; a gun that never got away
    for s, side, turn, tilt in ((c.near(-26, 104) - 1, -5.5, 24, -7),):
        x, z, yaw = c.at(s, side)
        tank(b, x, c.y(x, z) - 0.35, z, yaw + turn, tilt)
        c.solid(x, z, 3.2)
    strewn(b, c, [trio(b, c), nest(b, c), stub(b, c, 'Brick_6b5046_runs')], keep=[(kx, kz, 15)])
    tank(b, 46, c.y(46, 92) - 0.4, 92, 200, 9)
    tank(b, -58, c.y(-58, 30) - 0.5, 30, 320, -5)
    b.water(c.y(big[0], big[1]) + 3.0, 0, name='crater', poly=[(big[0] + 15 * math.cos(a * 0.35), big[1] + 15 * math.sin(a * 0.35)) for a in range(18)])
    # the farm on the island, the village at the end
    for x, z, w, d, h, yaw, k in ((44, 30, 11, 7.5, 5.6, 20, 1), (37, 44, 8, 6, 3.8, 70, 2), (-44, 176, 10, 8, 6.2, 8, 4), (-48, 150, 9, 8, 5.2, 95, 5), (24, 178, 11, 8, 6.4, -8, 6), (28, 156, 8, 9, 4.6, 12, 7),
                                  (-22, 206, 12, 8, 6.5, 4, 8), (8, 208, 9, 8, 5.4, -3, 9), (46, 196, 10, 9, 6, 30, 10), (-62, 196, 11, 9, 5, 60, 11)):
        if c.d(x, z) > 2:
            ruin(b, x, c.y(x, z), z, w, d, h, yaw, ('Brick_75584b_runs', 'Plaster_9c958a_runs', 'Brick_6b5046_runs')[k % 3], k, 'Plaster_aaa499')
    church(b, c, 42, 168, 186)
    M.stand(b, c, marks)
    rnd = b.random
    for i in range(400):
        s, side = rnd.uniform(0, L), rnd.choice((-1, 1)) * rnd.uniform(14, 120)
        x, z, _ = c.at(s, side)
        d = c.d(x, z)
        if d > 3 and not any(math.hypot(x - p[0], z - p[1]) < p[2] for p in pads) and math.hypot(x - big[0], z - big[1]) > 19 and (rough(x, z, 45, 21) > 0.05) and i % 3 == 0:
            dead_tree(b, x, c.y(x, z), z, rnd.uniform(3.0, 8.5), i)
    for x, z in ((46, -84), (-2, -70), (40, 60), (-36, 82), (62, -46), (-22, -84), (14, 84), (4, 128), (54, 6)):
        if c.d(x, z) > 1:
            for k in range(3):
                hedgehog(b, x + k * 2.6, c.y(x + k * 2.6, z + k), z + k * 1.1, 1.5, k * 40 + x, solid=False)
    b.air = dict(style='GoldenHour', sun=[15, 62, 0], sunColour='FFD3A6', sunPower=1.5, fog='B5A899', haze=0.0042, sky='6F87A8', above='8D93A6', side='C0A184', under='4E4439', reach=700)
    b.water_look = dict(shallow='5A5A44', deep='2E2E24', clarity=0.9, ripple=0.06, foam=0.05)
    c.finish(b, dict(_BaseColor='514a39', _Under='786c5b', _Deep='383029', _Stone='7b7468', _Pool='2f2920', _CrustSet=0, _UnderSet=1, _StoneSet=4, _Clods=0.5, _Damp=0.6, _Steep=0.15), surface='Dirt', dust='7d6a50', trail='2a1f15')


# --- what the next three share ------------------------------------------------------------------------------------------------------

def sunk(X, Z, path, half, bank, deep, ends=34):
    """A bed cut along a line, its ends running out into the ground."""
    e = off_path(X, Z, path)
    out = ease(6, ends, np.minimum(np.hypot(X - path[0][0], Z - path[0][1]), np.hypot(X - path[-1][0], Z - path[-1][1])))
    return -deep * out * (1 - ease(half, half + bank, e))


def stones(b, o, w, t, part, low=0.35, high=0.8):
    n = max(1, round(w / 1.25))
    for i in range(n):
        r = b.random.uniform(low, high)
        q = o.p(((i + 0.5) * w / n - w / 2, 0, b.random.uniform(-0.2, 0.5)))
        stone(b, f'DECO_stones{t}__{part}', q[0], q[1] + r * 0.25, q[2], r)


def battered(b, c, p, q, high, thick, part, t, gaps=(), step=3.0, seed=0, teeth=True):
    """A thick wall of mud or stone between two places, its crown eaten by weather; gaps: (from, to) metres along it."""
    long = math.dist(p, q)
    yaw, n = math.degrees(math.atan2(-(q[1] - p[1]), q[0] - p[0])), max(1, round(long / step))
    for i in range(n):
        m = (i + 0.5) * long / n
        near = min([abs(m - g[0]) for g in gaps] + [abs(m - g[1]) for g in gaps] + [99])
        if any(a < m < e for a, e in gaps):
            continue
        h = high * (1 - 0.13 * abs(math.sin(i * 1.3 + seed)) - 0.55 * max(0, 1 - near / 7.0) * abs(math.sin(i + seed + 1)))
        x, z = p[0] + (q[0] - p[0]) * m / long, p[1] + (q[1] - p[1]) * m / long
        y = c.y(x, z) - 1.0
        b.box(f'SOLID_wall{t}__{part}', x, y, z, long / n + 0.06, h + 1.0, thick, yaw, 0.0)
        b.box(f'SOLID_wall{t}__{part}', x, y, z, long / n + 0.06, 2.1, thick + 0.8, yaw, 0.03)
        if teeth and near > 6 and i % 4 != 3:
            b.box(f'DECO_wallteeth{t}__{part}', x, y + h + 0.95, z, long / n * 0.5, 0.8, thick * 0.9, yaw, 0.08)


def hut(b, x, y, z, w, d, high, yaw, body, beams=None, dark='Void_1b1612', flat=True):
    """A plain house: thick walls, deep door and windows, a flat roof with its parapet and the beams that carry it."""
    o, t = At(b, x, y, z, yaw), zone(z)
    box(o, f'SOLID_hut{t}__{body}', 0, -1.2, 0, w, high + 1.2, d, taper=0.02)
    box(o, f'DECO_hut{t}__{dark}', -w * 0.18, 0, -d / 2 + 0.02, 1.1, 2.1, 0.2)
    for k in (0.12, 0.33):
        box(o, f'DECO_hut{t}__{dark}', w * k, 1.3, -d / 2 + 0.02, 0.7, 0.9, 0.2)
    for e in (-1, 1):
        box(o, f'DECO_hut{t}__{dark}', e * (w / 2 - 0.02), 1.3, d * 0.1, 0.2, 0.9, 0.8)
    if flat:
        for e, turn, long in ((-1, 0, w), (1, 0, w), (-1, 90, d), (1, 90, d)):
            p = (0, e * (d / 2 - 0.2)) if turn == 0 else (e * (w / 2 - 0.2), 0)
            box(o, f'DECO_hut{t}__{body}', p[0], high - 0.02, p[1], long * 0.96, 0.45, 0.4, turn)
        if beams:
            for i in range(int(w / 1.3)):
                a = -w / 2 + 0.7 + i * 1.3
                round_bar_at(o, f'DECO_hutbeams{t}__{beams}', (a, high - 0.35, -d / 2 - 0.55), (a, high - 0.35, -d / 2 + 0.4), 0.1, 0.1, 6)


def gable(b, x, y, z, w, d, high, yaw, body, roof, up=0.62, dark='Void_1b1612', snow=None):
    """A house under a pitched roof with eaves; snow: its colour on the roof."""
    hut(b, x, y, z, w, d, high, yaw, body, flat=False)
    o, t, r = At(b, x, y, z, yaw), zone(z), w / 2 * up
    for e in (-1, 1):
        o.solid(f'SOLID_hut{t}__{body}', [[(-w / 2, high, e * d / 2 * 0.98), (w / 2, high, e * d / 2 * 0.98), (0, high + r, e * d / 2 * 0.98)], [(-w / 2, high, e * d / 2 * 0.9), (w / 2, high, e * d / 2 * 0.9), (0, high + r, e * d / 2 * 0.9)]])
    for e in (-1, 1):
        out = w / 2 + 0.6
        for part, lift, thick, grow in ((roof, 0.1, 0.16, 0.5),) + (((snow, 0.3, 0.26, 0.42),) if snow else ()):
            panel(o, f'DECO_roof{t}__{part}', [(0, high + r + lift, -d / 2 - grow), (0, high + r + lift, d / 2 + grow), (e * out, high + r - out * up + lift, d / 2 + grow), (e * out, high + r - out * up + lift, -d / 2 - grow)], thick)
    box(o, f'DECO_hut{t}__{body}', w * 0.22, high, d * 0.15, 0.8, r + 0.9, 0.8)


def grove(b, c, prefabs, count, where, gap, scale, lo=3.0, hi=90.0, sink=0.1):
    for x, z in sown(c, b.random, count, where, gap, lo, hi):
        b.prop(b.random.choice(prefabs), x, c.y(x, z) - sink, z, scale=b.random.uniform(*scale))


# --- the desert fort ----------------------------------------------------------------------------------------------------------------

def fort(b):
    """A mud-brick fort in the sand: through its gate, its yard and the breach behind, or round it down the dry river bed; palms and a village at the end."""
    bed = [(-20, -84), (-58, -62), (-78, -28), (-70, 8), (-80, 44), (-56, 74), (-18, 88)]
    c = Course('mine_fort', (-112, -208), (7, 13), [(36, -184, 17), (36, -150, 17), (28, -122, 14), (4, -100, 14), (-20, -84, 15), (-58, -62, 11), (-78, -28, 10), (-70, 8, 10.5), (-80, 44, 10.5), (-56, 74, 12),
                                                    (-18, 88, 16), (18, 98, 13), (46, 118, 11), (46, 146, 15), (32, 188, 17)], seed=5)
    c.branch([(-20, -84, 9), (4, -58, 8.5), (20, -26, 7.6), (22, 6, 12.5), (16, 36, 7.6), (-2, 64, 8.5), (-18, 88, 10)])
    s = c.near
    c.mined(0, 0, c.long, 0.30)
    c.mined(0, s(-20, -84), s(-18, 88), 0.20)
    c.mined(0, s(18, 98), s(46, 130), 0.38)
    c.mined(1, 0, c.long, 0.42)
    yard = (22, 6)
    holes = shell_holes(c, b.random, 46, (2.2, 3.4, 0.40), (2.5, 5.0, 1.1), keep=[(22, 6, 34)])
    kx, kz, kyaw = c.at(s(18, 98) - 4, 0)
    pool = (-2, 158, 15)

    def height(X, Z, q):
        d = q.d
        inside = 1 - ease(20, 30, np.maximum(np.abs(X - yard[0]), np.abs(Z - yard[1]) * 0.8))
        H = 2.4 * rough(X, Z, 80, 1) + 1.1 * ease(25, 60, q.s) * rough(X, Z, 36, 31) + (0.38 * rough(X, Z, 18, 2) + 0.09 * rough(X, Z, 6, 4)) * (0.3 + 0.7 * ease(25, 50, q.s))
        # dunes: long backs across the wind, steep to one side
        u = (X * 0.86 + Z * 0.51 + 14 * wave(X, Z, 70, 13)) / 46
        f = u - np.floor(u)
        H += (np.where(f < 0.7, ease(0, 0.7, f), 1 - ease(0.7, 1, f)) * 4.6 - 0.6) * ease(4, 42, d) * (0.45 + 0.55 * rough(X, Z, 90, 14)) * (1 - inside)
        H += 0.8 * ease(0, 3, d) * (1 - inside) * (0.7 + 0.5 * rough(X, Z, 8, 6))
        H = H * (1 - inside) + inside * (1.6 + 0.10 * rough(X, Z, 9, 3))
        H += sunk(X, Z, bed, 10.5, 5.0, 3.6) + dug(X, Z, holes)[0]
        # flat-topped hills a way off
        m = rough(X, Z, 210, 19)
        H += (34 * ease(0.10, 0.17, m) + 16 * ease(0.26, 0.31, m)) * ease(110, 190, d)
        H -= 2.2 * (1 - ease(pool[2] * 0.5, pool[2] * 1.3, np.hypot(X - pool[0], Z - pool[1]))) * ease(0, 3, d)
        return H + kicker(X, Z, kx, kz, kyaw, 6.0, 8.5, 1.25) * (1 - ease(-2, 0, d))

    def cover(X, Z, q):
        bottom = dug(X, Z, holes)[1]
        near = off_path(X, Z, bed)
        floor = (1 - ease(6, 12, near)) * ease(10, 34, np.minimum(np.hypot(X + 20, Z + 84), np.hypot(X + 18, Z - 88)))
        churned = 0.40 - 0.34 * ease(0, 10, q.d) + 0.6 * bottom + 0.16 * floor
        churned = np.where(np.maximum(np.abs(X - yard[0]), np.abs(Z - yard[1]) * 0.8) < 22, 0.56, churned)
        return churned, 0.10 + 0.30 * rough(X, Z, 19, 11) + 0.34 * floor, np.zeros(np.shape(X))

    c.ground(height, cover)
    mud, mud2, rock, wood = 'Plaster_ab8d6c_runs', 'Plaster_bda184_runs', 'Strata_a08667', 'Wood_6f5236'

    def style(x, z, s, island, k, yaw):
        if s < c.start + 2 or s > c.end + 4:
            return lambda o, w, t: bags(b, o, w, t, 3, 'Fabric_a4957a', 'Fabric_96876d')
        if abs(x - yard[0]) < 24 and abs(z - yard[1]) < 31:
            return lambda o, w, t: bags(b, o, w, t, 2, 'Fabric_a4957a', 'Fabric_96876d')
        if off_path(np.array([x]), np.array([z]), bed)[0] < 16 and -60 < z < 66:
            return lambda o, w, t: stones(b, o, w, t, rock)
        part = int(s // 24 + (3 if island else 0) + (x > c.at(s)[0]) * 2) % 3
        return (lambda o, w, t: stones(b, o, w, t, rock)) if part == 1 else lambda o, w, t: barbed(b, o, w, t, 'Rust_7d5e42', 'Wood_6f5236')
    border(b, c, style)
    signs(b, c)
    # the fort: four walls, a tower on each corner, gate towers, rooms against the walls, the breach
    x0, x1, z0, z1 = yard[0] - 23, yard[0] + 23, yard[1] - 30, yard[1] + 29
    def along(z):
        w = c.ways[1]
        return float(w[np.argmin(np.abs(w[:, 1] - z)), 0])
    g, h = along(z0), along(z1)
    battered(b, c, (x0, z0), (x1, z0), 7.2, 1.9, mud, zone(z0), [(g - x0 - 9.5, g - x0 + 9.5)], seed=1)
    battered(b, c, (x0, z1), (x1, z1), 6.6, 1.9, mud, zone(z1), [(h - x0 - 10.5, h - x0 + 10.5)], seed=3)
    for x, k in ((x0, 5), (x1, 7)):
        for a, e in ((z0, yard[1]), (yard[1], z1)):
            battered(b, c, (x, a), (x, e), 7.0, 1.9, mud, zone((a + e) / 2), seed=k + a)
    for x, z, high in ((x0, z0, 10.5), (x1, z0, 11.5), (x0, z1, 8.0), (x1, z1, 10.0), (g - 11.5, z0, 9.6), (g + 11.5, z0, 8.6)):
        y, t = c.y(x, z) - 1.2, zone(z)
        b.box(f'SOLID_fort{t}__{mud}', x, y, z, 6.0, high + 1.2, 6.0, 0, 0.07)
        b.box(f'DECO_fort{t}__{mud2}', x, y + high + 1.1, z, 5.7, 0.3, 5.7, 0)
        for i in range(8):
            a, e = ((-1, -1), (0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0))[i]
            if (i + int(x)) % 7 != 2:
                b.box(f'DECO_fort{t}__{mud}', x + a * 2.1, y + high + 1.35, z + e * 2.1, 1.25, 0.95, 1.25, 0, 0.1)
        for a, e, turn in ((0, -1, 0), (1, 0, 90), (-1, 0, 90), (0, 1, 0)):
            b.box(f'DECO_fort{t}__Void_1b1612', x + a * 2.68, y + high * 0.62, z + e * 2.68, 0.35, 1.5, 0.3, turn)
            for i in (-1, 0, 1):
                p = (x + a * 2.5 + (i * 1.3 if a == 0 else 0), y + high * 0.9, z + e * 2.5 + (i * 1.3 if e == 0 else 0))
                round_bar(b, f'DECO_fortbeams{t}__{wood}', p, (p[0] + a * 0.9, p[1], p[2] + e * 0.9), 0.1, 0.1, 5)
    for x, z, w, d, high, yaw in ((x0 + 4.2, yard[1] - 12, 11, 5.5, 3.6, 270), (x0 + 4.2, yard[1] + 9, 14, 5.5, 4.4, 270), (x1 - 4.0, yard[1] - 9, 15, 5.2, 4.0, 90), (x1 - 4.0, yard[1] + 12, 10, 5.2, 3.4, 90)):
        if c.d(x, z) > 2.9:
            hut(b, x, c.y(x, z), z, w, d, high, yaw, mud2, wood)
    for i in range(44):
        q, e = (g, z0) if i % 2 else (h, z1)
        x, z = q + b.random.choice((-1, 1)) * b.random.uniform(8.6, 13), e + b.random.uniform(-4, 4)
        if c.d(x, z) > 0.8:
            stone(b, f'DECO_rubble{zone(z)}__{mud}', x, c.y(x, z) + 0.1, z, b.random.uniform(0.35, 0.9), 0.8, i, 6)
    jump(b, c, kx, kz, kyaw, 5.4, 8.5, 'Wood_8b7557')
    # the ways are also marked by what was left: a burnt truck and a tank in the river bed, guns outside the gate
    kit, tk = 'CombatGen/Themes/Military/Kit/', 'Art/Trackside/Prefabs/'
    for at, side, prefab, turn, size in ((s(-76, -18), 5.0, kit + 'Tank2', 28, (3.6, 2.4, 6.5)), (s(-76, 42), -5.5, tk + 'TK_WreckTruck_Solid', 60, None)):
        x, z, yaw = c.at(at, side)
        if size:
            hulk(b, x, c.y(x, z) - 0.25, z, yaw + turn, 5, 'Rust_7d6550')
        else:
            b.prop(prefab, x, c.y(x, z) - 0.15, z, yaw + turn)
        c.solid(x, z, 3.6)
    strewn(b, c, [boulders(b, c, rock), stub(b, c, mud), nest(b, c, 'Fabric_a4957a', 'Fabric_96876d')], keep=[(kx, kz, 15)])
    for x, z, prefab, yaw in ((54, -92, kit + 'Tank1', 200), (-36, -36, kit + 'Tank3', 130), (70, -130, tk + 'TK_TentCamp_Solid', 20), (66, -160, tk + 'TK_Watchtower_Solid', 180), (2, -140, tk + 'TK_SandbagPost_Solid', 90),
                              (74, 96, tk + 'TK_Watchtower_Solid', 260), (66, -40, kit + 'Helicopter', 70)):
        if c.d(x, z) > 4:
            if '/Tank' in prefab:
                hulk(b, x, c.y(x, z) - 0.2, z, yaw, 5)
            else:
                b.prop(prefab, x, c.y(x, z) - 0.1, z, yaw)
    for i, (x, z, w, d, high, yaw) in enumerate(((70, 160, 9, 7, 3.8, 250), (72, 176, 8, 8, 6.2, 262), (62, 206, 10, 7, 4.0, 300), (40, 218, 9, 7, 5.6, 350), (22, 222, 8, 7, 3.6, 5), (4, 212, 9, 8, 4.4, 30), (80, 192, 9, 8, 4.0, 280), (54, 226, 9, 9, 8.5, 320),
                                                 (84, 146, 8, 7, 3.6, 255), (12, 236, 10, 8, 6.4, 10))):
        if c.d(x, z) > 4.5:
            hut(b, x, c.y(x, z) + 0.1, z, w, d, high, yaw, mud2 if i % 2 else 'Plaster_c9b294_runs', wood)
    b.water(c.y(pool[0], pool[1]) + 1.35, 0, name='oasis', poly=[(pool[0] + (13 + 2 * math.sin(a)) * math.cos(a * 0.35), pool[1] + 13 * math.sin(a * 0.35)) for a in range(18)])
    palms = ['Art/Flora/Plants/' + n for n in ('ShorePalm', 'ShorePalmTall', 'ShorePalmShort')]
    grove(b, c, palms, 24, lambda x, z, d: 15 < math.hypot(x - pool[0], z - pool[1]) < 42, 4.5, (0.9, 1.25), 2.5, 60)
    grove(b, c, palms, 8, lambda x, z, d: z > 140 and x > 40, 7, (0.9, 1.2), 3, 40)
    open_ = lambda x, z, d: abs(x - yard[0]) > 27 or abs(z - yard[1]) > 34
    grove(b, c, ['Art/Flora/Plants/' + n for n in ('DryBush', 'DeadScrub')], 12, open_, 9, (0.8, 1.4), 1.5, 24)
    for x, z in sown(c, b.random, 260, open_, 2.0, 1.0, 34):
        tuft(b, x, c.y(x, z), z, b.random.uniform(0.45, 0.9), 'Turf_a3935f')
    for x, z in sown(c, b.random, 46, lambda x, z, d: open_(x, z, d) and rough(x, z, 40, 27) > 0.1, 5, 4, 60):
        r = b.random.uniform(0.7, 2.4)
        stone(b, f'DECO_rocks{zone(z)}__{rock}', x, c.y(x, z) + r * 0.2, z, r, 0.7)
    for x, z in ((60, -112), (-4, -70), (44, 70), (-30, 112)):
        if c.d(x, z) > 1:
            for k in range(3):
                hedgehog(b, x + k * 2.6, c.y(x + k * 2.6, z + k), z + k * 1.1, 1.5, k * 40 + x, solid=False)
    b.air = dict(style='GoldenHour', sun=[32, 118, 0], sunColour='FFEBCF', sunPower=1.7, fog='D9BE95', haze=0.0026, sky='6C9CC8', above='8FA9C2', side='D6BB92', under='7A6242', reach=800)
    b.water_look = dict(shallow='5F8A78', deep='274E4C', clarity=1.4, ripple=0.10, foam=0.05)
    c.finish(b, dict(_BaseColor='c2a67f', _Under='a3835c', _Deep='785b40', _Stone='a08a70', _Pool='4a3a28', _CrustSet=2, _UnderSet=2, _StoneSet=4, _Clods=0.55, _Damp=0.05, _Steep=0.9, _Ripples=0.5), surface='Sand', dust='c9a878', trail='6b5030')


# --- the landing beach --------------------------------------------------------------------------------------------------------------

def craft(b, x, y, z, yaw, t=None):
    """A landing craft run ashore, its ramp down."""
    o, t = At(b, x, y, z, yaw), zone(z)
    grey, dark = 'Metal_6d7a7c_runs', 'Metal_4d585a'
    box(o, f'SOLID_craft{t}__{dark}', 0, -0.6, 0, 4.4, 0.9, 12)
    for e in (-1, 1):
        box(o, f'SOLID_craft{t}__{grey}', e * 2.25, -0.6, 0, 0.35, 3.0, 12.4)
        box(o, f'DECO_craft{t}__{dark}', e * 2.25, 2.4, 0, 0.55, 0.14, 12.4)
        for i in range(6):
            box(o, f'DECO_craft{t}__{dark}', e * 2.47, 0.1, -5 + i * 2, 0.12, 2.2, 0.16)
    box(o, f'SOLID_craft{t}__{grey}', 0, -0.6, -6.0, 4.8, 3.0, 0.4)
    box(o, f'SOLID_craft{t}__{grey}', 0, 0.3, -4.6, 2.4, 2.9, 2.0)
    panel(o, f'DECO_craft{t}__{grey}', [(-2.1, 0.3, 6.2), (2.1, 0.3, 6.2), (2.1, -0.75, 9.4), (-2.1, -0.75, 9.4)], 0.16)
    for i in range(5):
        panel(o, f'DECO_craft{t}__{dark}', [(-1.9, 0.33 - i * 0.2, 6.6 + i * 0.6), (1.9, 0.33 - i * 0.2, 6.6 + i * 0.6), (1.9, 0.31 - i * 0.2, 6.75 + i * 0.6), (-1.9, 0.31 - i * 0.2, 6.75 + i * 0.6)], 0.08)


def beach(b):
    """A landing beach under a grey sky: off the boats, through the obstacles, up the draw between the bunkers or along the sand and up by the dunes, to a farm behind the bluff."""
    c = Course('mine_beach', (-112, -208), (7, 13), [(-40, -184, 17), (-40, -150, 17), (-26, -122, 15), (4, -104, 15), (44, -92, 14), (78, -64, 11.5), (84, -26, 10.5), (66, 8, 10), (74, 42, 10), (52, 72, 12),
                                                     (14, 84, 16), (-22, 92, 13), (-44, 114, 11), (-34, 142, 15), (-12, 164, 17), (-8, 188, 17)], seed=7)
    c.branch([(4, -104, 9), (-12, -72, 8.5), (2, -36, 7.5), (-10, 0, 8), (0, 42, 8), (14, 84, 10)])
    s = c.near
    c.mined(0, 0, c.long, 0.28)
    c.mined(0, s(4, -104), s(14, 84), 0.20)
    c.mined(0, s(-22, 92), s(-40, 122), 0.36)
    c.mined(1, 0, c.long, 0.44)
    wall = -58.0
    kx, kz, kyaw = c.at(s(-26, -122) + 6, 0)
    trench = [(-120, 30), (-92, 24), (-70, 32), (-48, 25), (-28, 33), (-10, 26), (8, 32), (28, 25), (46, 32), (60, 26), (86, 33), (110, 26), (130, 32)]

    import MineMarks as M
    forts = [(-34, 6, 9), (26, 8, 9), (48, 34, 8), (-78, 12, 10), (100, 14, 9)]
    farm = [(26, 176, 10), (30, 200, 9), (-48, 186, 9), (-44, 212, 10), (-8, 224, 11), (60, 190, 9), (-84, 204, 9), (-66, -120, 6), (40, 120, 6)]
    marks = M.plan(c, [(M.aground(3, 9, 24), 6.2, 0), (M.stakes, 6.0, 0), (M.halftrack, 3.8, 0), (M.caisson, 5.6, 0), (M.casemate, 7.0, 0), (M.sea_wall_piece, 5.0, 0), (M.lookout, 5.0, 0), (M.boat, 4.6, 0), (M.casemate, 7.0, 0),
                       (M.aground(-4, -14, 200), 6.2, 1), (M.sea_wall_piece, 4.6, 1), (M.halftrack, 3.6, 1)], 44, 52, forts + farm, ([(-300, wall), (300, wall)], trench))
    pads = [(x, z, r) for _, x, z, _, r in marks] + forts + farm
    holes = shell_holes(c, b.random, 70, (2.2, 3.6, 0.42), (2.5, 5.5, 1.3), keep=[(kx, kz, 10)] + pads)

    def height(X, Z, q):
        d = q.d
        shore = -212 + 14 * wave(X, Z * 0, 120, 4) * ease(0, 40, d)
        sand = np.where(Z < shore, -4.5 * ease(0, 70, shore - Z), 2.3 * ease(0, 130, Z - shore)) + 0.35
        on = sand + 11.5 * ease(-34, 78, Z)
        off = sand + 13.0 * ease(-22, 30, Z) + ease(-50, 0, Z) * (2.4 * rough(X, Z, 34, 5) + 0.9 * rough(X, Z, 11, 6))
        k = ease(-0.5, 9, d)
        H = on * (1 - k) + off * k + 1.0 * ease(25, 60, q.s) * rough(X, Z, 32, 31) + (0.30 * rough(X, Z, 16, 2) + 0.07 * rough(X, Z, 5, 3)) * (0.3 + 0.7 * ease(25, 50, q.s))
        H += 0.55 * ease(0, 2.6, d) * ease(-150, -90, Z)
        # runnels the tide left
        H -= 0.28 * ease(0.15, 0.55, rough(X * 0.35, Z, 13, 9)) * (1 - ease(-120, -90, Z)) * ease(-186, -160, Z)
        # low dunes the wind laid along the lane, higher on the bluff; level at the wall and the trenches
        H += M.banks(X, Z, d, pads, 43, 24, 5.0) * ease(5, 13, np.abs(Z - wall)) * ease(-186, -160, Z) * ease(6, 12, off_path(X, Z, trench))
        H += dug(X, Z, holes)[0]
        e = off_path(X, Z, trench)
        fade = 1 - ease(20, 30, d)
        H -= np.where(d > 0.4, 2.0 * (1 - ease(0.85, 1.5, e)) * fade, 0.9 * (1 - ease(0.9, 4.6, e)))
        H += 12 * ease(150, 420, Z) * (0.6 + 0.8 * rough(X, Z, 170, 15))
        return H + kicker(X, Z, kx, kz, kyaw, 6.0, 8.5, 1.2) * (1 - ease(-2, 0, d))

    def cover(X, Z, q):
        bottom = dug(X, Z, holes)[1]
        wet = 1 - ease(-165, -95, Z + 9 * wave(X, Z, 30, 8))
        green = ease(6, 40, Z)
        churned = 0.30 + 0.55 * bottom + 0.30 * green * (1 - ease(-1, 5, q.d)) + 0.5 * (1 - ease(1, 4, off_path(X, Z, trench)))
        water = np.maximum(0.24 * wet + 0.36 * wet * ease(0.25, 0.6, rough(X * 0.35, Z, 13, 9)), 0.8 * ease(0.4, 0.6, bottom) * (1 - ease(-120, -60, Z)))
        return churned, 0.08 + 0.3 * rough(X, Z, 15, 11) + 0.35 * np.exp(-((Z + 66) / 7.0) ** 2), water * (Z > -400)

    c.ground(M.levelled(c, height, marks), cover)
    conc, sack = 'Concrete_9a968a_runs', ('Fabric_a3977a', 'Fabric_94886c')

    def style(x, z, s, island, k, yaw):
        if s > c.end + 4:
            return lambda o, w, t: bags(b, o, w, t, 3, *sack)
        if s < c.start + 2:
            return None if z < -170 else lambda o, w, t: bags(b, o, w, t, 2, *sack)
        if abs(z - wall) < 2.5 or off_path(np.array([x]), np.array([z]), trench)[0] < 2.2:
            return None
        if z < wall:
            return (lambda o, w, t: hedgehog(b, *o.p((0, 0, 0.9)), 1.5, yaw + k * 37)) if k % 2 == 0 else (lambda o, w, t: barbed(b, o, w, t)) if int(s // 30) % 2 else None
        part = int(s // 26 + (x > c.at(s)[0])) % 3
        return (lambda o, w, t: boards(b, o, w, t, 1.15, 'Wood_8d8069', 'Wood_6b6152', 0.03)) if part == 1 else lambda o, w, t: barbed(b, o, w, t)
    border(b, c, style)
    signs(b, c)
    # the sea wall: blown open where the course goes through, steps of stone before it
    x = -180.0
    while x < 180:
        if min(c.d(x, wall), c.d(x - 1.5, wall), c.d(x + 1.5, wall)) > 0.9:
            y, t = c.y(x, wall), zone(wall)
            low = 0.6 if min(c.d(x - 4, wall), c.d(x + 4, wall)) < 0.9 else 1
            b.solid(f'SOLID_seawall{t}__{conc}', [[(x + e, y + u, wall + v) for u, v in ((-1.5, -1.9), (0.7, -1.3), (2.3 * low, -0.45), (2.6 * low, -0.6), (2.6 * low, 0.5), (-1.5, 0.5))] for e in (-1.47, 1.47)]
                    + [[(x + e, y + u, wall + v) for e, (u, v) in ((-1.47, p), (1.47, p), (1.47, q), (-1.47, q))] for p, q in zip(((-1.5, -1.9), (0.7, -1.3), (2.3 * low, -0.45), (2.6 * low, -0.6), (2.6 * low, 0.5)), ((0.7, -1.3), (2.3 * low, -0.45), (2.6 * low, -0.6), (2.6 * low, 0.5), (-1.5, 0.5)))])
        x += 3.0
    for i in range(60):
        x, z = b.random.uniform(-60, 110), wall + b.random.uniform(-4, 4)
        if 0.8 < c.d(x, z) < 7:
            stone(b, f'DECO_rubble{zone(z)}__{conc}', x, c.y(x, z) + 0.1, z, b.random.uniform(0.35, 0.95), 0.8, i, 6)
    jump(b, c, kx, kz, kyaw, 5.4, 8.5, 'Wood_857a66')
    for x, z, yaw, w in ((-34, 6, -14, 11), (26, 8, 20, 11), (48, 34, -30, 9), (-78, 12, 4, 12), (100, 14, 24, 10)):
        if c.d(x, z) > 6.5:
            bunker(b, x, c.y(x, z) + 0.5, z, yaw, w, 8.0, conc)
    for i, (p, q) in enumerate(zip(trench, trench[1:])):
        n, yaw = max(1, round(math.dist(p, q) / 2.6)), math.degrees(math.atan2(-(q[1] - p[1]), q[0] - p[0]))
        for k in range(n):
            f = (k + 0.5) / n
            x, z = p[0] + (q[0] - p[0]) * f, p[1] + (q[1] - p[1]) * f
            if 0.6 < c.d(x, z) < 14:
                for turn in (0, 180):
                    boards(b, At(b, *At(b, x, c.y(x, z), z, yaw + turn).p((0, 0, 1.12)), yaw + turn), math.dist(p, q) / n, zone(z), 1.8)
    for way in (0, 1):
        w = c.ways[way]
        near = off_path(w[:, 0], w[:, 1], trench)
        for k in np.argwhere((near < 0.7)).ravel():
            if k and near[k - 1] < 0.7 or not 0 < k < len(w) - 1:
                continue
            bridge(b, c, float(w[k, 0]), float(w[k, 1]), float(w[k, 4]), 10.5, 4.4, 'Wood_857a66')
    # boats, stakes in the water, a tank that got no further, guns
    for x, z, yaw in ((-62, -203, 8), (-44, -212, -4), (-26, -208, 3), (-2, -214, -10), (34, -206, 14), (-96, -210, 5), (70, -222, -8)):
        craft(b, x, 0.35, z, yaw)
    for i in range(70):
        x, z = b.random.uniform(-130, 130), b.random.uniform(-200, -84)
        if c.d(x, z) > 2.5 and not any(math.hypot(x - p[0], z - p[1]) < p[2] + 1 for p in pads):
            y = c.y(x, z)
            if i % 3 == 0:
                a = b.random.uniform(-0.3, 0.3)
                round_bar(b, f'DECO_stakes{zone(z)}__Wood_5d5348', (x, y - 0.5, z + 1.2), (x + a, y + 2.5, z - 1.1), 0.17, 0.14, 7)
                round_bar(b, f'DECO_stakes{zone(z)}__Wood_5d5348', (x + a * 0.6, y - 0.3, z - 1.9), (x + a * 0.7, y + 1.6, z - 0.3), 0.13, 0.12, 6)
            else:
                hedgehog(b, x, y, z, 1.6, i * 47, solid=False)
    kit, tk = 'CombatGen/Themes/Military/Kit/', 'Art/Trackside/Prefabs/'
    for at, side, prefab, turn, size in ((s(44, -92) + 6, 7.0, kit + 'Tank1', 30, (3.6, 2.4, 6.5)),):
        x, z, yaw = c.at(at, side)
        hulk(b, x, c.y(x, z) - 0.2, z, yaw + turn, 4)
        c.solid(x, z, 3.6)
    strewn(b, c, [trio(b, c, 1.7), nest(b, c, *sack), trio(b, c, 1.5)], 24, keep=[(kx, kz, 15)])
    for x, z, prefab, yaw in ((-66, -120, kit + 'Tank3', 20), (40, 120, kit + 'Tank2', 200), (-80, 84, tk + 'TK_TentCamp_Solid', 20), (30, 52, tk + 'TK_SandbagPost_Solid', 200), (-38, 64, tk + 'TK_SandbagPost_Solid', 180), (24, 144, tk + 'TK_WreckTruck_Solid', 30),
                              (-74, 150, tk + 'TK_Ruin_Solid', 70)):
        if c.d(x, z) > 4:
            if '/Tank' in prefab:
                hulk(b, x, c.y(x, z) - 0.2, z, yaw, 5)
            else:
                b.prop(prefab, x, c.y(x, z) - 0.1, z, yaw)
    for i, (x, z, w, d, high, yaw) in enumerate(((26, 176, 9, 13, 4.6, 80), (30, 200, 8, 12, 4.2, 96), (-48, 186, 8, 12, 4.4, 84), (-44, 212, 9, 14, 4.8, 110), (-8, 224, 10, 15, 5.0, 2), (60, 190, 8, 11, 4.4, 20), (-84, 204, 9, 12, 4.4, 60))):
        if c.d(x, z) > 6:
            gable(b, x, c.y(x, z) + 0.1, z, w, d, high, yaw, ('Stone_a39a88_runs', 'Plaster_c9c0ac_runs')[i % 2], 'Roof_6e5147')
    for x, z in sown(c, b.random, 340, lambda x, z, d: z > -46 + 12 * rough(x, z, 20, 5), 1.5, 0.9, 46):
        tuft(b, x, c.y(x, z), z, b.random.uniform(0.5, 1.15), 'Turf_8d8f62' if (x * 7 + z) % 3 > 1 else 'Turf_a79c6c')
    for x, z in sown(c, b.random, 60, lambda x, z, d: z > 74, 5, 8, 80):
        fir(b, x, c.y(x, z), z, b.random.uniform(5, 11), 'Turf_3d4d3a')
    M.stand(b, c, marks)
    sea(b, 0.0, 1400, 12.0, 60)
    b.air = dict(style='Overcast', sun=[38, 205, 0], sunColour='F2EEE2', sunPower=1.15, fog='A9B2B4', haze=0.0034, sky='8C9DA8', above='A9B5BC', side='9AA19E', under='5D5849', reach=800)
    b.water_look = dict(shallow='6D8780', deep='2C444B', clarity=1.1, ripple=0.35, foam=0.8)
    c.finish(b, dict(_BaseColor='ada08a', _Under='877862', _Deep='5f4f3a', _Stone='85807a', _Pool='5c6462', _CrustSet=2, _UnderSet=2, _StoneSet=4, _Clods=0.6, _Damp=0.25, _Steep=0.35, _Ripples=0.4), surface='Sand', dust='b5a384', trail='5b4c36')


# --- the snow pass ------------------------------------------------------------------------------------------------------------------

def tooth(b, o, t, size=1.5, body='Concrete_8f9291_capbcc6d0'):
    """A block against tanks: a stump of concrete, narrower at the top."""
    box(o, f'SOLID_teeth{t}__{body}', 0, -0.5, 0, size, size * 0.9 + 0.5, size, 0, 0.28)


def post_hut(b, c, x, z, yaw, arm):
    """A border post: a hut with a wide roof, its barrier standing open."""
    y = c.y(x, z)
    gable(b, x, y, z, 5.2, 6.5, 3.0, yaw, 'Wood_6e5a46', 'Roof_4f4c4a', 0.55, snow='Snow_e9eef3')
    o, t = At(b, *arm[:1], c.y(arm[0], arm[1]), arm[1], yaw), zone(z)
    box(o, f'SOLID_barrier{t}__Concrete_8f9291', 0, -0.4, 0, 0.9, 1.5, 0.7)
    for i in range(8):
        part = 'Paint_b5483a' if i % 2 else 'Paint_e6e2d8'
        round_bar_at(o, f'DECO_barrier{t}__{part}', (0, 1.0 + i * 0.82, 0.1 * i), (0, 1.0 + (i + 1) * 0.82, 0.1 * (i + 1)), 0.13, 0.13, 8)


def mountain(b):
    """A border pass in the snow: over the frozen lake, or up the old road round its shoulder; then between blocks and the customs house over the top."""
    road = [(-10, -104), (-50, -88), (-80, -56), (-66, -20), (-84, 16), (-64, 52), (-26, 66)]
    c = Course('mine_pass', (-128, -208), (8, 13), [(30, -184, 17), (30, -150, 17), (20, -122, 14), (-10, -104, 15), (-50, -88, 11.5), (-80, -56, 10.5), (-66, -20, 10), (-84, 16, 10.5), (-64, 52, 11.5), (-26, 66, 16),
                                                    (14, 76, 13), (42, 100, 11), (34, 130, 13), (10, 158, 17), (6, 188, 17)], seed=11)
    c.branch([(-10, -104, 9), (12, -74, 9), (22, -36, 12), (16, 4, 10), (0, 38, 7.5), (-26, 66, 10)])
    c.branch([(14, 76, 9), (4, 102, 8), (4, 130, 8), (10, 156, 10)])
    s = c.near
    c.mined(0, 0, c.long, 0.30)
    c.mined(0, s(-10, -104), s(-26, 66), 0.20)
    c.mined(0, s(14, 76), s(38, 118), 0.28)
    c.mined(1, 0, c.long, 0.42)
    c.mined(2, 0, c.long, 0.46)
    lake = (22, -32)
    holes = shell_holes(c, b.random, 46, (2.2, 3.4, 0.40), (2.5, 5.0, 1.1), keep=[(lake[0], lake[1], 46)])
    kx, kz, kyaw = c.at(s(20, -122) + 8, 0)
    ring = lambda X, Z: np.hypot((X - lake[0]) / 31, (Z - lake[1]) / 41) + 0.09 * wave(X, Z, 16, 5)

    def height(X, Z, q):
        d = q.d
        H = 2.0 * rough(X, Z, 70, 1) + 1.2 * ease(25, 60, q.s) * rough(X, Z, 36, 31) + (0.40 * rough(X, Z, 17, 2) + 0.10 * rough(X, Z, 6, 4)) * (0.3 + 0.7 * ease(25, 50, q.s))
        H += 1.5 + 9.0 * ease(10, 130, Z) + 9.5 * np.exp(-((X + 92) / 42.0) ** 2 - ((Z + 12) / 52.0) ** 2)
        H += 1.0 * ease(-0.3, 2.5, d) * (0.8 + 0.5 * rough(X, Z, 9, 6)) + 3.0 * ease(5, 40, d) * (0.4 + 0.9 * rough(X, Z, 30, 8))
        k = ease(0.92, 1.25, ring(X, Z))
        H = H * k + (1 - k) * 0.25
        H += dug(X, Z, holes)[0]
        # the mountains on both sides, the gap ahead and behind
        side = np.abs(X + 8 - 20 * np.sin(Z / 130.0))
        ridge = 1 - np.abs(rough(X, Z, 120, 16))
        H += (70 + 90 * ease(150, 420, side)) * ease(82, 300, side) * (0.35 + 0.75 * ridge) + 9 * ease(75, 180, side) * rough(X, Z, 26, 17)
        H += 120 * ease(330, 760, np.abs(Z)) * ridge
        return H + kicker(X, Z, kx, kz, kyaw, 6.0, 8.5, 1.25) * (1 - ease(-2, 0, d))

    def cover(X, Z, q):
        bottom = dug(X, Z, holes)[1]
        r = ring(X, Z)
        ruts = np.exp(-((off_path(X, Z, road) - 2.6) / 1.5) ** 2)
        churned = 0.30 - 0.28 * ease(0, 8, q.d) + 0.6 * bottom + 0.26 * ruts
        ice = (1 - ease(0.93, 1.02, r)) * (0.86 + 0.30 * rough(X, Z, 12, 18))
        return churned * ease(0.9, 1.1, r), (0.05 + 0.24 * rough(X, Z, 21, 11) + 0.24 * ease(70, 160, q.d)) * ease(0.9, 1.1, r), ice

    c.ground(height, cover)
    conc, rock = 'Concrete_8f9291_capbcc6d0', 'Cliff_6f7378_capbcc6d0'

    def style(x, z, s, island, k, yaw):
        if s < c.start + 2 or s > c.end + 4:
            return lambda o, w, t: bags(b, o, w, t, 3, 'Fabric_8d8c80', 'Fabric_7f7e72')
        if ring(np.array([x]), np.array([z]))[0] < 1.05:
            return lambda o, w, t: barbed(b, o, w, t, 'Rust_66564a')
        part = int(s // 30 + (3 if island else 0) + (x > c.at(s)[0]) * 2) % 4
        if part == 0:
            return lambda o, w, t: [tooth(b, At(b, *o.p((e * w / 4, 0, 0.5 + (e > 0) * 0.5)), yaw), t, 1.35) for e in (-1, 1)]
        if part == 2:
            return lambda o, w, t: boards(b, o, w, t, 1.3, 'Wood_6e5a46', 'Wood_54463a', 0.02)
        return (lambda o, w, t: stones(b, o, w, t, rock)) if part == 3 else lambda o, w, t: barbed(b, o, w, t, 'Rust_66564a')
    border(b, c, style)
    signs(b, c)
    jump(b, c, kx, kz, kyaw, 5.4, 8.5, 'Wood_7b6a55')
    # rows of blocks across the valley, open where the course is
    for z0, lean in ((-132, 0.12), (112, -0.10)):
        for row in range(3):
            for i in range(-26, 27):
                x = i * 3.4 + row * 1.7
                z = z0 + row * 3.3 + x * lean
                if 1.6 < c.d(x, z) < 48:
                    tooth(b, At(b, x, c.y(x, z), z, 0), zone(z), 1.7)
    for at, side in ((c.start + 4, 1), (c.end + 2, 1)):
        x, z, yaw = c.at(at, side * 25)
        ax, az, _ = c.at(at, side * 19.5)
        post_hut(b, c, x, z, yaw - side * 90, (ax, az))
    kit, tk = 'CombatGen/Themes/Military/Kit/', 'Art/Trackside/Prefabs/'
    for x, z, yaw, w in ((-34, -52, 150, 9), (66, 72, 250, 10), (-34, 108, 190, 9), (-38, 20, 210, 8)):
        if c.d(x, z) > 6:
            bunker(b, x, c.y(x, z) + 0.3, z, yaw, w, 7.0, conc)
    for at, side, prefab, turn, size in ((s(-82, 8), -5.0, kit + 'Tank1', 160, (3.6, 2.4, 6.5)),):
        x, z, yaw = c.at(at, side)
        hulk(b, x, c.y(x, z) - 0.2, z, yaw + turn, -4, 'Rust_6b5647_capbcc6d0')
        c.solid(x, z, 3.6)
    def block(x, z, yaw):
        for e in (-1.3, 1.3):
            q = At(b, x, 0, z, yaw).p((e, 0, 0))
            tooth(b, At(b, q[0], c.y(q[0], q[2]), q[2], yaw + e * 9), zone(z), 1.6)
    strewn(b, c, [(2.3, block), boulders(b, c, rock), nest(b, c, 'Fabric_8d8c80', 'Fabric_7f7e72')], keep=[(kx, kz, 15)])
    for x, z, prefab, yaw in ((62, -112, tk + 'TK_Watchtower_Solid', 200), (-46, 92, tk + 'TK_Watchtower_Solid', 160), (-20, -140, tk + 'TK_WreckTruck_Solid', 40), (70, 130, kit + 'Radar', 210), (-34, 150, tk + 'TK_TentCamp_Solid', 90), (62, 40, kit + 'Tank3', 250)):
        if c.d(x, z) > 4:
            if '/Tank' in prefab:
                hulk(b, x, c.y(x, z) - 0.2, z, yaw, 5)
            else:
                b.prop(prefab, x, c.y(x, z) - 0.1, z, yaw)
    for i, (x, z, w, d, high, yaw) in enumerate(((44, 178, 9, 13, 4.8, 90), (46, 204, 8, 11, 4.4, 80), (-32, 190, 9, 12, 4.6, 95), (-26, 216, 8, 10, 4.4, 130), (22, 222, 10, 14, 5.2, 4))):
        if c.d(x, z) > 6:
            gable(b, x, c.y(x, z) + 0.1, z, w, d, high, yaw, ('Stone_8d8b88_runs', 'Plaster_bdb6a8_runs')[i % 2], 'Roof_5a4a42', 0.8, snow='Snow_e9eef3')
    free = lambda x, z, d: ring(np.array([x]), np.array([z]))[0] > 1.15
    for x, z in sown(c, b.random, 210, lambda x, z, d: free(x, z, d) and rough(x, z, 50, 23) > -0.25, 4.5, 3.5, 100):
        fir(b, x, c.y(x, z), z, b.random.uniform(5.5, 14), 'Turf_2f4238', snow='Snow_dbe2ea')
    for x, z in sown(c, b.random, 46, free, 7, 3.5, 70):
        r = b.random.uniform(0.7, 2.6)
        stone(b, f'DECO_rocks{zone(z)}__{rock}', x, c.y(x, z) + r * 0.2, z, r, 0.75)
    b.air = dict(style='Day', sun=[24, 232, 0], sunColour='FFEBD0', sunPower=1.55, fog='C3D0DC', haze=0.0026, sky='5F8FC4', above='8FAFD2', side='B9C6D2', under='8A929C', reach=800)
    c.finish(b, dict(_BaseColor='dfe6ee', _Under='8f8880', _Deep='574d46', _Stone='6d7176', _Pool='7fa3b3', _CrustSet=3, _UnderSet=1, _StoneSet=5, _Clods=0.7, _Damp=0.4, _Steep=1.0, _Ripples=0.08, _Glint=0.35, _Ice=1.0), surface='Snow', dust='e8eef4', trail='7a6f66')


MAPS = {'mine_front': front, 'mine_fort': fort, 'mine_beach': beach, 'mine_pass': mountain}
