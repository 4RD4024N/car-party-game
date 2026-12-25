"""
Lamps and windows as units of their own, seated in a car's skin (cargrid.Skin).

A Seat takes a run of skin cells (the place a unit goes), lays them out flat and gives the unit a surface to stand on:
lift(q, level) is the point over the flat place q, 'level' out of the skin, with the skin's normal. In it
  opening()  fills the cells' corners up to a rounded opening and turns its edge in (the body's or the door's part)
  bead()     a rubber seal running round the opening, with a rounded section
  ladder()   a lens or pane: strips across from edge to edge, all quads, crowned, its border under the seal
  wall()     a housing's wall from the opening inward
Everything is built on the car's left; mirror() gives the right side.
"""
import math
import numpy as np
from mathutils import Vector
import carskin as sk


class Seat:
    def __init__(self, V, F, EF, CN, cells, flat):
        """flat(vertex index, cell) -> (a, b): the cell's corner laid out flat, metres."""
        self.V, self.F, self.CN = V, F, CN
        self.cells = cells
        self.q = {}
        for fi in cells:
            for v in F[fi][0]:
                if v not in self.q:
                    self.q[v] = np.array(flat(v, fi), float)
        self.n = {}
        for fi in cells:
            for v in F[fi][0]:
                self.n[v] = self.n.get(v, Vector()) + CN[(fi, v)]
        for v in self.n:
            self.n[v].normalize()
        tri = []
        for fi in cells:
            vs = F[fi][0]
            for k in range(1, len(vs) - 1):
                tri.append((vs[0], vs[k], vs[k + 1]))
        self.tri = tri
        self.A = np.array([self.q[t[0]] for t in tri])
        self.B = np.array([self.q[t[1]] for t in tri]) - self.A
        self.C = np.array([self.q[t[2]] for t in tri]) - self.A
        self.D = self.B[:, 0] * self.C[:, 1] - self.B[:, 1] * self.C[:, 0]
        self.D[np.abs(self.D) < 1e-12] = 1e-12
        # the border, anticlockwise in the flat
        sel = set(cells)
        nxt = {}
        for fi in cells:
            vs = F[fi][0]
            for a, b in zip(vs, vs[1:] + vs[:1]):
                if sum(g in sel for g in EF[(min(a, b), max(a, b))]) == 1:
                    nxt[a] = b
        v0 = next(iter(nxt))
        loop, v = [v0], nxt[v0]
        while v != v0:
            loop.append(v)
            v = nxt[v]
        P = np.array([self.q[v] for v in loop])
        self.flip = sk.area2(P) < 0
        if self.flip:
            loop.reverse()
        self.loop = loop
        self.P = np.array([self.q[v] for v in loop])

    def lift(self, q, level=0.0):
        """(point, normal) over the flat place q; rounded between the cells' corners (Phong tessellation)."""
        d = np.asarray(q, float) - self.A
        u = (d[:, 0] * self.C[:, 1] - d[:, 1] * self.C[:, 0]) / self.D
        w = (self.B[:, 0] * d[:, 1] - self.B[:, 1] * d[:, 0]) / self.D
        worst = np.minimum(np.minimum(u, w), 1 - u - w)
        i = int(np.argmax(worst))
        u, w = float(u[i]), float(w[i])
        k = (1 - u - w, u, w)
        t = self.tri[i]
        p = sum((self.V[v] * c for v, c in zip(t, k)), Vector())
        n = sum((self.n[v] * c for v, c in zip(t, k)), Vector()).normalized()
        if worst[i] > -0.2:
            b = sum(((p - self.n[v] * (p - self.V[v]).dot(self.n[v])) * c for v, c in zip(t, k)), Vector())
            p = p.lerp(b, 0.6)
        return p + n * level, n

    # ---- outlines ------------------------------------------------------------------------------------------------------
    def rounded(self, d, radii, turn=24.0):
        """The opening's outline: the border drawn in by d (a number, or f(flat point) for a frame of uneven width) with
        its corners rounded. radii: one radius or f(corner point) -> radius. Returns (points, for each the border
        vertex it belongs to)."""
        P, n = self.P, len(self.P)
        dist = d if callable(d) else (lambda q: d)
        e = np.roll(P, -1, 0) - P
        e /= np.linalg.norm(e, axis=1)[:, None]
        nrm = np.stack([-e[:, 1], e[:, 0]], 1)                          # inward: the loop runs anticlockwise
        ang = [math.degrees(math.atan2(e[i - 1][0] * e[i][1] - e[i - 1][1] * e[i][0], float(np.dot(e[i - 1], e[i])))) for i in range(n)]
        corners = [i for i in range(n) if abs(ang[i]) > turn]
        pts, tag = {}, {}
        inner = []
        for i in range(n):                                              # each vertex moved in along its mitre
            a, b = nrm[i - 1], nrm[i]
            k = 1 + float(np.dot(a, b))
            inner.append(P[i] + (a + b) / max(k, .3) * dist(P[i]))
        inner = np.array(inner)
        s = np.concatenate([[0], np.cumsum(np.linalg.norm(np.roll(inner, -1, 0) - inner, axis=1))])
        total = s[-1]
        cut = {}
        for i in corners:
            r = radii(P[i]) if callable(radii) else radii
            cut[i] = (r, r * math.tan(math.radians(abs(ang[i])) / 2))
        out, tags = [], []

        def along(t):
            t %= total
            j = int(np.searchsorted(s, t, side='right') - 1)
            j = min(j, n - 1)
            f = (t - s[j]) / max(s[j + 1] - s[j], 1e-9)
            return inner[j] * (1 - f) + inner[(j + 1) % n] * f

        for i in range(n):
            if i in cut:
                r, c = cut[i]
                p0, p1 = along(s[i] - c), along(s[i] + c)
                m = max(2, int(round(abs(ang[i]) / 20.0)), min(7, int(2 * c / .026)))
                for k in range(m + 1):
                    t = k / m
                    # a quarter-round as a rational Bezier: exact circle for straight edges, follows bent ones
                    w = math.cos(math.radians(abs(ang[i])) / 2)
                    b0, b1, b2 = (1 - t) ** 2, 2 * t * (1 - t) * w, t * t
                    out.append((p0 * b0 + inner[i] * b1 + p1 * b2) / (b0 + b1 + b2))
                    tags.append(i)
            else:
                near = any(min(abs(s[i] - s[j]), total - abs(s[i] - s[j])) < cut[j][1] - 1e-6 for j in cut)
                if not near:
                    out.append(inner[i])
                    tags.append(i)
        return np.array(out), tags

    @staticmethod
    def inset(L, d):
        """An outline drawn in by d, point for point."""
        e = np.roll(L, -1, 0) - L
        ln = np.linalg.norm(e, axis=1)[:, None]
        e = e / np.maximum(ln, 1e-9)
        nr = np.stack([-e[:, 1], e[:, 0]], 1)
        a = np.roll(nr, 1, 0)
        k = 1 + np.sum(a * nr, 1)
        return L + (a + nr) / np.maximum(k, .4)[:, None] * d

    # ---- meshes --------------------------------------------------------------------------------------------------------
    def face(self, part, vs, mat, normals=None, smooth=True, uv=None):
        """vs run anticlockwise in the flat; turned over where the flat is laid out mirrored."""
        if self.flip:
            vs = list(reversed(vs))
            normals = list(reversed(normals)) if normals else None
            uv = list(reversed(uv)) if uv else None
        part.face(vs, mat, normals, smooth, uv)

    def ring(self, part, loops, mats, smooth=True, normals=False):
        """Bands between outlines of equal length: loops [(points, level or f(q))]; mats one per band."""
        rows = []
        for L, lev in loops:
            row = []
            for q in L:
                p, n = self.lift(q, lev(q) if callable(lev) else lev)
                row.append((part.vert(p), n))
            rows.append(row)
        for k in range(len(rows) - 1):
            a, b = rows[k], rows[k + 1]
            m = mats if isinstance(mats, str) else mats[k]
            for i in range(len(a)):
                j = (i + 1) % len(a)
                self.face(part, [a[i][0], a[j][0], b[j][0], b[i][0]], m, [a[i][1], a[j][1], b[j][1], b[i][1]] if normals else None, smooth)
        return rows

    def opening(self, part, L, tags, mat, depth=0.007, level=0.0, inside=None, only=None):
        """The strip from the cells' border to the rounded opening, and the opening's edge turned in. mat: one, or f(q).
        inside: the material of its other side (a window's frame seen from the cabin). only(q): just those corners."""
        first = len(part.f)
        m_of = mat if callable(mat) else (lambda q: mat)
        o = [part.vert(self.V[v] + self.n[v] * level) for v in self.loop]
        on = [self.n[v] for v in self.loop]
        row = [self.lift(q, level) for q in L]
        a = [part.vert(p) for p, _n in row]
        n0, n1 = len(o), len(a)
        i, j = 0, 0                                                     # i along the opening, j along the border
        t = tags + [tags[0] + n0]
        j = tags[0]
        while i < n1 or j < tags[0] + n0:
            jj, ii = j % n0, i % n1
            ni, nj = (i + 1) % n1, (j + 1) % n0
            q = self.P[jj]
            if i < n1 and j < tags[0] + n0 and t[i + 1] == j + 1:
                self.face(part, [o[jj], o[nj], a[ni], a[ii]], m_of(q), [on[jj], on[nj], row[ni][1], row[ii][1]])
                i, j = i + 1, j + 1
            elif i < n1 and t[i + 1] <= j:
                self.face(part, [o[jj], a[ni], a[ii]], m_of(q), [on[jj], row[ni][1], row[ii][1]])
                i += 1
            else:
                self.face(part, [o[jj], o[nj], a[ii]], m_of(q), [on[jj], on[nj], row[ii][1]])
                j += 1
        if only:
            keep = [k for k in range(first, len(part.f)) if len(part.f[k]) == 3 and only(self._mid(part, part.f[k], o, a, L))]
            for name in ("f", "n", "mat", "smooth", "tex"):
                lst = getattr(part, name)
                lst[first:] = [lst[k] for k in keep]
        if inside:
            nv = dict(zip(o, on))
            nv.update({i: n for i, (_p, n) in zip(a, row)})
            for f in list(part.f[first:]):
                part.face([part.vert(part.v[i] - nv[i] * .011) for i in reversed(f)], inside, None, False)
            k = len(part.f)
            self.ring(part, [(L, -.011), (self.inset(L, .012), -.005)], inside, smooth=False)
            for i in range(k, len(part.f)):
                part.f[i].reverse()
        top = [part.vert(p) for p, _n in row]
        low = [part.vert(p - n * depth) for p, n in row]
        for i in range(n1):
            k = (i + 1) % n1
            if only and not only(L[i]):
                continue
            self.face(part, [top[i], top[k], low[k], low[i]], m_of(L[i]), None, True)

    def _mid(self, part, f, o, a, L):
        at = dict(zip(o, self.P))
        at.update(zip(a, L))
        return sum(at[i] for i in f) / len(f)

    def bead(self, part, L, width, height, mat="Rubber", sink=0.004, flat=0.0):
        """A seal round the opening: from under its edge over a rounded back and down again inside."""
        prof = [(-.0015, -sink), (width * .12, height * .7), (width * .55, height), (width + .0003, -sink * .6 + flat)]
        return self.ring(part, [(self.inset(L, d), lev) for d, lev in prof], mat)

    def wall(self, part, L, go, depths, mat):
        """A housing's wall: outlines inset by d at depth z along 'go' (a direction): depths [(d, z), ...]."""
        rows = []
        for d, z in depths:
            rows.append([part.vert(self.lift(q)[0] + go * z) for q in self.inset(L, d)])
        for a, b in zip(rows, rows[1:]):
            for i in range(len(a)):
                j = (i + 1) % len(a)
                self.face(part, [a[i], a[j], b[j], b[i]], mat, None, True)

    @staticmethod
    def span(L, x):
        """Lowest and highest b of the outline at a = x."""
        ys = []
        for p, q in zip(L, np.roll(L, -1, 0)):
            if (p[0] - x) * (q[0] - x) <= 0 and abs(p[0] - q[0]) > 1e-12:
                ys.append(p[1] + (q[1] - p[1]) * (x - p[0]) / (q[0] - p[0]))
        return (min(ys), max(ys)) if ys else None

    def ladder(self, part, L, n, rows, mat, level, lean=0.0, stops=(), keep=None, go=None, smooth=True, close=True, uv=None, face_uv=None, exact=False):
        """A lens over the outline L: n strips along it, each 'rows' (a count or fractions 0..1) from its lower to its
        upper edge. mat(a, f), level(q, to_edge, a, f): by place along (0..1 of the length, or the stop it is past) and
        fraction across. lean: the strips lean, da per db. stops: places along (flat a, at mid height) a strip must
        begin at. uv(share along, f): a texture's place. keep(a, f): only those cells. exact: a strip ends at every corner of
        the outline, so the pane fills it whatever its edges lean like (else the strips cut across a slanted end). go: a direction that replaces the normal (a housing's floor)."""
        bm = float(np.mean(L[:, 1]))
        S = np.stack([L[:, 0] - lean * (L[:, 1] - bm), L[:, 1]], 1)
        x0, x1 = float(S[:, 0].min()), float(S[:, 0].max())
        xs = set()
        marks = [x0] + sorted(stops) + [x1]
        for a, b in zip(marks, marks[1:]):
            k = max(1, int(round(n * (b - a) / (x1 - x0))))
            xs |= {a + (b - a) * i / k for i in range(k + 1)}
        if close:                                                       # the rounded ends
            for e in (.003, .012):
                xs |= {x0 + e, x1 - e}
        near = 6e-4
        if exact:
            xs |= {float(x) for x in S[:, 0]}
            near = 1.2e-3
        xs = sorted(xs)
        xs = [x for i, x in enumerate(xs) if i == 0 or x - xs[i - 1] > near]
        xs[0], xs[-1] = x0 + 2e-5, x1 - 2e-5
        fr = [i / rows for i in range(rows + 1)] if isinstance(rows, int) else list(rows)
        grid, flat = [], []
        for x in xs:
            s = self.span(S, x)
            col, qs = [], []
            for f in fr:
                b = s[0] + (s[1] - s[0]) * f
                q = np.array([x + lean * (b - bm), b])
                e = float(sk.dist_poly(q[None], L)[0])
                lv = level(q, e, x, f)
                if go is None:
                    p, nn = self.lift(q, lv)
                else:
                    p, nn = self.lift(q)
                    p = p + go * lv
                col.append(part.vert(p))
                qs.append(q)
            grid.append(col)
            flat.append(qs)
        for i in range(len(xs) - 1):
            xm = .5 * (xs[i] + xs[i + 1])
            for j in range(len(fr) - 1):
                fm = .5 * (fr[j] + fr[j + 1])
                if keep and not keep(xm, fm):
                    continue
                vs = [grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]]
                tx = None
                if uv:
                    a0, a1 = (xs[i] - x0) / (x1 - x0), (xs[i + 1] - x0) / (x1 - x0)
                    tx = [uv(a0, fr[j]), uv(a1, fr[j]), uv(a1, fr[j + 1]), uv(a0, fr[j + 1])]
                if face_uv:                                             # face_uv(four flat corners) -> their places
                    tx = face_uv([flat[i][j], flat[i + 1][j], flat[i + 1][j + 1], flat[i][j + 1]])
                self.face(part, vs, mat(xm, fm) if callable(mat) else mat, None, smooth, tx)


def mirror(Part, src):
    """The same on the car's other side."""
    P = Part()
    P.v = [Vector((-p.x, p.y, p.z)) for p in src.v]
    for f, n, m, s in zip(src.f, src.n, src.mat, src.smooth):
        P.f.append(list(reversed(f)))
        P.n.append([Vector((-q.x, q.y, q.z)) for q in reversed(n)] if n else None)
        P.mat.append(m)
        P.smooth.append(s)
    P.tex = [list(reversed(t)) if t else None for t in src.tex]
    return P


def absorb(dst, src):
    """Takes another part's mesh in."""
    k = len(dst.v)
    dst.v += [p.copy() for p in src.v]
    for f, n, m, s in zip(src.f, src.n, src.mat, src.smooth):
        dst.f.append([i + k for i in f])
        dst.n.append(n)
        dst.mat.append(m)
        dst.smooth.append(s)
    dst.tex += src.tex


# ---- outlines drawn by hand -------------------------------------------------------------------------------------------------
def dense(pts, step):
    """A closed outline with points at least every 'step'."""
    out = []
    for a, b in zip(pts, pts[1:] + pts[:1]):
        k = max(1, int(math.ceil(math.dist(a, b) / step)))
        out += [(a[0] + (b[0] - a[0]) * i / k, a[1] + (b[1] - a[1]) * i / k) for i in range(k)]
    return np.array(out)


def soft(pts, radii, step=.04, n=4):
    """A closed outline (anticlockwise) with rounded corners, points at least every 'step'."""
    return dense([(p.x, p.y) for p in sk.round_poly(list(pts), radii if isinstance(radii, (list, tuple)) else [radii] * len(pts), n)], step)


def oval(c, rx, rz, n=20):
    """An ellipse round c, anticlockwise."""
    return np.array([(c[0] + rx * math.cos(2 * math.pi * i / n), c[1] + rz * math.sin(2 * math.pi * i / n)) for i in range(n)])


def drawn(st, part, L, mat, depth, inside=None):
    """An opening of any drawn outline L in the seat's cells: each of its points is tied to the nearest corner of the border, in order all
    the way round (the least sum of squares), so that no face of the strip between them reaches over the opening."""
    area = lambda q: float(np.sum(q[:, 0] * np.roll(q[:, 1], -1) - q[:, 1] * np.roll(q[:, 0], -1)))
    assert area(L) * area(st.P) > 0, "the outline runs the other way round"
    n, nb = len(L), len(st.P)
    D = ((L[:, None, :] - st.P[None, :, :]) ** 2).sum(2)
    k0 = int(np.argmin(D[0]))
    D = D[:, [(k0 + j) % nb for j in range(nb)]]
    cost, came = D[0] + 1e3 * (np.arange(nb) > 0), []
    for i in range(1, n):
        came.append([int(np.argmin(cost[:j + 1])) for j in range(nb)])
        cost = np.minimum.accumulate(cost) + D[i]
    j = int(np.argmin(cost))
    tags = [j]
    for row in came[::-1]:
        j = row[j]
        tags.append(j)
    st.opening(part, L, [k0 + j for j in tags[::-1]], mat, depth=depth, inside=inside)
