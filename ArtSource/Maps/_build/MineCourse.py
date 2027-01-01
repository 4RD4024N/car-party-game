"""A minefield's course for PartyMine.py: ways with widths and branches as lines of points, and from them the squares mines may lie under, how far on each
one is, how densely each stretch is mined, the heights of the ground cars drive on and its borders. The game reads the same numbers (MineCourse.cs)
from Resources/PartyMaps/<id>_course.bytes, so what is seen and what is counted cannot differ.

    c = Course('mine_x', corner=(-96, -192), tiles=(6, 12), main=[(x, z, half width), ..])
    c.branch([(x, z, half), ..])        leaves the main way where its first point is, comes back where its last one is
    c.mined(0, 90, 130, 0.5)            way, from and to (m along it), share of its squares with a mine
    c.solid(x, z, r) / c.calm(x, z, r)  something stands there / no mines there
    c.ground(height, cover)             height(X, Z, q) and cover(X, Z, q) -> (churned, stones, water), all numpy; q.d: m past the border, q.s: m along
    c.finish(b, look)                   the ground's far part, its material and the numbers"""
import math, os, struct
import numpy as np

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', '..', 'Assets', '_Game'))
SHADER = None
TILE, CELL = 32, 5.0
# the yards' lengths, and how far from either line the mines keep
RUN_IN, RUN_OUT, CLEAR = 40.0, 44.0, 10.0


# --- noise ------------------------------------------------------------------------------------------------------------------------

def _hash(i, j, seed):
    h = (i.astype(np.int64) * 374761393 + j.astype(np.int64) * 668265263 + int(seed * 977) * 1274126177) & 0xffffffff
    h = ((h ^ (h >> 13)) * 1274126177) & 0xffffffff
    return ((h ^ (h >> 16)) & 0xffff) / 65535.0


def wave(X, Z, size, seed=0.0):
    """Smooth noise, -1..1, bumps about `size` metres across."""
    x, z = np.asarray(X, float) / size + 1000, np.asarray(Z, float) / size + 1000
    i, j = np.floor(x), np.floor(z)
    f, g = x - i, z - j
    f, g = f * f * f * (f * (f * 6 - 15) + 10), g * g * g * (g * (g * 6 - 15) + 10)
    a = _hash(i, j, seed) * (1 - f) + _hash(i + 1, j, seed) * f
    c = _hash(i, j + 1, seed) * (1 - f) + _hash(i + 1, j + 1, seed) * f
    return (a * (1 - g) + c * g) * 2 - 1


def rough(X, Z, size, seed=0.0):
    return wave(X, Z, size, seed) * 0.6 + wave(X, Z, size / 2.1, seed + 3) * 0.28 + wave(X, Z, size / 4.3, seed + 7) * 0.12


def ease(a, b, x):
    t = np.clip((np.asarray(x, float) - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


# --- shapes in the ground -----------------------------------------------------------------------------------------------------------

def off_path(X, Z, path):
    """Metres to a line of points."""
    best = np.full(np.shape(X), 1e9)
    for (ax, az), (bx, bz) in zip(path, path[1:]):
        dx, dz = bx - ax, bz - az
        t = np.clip(((X - ax) * dx + (Z - az) * dz) / max(dx * dx + dz * dz, 1e-9), 0, 1)
        best = np.minimum(best, np.hypot(X - ax - dx * t, Z - az - dz * t))
    return best


def bowl(X, Z, x, z, r, deep, lip=0.16, seed=0.0):
    """A shell hole: how much it takes away (and its lip puts on), and its water line share 0..1."""
    a = np.arctan2(Z - z, X - x)
    share = np.hypot(X - x, Z - z) / (r * (1 + 0.12 * np.sin(a * 3 + seed) + 0.07 * np.sin(a * 5 - seed * 2)))
    t = np.clip(1 - share, 0, 1)
    return -deep * t * t * (3 - 2 * t) + lip * deep * np.clip(1 - np.abs(share - 1.08) / 0.34, 0, 1) ** 1.5, np.clip(1 - share, 0, 1)


def kicker(X, Z, x, z, yaw, wide, long, high):
    """A ramp of earth driven up towards yaw and flown off: its lip is at (x, z)."""
    c, s = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))
    u, v = (X - x) * s + (Z - z) * c, (X - x) * c - (Z - z) * s
    up = np.where(u <= 0, np.clip(1 + u / long, 0, 1) ** 1.25, np.clip(1 - u / 2.2, 0, 1))
    return high * up * (1 - ease(wide / 2, wide / 2 + 2.5, np.abs(v)))


# --- the course --------------------------------------------------------------------------------------------------------------------

def curve(points, step=1.0):
    """Points (x, z, half) every step metres along a smooth line through them."""
    p = np.array([points[0]] + list(points) + [points[-1]], float)
    p[0], p[-1] = 2 * p[1] - p[2], 2 * p[-2] - p[-3]
    out = []
    for i in range(1, len(p) - 2):
        a, b, c, d = p[i - 1:i + 3]
        for k in range(40):
            t = k / 40
            out.append(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    out = np.array(out + [p[-2]])
    along = np.concatenate([[0], np.cumsum(np.hypot(*np.diff(out[:, :2], axis=0).T))])
    s = np.arange(0, along[-1], step)
    return np.stack([np.interp(s, along, out[:, k]) for k in range(3)] + [s], 1)


class Query:
    pass


class Course:
    def __init__(self, name, corner, tiles, main, seed=1, wobble=1.3):
        self.name, self.corner, self.tiles, self.seed, self.wobble = name, corner, tiles, seed, wobble
        self.ways = [self.turned(curve(main))]
        self.long = self.ways[0][-1, 3]
        self.start, self.end = RUN_IN, self.long - RUN_OUT
        self.risks, self.blocked, self.quiet = [], [], []
        self.size = (tiles[0] * TILE, tiles[1] * TILE)

    @staticmethod
    def turned(w):
        d = np.gradient(w[:, :2], axis=0)
        return np.column_stack([w, np.degrees(np.arctan2(d[:, 0], d[:, 1]))])

    def near(self, x, z):
        """Metres along the main way at the point of it nearest to a place."""
        w = self.ways[0]
        return w[np.argmin(np.hypot(w[:, 0] - x, w[:, 1] - z)), 3]

    def branch(self, points):
        w = self.turned(curve(points))
        a, c = self.near(*points[0][:2]), self.near(*points[-1][:2])
        long = w[-1, 3]
        w[:, 3] = a + (c - a) * w[:, 3] / long
        self.ways.append(w)
        print(f'[Party]   way {len(self.ways) - 1}: {long:.0f} m instead of {c - a:.0f} m, from {a:.0f} to {c:.0f}')
        return self

    def at(self, s, side=0.0, way=0):
        """(x, z, yaw) at s metres along a way, side metres to its right."""
        w = self.ways[way]
        x, z, half, _, _ = (np.interp(s, w[:, 3], w[:, k]) for k in range(5))
        yaw = w[np.argmin(np.abs(w[:, 3] - s)), 4]
        a = math.radians(yaw)
        return float(x + side * math.cos(a)), float(z - side * math.sin(a)), float(yaw)

    def half(self, s, way=0):
        return float(np.interp(s, self.ways[way][:, 3], self.ways[way][:, 2]))

    def ask(self, X, Z):
        """Of places (numpy): d metres past the border (below 0 inside), s metres along, way, yaw."""
        X, Z = np.asarray(X, float), np.asarray(Z, float)
        x, z = X.ravel(), Z.ravel()
        d, s, way, yaw = np.full(x.shape, 1e9), np.zeros(x.shape), np.zeros(x.shape, int), np.zeros(x.shape)
        for k, w in enumerate(self.ways):
            for i in range(0, len(x), 4000):
                e = slice(i, i + 4000)
                off = np.hypot(x[e, None] - w[None, :, 0], z[e, None] - w[None, :, 1]) - w[None, :, 2]
                j = np.argmin(off, 1)
                off = off[np.arange(len(j)), j]
                better = off < d[e]
                d[e] = np.where(better, off, d[e])
                s[e], way[e], yaw[e] = np.where(better, w[j, 3], s[e]), np.where(better, k, way[e]), np.where(better, w[j, 4], yaw[e])
        q = Query()
        q.d = (d + self.wobble * rough(x, z, 13, self.seed) * ease(0, 30, np.minimum(s - 4, self.long - 4 - s))).reshape(X.shape)
        q.s, q.way, q.yaw = s.reshape(X.shape), way.reshape(X.shape), yaw.reshape(X.shape)
        return q

    def mined(self, way, a, c, share):
        self.risks.append((way, a, c, share))

    def solid(self, x, z, r):
        self.blocked.append((x, z, r))

    def calm(self, x, z, r):
        self.quiet.append((x, z, r))

    # the ground

    def ground(self, height, cover):
        self.height_of, self.cover_of = height, cover
        nx, nz = self.size[0] + 1, self.size[1] + 1
        X, Z = np.meshgrid(self.corner[0] + np.arange(nx), self.corner[1] + np.arange(nz))
        q = self.ask(X, Z)
        self.X, self.Z, self.q = X, Z, q
        # the stretches the game draws and digs: wherever the course or its banks are
        self.live = np.zeros((self.tiles[1], self.tiles[0]), bool)
        for j in range(self.tiles[1]):
            for i in range(self.tiles[0]):
                self.live[j, i] = q.d[j * TILE:(j + 1) * TILE + 1, i * TILE:(i + 1) * TILE + 1].min() < 7.0
        self.H = self.height_of(X, Z, q)
        # along the seam with the far land the heights follow its 4 m edges
        n = TILE
        for j in range(self.tiles[1]):
            for i in range(self.tiles[0]):
                if not self.live[j, i]:
                    continue
                for dj, di, rows, cols in ((-1, 0, j * n, None), (1, 0, (j + 1) * n, None), (0, -1, None, i * n), (0, 1, None, (i + 1) * n)):
                    a, c = j + dj, i + di
                    if 0 <= a < self.tiles[1] and 0 <= c < self.tiles[0] and self.live[a, c]:
                        continue
                    t = np.arange(0, n + 1)
                    if rows is not None:
                        k = i * n + np.arange(0, n + 1, 4)
                        self.H[rows, i * n:(i + 1) * n + 1] = np.interp(t, np.arange(0, n + 1, 4), self.H[rows, k])
                    else:
                        k = j * n + np.arange(0, n + 1, 4)
                        self.H[j * n:(j + 1) * n + 1, cols] = np.interp(t, np.arange(0, n + 1, 4), self.H[k, cols])
        self.C = [np.clip(a, 0, 1) for a in self.cover_of(X, Z, q)]

    def y(self, x, z):
        """The ground's height at a place."""
        u, v = x - self.corner[0], z - self.corner[1]
        if not (0 <= u < self.size[0] and 0 <= v < self.size[1]):
            X, Z = np.array([x]), np.array([z])
            return float(self.height_of(X, Z, self.ask(X, Z))[0])
        i, j = int(u), int(v)
        u, v = u - i, v - j
        h = self.H
        return float((h[j, i] * (1 - u) + h[j, i + 1] * u) * (1 - v) + (h[j + 1, i] * (1 - u) + h[j + 1, i + 1] * u) * v)

    def d(self, x, z):
        return float(self.ask(np.array([x]), np.array([z])).d[0])

    # its border

    def borders(self, level=0.0, step=2.0):
        """Closed lines round the course and its islands, `level` metres past the border, as lists of (x, z)."""
        D, edges = self.q.d - level, {}
        nz, nx = D.shape
        sign = D < 0
        mixed = np.argwhere((sign[:-1, :-1] != sign[1:, :-1]) | (sign[:-1, :-1] != sign[:-1, 1:]) | (sign[:-1, :-1] != sign[1:, 1:]))

        def cut(a, c):
            da, dc = D[a], D[c]
            t = da / (da - dc)
            return (a[1] + (c[1] - a[1]) * t, a[0] + (c[0] - a[0]) * t)
        for j, i in mixed:
            p = [(j, i), (j, i + 1), (j + 1, i + 1), (j + 1, i)]
            hits = [(min(p[k], p[(k + 1) % 4]), max(p[k], p[(k + 1) % 4])) for k in range(4) if sign[p[k]] != sign[p[(k + 1) % 4]]]
            for a, c in (hits[:2], hits[2:]) if len(hits) == 4 else (hits,):
                edges.setdefault(a, []).append(c)
                edges.setdefault(c, []).append(a)
        loops, seen = [], set()
        for first in edges:
            if first in seen:
                continue
            loop, at = [], first
            while at is not None and at not in seen:
                seen.add(at)
                loop.append(cut(*at))
                at = next((e for e in edges[at] if e not in seen), None)
            if len(loop) < 24:
                continue
            p = np.array(loop) + np.array(self.corner)
            for _ in range(6):
                p = p * 0.5 + (np.roll(p, 1, 0) + np.roll(p, -1, 0)) * 0.25
            s = np.concatenate([[0], np.cumsum(np.hypot(*(np.roll(p, -1, 0) - p).T))])
            n = max(8, round(s[-1] / step))
            t, c = np.arange(n) * s[-1] / n, np.vstack([p, p[:1]])
            loops.append([(float(a), float(e)) for a, e in zip(np.interp(t, s, c[:, 0]), np.interp(t, s, c[:, 1]))])
        loops.sort(key=len, reverse=True)
        return loops

    # the squares

    def squares(self):
        nx, nz = int(self.size[0] / CELL), int(self.size[1] / CELL)
        X, Z = np.meshgrid(self.corner[0] + (np.arange(nx) + 0.5) * CELL, self.corner[1] + (np.arange(nz) + 0.5) * CELL)
        q = self.ask(X, Z)
        on = (q.d < -1.9) & (q.s > 2) & (q.s < self.long - 2)
        for x, z, r in self.blocked:
            on &= np.hypot(X - x, Z - z) > r + 1.9
        # only what can be reached from the start
        todo, reach = [(j, i) for j, i in np.argwhere(on) if q.s[j, i] < self.start - 6], np.zeros(on.shape, bool)
        for at in todo:
            reach[at] = True
        while todo:
            j, i = todo.pop()
            for a, c in ((j + 1, i), (j - 1, i), (j, i + 1), (j, i - 1)):
                if 0 <= a < nz and 0 <= c < nx and on[a, c] and not reach[a, c]:
                    reach[a, c] = True
                    todo.append((a, c))
        if (on & ~reach).any():
            print(f'[Party]   {(on & ~reach).sum()} squares cut off, left out')
        share = np.zeros(on.shape)
        for way, a, c, s in self.risks:
            share = np.where((q.way == way) & (q.s >= a) & (q.s < c), s, share)
        share = np.where((q.s < self.start + CLEAR) | (q.s > self.end - CLEAR), 0, share)
        for x, z, r in self.quiet:
            share = np.where(np.hypot(X - x, Z - z) < r, 0, share)
        out = [(i, j, q.s[j, i], q.yaw[j, i], int(q.way[j, i]), share[j, i]) for j, i in np.argwhere(reach)]
        for s in np.arange(self.start, self.end, 5):
            row = [e for e in out if s <= e[2] < s + 5]
            if not row:
                print(f'[Party]   no squares at {s:.0f} m')
        print(f'[Party]   course {self.long:.0f} m, {len(out)} squares, about {sum(e[5] for e in out):.0f} mines')
        return out

    # out

    def finish(self, b, look, reach=620, surface='Dirt', dust='8a7a60', trail='241a12'):
        """look: colours and amounts of CarParty/Mine Ground."""
        kind = 'Ground_' + look['_BaseColor']
        self.far_land(b, kind, reach)
        write_material(self.name, look)
        b.material(kind, f'Art/Arenas/Party/Materials/{self.name}_ground')
        for k in range(24):
            x, z, yaw = self.at(7.5 + (k // 6) * 8.0, (k % 6 - 2.5) * 4.7)
            b.point('start', x, self.y(x, z) + 0.6, z, yaw)
            x, z, yaw = self.at(self.end + 15 + (k // 6) * 7.0, (k % 6 - 2.5) * 4.4)
            b.point('rest', x, self.y(x, z), z, yaw)
        cells = self.squares()
        nx, nz = self.size[0] + 1, self.size[1] + 1
        sx, sz, syaw = self.at(self.start)
        fx, fz, fyaw = self.at(self.end)
        text = lambda s: struct.pack('<B', len(s)) + s.encode()
        out = [b'MINE', struct.pack('<iffiif', 1, *self.corner, *self.tiles, CELL), text(surface), text(dust), text(trail),
               struct.pack('<ff', self.start, self.end), struct.pack('<ffff', sx, sz, syaw, self.half(self.start)), struct.pack('<ffff', fx, fz, fyaw, self.half(self.end)),
               self.live.astype(np.uint8).tobytes(),
               np.clip(np.round(self.H / 0.002), -32767, 32767).astype('<i2').tobytes(), np.clip(np.round(self.q.d * 8), -127, 127).astype(np.int8).tobytes(),
               *[np.round(a * 255).astype(np.uint8).tobytes() for a in self.C], struct.pack('<i', len(cells))]
        out += [struct.pack('<HHffBB', i, j, s, yaw, way, round(share * 200)) for i, j, s, yaw, way, share in cells]
        path = os.path.join(ROOT, 'Resources', 'PartyMaps', self.name + '_course.bytes')
        os.makedirs(os.path.dirname(path), exist_ok=True)
        open(path, 'wb').write(b''.join(out))
        assert self.H.shape == (nz, nx)
        count = {}
        for part, (_, faces) in b.parts.items():
            key = part.split('_')[1].rstrip('0123456789') if not part.startswith('FLOOR') else part
            count[key] = count.get(key, 0) + sum(len(f) - 2 for f in faces)
        print('[Party]   triangles:', ', '.join(f'{k} {v}' for k, v in sorted(count.items(), key=lambda e: -e[1])[:12]), '+ the ground', int(self.live.sum()) * 2048)
        views = [('air', 0, 0)] + [(f's{s:.0f}', s, 0) for s in (18, self.start + 22, self.long * 0.25, self.long * 0.42, self.long * 0.58, self.long * 0.74, self.long * 0.88)]
        views += [(f'b{k}', float(w[len(w) // 2, 3]), k) for k, w in enumerate(self.ways) if k]
        out = []
        for n, s, way in views:
            if n == 'air':
                x, z = self.corner[0] + self.size[0] / 2, self.corner[1]
                out.append(f'air={x + 90:.0f},150,{z - 70:.0f},{x:.0f},0,{z + self.size[1] * 0.42:.0f},55')
                continue
            x, z, yaw = self.at(s, 0, way)
            a = math.radians(yaw)
            px, pz = x - 7.5 * math.sin(a), z - 7.5 * math.cos(a)
            tx, tz = x + 7 * math.sin(a), z + 7 * math.cos(a)
            out.append(f'{n}={px:.1f},{max(self.y(px, pz), self.y(x, z)) + 3.0:.1f},{pz:.1f},{tx:.1f},{self.y(tx, tz) + 1.1:.1f},{tz:.1f},65')
        open(os.path.join(ROOT, '..', '..', 'Logs', self.name + '_views.txt'), 'w').write(';'.join(out))
        picture(self, cells)
        return self

    def far_land(self, b, kind, reach):
        """All the ground the game does not draw itself: 4 m near the course, coarser to the horizon."""
        def steps(lo, hi):
            out, grow = list(np.arange(lo, hi + 1, 4.0)), 4.0
            a, c = lo, hi
            while c - hi < reach:
                grow *= 1.16
                a, c = a - grow, c + grow
                out = [a] + out + [c]
            return np.array(out)
        xs, zs = steps(self.corner[0], self.corner[0] + self.size[0]), steps(self.corner[1], self.corner[1] + self.size[1])
        X, Z = np.meshgrid(xs, zs)
        q = self.ask(X, Z)
        H, C = self.height_of(X, Z, q), [np.clip(a, 0, 1) for a in self.cover_of(X, Z, q)]
        # parts by place, so that what is behind the camera is not drawn
        made = {}
        for j in range(len(zs) - 1):
            for i in range(len(xs) - 1):
                u, v = (xs[i] + xs[i + 1]) / 2 - self.corner[0], (zs[j] + zs[j + 1]) / 2 - self.corner[1]
                inside = 0 <= u < self.size[0] and 0 <= v < self.size[1]
                if inside and self.live[int(v // TILE), int(u // TILE)]:
                    continue
                part = f'DECO_land{int(np.clip((u + 96) // 192, 0, 2))}{int(np.clip((v + 96) // 128, 0, 4))}__{kind}'
                verts, faces = b.parts.setdefault(part, ([], []))
                f = []
                for a, c in ((j, i), (j + 1, i), (j + 1, i + 1), (j, i + 1)):
                    key = (part, a, c)
                    if key not in made:
                        made[key] = len(verts)
                        verts.append((float(X[a, c]), float(H[a, c]), float(Z[a, c])))
                    f.append(made[key])
                faces.append(tuple(f))
                # said aloud: without a second channel Unity hands the shader the first one again
                b.__dict__.setdefault('extras', {}).setdefault(part, []).append((0.0, 0.0))
                b.uvs.setdefault(part, []).append([(float(C[0][a, c]), float(C[1][a, c])) for a, c in ((j, i), (j + 1, i), (j + 1, i + 1), (j, i + 1))])


def write_material(name, look):
    """The ground's material, written out: colours are rrggbb, the rest numbers."""
    guid = next(l.split()[1] for l in open(os.path.join(ROOT, 'Shaders', 'MineGround.shader.meta')) if l.startswith('guid'))
    colours = ''.join(f"    - {k}: {{{', '.join(f'{c}: {int(v[i:i + 2], 16) / 255:.5f}' for c, i in zip('rgb', (0, 2, 4)))}, a: 1}}\n" for k, v in sorted(look.items()) if isinstance(v, str))
    floats = ''.join(f'    - {k}: {v}\n' for k, v in sorted(look.items()) if not isinstance(v, str))
    folder = os.path.join(ROOT, 'Art', 'Arenas', 'Party', 'Materials')
    os.makedirs(folder, exist_ok=True)
    open(os.path.join(folder, name + '_ground.mat'), 'w', newline='\n').write(f'''%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!21 &2100000
Material:
  serializedVersion: 8
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_Name: {name}_ground
  m_Shader: {{fileID: 4800000, guid: {guid}, type: 3}}
  m_Parent: {{fileID: 0}}
  m_ModifiedSerializedProperties: 0
  m_ValidKeywords: []
  m_InvalidKeywords: []
  m_LightmapFlags: 4
  m_EnableInstancingVariants: 0
  m_DoubleSidedGI: 0
  m_CustomRenderQueue: -1
  stringTagMap: {{}}
  disabledShaderPasses: []
  m_LockedProperties:
  m_SavedProperties:
    serializedVersion: 3
    m_TexEnvs: []
    m_Ints: []
    m_Floats:
{floats}    m_Colors:
{colours}  m_BuildTextureStacks: []
  m_AllowLocking: 1
''')


def picture(c, cells):
    """A plan to look at: Logs/<name>_plan.ppm turned png by whoever wants it."""
    h = np.clip((c.H - np.percentile(c.H, 1)) / (np.ptp(c.H) + 1e-6), 0, 1)
    gx = np.clip(0.5 + np.gradient(c.H, axis=1) * 0.8, 0, 1)
    im = np.stack([gx * 0.7 + h * 0.3] * 3, 2)
    im[c.q.d > 0] *= (0.6, 0.75, 0.6)
    for i, j, s, yaw, way, share in cells:
        x, z = int((i + 0.5) * CELL), int((j + 0.5) * CELL)
        im[z - 1:z + 2, x - 1:x + 2] = (share * 2, 1 - share * 1.6, 0.2)
    im = (np.clip(im[::-1], 0, 1) * 255).astype(np.uint8)
    path = os.path.join(ROOT, '..', '..', 'Logs', c.name + '_plan.ppm')
    open(path, 'wb').write(b'P6\n%d %d\n255\n' % (im.shape[1], im.shape[0]) + im.tobytes())
