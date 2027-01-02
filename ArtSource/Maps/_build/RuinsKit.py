"""Ancient places as they are built and as they fall down: fluted columns, what lies on them, worn paving, clipped and wild green, fire bowls.
Used by PartyRedLight.py. Looks only, unless a name says otherwise: what a car hits is drawn beside it under COL_, in the shapes the maps' play was
made with (hard() below), so a thing can be drawn finer without moving a wall."""
import math, random
from mathutils import Vector, noise
from SumoKit import moved, walk, inside
from SumoPlaces import At, box, smooth, fbm
from SumoDetail import block, decal, ridged

BRONZE, DARK, COAL = 'Metal_7d5a34', 'Metal_4a3a2a', 'Paint_2a2422'


def hard(part):
    """The unseen twin of a SOLID_ part's name; anything else keeps its own."""
    return 'COL_' + part[6:].split('__')[0] + '__none' if part.startswith('SOLID_') else part


def rng(b, name):
    """Chance of its own for what is only seen: the recipe's b.random stays as the map's play was laid out with."""
    made = b.__dict__.setdefault('chances', {})
    return made.setdefault(name, random.Random(name))


def sides(b, part, f):
    """A leaf: seen from both its sides. (With UVs of its own a part is left as it is drawn, twice over.)"""
    for g in (f, f[::-1]):
        b.face(part, g)
        b.uvs.setdefault(part, []).append([(0.0, 0.0)] * len(g))


# --- paving -----------------------------------------------------------------------------------------------------------------------

def courses(at, long, wide, stone, tones, rnd, gone=0.08, joint=0.06, fill=(), keep=None, rough=0.03):
    """Rows of slabs laid across a way, none quite square and some gone: patches for floors(). at(s, e): the place s along and e across (x, z);
    stone: (how long a row is, how wide a slab). fill: what lies where one is missing (the joints show the ground under them)."""
    out, s = [], 0.0
    while s < long - 0.4:
        deep = min(stone[0] * rnd.uniform(0.8, 1.2), long - s)
        n = max(1, round(wide / stone[1]))
        cuts = [-wide / 2] + [wide * ((k + (0.5 if len(out) % 2 else 0) * 0.5) / n - 0.5) + rnd.uniform(-0.2, 0.2) * stone[1] * 0.5 for k in range(1, n)] + [wide / 2]
        for e0, e1 in zip(cuts, cuts[1:]):
            m = at(s + deep / 2, (e0 + e1) / 2)
            if keep and not keep(*m):
                continue
            lost = rnd.random() < (gone(*m) if callable(gone) else gone)
            if lost and not fill:
                continue
            j = lambda: joint * 0.5 + rnd.uniform(0, rough)
            four = [at(s + j(), e0 + j()), at(s + j(), e1 - j()), at(s + deep - j(), e1 - j()), at(s + deep - j(), e0 + j())]
            out.append((four, rnd.choice(fill) if lost else rnd.choice(tones)))
        s += deep
    return out


def rings(x, z, r0, r1, deep, wide, tones, rnd, joint=0.06, gone=0.0):
    """The same round a middle: every ring its own number of stones."""
    out, r = [], r0
    while r < r1 - 0.3:
        d = min(deep, r1 - r)
        n = max(6, round(2 * math.pi * (r + d / 2) / wide))
        turn = rnd.uniform(0, 1)
        for k in range(n):
            if rnd.random() < gone:
                continue
            a0, a1 = [2 * math.pi * (k + turn + t) / n for t in (0, 1)]
            g0, g1 = joint / 2 / max(r, 0.5), joint / 2 / (r + d)
            p = lambda q, a: (x + q * math.sin(a), z + q * math.cos(a))
            o = [p(r + joint / 2, a0 + g0), p(r + joint / 2, a1 - g0), p(r + d - joint / 2, a1 - g1), p(r + d - joint / 2, (a0 + a1) / 2), p(r + d - joint / 2, a0 + g1)]
            out.append((o[:3] + o[3:], tones[int(rnd.random() * len(tones))]))
        r += d
    return out


def cracks(b, rnd, n, size=(2.0, 4.5), strong=0.55):
    """Lines where the ground has moved, over any floor: a dark seam seen from a car, nothing it feels."""
    spots, tries = [], 0
    pool = [f for f in b.ground.floors]
    while len(spots) < n and tries < n * 80:
        tries += 1
        o = rnd.choice(pool)[0]
        x, z = rnd.uniform(min(p[0] for p in o), max(p[0] for p in o)), rnd.uniform(min(p[1] for p in o), max(p[1] for p in o))
        s, yaw = rnd.uniform(*size), rnd.uniform(0, 180)
        c, k = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))
        four = [(-1, -1), (-1, 1), (1, 1), (1, -1)]
        at = [(x + a * s * c + e * s * 0.35 * k, z - a * s * k + e * s * 0.35 * c) for a, e in four]
        on = [b.ground.at(p) for p in at]
        if any(q is None for q in on) or max(q[0] for q in on) - min(q[0] for q in on) > 0.01 or any(math.dist((x, z), q) < 6 for q in spots):
            continue
        spots.append((x, z))
        seed = rnd.random()
        decal(b, [(p[0], on[0][0] + 0.034, p[1]) for p in at], four, [(seed, 0.5, 0, strong)] * 4)


def ruts(b, path, y, gap=1.55, w=0.3, strong=0.5, part=6.0):
    """Two darker lines worn by wheels along a way (a list of points); y a height or y(p)."""
    line = walk(path, 2.0)
    for side in (-1, 1):
        l, r = [moved(line, side * gap / 2 + e * w / 2, False) for e in (1, -1)]
        seed, run, n = rng(b, 'ruts').random(), 0.0, len(line) - 1
        fade = lambda i: strong * smooth(0, part, i * 2.0) * smooth(0, part, (n - i) * 2.0) * (0.75 + 0.5 * fbm(line[i][0], line[i][1], 14, side))
        for i in range(n):
            step = math.dist(line[i], line[i + 1])
            four = [l[i], l[i + 1], r[i + 1], r[i]]
            h = (lambda p: y(p)) if callable(y) else (lambda p: y)
            if all(b.ground.at(f) for f in four):
                decal(b, [(f[0], h(f) + 0.036, f[1]) for f in four], [(1, run), (1, run + step), (-1, run + step), (-1, run)], [(seed, 1.0, 0, a) for a in (fade(i), fade(i + 1), fade(i + 1), fade(i))])
            run += step


def tufts(b, where, n, rnd, kind='Turf_7f8f45', size=(0.25, 0.5), y=None, part='DECO_land_tufts'):
    """Grass in the joints and at the foot of things: a few blades each, in one mesh. where() gives a place (x, z)."""
    for _ in range(n):
        x, z = where()
        on = b.ground.at((x, z)) if y is None else (y, None)
        if on is None:
            continue
        s, h = rnd.uniform(*size), on[0]
        for k in range(5):
            a = rnd.uniform(0, 6.28)
            c, d = math.cos(a), math.sin(a)
            o, t = (x + c * s * 0.25, z + d * s * 0.25), rnd.uniform(0.7, 1.25)
            foot = [(o[0] - d * 0.05, h - 0.02, o[1] + c * 0.05), (o[0] + d * 0.05, h - 0.02, o[1] - c * 0.05)]
            tip = (o[0] + c * s * 0.55 * t, h + s * t, o[1] + d * s * 0.55 * t)
            sides(b, f'{part}__{kind}', [foot[0], foot[1], tip])


# --- columns and what they carry ---------------------------------------------------------------------------------------------------

def flutes(o, part, rings_, n=14, lid=True, jag=0.0, seed=0):
    """A fluted shaft: rings of (radius, height). jag: how rough its top has broken."""
    rows = []
    for k, (r, h) in enumerate(rings_):
        last = jag if k == len(rings_) - 1 else 0
        rows.append([((r if i % 2 else r * 0.885) * math.cos(math.pi * i / n), h + last * (noise.noise(Vector((math.cos(math.pi * i / n) * 1.6 + seed, seed, math.sin(math.pi * i / n) * 1.6))) * 1.5 + 0.55 * math.cos(math.pi * i / n + seed)),
                      (r if i % 2 else r * 0.885) * math.sin(math.pi * i / n)) for i in range(2 * n)])
    for lo, hi in zip(rows, rows[1:]):
        m = (0, (lo[0][1] + hi[0][1]) / 2, 0)
        for i in range(2 * n):
            j = (i + 1) % (2 * n)
            o.solid(part, [[lo[i], hi[i], hi[j], lo[j]]], m)
    if lid:
        top = rows[-1]
        c = (0, sum(p[1] for p in top) / len(top) - jag * 0.35, 0)
        for i in range(2 * n):
            o.solid(part, [[top[i], top[(i + 1) % (2 * n)], c]], (0, c[1] - 9, 0))


def column(b, x, z, y, h, r, kind, broken=None, pre='DECO', yaw=0.0, n=12, seed=0.0, foot=False):
    """A Doric column: a step under it, the shaft swelling a little before it narrows, rings cut in its neck, a cushion and a plate on top."""
    o, part = At(b, x, y, z, yaw), f'{pre}_columns__{kind}'
    box(o, part, 0, -0.3, 0, r * 2.7, 0.75 if not foot else 0.62, r * 2.7)
    if foot:
        b.lathe(part, x, y, z, [(r * 1.22, 0.3), (r * 1.25, 0.37), (r * 1.2, 0.45), (r * 0.9, 0.47)], 18)
    if broken:
        t = h * broken
        flutes(o, part, [(r, 0.42), (r * 0.98, t * 0.55), (r * 0.94, t)], n, jag=r * 0.75, seed=x * 0.7 + z * 0.31 + seed)
        return
    neck = h - r * 1.15
    flutes(o, part, [(r, 0.42), (r * 0.965, h * 0.5), (r * 0.8, neck)], n, False)
    b.lathe(part, x, y, z, [(r * 0.85, neck - 0.03), (r * 0.85, neck + r * 0.12), (r * 1.1, neck + r * 0.34), (r * 1.3, neck + r * 0.58), (r * 1.28, neck + r * 0.66)], 14)
    box(o, part, 0, h - r * 0.5, 0, r * 2.75, r * 0.5, r * 2.75, bottom=True)


def drum(b, x, z, yaw, long, r, kind, y=None, pre='DECO', n=14, sink=0.14):
    """A length of a fallen column: one end as it was cut, with the hole its dowel sat in, the other broken."""
    y = b.ground.at((x, z))[0] if y is None else y
    o = At(b, x, y + r * (1 - sink), z, yaw)

    class Lying:
        def solid(_, part, faces, middle=None):
            o.solid(part, [[(p[0], p[2], p[1] - long / 2) for p in f] for f in faces], (middle[0], middle[2], middle[1] - long / 2) if middle else None)
    part = f'{pre}_columns__{kind}'
    flutes(Lying(), part, [(r * 0.99, 0.05), (r, long * 0.5), (r * 0.96, long)], n, jag=r * 0.3, seed=x + z)
    ring = lambda q, e: [(q * math.cos(2 * math.pi * i / n), q * math.sin(2 * math.pi * i / n), e) for i in range(n)]
    o.solid(part, [ring(r * 0.99, -long / 2 + 0.05)], (0, 0, 0))
    box(o, f'DECO_dowels__Void_241f1a', 0, -0.13, -long / 2 + 0.05, 0.26, 0.26, 0.03, bottom=True)


def entablature(o, x0, x1, y, deep, stone, high=1.0, blue='Paint_2f5f86', red='Paint_a8452f', bay=2.9, ends=(True, True)):
    """What lies on a row of columns along x: the beam in two steps, a red band, blue three-barred blocks with plain panels between, and the
    cornice with its blocks under it. high: 1 is for columns of some ten metres."""
    w, m, h = x1 - x0, (x0 + x1) / 2, high
    box(o, f'DECO_beams__{stone}', m, y, 0, w, 0.72 * h, deep, bottom=True)
    box(o, f'DECO_beams__{stone}', m, y + 0.72 * h, 0, w + 0.06, 0.6 * h, deep + 0.16 * h, bottom=True)
    box(o, f'DECO_bands__{red}', m, y + 1.32 * h, 0, w + 0.1, 0.16 * h, deep + 0.3 * h, bottom=True)
    box(o, f'DECO_beams__{stone}', m, y + 1.48 * h, 0, w - 0.1, 1.0 * h, deep - 0.04)
    n = max(1, round(w / (bay * h)))
    for k in range(n + 1):
        x = x0 + 0.45 * h + (w - 0.9 * h) * k / n
        for q in (-1, 1):
            for e in (-0.28, 0, 0.28):
                u0, u1, z0, z1, a, c = y + 1.48 * h, y + 2.44 * h, q * (deep / 2 - 0.1), q * (deep / 2 + 0.1 * h), x + (e - 0.1) * h, x + (e + 0.1) * h
                o.solid(f'DECO_bars__{blue}', [[(a, u0, z1), (c, u0, z1), (c, u1, z1), (a, u1, z1)], [(a, u0, z0), (a, u0, z1), (a, u1, z1), (a, u1, z0)], [(c, u0, z0), (c, u0, z1), (c, u1, z1), (c, u1, z0)]], (x + e * h, (u0 + u1) / 2, 0))
            box(o, f'DECO_trim__{stone}', x, y + 2.28 * h, q * (deep / 2 + 0.3 * h), 0.82 * h, 0.16 * h, 0.5 * h, bottom=True)
    box(o, f'DECO_beams__{stone}', m, y + 2.44 * h, 0, w + 0.3, 0.34 * h, deep + 1.3 * h, bottom=True)
    box(o, f'DECO_bands__{red}', m, y + 2.78 * h, 0, w + 0.2, 0.1 * h, deep + 1.36 * h)
    box(o, f'DECO_beams__{stone}', m, y + 2.88 * h, 0, w + 0.3, 0.22 * h, deep + 1.5 * h, bottom=True)


def rubble(b, part, x, z, y, n, r, size, rnd):
    """What came down, lying where it fell."""
    keep, b.random = b.random, rnd
    for _ in range(n):
        a, d = rnd.uniform(0, 6.28), r * rnd.random() ** 0.6
        block(b, part, x + d * math.cos(a), y, z + d * math.sin(a), rnd.uniform(*size))
    b.random = keep


# --- fire ---------------------------------------------------------------------------------------------------------------------------

def bowl(b, x, z, y, high, kind):
    """A bronze bowl on three feet, on a moulded block: coals heaped in it. The flame is the caller's."""
    for w, h0, h1 in ((1.5, -0.2, 0.22), (1.38, 0.22, 0.34)):
        b.box(f'DECO_plinths__{kind}', x, y + h0, z, w, h1 - h0, w)
    b.box(f'DECO_plinths__{kind}', x, y + 0.34, z, 1.18, high - 0.34, 1.18, taper=0.05)
    b.box(f'DECO_plinths__{kind}', x, y + high, z, 1.42, 0.2, 1.42, bottom=True)
    for q, (dx, dz) in enumerate(((0, 1), (0, -1), (1, 0), (-1, 0))):                              # a round boss on every side
        o = At(b, x, y + high * 0.58, z, math.degrees(math.atan2(dx, dz)))
        o.solid(f'DECO_bowls__{BRONZE}', [[(0.2 * math.cos(math.pi * i / 4), 0.2 * math.sin(math.pi * i / 4), 0.60) for i in range(8)]], (0, 0, 0))
    t = y + high + 0.2
    b.lathe(f'DECO_bowls__{BRONZE}', x, t, z, [(0.5, 0), (0.28, 0.12), (0.3, 0.3), (0.74, 0.5), (1.02, 0.84), (1.05, 0.98), (1.16, 1.0), (1.16, 1.1), (0.96, 1.08)], 12)
    b.lathe(f'DECO_bowls__{COAL}', x, t, z, [(0.96, 0.95), (0.6, 1.06), (0.25, 1.12), (0, 1.14)], 9)
    for k in range(3):
        a = 2 * math.pi * k / 3 + 0.5
        c, s = math.cos(a), math.sin(a)
        from SumoTower import beam
        beam(b, f'DECO_bowls__{DARK}', (x + c * 0.52, t - 0.02, z + s * 0.52), (x + c * 0.86, t + 0.62, z + s * 0.86), 0.14)


# --- green --------------------------------------------------------------------------------------------------------------------------

def cypress(b, x, z, y, h, rnd, kind='Turf_4a7339_leaf', wide=0.115):
    """A dark flame of a tree, its foliage in folds."""
    n, seed = 8, rnd.uniform(0, 99)
    b.cylinder('DECO_trunks__Bark_6b5138', x, y - 0.4, z, 0.17, h * 0.12 + 0.5, 6)
    prof = ((0.0, 0.05), (0.66, 0.06), (0.95, 0.15), (1.06, 0.26), (1.04, 0.37), (0.96, 0.48), (0.84, 0.59), (0.69, 0.70), (0.5, 0.81), (0.27, 0.91), (0.0, 1.0))
    rows = []
    for k, (r, u) in enumerate(prof):
        row = []
        for i in range(n):
            a = 2 * math.pi * i / n + k * 0.2
            q = h * wide * r * (1 + 0.17 * (1 if (i + k) % 2 else -1) * (0 < k < len(prof) - 1) + 0.28 * noise.noise(Vector((math.cos(a) * 1.5 + seed, u * 5, math.sin(a) * 1.5))))
            row.append((x + q * math.cos(a) + 0.02 * h * math.sin(seed) * u * u, y + h * (u + (0.028 if (i + k) % 2 else -0.028) * (0 < k < len(prof) - 1)), z + q * math.sin(a)))
        rows.append(row)
    for A, B in zip(rows, rows[1:]):
        for i in range(n):
            b.solid(f'DECO_cypress_smooth__{kind}', [[A[i], B[i], B[(i + 1) % n], A[(i + 1) % n]]], (x, (A[0][1] + B[0][1]) / 2, z))


def bush(b, x, z, y, s, rnd, kind='Turf_5f7d3a_leaf', part='DECO_bushes_smooth_leaves', squash=0.8, n=7, low=-0.35):
    """A round shrub: a ball that has been leaned on."""
    seed, k = rnd.uniform(0, 99), 4
    rows = []
    for i in range(k + 1):
        e = low + (math.pi / 2 - low) * i / k
        rows.append([(x + s * math.cos(e) * math.cos(a) * w, y + s * squash * math.sin(e) * w, z + s * math.cos(e) * math.sin(a) * w) for a in [2 * math.pi * (j + 0.5 * (i % 2)) / n for j in range(n)]
                     for w in (1 + 0.34 * noise.noise(Vector((math.cos(a) * 1.4 + seed, e * 1.8, math.sin(a) * 1.4))),)])
    for A, B in zip(rows, rows[1:]):
        for j in range(n):
            b.solid(f'{part}__{kind}', [[A[j], B[j], B[(j + 1) % n], A[(j + 1) % n]]], (x, y, z))


def hedge(b, x, z, w, d, h, rnd, kind='Turf_4b7439_leaf', y=0.0):
    """Clipped, but it grows: a box with soft shoulders and a skin that bulges a hand here and there. Never more than that past the box a car hits."""
    step = 1.6
    nx, nz = max(2, round(w / step)), max(2, round(d / step))
    sh = min(0.38, w * 0.2, d * 0.2)
    seed = rnd.uniform(0, 99)
    part = f'DECO_hedges_smooth_leaves__{kind}'
    def skin(px, pu, pz):
        k = 0.085 * noise.noise(Vector((px * 0.9 + seed, pu * 1.3, pz * 0.9))) + 0.05 * noise.noise(Vector((px * 2.3, pu * 2.3 + seed, pz * 2.3)))
        m = Vector((px / max(w, 0.1), (pu - h * 0.4) / h * 0.9, pz / max(d, 0.1)))
        m = m.normalized() if m.length > 1e-4 else Vector((0, 1, 0))
        return (x + px + m.x * k, y + pu + m.y * k, z + pz + m.z * k)
    # round it, from the foot up over the shoulder
    def loop(inset):
        a, c = w / 2 - inset, d / 2 - inset
        p = [(-a + 2 * a * i / nx, -c) for i in range(nx)] + [(a, -c + 2 * c * i / nz) for i in range(nz)]
        return p + [(a - 2 * a * i / nx, c) for i in range(nx)] + [(-a, c - 2 * c * i / nz) for i in range(nz)]
    rows = [[skin(px, u, pz) for px, pz in loop(q)] for q, u in ((0.03, -0.1), (0.0, h * 0.45), (0.0, h - sh), (sh * 0.35, h - sh * 0.3), (sh, h))]
    n = len(rows[0])
    for A, B in zip(rows, rows[1:]):
        for i in range(n):
            b.solid(part, [[A[i], B[i], B[(i + 1) % n], A[(i + 1) % n]]], (x, y + h * 0.4, z))
    a, c = w / 2 - sh, d / 2 - sh
    grid = [[skin(-a + 2 * a * i / nx, h + 0.03 * (0 < i < nx and 0 < j < nz), -c + 2 * c * j / nz) for i in range(nx + 1)] for j in range(nz + 1)]
    for r0, r1 in zip(grid, grid[1:]):
        for i in range(nx):
            b.solid(part, [[r0[i], r1[i], r1[i + 1], r0[i + 1]]], (x, y - 50, z))


def vine(b, x, y, z, long, rnd, kind='Turf_4f7d3a', out=(0, 0)):
    """A strand hanging down, leaves to both sides of it."""
    part, a = f'DECO_land_vines__{kind}', rnd.uniform(0, 3.14)
    n = max(3, int(long / 0.9))
    sway = rnd.uniform(0, 6)
    at = lambda t: (x + out[0] * t * (1 - t) * 3 + 0.25 * math.sin(t * 5 + sway), y - long * t, z + out[1] * t * (1 - t) * 3 + 0.25 * math.cos(t * 4 + sway))
    for k in range(n):
        p, q = at(k / n), at((k + 1) / n)
        s = 0.6 * (1 - 0.5 * k / n) * rnd.uniform(0.8, 1.25)
        for turn in (a + k * 1.1, a + k * 1.1 + 1.6):
            c, d = math.cos(turn) * s, math.sin(turn) * s
            f = [p, (p[0] + c, (p[1] + q[1]) / 2 - 0.12, p[2] + d), q, (p[0] - c, (p[1] + q[1]) / 2 + 0.1, p[2] - d)]
            sides(b, part, f)


def tooth(b, part, x, y, z, r, h, seed, n=10):
    """Dripstone: hanging (h > 0 goes down from y) or standing (h < 0): folds run along it, it swells where it has dripped longest."""
    rows, k = [], 7
    for i in range(k + 1):
        u = i / k
        w = (1 - u) ** 1.25 * (1 + 0.16 * math.sin(u * 15 + seed)) + 0.06 * (i < k)
        rows.append([(x + r * w * q * math.cos(a) + 0.12 * r * math.sin(u * 4 + seed), y - h * u, z + r * w * q * math.sin(a)) for a in [2 * math.pi * j / n for j in range(n)]
                     for q in (1 + 0.16 * math.cos(3 * a + seed) + 0.12 * math.cos(5 * a + seed * 2),)])
    for A, B in zip(rows, rows[1:]):
        for j in range(n):
            b.solid(part, [[A[j], B[j], B[(j + 1) % n], A[(j + 1) % n]]], (x, (A[0][1] + B[0][1]) / 2, z))


def fall(b, name, line, drop, wide, kind='Flow_a8d4cc_white', out=0.0, pour=9.0):
    """Water coming down in a sheet: line = its lip ((x, y, z)...), drop to this height; out: how far it is thrown, away from the line's left."""
    rows, uvs, run, k = [], [], 0.0, 9
    for i in range(k + 1):
        u = i / k
        row, v = [], []
        for j, (x, y, z) in enumerate(line):
            a, c = line[max(j - 1, 0)], line[min(j + 1, len(line) - 1)]
            dx, dz = c[0] - a[0], c[2] - a[2]
            l = math.hypot(dx, dz) or 1
            o = out * u ** 0.5
            row.append((x + dz / l * o, y + (drop - y) * u ** 1.15, z - dx / l * o))
            v.append((wide * j / (len(line) - 1), pour * u))
        rows.append(row)
        uvs.append(v)
    b.sheet(f'DECO_fall_{name}__{kind}', rows, uvs)
    b.sheet(f'DECO_fall_{name}__{kind}', [r[::-1] for r in rows], [v[::-1] for v in uvs])


def urn(b, x, y, z, s, kind, green='Turf_6b8a3c_leaf', rnd=random):
    """A stone vase with something growing in it."""
    b.lathe(f'DECO_urns__{kind}', x, y, z, [(r * s, h * s) for r, h in ((0.44, 0), (0.42, 0.12), (0.2, 0.24), (0.56, 0.62), (0.66, 0.95), (0.54, 1.18), (0.7, 1.34), (0.5, 1.36))], 9)
    bush(b, x, z, y + 1.3 * s, 0.62 * s, rnd, green, 'DECO_urnleaves_smooth', n=6)


# --- far off ------------------------------------------------------------------------------------------------------------------------

def house(b, x, z, y, w, h, d, yaw, rnd, wall='Plaster_ece6da', roof='Roof_b5623f'):
    b.box(f'DECO_city__{wall}', x, y - 6, z, w, h + 6, d, yaw)
    o = At(b, x, y + h, z, yaw)
    a, c, up = w / 2 + 0.5, d / 2 + 0.5, min(w, d) * 0.3
    if rnd.random() < 0.75:
        ridge = [(0, up, -c + min(a, c) * 0.9), (0, up, c - min(a, c) * 0.9)]
        o.solid(f'DECO_cityroof__{roof}', [[(-a, 0, -c), (-a, 0, c), ridge[1], ridge[0]], [(a, 0, -c), (a, 0, c), ridge[1], ridge[0]], [(-a, 0, -c), (a, 0, -c), ridge[0]], [(-a, 0, c), (a, 0, c), ridge[1]]], (0, -3, 0))
    else:
        o.solid(f'DECO_city__{wall}', [[(-a + 0.5, 1, -c + 0.5), (a - 0.5, 1, -c + 0.5), (a - 0.5, 1, c - 0.5), (-a + 0.5, 1, c - 0.5)]], (0, -9, 0))
    for q in (-1, 1):
        for k in range(max(1, int(d / 4))):
            box(o, 'DECO_cityholes__Void_3b4650', q * (w / 2), -h * 0.55, -d / 2 + 2 + k * 4, 0.1, 1.7, 1.2, bottom=True)


def sailboat(b, x, z, y, s, yaw, sail='Paint_efe8d8', hull='Wood_7a4b2c'):
    o = At(b, x, y, z, yaw)
    from SumoPlaces import loft
    class Big:
        def solid(_, part, faces, middle=None):
            o.solid(part, [[tuple(c * s for c in p) for p in f] for f in faces], tuple(c * s for c in middle) if middle else None)
    g = Big()
    loft(g, f'DECO_land_boats__{hull}', [(-5.5, 0.5, 0.5, 1.5), (-3.5, 1.3, 0.9, 0.7), (0, 1.7, 1.0, 0.5), (3.2, 1.2, 0.95, 0.7), (6, 0.15, 0.5, 1.7)])
    box(g, f'DECO_land_boats__{hull}', 0, 1.2, 0.4, 0.24, 9.5, 0.24)
    rows = [[(-3.2 + 6.4 * i / 4, 3.0 + 6.6 * k / 3, 0.7 + 1.3 * math.sin(math.pi * k / 3) * math.sin(math.pi * i / 4)) for i in range(5)] for k in range(4)]
    for A, B in zip(rows, rows[1:]):
        for i in range(4):
            for e in (-99, 99):
                g.solid(f'DECO_land_boats__{sail}', [[(q[0], q[1], q[2] + (0.02 if e < 0 else -0.02)) for q in (A[i], B[i], B[i + 1], A[i + 1])]], (0, 6, e))
    box(g, f'DECO_land_boats__{hull}', 0, 9.6, 0.5, 7.0, 0.22, 0.22, bottom=True)
