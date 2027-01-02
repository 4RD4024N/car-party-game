"""What brings the sumo's places up to the race tracks and the city: things modelled as they are made (tubes, ribs, flanges, bolts), rock that
breaks into buttresses and ledges, rubber and wear on the floors. Looks only: whatever stops a car keeps the size the plan's play was made with.
Used by SumoPlaces.py and SumoTower.py; asks for SumoMaps.py's b.bevel, b.round and b.looks."""
import math
from mathutils import Vector, noise
from SumoKit import moved, walk
import SumoPlaces as P
import SumoTower as T

STEEL, DARK, BLACK, WHITE = 'Metal_6b757b', 'Metal_3a4146', 'Paint_26282b', 'Paint_e2dfd4'


def worn(paint, floor):
    """A floor's paint with the floor showing through it."""
    return f'{paint}_worn{floor}'


# --- on the floor -----------------------------------------------------------------------------------------------------------------

def decal(b, points, uvs, tints, part='DECO_wear__Wear'):
    """A piece of CarParty/Park Wear: seen from above, its tints (seed, kind / 4, 0, how strong) per corner."""
    v = [Vector(p) for p in points]
    if (v[2] - v[0]).cross(v[3] - v[1]).y < 0:
        points, uvs, tints = points[::-1], uvs[::-1], tints[::-1]
    b.face(part, points)
    b.uvs.setdefault(part, []).append(uvs)
    b.__dict__.setdefault('tints', {}).setdefault(part, []).append(tints)


def spot(b, kind, x, z, w, d, yaw=0.0, strong=0.8, y=0.036):
    """Oil, a drain, tar along a crack or a round cover."""
    k = ('oil', 'drain', 'tar', 'cover').index(kind) / 4
    c, s, seed = math.cos(math.radians(yaw)), math.sin(math.radians(yaw)), b.random.random()
    four = [(-1, -1), (-1, 1), (1, 1), (1, -1)]
    decal(b, [(x + a * w / 2 * c + e * d / 2 * s, y, z - a * w / 2 * s + e * d / 2 * c) for a, e in four], four, [(seed, k, 0, strong)] * 4)


def marks(b, *runs, gap=1.55, w=0.27, strong=0.75, y=0.04):
    """Where tyres slid: pairs of bent lines (from, to, pulled towards), fading in and out. Kept off anything that isn't floor."""
    for p, q, c in runs:
        line = walk(T.bend(p, q, c, 20), 1.2)
        for side in (-1, 1):
            l, r = [moved(line, side * gap / 2 + e * w / 2, False) for e in (1, -1)]
            seed, run, n = b.random.random(), 0.0, len(line) - 1
            fade = lambda i: strong * P.smooth(0, 0.22, i / n) * P.smooth(1, 0.6, i / n)
            for i in range(n):
                step = math.dist(line[i], line[i + 1])
                four = [l[i], l[i + 1], r[i + 1], r[i]]
                if all(b.ground.at(f) for f in four):
                    decal(b, [(f[0], y, f[1]) for f in four], [(1, run), (1, run + step), (-1, run + step), (-1, run)],
                          [(seed, 1.0, 0, a) for a in (fade(i), fade(i + 1), fade(i + 1), fade(i))])
                run += step


def litter(b, n, kinds=('oil', 'tar'), size=(1.2, 3.0), clear=()):
    """Old drips and sealed cracks over a floor, few and apart."""
    o = b.ground.floors[0][0]
    xs, zs = [p[0] for p in o], [p[1] for p in o]
    done, tries = [], 0
    while len(done) < n and tries < n * 50:
        tries += 1
        x, z = b.random.uniform(min(xs), max(xs)), b.random.uniform(min(zs), max(zs))
        s = b.random.uniform(*size)
        if any(math.dist((x, z), q) < 7 for q in done) or any(math.dist((x, z), q[:2]) < q[2] for q in clear):
            continue
        if not all(b.ground.at((x + a * s, z + e * s)) for a in (-1, 0, 1) for e in (-1, 0, 1)):
            continue
        done.append((x, z))
        kind = kinds[len(done) % len(kinds)]
        spot(b, kind, x, z, s * (2.6 if kind == 'tar' else 1), s * (0.9 if kind == 'tar' else b.random.uniform(0.7, 1)), b.random.uniform(0, 180), 0.6)


def coping(b, material, drop=0.5, out=0.16, top=-0.03, bolts=None, every=3.0, lamp=None):
    """A steel or cast edge beam round every drop, a hand lower than the floor: what the painted band ends on. lamp: small lights let into it."""
    for level, loop in b.rims:
        for i, a in enumerate(loop):
            c = loop[(i + 1) % len(loop)]
            long = math.dist(a, c)
            if b.kind(a, c, level) != 'drop' or long < 0.3:
                continue
            n = ((c[1] - a[1]) / long, (a[0] - c[0]) / long)
            u = ((c[0] - a[0]) / long, (c[1] - a[1]) / long)
            m = ((a[0] + c[0]) / 2 + n[0] * out / 2, (a[1] + c[1]) / 2 + n[1] * out / 2)
            yaw = math.degrees(math.atan2(-u[1], u[0]))
            b.box(f'DECO_coping__{material}', m[0], level + top - drop, m[1], long + out, drop, out, yaw, bottom=True)
            if not (bolts or lamp) or long < every:
                continue
            k = max(1, int(long / every))
            for j in range(k):
                s = (j + 0.5) * long / k
                p = (a[0] + u[0] * s + n[0] * (out + 0.05), a[1] + u[1] * s + n[1] * (out + 0.05))
                if bolts:
                    b.box(f'DECO_coping__{bolts}', p[0], level + top - drop - 0.25, p[1], 0.34, drop + 0.2, 0.2, yaw, taper=0.0, bottom=True)
                if lamp:
                    b.box(f'DECO_edgelamps__{lamp}', p[0] + n[0] * 0.08, level + top - 0.2, p[1] + n[1] * 0.08, 0.26, 0.16, 0.12, yaw, bottom=True)


# --- made of tube and sheet -------------------------------------------------------------------------------------------------------

def rounded(points, r):
    """A line with its corners taken round."""
    out = [Vector(points[0])]
    for a, p, c in zip(points, points[1:], points[2:]):
        a, p, c = Vector(a), Vector(p), Vector(c)
        u, v = (a - p), (c - p)
        k = min(r, u.length * 0.45, v.length * 0.45)
        s, e = p + u.normalized() * k, p + v.normalized() * k
        out += [s.lerp(p, t).lerp(p.lerp(e, t), t) for t in (0, 0.33, 0.67, 1)]
    return out + [Vector(points[-1])]


def pipe(o, part, points, r, n=10, turn=None, flanges=0.0, cap=True):
    """A tube along a line of points, its corners bent, a flange every so many metres."""
    line = rounded(points, turn or r * 3)
    u, rings = None, []
    for i, p in enumerate(line):
        d = (line[min(i + 1, len(line) - 1)] - line[max(i - 1, 0)]).normalized()
        if u is None:
            u = d.cross(Vector((0, 1, 0)) if abs(d.y) < 0.9 else Vector((1, 0, 0))).normalized()
        u = (u - d * u.dot(d)).normalized()
        v = d.cross(u)
        rings.append([tuple(p + (u * math.cos(2 * math.pi * k / n) + v * math.sin(2 * math.pi * k / n)) * r) for k in range(n)])
    for (A, a), (B, c) in zip(zip(rings, line), zip(rings[1:], line[1:])):
        for k in range(n):
            o.solid(part, [[A[k], A[(k + 1) % n], B[(k + 1) % n], B[k]]], tuple((a + c) / 2))
    if cap:
        for R, e, w in ((rings[0], line[0], line[1]), (rings[-1], line[-1], line[-2])):
            o.solid(part, [R], tuple(w))
    if flanges:
        for a, c in zip(points, points[1:]):
            a, c = Vector(a), Vector(c)
            long = (c - a).length
            for k in range(int(long / flanges)):
                m, d = a.lerp(c, (k + 0.5) / max(1, int(long / flanges))), (c - a).normalized() * 0.07
                pipe(o, part, [tuple(m - d), tuple(m + d)], r * 1.4, n)


def rail(b, path, y=0.0, tube='Metal_dda32a', infill='mesh', name='rail', solid=True, high=1.24):
    """A guard rail as it is built: round posts on feet, three tubes, a toe board, wire mesh or a slack net. The same unseen wall as guard()."""
    line = walk(path, 2.6)
    for i, p in enumerate(line):
        q, r = line[min(i + 1, len(line) - 1)], line[max(i - 1, 0)]
        yaw = math.degrees(math.atan2(-(q[1] - r[1]), q[0] - r[0]))
        b.cylinder(f'DECO_{name}__{tube}', p[0], y, p[1], 0.085, high + 0.06, 8)
        b.box(f'DECO_{name}__{DARK}', p[0], y, p[1], 0.3, 0.09, 0.56, yaw)
    for a, c in zip(line, line[1:]):
        for h, r in ((high, 0.075), (high * 0.56, 0.05)):
            pipe(b, f'DECO_{name}__{tube}', [(a[0], y + h, a[1]), (c[0], y + h, c[1])], r, 8, cap=False)
        yaw, m, w = math.degrees(math.atan2(-(c[1] - a[1]), c[0] - a[0])), ((a[0] + c[0]) / 2, (a[1] + c[1]) / 2), math.dist(a, c)
        if infill == 'net':
            # hung between the posts, so it sags
            n = ((c[1] - a[1]) / w * 0.05, (a[0] - c[0]) / w * 0.05)
            cut = 6
            at = lambda t, h: (a[0] + (c[0] - a[0]) * t + n[0], y + h, a[1] + (c[1] - a[1]) * t + n[1])
            top = lambda t: high - 0.05 - 0.17 * math.sin(math.pi * t)
            for k in range(cut):
                t0, t1 = k / cut, (k + 1) / cut
                f = [at(t0, 0.24), at(t1, 0.24), at(t1, top(t1)), at(t0, top(t0))]
                for s in (-1, 1):
                    b.solid(f'DECO_{name}net__Weave_e0682c', [f], (f[0][0] + n[0] * 99 * s, y + 0.6, f[0][2] + n[1] * 99 * s))
                g = [at(t0, top(t0) - 0.07), at(t1, top(t1) - 0.07), at(t1, top(t1) + 0.01), at(t0, top(t0) + 0.01)]
                g = [(q[0] + n[0] * 0.2, q[1], q[2] + n[1] * 0.2) for q in g]
                b.solid(f'DECO_{name}__{WHITE}', [g], (g[0][0] - n[0] * 99, y + 0.6, g[0][2] - n[1] * 99))
        elif infill == 'mesh':
            b.sheet(f'DECO_{name}wire__Mesh', [[(a[0], y + 0.2, a[1]), (c[0], y + 0.2, c[1])], [(a[0], y + high - 0.04, a[1]), (c[0], y + high - 0.04, c[1])]],
                    [[(0, 0), (w, 0)], [(0, high - 0.24), (w, high - 0.24)]], (a[0] + (c[1] - a[1]) * 20, y, a[1] - (c[0] - a[0]) * 20))
        b.box(f'DECO_{name}__' + ('Wood_96683a' if infill == 'net' else tube), m[0], y + 0.03, m[1], w - 0.12, 0.19, 0.05, yaw, bottom=True)
        if solid:
            b.box(f'COL_{name}__none', m[0], y - 0.2, m[1], w + 0.1, 1.6, 0.3, yaw)


def ladder(o, part, x, z, y0, y1, face=1, cage=True):
    """A caged ladder up something, standing off it towards z * face."""
    for q in (-0.28, 0.28):
        pipe(o, part, [(x + q, y0, z), (x + q, y1, z)], 0.045, 6)
    for k in range(int((y1 - y0) / 0.42)):
        pipe(o, part, [(x - 0.28, y0 + 0.3 + k * 0.42, z), (x + 0.28, y0 + 0.3 + k * 0.42, z)], 0.03, 5, cap=False)
    if cage:
        hoop = [(0.42 * math.cos(math.pi * i / 5), 0.72 * math.sin(math.pi * i / 5)) for i in range(6)]
        k = 0
        while y0 + 2.4 + k * 1.1 < y1:
            T_ = [(x + a, y0 + 2.4 + k * 1.1, z + e * face) for a, e in hoop]
            pipe(o, part, T_, 0.03, 5, 0.02, cap=False)
            k += 1
        if k > 1:
            for a, e in hoop[1:5]:
                pipe(o, part, [(x + a, y0 + 2.4, z + e * face), (x + a, y0 + 2.4 + (k - 1) * 1.1, z + e * face)], 0.022, 4, cap=False)


def container(b, x, z, yaw, colour, y=0.0, long=6.1, solid=True, part='goods'):
    """A shipping container: folded side sheets, posts and castings, the doors with their bars and hinges."""
    o = P.At(b, x, y, z, yaw)
    pre, h, w, e = 'SOLID' if solid else 'DECO', 2.59, 2.44, long / 2
    body = f'{pre}_{part}__{colour.replace("Corrugated", "Metal")}'  # the folds are modelled: none drawn over them
    frame = f'DECO_{part}frame__{colour.replace("Corrugated", "Metal").replace("Paint", "Metal")}'
    P.box(o, body, 0, 0.14, 0, w - 0.22, h - 0.22, long - 0.16, bottom=True)
    # the folds: out, along, in, along
    fold, deep = 0.28, 0.055
    n = int((long - 0.5) / fold)
    for q in (-1, 1):
        x0 = q * (w / 2 - 0.11)
        for k in range(n):
            a = -n * fold / 2 + k * fold
            p = [(x0, a), (x0 + q * deep, a + fold * 0.18), (x0 + q * deep, a + fold * 0.5), (x0, a + fold * 0.68)]
            for c, d in zip(p, p[1:]):
                o.solid(body, [[(c[0], 0.2, c[1]), (d[0], 0.2, d[1]), (d[0], h - 0.18, d[1]), (c[0], h - 0.18, c[1])]], (0, h / 2, (c[1] + d[1]) / 2))
        for up in (0.03, h - 0.16):
            P.box(o, frame, q * (w / 2 - 0.07), up, 0, 0.15, 0.16, long - 0.1, bottom=True)
        for s in (-1, 1):
            P.box(o, frame, q * (w / 2 - 0.08), 0.02, s * (e - 0.08), 0.18, h - 0.04, 0.18)
            for up in (0.0, h - 0.13):
                P.box(o, f'DECO_{part}frame__{DARK}', q * (w / 2 - 0.085), up, s * (e - 0.085), 0.2, 0.13, 0.2, bottom=True)
        for up in (0.03, h - 0.16):
            P.box(o, frame, 0, up, q * (e - 0.07), w - 0.2, 0.18, 0.14, bottom=True)
        # four bars on the doors, their handles and hinges
        for c in (0.25, 0.82):
            pipe(o, f'DECO_{part}frame__{STEEL}', [(q * c, 0.16, e + 0.03), (q * c, h - 0.16, e + 0.03)], 0.032, 6)
            P.box(o, f'DECO_{part}frame__{STEEL}', q * (c - 0.1), 1.0, e + 0.04, 0.3, 0.07, 0.05, bottom=True)
        for k in range(4):
            P.box(o, f'DECO_{part}frame__{DARK}', q * (w / 2 - 0.1), 0.4 + k * 0.58, e + 0.02, 0.2, 0.1, 0.06, bottom=True)
    P.box(o, f'DECO_{part}frame__{BLACK}', 0, 0.2, e - 0.06, 0.05, h - 0.4, 0.08, bottom=True)


def light_tower(b, x, z, yaw, high, body='Metal_6b757b', glow='Glow_fff1d6_hot', rows=2, across=3, trunk=0.45):
    """A floodlight tower: a stout tapering tube on a bolted foot, its ladder, a railed head and hooded lamps."""
    b.cylinder(f'SOLID_towers__{body}', x, -0.05, z, trunk, high, 14, trunk * 0.62)
    b.cylinder(f'DECO_towers__{DARK}', x, 0, z, trunk * 1.75, 0.16, 14)
    for k in range(8):
        a = math.pi * k / 4
        b.cylinder(f'DECO_towers__{STEEL}', x + trunk * 1.45 * math.cos(a), 0.1, z + trunk * 1.45 * math.sin(a), 0.07, 0.2, 6)
    for h in (1.6, high * 0.5, high - 1.0):
        b.lathe(f'DECO_towers__{DARK}', x, h, z, [(trunk, 0), (trunk * 1.14, 0.03), (trunk * 1.14, 0.2), (trunk * 0.8, 0.23)], 14)
    o = P.At(b, x, high, z, yaw)
    ladder(P.At(b, *o.p((0, 0, -trunk - 0.12)), yaw), f'DECO_towers__{STEEL}', 0, 0, 1.2 - high, 0.4, -1)
    wide = across * 1.22
    for up in range(rows):
        pipe(o, f'DECO_towers__{STEEL}', [(-wide / 2, 0.3 + up * 1.1, 0.1), (wide / 2, 0.3 + up * 1.1, 0.1)], 0.09, 8)
        for k in range(across):
            a = (k - (across - 1) / 2) * 1.18
            P.box(o, f'DECO_towers__{DARK}', a, 0.0 + up * 1.1, 0.42, 1.0, 0.82, 0.5, bottom=True)
            P.box(o, f'DECO_towers__{STEEL}', a, 0.84 + up * 1.1, 0.72, 1.06, 0.07, 0.56, bottom=True)
            P.box(o, f'DECO_lit__{glow}', a, 0.07 + up * 1.1, 0.68, 0.84, 0.68, 0.06, bottom=True)
    for q in (-1, 1):
        T.beam(o, f'DECO_towers__{STEEL}', (q * wide * 0.42, -0.1, 0.1), (q * wide * 0.42, rows * 1.1 - 0.1, 0.1), 0.14)
        T.beam(o, f'DECO_towers__{STEEL}', (0, -1.6, 0), (q * wide * 0.42, 0.1, 0.1), 0.14)


def bulkhead(o, part, x, y, z, glow='Glow_ffe2b0_hot', dx=0, dz=1):
    """A caged lamp on a wall facing (dx, dz)."""
    P.box(o, part + '__' + DARK, x, y, z, 0.5 if dz else 0.2, 0.36, 0.2 if dz else 0.5, bottom=True)
    P.box(o, 'DECO_lit__' + glow, x + dx * 0.14, y + 0.06, z + dz * 0.14, 0.38 if dz else 0.12, 0.24, 0.12 if dz else 0.38, bottom=True)


def wheel(o, part, x, y, z, r, w, rim=STEEL, tyre=BLACK, n=14, axis='x'):
    """A tyre and its rim; its axle lies along axis."""
    at = lambda a, u, e: (x + a, y + u, z + e) if axis == 'x' else (x + e, y + u, z + a)
    ring = lambda a, q: [at(a, q * math.sin(2 * math.pi * i / n), q * math.cos(2 * math.pi * i / n)) for i in range(n)]
    prof = [(-w / 2, r * 0.62), (-w / 2, r * 0.92), (-w * 0.3, r), (w * 0.3, r), (w / 2, r * 0.92), (w / 2, r * 0.62)]
    for (a0, r0), (a1, r1) in zip(prof, prof[1:]):
        A, B = ring(a0, r0), ring(a1, r1)
        o.solid(f'{part}__{tyre}', [[A[i], A[(i + 1) % n], B[(i + 1) % n], B[i]] for i in range(n)], at(0, 0, 0))
    for s in (-1, 1):
        o.solid(f'{part}__{rim}', [ring(s * w * 0.4, r * 0.64)], at(0, 0, 0))
        o.solid(f'{part}__{DARK}', [ring(s * w * 0.46, r * 0.2)], at(0, 0, 0))


def car(o, part, colour, glass='Glass_23323c'):
    """A passing car, seen from some way off: a waisted body, its glasshouse, wheels and lamps; nose to z."""
    ring = [(0.84, 0.3), (0.93, 0.58), (0.9, 0.84), (0.76, 0.93)]
    stations = [(-2.2, 0.9, 0.95), (-2.0, 1, 1), (-0.9, 1, 1.02), (0.9, 1, 0.98), (1.75, 0.98, 0.88), (2.15, 0.88, 0.74)]
    rows = [[(q * a * w, u * (h if u > 0.5 else 1), e) for q, r in ((1, ring), (-1, ring[::-1])) for a, u in r] for e, w, h in stations]
    for A, B in zip(rows, rows[1:]):
        for i in range(8):
            o.solid(f'{part}__{colour}', [[A[i], A[(i + 1) % 8], B[(i + 1) % 8], B[i]]], (0, 0.6, (A[0][2] + B[0][2]) / 2))
    for r, e in ((rows[0], 3), (rows[-1], -3)):
        o.solid(f'{part}__{colour}', [r], (0, 0.6, e * 0.1))
    foot = [(q * 0.76, 0.93, e) for q, e in ((1, -1.75), (1, 0.95), (-1, 0.95), (-1, -1.75))]
    roof = [(q * 0.6, 1.4, e) for q, e in ((1, -1.2), (1, 0.15), (-1, 0.15), (-1, -1.2))]
    o.solid(f'{part}__{glass}', [[foot[i], foot[(i + 1) % 4], roof[(i + 1) % 4], roof[i]] for i in range(4)], (0, 1.1, -0.5))
    P.box(o, f'{part}__{colour}', 0, 1.38, -0.52, 1.24, 0.07, 1.4)
    for q in (-1, 1):
        for e in (-1.38, 1.32):
            wheel(o, part, q * 0.82, 0.33, e, 0.33, 0.24, n=10)
        P.box(o, f'{part}__Glow_ffe9c4', q * 0.6, 0.56, 2.1, 0.34, 0.15, 0.1, bottom=True)
        P.box(o, f'{part}__Paint_9c2a20', q * 0.64, 0.64, -2.2, 0.32, 0.15, 0.06, bottom=True)


# --- rock and green ---------------------------------------------------------------------------------------------------------------

def ridged(x, z, s, seed=0.0):
    """0 in the gullies, 1 on the ribs between them."""
    return 1 - min(1, abs(noise.noise(Vector((x / s, seed, z / s)))) * 2.4)


def buttress(x, z, big=34.0, seed=3.0):
    """How far a cliff's line comes forward or falls back (m): broad ribs with narrower ones on them."""
    return ridged(x, z, big, seed) * 11 + ridged(x, z, big * 0.36, seed + 5) * 4.5 - 7.5


def ledges(y, foot, high, x, z, hold=0.55, much=0.92):
    """A slope broken into cliffs: each step leans back as scree, then stands nearly upright; no two as high."""
    w = y + 3.2 * noise.noise(Vector((x / 60, 4, z / 60)))
    q = (w - foot) / high
    f = q % 1
    step = (math.floor(q) + 0.24 * min(1, f / hold) + 0.76 * P.smooth(hold, hold + 0.22, f)) * high + foot - (w - y)
    return y + (step - y) * much


def block(b, part, x, y, z, s):
    """A stone that broke off: a few flat faces with sharp edges, its foot in the ground."""
    n = b.random.randint(5, 7)
    turn, lean = b.random.uniform(0, 6.28), (b.random.uniform(-0.25, 0.25), b.random.uniform(-0.25, 0.25))
    far = [b.random.uniform(0.75, 1.15) for _ in range(n)]
    tall = b.random.uniform(0.7, 1.15)
    rows = []
    for q, u in ((1.0, -0.5), (1.04, 0.15), (0.88, 0.62 * tall), (0.5, 0.95 * tall)):
        rows.append([(x + s * (q * far[i] * math.cos(turn + 2 * math.pi * i / n) + lean[0] * u), y + s * (u + (0.16 * math.sin(i * 2.1 + turn) if u > 0.5 else 0)),
                      z + s * (q * far[i] * math.sin(turn + 2 * math.pi * i / n) + lean[1] * u)) for i in range(n)])
    for A, B in zip(rows, rows[1:]):
        for i in range(n):
            b.solid(part, [[A[i], B[i], B[(i + 1) % n], A[(i + 1) % n]]], (x, y, z))
    b.solid(part, [rows[-1]], (x, y - s, z))


def boulders(b, part, n, where, height, size=(0.8, 3.0), reach=300, near=0.0, gap=4.0):
    """Stones broken off a cliff, drawn with it: no draw of their own."""
    spots, tries = [], 0
    while len(spots) < n and tries < n * 80:
        tries += 1
        a, r = b.random.uniform(0, 2 * math.pi), near + (reach - near) * b.random.random() ** 0.6
        x, z = r * math.cos(a), r * math.sin(a)
        if not where(x, z) or any(math.dist((x, z), q) < gap for q in spots):
            continue
        y = height(x, z)
        # they lie where a stone would stay lying
        if y is None or max(abs(height(x + a, z + e) - y) for a, e in ((2.5, 0), (-2.5, 0), (0, 2.5), (0, -2.5))) > 2.4:
            continue
        spots.append((x, z))
        s = b.random.uniform(*size) * (1 + b.random.random() ** 4)
        block(b, part, x, y, z, s)
    return spots


def disc(o, part, x, y, z, r, w, axis='z', n=16):
    """A short drum lying on its side: a signal's lens, a pulley, a wheel of steel."""
    at = lambda a, u, e: (x + a, y + u, z + e) if axis == 'z' else (x + e, y + u, z + a)
    A, B = [[at(r * math.cos(2 * math.pi * i / n), r * math.sin(2 * math.pi * i / n), e) for i in range(n)] for e in (-w / 2, w / 2)]
    o.solid(part, [A, B] + [[A[i], A[(i + 1) % n], B[(i + 1) % n], B[i]] for i in range(n)], (x, y, z))


def signal(o, x, y, z, face, lens, part='DECO_gantry', count=2, r=0.3):
    """A signal head looking along x * face: a back board, hooded lenses. The lenses are the part the game lights."""
    P.box(o, f'{part}__{BLACK}', x, y, z, 0.3, count * 0.95 + 0.25, 1.0, bottom=True)
    P.box(o, f'{part}__{WHITE}', x - face * 0.1, y - 0.08, z, 0.08, count * 0.95 + 0.41, 1.18, bottom=True)
    for k in range(count):
        m = y + 0.6 + k * 0.95
        disc(o, lens, x + face * 0.2, m, z, r, 0.12, 'x')
        hood = [(r * 1.22 * math.cos(math.pi * i / 8), r * 1.22 * math.sin(math.pi * i / 8)) for i in range(9)]
        for (a0, u0), (a1, u1) in zip(hood, hood[1:]):
            f = [(x + face * 0.15, m + u0, z + a0), (x + face * 0.15, m + u1, z + a1), (x + face * 0.62, m + u1 * 0.96, z + a1), (x + face * 0.62, m + u0 * 0.96, z + a0)]
            for s in (-5, 5):
                o.solid(f'{part}__{BLACK}', [f], (x, m + s if s < 0 else m + 9, z))


def hazard(b, part, x, y, z, w, d, high, yellow='Paint_dda32a', bands=4):
    """Black and yellow round the foot of something that stands where cars drive."""
    for k in range(bands):
        b.box(f'{part}__{yellow if k % 2 == 0 else BLACK}', x, y + k * high / bands, z, w, high / bands, d)


def ring(b, r, w, material, dash=3.0, gap=0.0, y=0.03):
    """A painted circle round the middle, left out where there is no floor under it."""
    n = max(8, int(2 * math.pi * r / (dash + gap)))
    for k in range(n):
        cut = max(1, int(dash / 0.7))
        for j in range(cut):
            a0, a1 = [2 * math.pi * (k + dash / (dash + gap) * t / cut) / n for t in (j, j + 1)]
            f = [(q * math.cos(a), q * math.sin(a)) for q, a in ((r - w / 2, a0), (r + w / 2, a0), (r + w / 2, a1), (r - w / 2, a1))]
            m = (f[0][0] + f[2][0]) / 2, (f[0][1] + f[2][1]) / 2
            if all(b.ground.at((m[0] + 1.3 * x, m[1] + 1.3 * z)) for x in (-1, 0, 1) for z in (-1, 0, 1)):
                b.solid('DECO_lines__' + material, [[(p[0], y, p[1]) for p in f]], (f[0][0], -50, f[0][1]))


def crust(b, part, line, closed, inward, width, rough=0.7, y=0.02, seed=0.0, lip=0.0):
    """A rim that broke rather than was cut: a band along a line whose inner side wanders. lip: how far it stands out over the drop."""
    pts = walk(line, 0.9, closed)
    n = len(pts)
    row = []
    for i, p in enumerate(pts):
        a, c = pts[(i - 1) % n if closed else max(i - 1, 0)], pts[(i + 1) % n if closed else min(i + 1, n - 1)]
        long = math.hypot(c[0] - a[0], c[1] - a[1]) or 1
        u = ((c[1] - a[1]) / long * inward, (a[0] - c[0]) / long * inward)
        w = width + rough * (noise.noise(Vector((p[0] * 0.55, seed, p[1] * 0.55))) + 0.5 * noise.noise(Vector((p[0] * 1.9, seed + 3, p[1] * 1.9))))
        row.append(((p[0] - u[0] * lip, y, p[1] - u[1] * lip), (p[0] + u[0] * max(0.15, w), y, p[1] + u[1] * max(0.15, w))))
    for i in range(n if closed else n - 1):
        (a, d), (e, f) = row[i], row[(i + 1) % n]
        b.solid(part, [[a, e, f, d]], (a[0], -50, a[2]))
