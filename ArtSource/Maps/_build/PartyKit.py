"""Things more than one party map uses, drawn into a PartyMaps.Party builder. Each takes its place first, then its size and colours."""
import math
from SumoKit import walk
from SumoPlaces import At, box, loft, tube, panel, smooth, fbm
from SumoTower import beam, mast, boom, strip, rect

DARK, STEEL, WHITE, BLACK = 'Metal_34393d', 'Metal_6b757b', 'Paint_e2dfd4', 'Paint_26282b'
YELLOW, RED = 'Paint_e0a92b', 'Paint_b23b2c'


def bars(path):
    """(middle x, middle z, yaw, length) of every stretch of a line; box's width runs along it."""
    for a, c in zip(path, path[1:]):
        yield (a[0] + c[0]) / 2, (a[1] + c[1]) / 2, math.degrees(math.atan2(-(c[1] - a[1]), c[0] - a[0])), math.dist(a, c)


def shut(b, path, y=0.0, high=16.0, step=200.0):
    """Nothing to be seen: a wall no car flies over."""
    for x, z, yaw, w in bars(walk(path, step)):
        b.box('COL_shut__none', x, y - 1, z, w + 0.4, high + 1, 0.4, yaw)


def parapet(b, path, y=0.0, high=1.0, thick=0.5, body='Concrete_a7a49b_runs', cap='Paint_e0a92b', block=5.0, gap=0.06):
    """Cast barrier pieces end to end, their foot wider than their top, a painted cap on every one."""
    for x, z, yaw, w in bars(walk(path, block)):
        o = At(b, x, y, z, yaw)
        h = w / 2 - gap
        side = [(-thick * 0.75, -0.1), (-thick * 0.75, 0.22), (-thick * 0.42, 0.5), (-thick * 0.34, high), (thick * 0.34, high), (thick * 0.42, 0.5), (thick * 0.75, 0.22), (thick * 0.75, -0.1)]
        A, B = [[(e, u, a) for a, u in side] for e in (-h, h)]
        for i in range(7):
            o.solid(f'SOLID_barrier__{body}', [[A[i], A[i + 1], B[i + 1], B[i]]], (0, high * 0.4, 0))
        for f in (A, B):
            o.solid(f'SOLID_barrier__{body}', [f], (0, high * 0.4, 0))
        if cap:
            box(o, f'DECO_barriercap__{cap}', 0, high - 0.02, 0, w - 0.3, 0.07, thick * 0.74, bottom=False)


def lamp_mast(b, x, z, high=13.0, yaw=0.0, metal=STEEL, glow='Glow_ffe2b0', heads=4, y=0.0):
    """A stout mast with a crown of floodlights."""
    b.cylinder(f'SOLID_mast__Concrete_a7a49b', x, y - 0.2, z, 0.95, 1.1, 12)
    b.cylinder(f'SOLID_mast__{metal}', x, y + 0.9, z, 0.36, high - 0.9, 10, 0.24)
    o = At(b, x, y + high, z, yaw)
    box(o, f'DECO_mast__{metal}', 0, -0.2, 0, 3.4, 0.24, 0.5, bottom=True)
    for k in range(heads):
        e = (k - (heads - 1) / 2) * 0.86
        box(o, f'DECO_mast__{DARK}', e, 0.04, 0.18, 0.66, 0.6, 0.34, bottom=True)
        box(o, f'DECO_lit__{glow}', e, 0.12, 0.37, 0.52, 0.44, 0.05, bottom=True)


def tyres(b, x, z, n=3, r=0.62, y=0.0):
    """A stack of old tyres."""
    for k in range(n):
        j = 0.07 * ((k * 7) % 3 - 1)
        b.lathe('SOLID_tyres__Paint_2b2c2e', x + j, y + k * 0.4, z - j, [(r * 0.55, 0.03), (r * 0.9, 0.0), (r, 0.1), (r, 0.3), (r * 0.9, 0.4), (r * 0.55, 0.37), (r * 0.5, 0.2)], 14)


def drum(b, x, z, colour='Metal_b5552f', y=0.0):
    b.lathe(f'SOLID_drums__{colour}', x, y, z, [(0.3, 0), (0.31, 0.02), (0.31, 0.3), (0.335, 0.33), (0.31, 0.36), (0.31, 0.62), (0.335, 0.65), (0.31, 0.68), (0.31, 0.95), (0.28, 0.96), (0, 0.94)], 14)


def container(b, x, z, yaw, colour, y=0.0, long=12.2, solid=True):
    """A forty-foot box: corrugated sides, its frame, corner castings and the door's four bars."""
    o = At(b, x, y, z, yaw)
    pre, h, w = 'SOLID' if solid else 'DECO', 2.6, 2.44
    box(o, f'{pre}_box__{colour}', 0, 0.1, 0, w - 0.1, h - 0.2, long - 0.1, bottom=True)
    for q in (-1, 1):
        for up in (0.0, h - 0.17):
            box(o, f'DECO_boxframe__{DARK}', q * (w / 2 - 0.07), up, 0, 0.14, 0.17, long, bottom=True)
        for e in (-1, 1):
            box(o, f'DECO_boxframe__{DARK}', q * (w / 2 - 0.08), 0, e * (long / 2 - 0.08), 0.17, h, 0.17)
        for up in (0.0, h - 0.17):
            box(o, f'DECO_boxframe__{DARK}', 0, up, q * (long / 2 - 0.07), w, 0.17, 0.14, bottom=True)
        box(o, f'DECO_boxframe__{STEEL}', q * 0.55, 0.15, long / 2 - 0.02, 0.07, h - 0.3, 0.07)
        box(o, f'DECO_boxframe__{STEEL}', q * 0.22, 0.15, long / 2 - 0.02, 0.07, h - 0.3, 0.07)


def stone(b, part, x, y, z, size, squash=0.7, seed=0.0, n=9):
    """A boulder: a ball knocked about."""
    k, rows = 6, []
    for i in range(k + 1):
        a = math.pi * i / k
        row = []
        for j in range(n):
            t = 2 * math.pi * j / n
            d = (math.sin(a) * math.cos(t), -math.cos(a), math.sin(a) * math.sin(t))
            s = size * (1 + 0.34 * fbm(d[0] * 2 + seed * 3.7, d[2] * 2 + d[1] * 1.3, 1.0, seed))
            row.append((x + d[0] * s, y + d[1] * s * squash, z + d[2] * s))
        rows.append(row)
    for lo, hi in zip(rows, rows[1:]):
        for j in range(n):
            b.solid(part, [[lo[j], hi[j], hi[(j + 1) % n], lo[(j + 1) % n]]], (x, y, z))


# --- people and what they sit on --------------------------------------------------------------------------------------------------

CROWD = 'Art/TrackKit/Materials/M_Kit_Crowd'


def fan(b, x, y, z, fx, fz, stands=False, kind='Crowd', part='DECO_fans'):
    """One spectator, a card turned to the camera by CarParty/Race Crowd, looking along (fx, fz). b.material('Crowd', CROWD) first."""
    d = math.hypot(fx, fz)
    ax, az, h = fz / d * 0.55, -fx / d * 0.55, 2.08 if stands else 1.76
    name = f'{part}__{kind}'
    b.sheet(name, [[(x - ax, y, z - az), (x + ax, y, z + az)], [(x - ax, y + h, z - az), (x + ax, y + h, z + az)]], [[(-0.55, 0), (0.55, 0)], [(-0.55, h), (0.55, h)]],
            (x - fx, y + h / 2, z - fz))
    b.__dict__.setdefault('extras', {}).setdefault(name, []).append((b.random.randrange(5), (1 if stands else 0) + 0.01 + b.random.random() * 0.97))


def normals(line, closed=False, side=1):
    """A unit normal at every point of a line (to its left, or right with side -1)."""
    out, n = [], len(line)
    for i in range(n):
        a = line[i - 1] if closed or i else line[i]
        c = line[(i + 1) % n] if closed or i < n - 1 else line[i]
        d = math.dist(a, c)
        out.append((-(c[1] - a[1]) / d * side, (c[0] - a[0]) / d * side))
    return out


def terrace(b, line, out, rows, rise=0.45, deep=0.85, first=1.2, y=0.0, closed=False, step='Concrete_9c9a92', seat='Wood_8a6a45', crowd=0.7, aisle=11.0, part='stand', kind='Crowd',
            skip=None, back=None, roomy=0.6):
    """Rows of seats going up and away from a front line (out: its normals, away from the show), with people on them. skip(x, z): no people there.
    Returns (the height of the last row, how far back it goes)."""
    n = len(line)
    at = lambda i, off, h: (line[i % n][0] + out[i % n][0] * off, y + h, line[i % n][1] + out[i % n][1] * off)
    span = range(n if closed else n - 1)
    along = [0.0]
    for i in span:
        along.append(along[-1] + math.dist(line[i], line[(i + 1) % n]))
    for r in range(rows):
        h, o = first + r * rise, r * deep
        for i in span:
            under = at(i, o + 3, h - 6)
            lo = -0.3 if r == 0 else h - rise
            b.solid(f'DECO_{part}__{step}', [[at(i, o, lo), at(i + 1, o, lo), at(i + 1, o, h), at(i, o, h)]], under)
            b.solid(f'DECO_{part}__{step}', [[at(i, o, h), at(i + 1, o, h), at(i + 1, o + deep, h), at(i, o + deep, h)]], under)
            if seat:
                s0, s1 = o + deep * 0.5, o + deep * 0.98
                b.solid(f'DECO_{part}seat__{seat}', [[at(i, s0, h + 0.42), at(i + 1, s0, h + 0.42), at(i + 1, s1, h + 0.42), at(i, s1, h + 0.42)]], under)
                b.solid(f'DECO_{part}seat__{seat}', [[at(i, s0, h + 0.28), at(i + 1, s0, h + 0.28), at(i + 1, s0, h + 0.42), at(i, s0, h + 0.42)]], under)
        if crowd <= 0:
            continue
        s, i, party = 0.4, 0, b.random.uniform(0, 99)
        while s < along[-1] - 0.4:
            while along[i + 1] < s:
                i += 1
            t = (s - along[i]) / (along[i + 1] - along[i])
            p, q = at(i, o + deep * 0.42, h), at(i + 1, o + deep * 0.42, h)
            x, z = p[0] + (q[0] - p[0]) * t, p[2] + (q[2] - p[2]) * t
            if (s + 1.0) % aisle > 1.5 and b.random.random() < crowd * (1 + 0.9 * fbm(s + party, r * 2.6, 9, 3)) and not (skip and skip(x, z)):
                fan(b, x, h + y, z, -out[i % n][0], -out[i % n][1], b.random.random() < 0.2, kind, f'DECO_fans{part}')
            s += roomy
    top, far = first + (rows - 1) * rise, rows * deep
    if back:
        for i in span:
            m = at(i, far - 4, top)
            b.solid(f'DECO_{part}__{back}', [[at(i, far, -0.3), at(i + 1, far, -0.3), at(i + 1, far, top + 1.1), at(i, far, top + 1.1)]], m)
            b.solid(f'DECO_{part}__{back}', [[at(i, far - 0.15, top), at(i + 1, far - 0.15, top), at(i + 1, far - 0.15, top + 1.1), at(i, far - 0.15, top + 1.1)]], at(i, far + 4, top))
        for i in () if closed else (0, n - 1):
            s = -1 if i == 0 else 1
            a, c = line[0 if i == 0 else n - 2], line[1 if i == 0 else n - 1]
            m = at(i, far / 2, 0)
            d = math.dist(a, c)
            m = (m[0] - s * (c[0] - a[0]) / d * 4, m[1], m[2] - s * (c[1] - a[1]) / d * 4)
            b.solid(f'DECO_{part}__{back}', [[at(i, 0, -0.3), at(i, far, -0.3), at(i, far, top + 1.1), at(i, 0, first + 0.6)]], m)
    return y + top, far


def catch_fence(b, line, y=1.0, high=3.4, gap=5.0, metal='Metal_7d868b', kind='Mesh', lean=0.5):
    """Wire mesh on stout posts that lean in over the track at their head (b.material('Mesh', 'Art/TrackKit/Materials/M_Kit_Fence'))."""
    line, s = walk(line, gap), 0.0
    n = normals(line)
    for i, p in enumerate(line):
        beam(b, f'DECO_catch__{metal}', (p[0], y, p[1]), (p[0], y + high * 0.75, p[1]), 0.17)
        beam(b, f'DECO_catch__{metal}', (p[0], y + high * 0.75, p[1]), (p[0] + n[i][0] * lean, y + high, p[1] + n[i][1] * lean), 0.15)
    for i, (a, c) in enumerate(zip(line, line[1:])):
        d = math.dist(a, c)
        b.sheet(f'DECO_fans_wire__{kind}', [[(a[0], y, a[1]), (c[0], y, c[1])], [(a[0], y + high * 0.75, a[1]), (c[0], y + high * 0.75, c[1])]], [[(s, 0), (s + d, 0)], [(s, high * 0.75), (s + d, high * 0.75)]],
                (a[0] - n[i][0] * 50, y, a[1] - n[i][1] * 50))
        beam(b, f'DECO_catch__{metal}', (a[0], y + high * 0.75, a[1]), (c[0], y + high * 0.75, c[1]), 0.09)
        s += d


def car_wreck(b, x, z, yaw, colour='Paint_7a3b2c', y=0.0, seed=0, pre='SOLID', lift=0.0, wheels=True):
    """A car that has had its day: dented sides, no glass left, one corner down."""
    o = At(b, x, y + lift, z, yaw)
    dent = lambda a, u, e: (a + 0.16 * fbm(a * 3 + seed * 9, e * 1.3 + u, 1, seed), u + 0.12 * fbm(a + seed, e * 1.7, 1, seed + 4), e + 0.14 * fbm(a * 2, u * 3 + seed, 1, seed + 7))
    ring = [(0.84, 0.3), (0.92, 0.62), (0.88, 0.9), (0.72, 0.98)]
    stations = [(-2.25, 0.86, 0.92), (-1.9, 1, 1), (-0.95, 1, 1.02), (0, 1, 1), (0.95, 1, 0.98), (1.7, 0.99, 0.92), (2.2, 0.86, 0.78)]
    rows = [[dent(q * a * w, u * (h if u > 0.5 else 1), e) for q, r in ((1, ring), (-1, ring[::-1])) for a, u in r] for e, w, h in stations]
    for A, B in zip(rows, rows[1:]):
        for i in range(8):
            o.solid(f'{pre}_wrecks__{colour}', [[A[i], A[(i + 1) % 8], B[(i + 1) % 8], B[i]]], (0, 0.62, (A[0][2] + B[0][2]) / 2))
    for e, r in ((-3, rows[0]), (3, rows[-1])):
        o.solid(f'{pre}_wrecks__{DARK}', [r], (0, 0.6, e * 0.2))
    roof = [dent(q * 0.58, 1.38, e) for q, e in ((1, -1.25), (1, 0.1), (-1, 0.1), (-1, -1.25))]
    foot = [(q * 0.74, 0.95, e) for q, e in ((1, -1.8), (1, 0.85), (-1, 0.85), (-1, -1.8))]
    o.solid(f'{pre}_wrecks__{colour}', [roof], (0, 0.5, -0.5))
    for i in range(4):
        j = (i + 1) % 4
        o.solid(f'{pre}_wrecks__Paint_1e2022', [[foot[i], foot[j], roof[j], roof[i]]], (0, 1.0, -0.5))
        beam(o, f'DECO_wrecks__{colour}', foot[i], roof[i], 0.12)
    for k, (q, e) in enumerate(((1, -1.4), (-1, -1.4), (1, 1.35), (-1, 1.35))):
        if not wheels or (k + seed) % 4 == 0:
            continue
        n = 10
        disc = lambda a, r: [(a, 0.32 + r * math.cos(2 * math.pi * i / n), e + r * math.sin(2 * math.pi * i / n)) for i in range(n)]
        A, B = disc(q * 0.68, 0.33), disc(q * 0.95, 0.33)
        o.solid(f'DECO_wrecks__Paint_26282b', [[A[i], A[(i + 1) % n], B[(i + 1) % n], B[i]] for i in range(n)] + [B])
        o.solid(f'DECO_wrecks__Rust_7a4a30', [disc(q * 0.96, 0.19)], (0, 0.32, e))


# the colours of small many-coloured things (flowers, bunting, rides): cells of Art/Arenas/Party/T_PartyColours.png, four to a row
TONES = 'c23b3a e0b23c d9748c e9e2d6 7d4a86 dd7a35 557a3a 6f9450 3a5f78 4f7a5a 9c3a30 d8b04a d7d2c4 7a5a3a 44484c 8fb0c0'.split()


def tones_to_one(b):
    """Every part of a Tone_<colour of TONES> joins one part per name in the material Colours: a draw each however many colours. Last in a recipe."""
    b.material('Colours', 'Art/Arenas/Party/M_PartyColours')
    for name in [n for n in b.parts if '__Tone_' in n]:
        part, kind = name.split('__')
        k = TONES.index(kind.split('_')[1])
        uv = ((k % 4 + 0.5) / 4, 1 - (k // 4 + 0.5) / 4)
        verts, faces = b.parts.pop(name)
        to, all_ = b.parts.setdefault(part + '__Colours', ([], []))
        n = len(to)
        to += verts
        all_ += [tuple(i + n for i in f) for f in faces]
        b.uvs.setdefault(part + '__Colours', []).extend([uv] * len(f) for f in faces)


def blend_ground(b, kind, height, across, past, inside, x1, z1, step, first, second=None):
    """A floor in the material kind (CarParty/Map Blend Ground), one ground fraying into another. across(x, z): metres across the track, past(x, z):
    metres past the border of the two, inside(x, z) > 0 where there is floor. Floor and border are cut as curves. first, second: the names
    of the two grounds' parts, each FLOOR_<its surface>_."""
    def cut(f, p, q):
        side, lo, hi = f(*p) > 0, 0.0, 1.0
        for _ in range(9):
            t = (lo + hi) / 2
            if (f(p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t) > 0) == side:
                lo = t
            else:
                hi = t
        return p[0] + (q[0] - p[0]) * lo, p[1] + (q[1] - p[1]) * lo

    def clip(poly, f, keep):
        out = []
        for p, q in zip(poly, poly[1:] + poly[:1]):
            a, c = (f(*p) > 0) == keep, (f(*q) > 0) == keep
            if a:
                out.append(p)
            if a != c:
                # always from the same end, so neighbours cut alike
                out.append(cut(f, *sorted((p, q))))
        tidy = [p for i, p in enumerate(out) if math.dist(p, out[i - 1]) > 0.004]
        return tidy if len(tidy) > 2 else []

    def put(part, poly):
        if poly:
            b.face(f'{part}__{kind}', [(x, height(x, z), z) for x, z in poly])
            b.uvs.setdefault(f'{part}__{kind}', []).append([(across(x, z), max(-9.0, min(9.0, past(x, z)))) for x, z in poly])
    nx, nz = math.ceil(x1 / step), math.ceil(z1 / step)
    for i in range(-nx, nx):
        for j in range(-nz, nz):
            cell = [(i * step, j * step), (i * step, (j + 1) * step), ((i + 1) * step, (j + 1) * step), ((i + 1) * step, j * step)]
            signs = [inside(*p) > 0 for p in cell]
            if not any(signs):
                continue
            poly = cell if all(signs) else clip(cell, inside, True)
            if second and poly:
                over = [past(*p) > 0 for p in poly]
                if any(over) and not all(over):
                    put(first, clip(poly, past, False))
                    put(second, clip(poly, past, True))
                    continue
                put(second if all(over) else first, poly)
            else:
                put(first, poly)
