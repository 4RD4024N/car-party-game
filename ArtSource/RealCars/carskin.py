"""Body skins from designed surfaces, drawn into exact Side / Top patches joined by a rounded seam.

Runs inside Blender with carparts. Domains: Side is (u, z) along the top-view guide, Top is height z over (x, y).
Blender space as in carparts: Z up, front toward -Y, the car's left +X, metres.
"""
import bpy, bmesh, math, bisect
import numpy as np
from mathutils import Vector
from mathutils.geometry import delaunay_2d_cdt
import carparts as cp
from carparts import Geo, lerp, clamp, smooth01


class Pchip:
    """A smooth monotone curve through (x, y) rows (x rising). kinks {index: weight 0..1}: a corner at that row
    (the slope there taken from each side by itself). Straight beyond its ends."""

    def __init__(self, xs, ys, kinks=None):
        self.x = [float(v) for v in xs]
        self.y = [float(v) for v in ys]
        n = len(self.x)
        h = [self.x[i + 1] - self.x[i] for i in range(n - 1)]
        d = [(self.y[i + 1] - self.y[i]) / h[i] for i in range(n - 1)]
        m = [0.0] * n
        m[0], m[-1] = d[0], d[-1]
        for i in range(1, n - 1):
            if d[i - 1] * d[i] > 0:
                w1, w2 = 2 * h[i] + h[i - 1], h[i] + 2 * h[i - 1]
                m[i] = (w1 + w2) / (w1 / d[i - 1] + w2 / d[i])
        self.ml = m[:-1]
        self.mr = m[1:]
        if kinks:
            for i, w in kinks.items():
                if 0 < i < n - 1 and w > 0:
                    self.mr[i - 1] = lerp(m[i], d[i - 1], w)
                    self.ml[i] = lerp(m[i], d[i], w)
        self.h = h

    def _seg(self, x):
        return max(0, min(len(self.h) - 1, bisect.bisect_right(self.x, x) - 1))

    def __call__(self, x):
        X = self.x
        if x <= X[0]:
            return self.y[0] + self.ml[0] * (x - X[0])
        if x >= X[-1]:
            return self.y[-1] + self.mr[-1] * (x - X[-1])
        i = self._seg(x)
        h = self.h[i]
        t = (x - X[i]) / h
        t2, t3 = t * t, t * t * t
        return ((2 * t3 - 3 * t2 + 1) * self.y[i] + (t3 - 2 * t2 + t) * h * self.ml[i]
                + (-2 * t3 + 3 * t2) * self.y[i + 1] + (t3 - t2) * h * self.mr[i])

    def d(self, x):
        X = self.x
        if x <= X[0]:
            return self.ml[0]
        if x >= X[-1]:
            return self.mr[-1]
        i = self._seg(x)
        h = self.h[i]
        t = (x - X[i]) / h
        t2 = t * t
        return ((6 * t2 - 6 * t) * self.y[i] / h + (3 * t2 - 4 * t + 1) * self.ml[i]
                + (-6 * t2 + 6 * t) * self.y[i + 1] / h + (3 * t2 - 2 * t) * self.mr[i])


def arc_path(pts, radii, ds=0.005):
    """A polyline with its inner corners rounded by true arcs (one radius for all or one per inner corner), as
    points about ds apart."""
    P = [Vector((p[0], p[1])) for p in pts]
    n = len(P)
    rs = list(radii) if hasattr(radii, '__len__') else [radii] * (n - 2)
    out = [P[0].copy()]

    def line(a, b):
        L = (b - a).length
        k = max(1, int(math.ceil(L / ds)))
        for i in range(1, k + 1):
            out.append(a + (b - a) * (i / k))

    cur = P[0]
    for i in range(1, n - 1):
        b, c = P[i], P[i + 1]
        d0, d1 = cur - b, c - b
        l0, l1 = d0.length, d1.length
        d0 /= l0
        d1 /= l1
        ang = math.acos(clamp(d0.dot(d1), -1.0, 1.0))
        r = rs[i - 1]
        if r <= 1e-6 or ang > math.pi - 1e-4:
            line(cur, b)
            cur = b
            continue
        t = min(r / math.tan(ang / 2), 0.98 * l0, (0.49 if i < n - 2 else 0.98) * l1)
        r = t * math.tan(ang / 2)
        p0, p1 = b + d0 * t, b + d1 * t
        ctr = b + (d0 + d1).normalized() * (r / math.sin(ang / 2))
        line(cur, p0)
        a0 = math.atan2(p0.y - ctr.y, p0.x - ctr.x)
        da = math.atan2(p1.y - ctr.y, p1.x - ctr.x) - a0
        while da > math.pi:
            da -= 2 * math.pi
        while da < -math.pi:
            da += 2 * math.pi
        k = max(2, int(math.ceil(abs(da) * r / ds)))
        for j in range(1, k + 1):
            aa = a0 + da * j / k
            out.append(Vector((ctr.x + r * math.cos(aa), ctr.y + r * math.sin(aa))))
        cur = p1
    line(cur, P[-1])
    return out


def profile(pts, radii, ds=0.01):
    P = np.array([(p.x, p.y) for p in arc_path(pts, radii, ds)])
    xs, ys = P[:, 0], P[:, 1]
    s0 = (ys[1] - ys[0]) / (xs[1] - xs[0])
    s1 = (ys[-1] - ys[-2]) / (xs[-1] - xs[-2])

    def f(x):
        if x <= xs[0]:
            return ys[0] + s0 * (x - xs[0])
        if x >= xs[-1]:
            return ys[-1] + s1 * (x - xs[-1])
        return float(np.interp(x, xs, ys))
    return f


class Guide:
    """Half of the body's outline in the top view, from the centre line at the nose round the car's left (+X) to
    the centre line at the tail, by arc length u. The outward normal is the tangent turned clockwise."""

    def __init__(self, pts):
        P = np.array([(p[0], p[1]) for p in pts], float)
        d = np.hypot(*np.diff(P, axis=0).T)
        P = P[np.concatenate(([True], d > 1e-9))]
        self.P = P
        self.s = np.concatenate(([0.0], np.cumsum(np.hypot(*np.diff(P, axis=0).T))))
        self.U = float(self.s[-1])
        T = np.gradient(P, self.s, axis=0)
        T /= np.linalg.norm(T, axis=1)[:, None]
        self.T = T

    def at(self, u):
        s = self.s
        return (float(np.interp(u, s, self.P[:, 0])), float(np.interp(u, s, self.P[:, 1])),
                float(np.interp(u, s, self.T[:, 0])), float(np.interp(u, s, self.T[:, 1])))

    def u_of_y(self, y):
        return float(np.interp(y, self.P[:, 1], self.s))

    def u_front(self, x):
        """u along the guide where the front half of the outline is x across."""
        k = int(np.argmax(self.P[:, 0]))
        return float(np.interp(x, self.P[:k, 0], self.s[:k]))

    def u_rear(self, x):
        """u along the guide (from the nose) where the rear half of the outline is x across."""
        k = int(np.argmax(self.P[:, 0]))
        return float(np.interp(x, self.P[:k:-1, 0], self.s[:k:-1]))


class Side:
    """The swept side: P(u, z) = guide(u) - normal(u) * a(u, z) + z. sections: [(u, [(z, a), ...])] - the same
    number of rows in each, bottom to top; between the stations every number runs smoothly. kinks: {row: [(u, w)]}
    - rows that are creases, and how sharp along the car."""

    def __init__(self, guide, sections, kinks=None):
        self.g = guide
        us = [s[0] for s in sections]
        n = len(sections[0][1])
        self.zf = [Pchip(us, [s[1][k][0] for s in sections]) for k in range(n)]
        self.af = [Pchip(us, [s[1][k][1] for s in sections]) for k in range(n)]
        self.kf = {k: Pchip([t[0] for t in tbl], [t[1] for t in tbl]) for k, tbl in (kinks or {}).items()}
        self._cache = {}

    def sec(self, u):
        key = round(u, 6)
        s = self._cache.get(key)
        if s is None:
            kk = {k: clamp(f(u), 0.0, 1.0) for k, f in self.kf.items()}
            s = Pchip([f(u) for f in self.zf], [f(u) for f in self.af], kk)
            self._cache[key] = s
        return s

    def a(self, u, z):
        return self.sec(u)(z)

    def zbot(self, u):
        return self.zf[0](u)

    def P(self, u, z, lift=0.0):
        x, y, tx, ty = self.g.at(u)
        a = self.sec(u)(z)
        p = Vector((x - ty * a, y + tx * a, z))
        if lift:
            p += self.nrm(u, z) * lift
        return p

    def nrm(self, u, z):
        e = 1.5e-3
        n = (self.P(u + e, z) - self.P(u - e, z)).cross(self.P(u, z + e) - self.P(u, z - e))
        n.normalize()
        return n


class Top:
    """The upward surfaces: z = the highest of the given height functions f(x, y) (lower deck, canopy)."""

    def __init__(self, *fs):
        self.fs = fs

    def z(self, x, y):
        return max(f(x, y) for f in self.fs)

    def branch(self, x, y):
        v = [f(x, y) for f in self.fs]
        return v.index(max(v))

    def P(self, x, y, lift=0.0):
        p = Vector((x, y, self.z(x, y)))
        if lift:
            p += self.nrm(x, y) * lift
        return p

    def nrm(self, x, y):
        e = 1.5e-3
        n = Vector((-(self.z(x + e, y) - self.z(x - e, y)) / (2 * e), -(self.z(x, y + e) - self.z(x, y - e)) / (2 * e), 1.0))
        n.normalize()
        return n


class Seam:
    """The rounded edge between a Side and a Top. At each station u: the corner (where the section meets the top),
    A on the side 'setback' below it, B on the top 'setback' inward, and a conic between them (k steps, fullness w).
    us is refined with the stations where the top changes from one of its surfaces to the next (a screen's foot),
    so the creases of the top can end on a border vertex."""

    def __init__(self, side, top, us, setback, k=4, w=0.75, cuts=(), cut_mat="Trim"):
        """cuts: [(u, width)] - where a panel gap crosses the edge: two stations 'width' apart, the strip between
        them of cut_mat (cut_pairs: their station indices, for the patches' gaps to end on)."""
        self.side, self.top, self.setback, self.k, self.w = side, top, setback, k, w
        self.cut_mat = cut_mat
        self.mat = None
        us = sorted(us)
        extra = []
        br = [top.branch(*self._B(u)[:2]) for u in us]
        for i in range(len(us) - 1):
            if br[i] != br[i + 1]:
                lo, hi = us[i], us[i + 1]
                for _ in range(40):
                    mid = 0.5 * (lo + hi)
                    if top.branch(*self._B(mid)[:2]) == br[i]:
                        lo = mid
                    else:
                        hi = mid
                extra.append(0.5 * (lo + hi))
        self.kinks = extra
        us = [u for u in us if all(abs(u - e) > 0.02 for e in extra)] + extra
        for uc, wd in cuts:
            us = [u for u in us if abs(u - uc) > 0.03 or u in extra] + [uc - wd / 2, uc + wd / 2]
        self.us = sorted(us)
        self.cut_pairs = [(self.us.index(uc - wd / 2), self.us.index(uc + wd / 2)) for uc, wd in cuts]
        self.rows = [self._station(u) for u in self.us]
        self.zA = [r[0].z for r in self.rows]
        self.B = [(r[-1].x, r[-1].y) for r in self.rows]

    def corner(self, u):
        s, t = self.side, self.top

        def f(z):
            p = s.P(u, z)
            return t.z(p.x, p.y) - z
        z = s.zbot(u) + 0.02
        f0 = f(z)
        while z < 3.5:
            z1 = z + 0.01
            f1 = f(z1)
            if f0 > 0 >= f1:
                lo, hi = z, z1
                for _ in range(44):
                    mid = 0.5 * (lo + hi)
                    if f(mid) > 0:
                        lo = mid
                    else:
                        hi = mid
                return 0.5 * (lo + hi)
            z, f0 = z1, f1
        raise RuntimeError("the section at u %.3f never meets the top surface" % u)

    def _frame(self, u):
        s = self.side
        zc = self.corner(u)
        x, y, tx, ty = s.g.at(u)
        nx, ny = ty, -tx
        sec = s.sec(u)
        ac = sec(zc)
        d = self.setback(u)

        def tz(n):
            return self.top.z(x + nx * n, y + ny * n)
        e = 2e-3
        st = (tz(-ac - e) - tz(-ac)) / e
        nB = -ac - d / math.sqrt(1 + st * st)
        return zc, x, y, nx, ny, sec, ac, d, tz, nB

    def _B(self, u):
        zc, x, y, nx, ny, sec, ac, d, tz, nB = self._frame(u)
        return x + nx * nB, y + ny * nB, tz(nB)

    def _station(self, u):
        zc, x, y, nx, ny, sec, ac, d, tz, nB = self._frame(u)
        az = sec.d(zc)
        zA = zc - d / math.sqrt(1 + az * az)
        aA, azA = sec(zA), sec.d(zA)
        zB = tz(nB)
        e = 2e-3
        stB = (tz(nB - e) - tz(nB + e)) / (2 * e)
        A2, B2 = Vector((-aA, zA)), Vector((nB, zB))
        dS, dT = Vector((-azA, 1.0)), Vector((1.0, -stB))
        det = dS.x * (-dT.y) + dS.y * dT.x
        C2 = Vector((-ac, zc))
        if abs(det) > 1e-6:
            r = B2 - A2
            l = (r.x * (-dT.y) + r.y * dT.x) / det
            c = A2 + dS * l
            if l > 0 and (c - A2).length < 4 * d and (c - B2).length < 4 * d:
                C2 = c
        row = [self.side.P(u, zA)]
        w = self.w
        for j in range(1, self.k):
            t = j / self.k
            b0, b1, b2 = (1 - t) ** 2, 2 * t * (1 - t) * w, t * t
            q = (A2 * b0 + C2 * b1 + B2 * b2) / (b0 + b1 + b2)
            row.append(Vector((x + nx * q.x, y + ny * q.x, q.y)))
        row.append(self.top.P(x + nx * nB, y + ny * nB))
        return row

    def emit(self, geo, mat_name="CarPaint"):
        vr = [[geo.bm.verts.new(p) for p in row] for row in self.rows]
        cols = {a for a, b in self.cut_pairs}
        fs = []
        self.cols = []      # the faces between station i and i + 1 (Panel.seam)
        for i in range(len(vr) - 1):
            m = self.cut_mat if i in cols else (self.mat(i) if self.mat else None) or mat_name
            col = []
            for j in range(self.k):
                f = geo._face((vr[i][j], vr[i + 1][j], vr[i + 1][j + 1], vr[i][j + 1]), m, True)
                if f:
                    fs.append(f)
                    col.append(f)
            self.cols.append(col)
            if i in cols:
                for row in (vr[i], vr[i + 1]):
                    for j in range(self.k):
                        e = geo.bm.edges.get((row[j], row[j + 1]))
                        if e:
                            e.smooth = False
        return fs


def area2(P):
    x, y = P[:, 0], P[:, 1]
    return 0.5 * float(np.sum(x * np.roll(y, -1) - np.roll(x, -1) * y))


def as_poly(pts):
    P = np.array([(p[0], p[1]) for p in pts], float)
    keep = np.linalg.norm(P - np.roll(P, 1, 0), axis=1) > 1e-7
    P = P[keep]
    if area2(P) < 0:
        P = P[::-1].copy()
    return P


def offset_poly(pts, d):
    P = as_poly(pts)
    e0 = P - np.roll(P, 1, 0)
    e1 = np.roll(P, -1, 0) - P
    e0 /= np.linalg.norm(e0, axis=1)[:, None]
    e1 /= np.linalg.norm(e1, axis=1)[:, None]
    n0 = np.stack([e0[:, 1], -e0[:, 0]], 1)
    n1 = np.stack([e1[:, 1], -e1[:, 0]], 1)
    m = (n0 + n1) / np.maximum(1.0 + np.sum(n0 * n1, axis=1), 0.3)[:, None]
    return P + m * d


def offset_line(pts, d):
    P = np.array([(p[0], p[1]) for p in pts], float)
    e = np.diff(P, axis=0)
    e /= np.linalg.norm(e, axis=1)[:, None]
    n = np.stack([e[:, 1], -e[:, 0]], 1)
    nn = np.vstack([n[:1], (n[:-1] + n[1:]), n[-1:]])
    den = np.concatenate(([1.0], 1.0 + np.sum(n[:-1] * n[1:], axis=1), [1.0]))
    nn[1:-1] /= np.maximum(den[1:-1], 0.3)[:, None]
    return P + nn * d


def strip(pts, width):
    a = offset_line(pts, width / 2)
    b = offset_line(pts, -width / 2)
    return np.vstack([a, b[::-1]])


def round_poly(pts, radii, n=4, closed=True):
    """Corners of a polygon / polyline rounded (radii: one for all, or one per point; 0 keeps the corner)."""
    P = [Vector((p[0], p[1])) for p in pts]
    m = len(P)
    rs = list(radii) if hasattr(radii, '__len__') else [radii] * m
    out = []
    for i in range(m):
        if (not closed and i in (0, m - 1)) or rs[i] <= 0:
            out.append(P[i])
            continue
        a, b, c = P[(i - 1) % m], P[i], P[(i + 1) % m]
        d0, d1 = a - b, c - b
        l0, l1 = d0.length, d1.length
        if l0 < 1e-9 or l1 < 1e-9:
            out.append(b)
            continue
        d0 /= l0
        d1 /= l1
        ang = math.acos(clamp(d0.dot(d1), -1.0, 1.0))
        if ang > math.pi - 1e-3 or ang < 1e-3:
            out.append(b)
            continue
        t = min(rs[i] / math.tan(ang / 2), 0.45 * l0, 0.45 * l1)
        r = t * math.tan(ang / 2)
        ctr = b + (d0 + d1).normalized() * (r / math.sin(ang / 2))
        p0, p1 = b + d0 * t, b + d1 * t
        a0 = math.atan2(p0.y - ctr.y, p0.x - ctr.x)
        da = math.atan2(p1.y - ctr.y, p1.x - ctr.x) - a0
        while da > math.pi:
            da -= 2 * math.pi
        while da < -math.pi:
            da += 2 * math.pi
        for k in range(n + 1):
            aa = a0 + da * k / n
            out.append(Vector((ctr.x + r * math.cos(aa), ctr.y + r * math.sin(aa))))
    return out


def dense(pts, step, closed=True):
    return [(p.x, p.y) for p in cp.resample([(p[0], p[1]) for p in pts], step, closed)]


def rrect(p0, q0, p1, q1, r=0.01, n=3):
    a0, a1 = min(p0, p1), max(p0, p1)
    b0, b1 = min(q0, q1), max(q0, q1)
    return round_poly([(a0, b0), (a1, b0), (a1, b1), (a0, b1)], r, n)


def capsule(p0, r0, p1, r1, n=6):
    """The outline round two circles (a teardrop when the radii differ): centres p0, p1, radii r0 >= r1."""
    dx, dy = p1[0] - p0[0], p1[1] - p0[1]
    L = math.hypot(dx, dy)
    th = math.atan2(dy, dx)
    al = math.acos(clamp((r0 - r1) / L, -1.0, 1.0))
    out = []
    for k in range(n + 1):
        a = th + al + (2 * math.pi - 2 * al) * k / n
        out.append((p0[0] + r0 * math.cos(a), p0[1] + r0 * math.sin(a)))
    m = max(2, n // 2)
    for k in range(m + 1):
        a = th - al + 2 * al * k / m
        out.append((p1[0] + r1 * math.cos(a), p1[1] + r1 * math.sin(a)))
    return out


def ring(c, r, n=20, a0=0.0, a1=360.0):
    k = n if a1 - a0 >= 360.0 else n + 1
    return [(c[0] + r * math.cos(math.radians(lerp(a0, a1, i / n))), c[1] + r * math.sin(math.radians(lerp(a0, a1, i / n)))) for i in range(k)]


def pip(P, poly):
    res = np.zeros(len(P), bool)
    if len(P) == 0:
        return res
    lo, hi = poly.min(0), poly.max(0)
    idx = np.nonzero((P[:, 0] >= lo[0]) & (P[:, 0] <= hi[0]) & (P[:, 1] >= lo[1]) & (P[:, 1] <= hi[1]))[0]
    if not len(idx):
        return res
    xs, ys = P[idx, 0][None, :], P[idx, 1][None, :]
    x0, y0 = poly[:, 0][:, None], poly[:, 1][:, None]
    x1, y1 = np.roll(poly[:, 0], -1)[:, None], np.roll(poly[:, 1], -1)[:, None]
    cond = (y0 > ys) != (y1 > ys)
    dy = np.where(np.abs(y1 - y0) < 1e-300, 1e-300, y1 - y0)
    xint = x0 + (ys - y0) * (x1 - x0) / dy
    res[idx] = (np.sum(cond & (xs < xint), axis=0) % 2) == 1
    return res


def dist_segs(P, A, B):
    out = np.full(len(P), 1e9)
    if len(P) == 0 or len(A) == 0:
        return out
    for i in range(0, len(A), 256):
        a, b = A[i:i + 256][None], B[i:i + 256][None]
        p = P[:, None, :]
        ab = b - a
        t = np.clip(np.sum((p - a) * ab, axis=-1) / np.maximum(np.sum(ab * ab, axis=-1), 1e-18), 0.0, 1.0)
        d = np.linalg.norm(p - (a + ab * t[..., None]), axis=-1).min(axis=1)
        out = np.minimum(out, d)
    return out


def dist_poly(P, poly):
    return dist_segs(P, poly, np.roll(poly, -1, 0))


class Region:
    """A closed outline in a patch. Inside it (inside 'inner': the outline drawn in by 'ramp', or given) the skin
    stands at 'level' (metres out of the base surface; negative: sunk) and takes 'mat'; the ring between outline
    and inner is the chamfer ('ramp_mat'). hole: nothing inside. Regions are painted in the order given: list a
    region after the one it lies in. sharp: (outline edge, inner edge) shaded as hard edges. level None: only the
    material changes - the skin keeps the levels of whatever lies under it (a gap's strip laid across other parts)."""

    def __init__(self, outline, level=0.0, ramp=0.0, mat=None, ramp_mat=None, hole=False, sharp=(True, True),
                 name=None, inner=None, step=0.06):
        self.out = as_poly(dense(as_poly(outline), step))
        if level is None:
            self.inn = self.out
            self.ramped = False
        elif inner is not None:
            self.inn = as_poly(dense(as_poly(inner), step))
            self.ramped = True
        elif ramp > 0:
            self.inn = offset_poly(self.out, -ramp)
            self.ramped = True
        else:
            self.inn = self.out
            self.ramped = False
        self.level, self.mat, self.ramp_mat, self.hole, self.sharp, self.name = level, mat, ramp_mat, hole, sharp, name


class Line:
    """A polyline in a patch that the mesh follows. level: its vertices stand there (the bottom of a groove);
    rel: measured from the skin under it, not from the base surface."""

    def __init__(self, pts, level=None, sharp=False, closed=False, step=0.06, rel=False):
        self.pts = np.array(dense(pts, step, closed), float)
        self.level, self.sharp, self.closed, self.rel = level, sharp, closed, rel


def groove(path, closed=False, width=0.008, depth=0.006, mat="Trim", step=0.06, start=None, end=None, short=0.015):
    """A panel gap along a path, laid OVER whatever it crosses (a flare, a lamp band): a strip of 'mat' whose
    middle is sunk 'depth' below the skin there. closed: the path is a loop. start / end: two border vertices
    (p, q) the strip's end is to stand on exactly (a gap that runs on in the next patch); the groove itself stops
    'short' before such an end. Returns (regions, lines) - list the regions after those they cross."""
    P = [(float(p[0]), float(p[1])) for p in path]
    if closed:
        a, b = offset_poly(P, width / 2), offset_poly(P, -width / 2)
        poly = [tuple(p) for p in a] + [tuple(a[0]), tuple(b[0])] + [tuple(p) for p in b[::-1]]
        return [Region(poly, level=None, mat=mat, step=step)], [Line(as_poly(P), level=-depth, sharp=True, closed=True, step=step, rel=True)]
    n = len(P)
    poly = [tuple(p) for p in strip(P, width)]
    for pair, ia, ib in ((start, 0, 2 * n - 1), (end, n - 1, n)):
        if pair is None:
            continue
        c0, c1 = Vector(pair[0]), Vector(pair[1])
        pa, pb = Vector(poly[ia]), Vector(poly[ib])
        if (pa - c0).length + (pb - c1).length > (pa - c1).length + (pb - c0).length:
            c0, c1 = c1, c0
        poly[ia], poly[ib] = (c0.x, c0.y), (c1.x, c1.y)
    V2 = [Vector(p) for p in P]
    if start is not None:
        V2[0] = V2[0] + (V2[1] - V2[0]).normalized() * short
    if end is not None:
        V2[-1] = V2[-1] + (V2[-2] - V2[-1]).normalized() * short
    return [Region(poly, level=None, mat=mat, step=step)], [Line([(p.x, p.y) for p in V2], level=-depth, sharp=True, step=step, rel=True)]


def gap(outline, islands, width=0.008, depth=0.006, mat="Trim", island_mat="CarPaint", step=0.06, name=None):
    """A panel gap as a V groove: outline is the gap's outer edge loop (the panels' common outline), islands the
    panels inside it. Returns (regions, lines)."""
    regs = [Region(offset_poly(outline, width / 2), mat=mat, step=step, sharp=(True, True))]
    lines = [Line(as_poly(outline), level=-depth, sharp=True, closed=True, step=step)]
    for isl in islands:
        regs.append(Region(offset_poly(isl, -width / 2), mat=island_mat, step=step, sharp=(True, True), name=name))
    return regs, lines


class Patch:
    pass


def mesh_patch(boundary, fP, regions=(), lines=(), grid=(), base_mat="CarPaint", clear=0.012, eps=1e-6, name="patch", snap=None):
    """Triangulates the domain inside 'boundary' ([(p, q)], closed) with every region outline and line as mesh
    edges and the 'grid' points between them (those nearer than 'clear' to an outline are left out), and lifts it
    with fP(p, q, level) -> Vector. snap(p, q) -> (p, q) puts the vertices on the border exactly where they belong
    (an outline crossing the car's centre line meets it a hair off; the mirrored half would not weld). Returns a
    Patch: co {vertex: Vector}, tris, mats, tags, sharp, bnd {boundary point index: vertex}."""
    bnd = np.array([(p[0], p[1]) for p in boundary], float)
    polys = []
    polys.append((bnd, True, 'bnd', None, False))
    for ri, r in enumerate(regions):
        if r.ramped:
            polys.append((r.out, True, 'out', ri, r.sharp[0]))
        polys.append((r.inn, True, 'in', ri, r.sharp[1]))
    for li, l in enumerate(lines):
        polys.append((l.pts, l.closed, 'line', li, l.sharp))
    vin, ein, vline, eline = [], [], [], []
    segA, segB = [], []
    for pid, (pts, closed, kind, ref, sharp) in enumerate(polys):
        base = len(vin)
        n = len(pts)
        for p in pts:
            vin.append((float(p[0]), float(p[1])))
            vline.append(pid)
        for i in range(n if closed else n - 1):
            ein.append((base + i, base + (i + 1) % n))
            eline.append(pid)
            segA.append(pts[i])
            segB.append(pts[(i + 1) % n])
    n_line_verts = len(vin)
    segA, segB = np.array(segA), np.array(segB)
    G = np.array([(p[0], p[1]) for p in grid], float).reshape(-1, 2)
    if len(G):
        ok = pip(G, bnd)
        G = G[ok]
        G = G[dist_segs(G, segA, segB) >= clear]
        for r in regions:
            if r.hole and len(G):
                G = G[~pip(G, r.inn)]
    for p in G:
        vin.append((float(p[0]), float(p[1])))
    res = delaunay_2d_cdt([Vector(p) for p in vin], ein, [], 0, eps)
    v2, e2, f2, ov, oe, _of = res
    V = np.array([(p.x, p.y) for p in v2], float)
    nv = len(V)
    vl = [set() for _ in range(nv)]
    inv = {}
    for o, ivs in enumerate(ov):
        for iv in ivs:
            inv[iv] = o
            if iv < n_line_verts:
                vl[o].add(vline[iv])
    sharp = set()
    for o, (a, b) in enumerate(e2):
        for ie in oe[o]:
            pid = eline[ie]
            vl[a].add(pid)
            vl[b].add(pid)
            if polys[pid][4]:
                sharp.add((a, b))
    if snap is not None:
        for v in range(nv):
            V[v] = snap(float(V[v, 0]), float(V[v, 1]))
    on_out, on_in, on_line = {}, {}, {}
    for v, s in enumerate(vl):
        for pid in s:
            kind, ref = polys[pid][2], polys[pid][3]
            if kind == 'out':
                on_out.setdefault(ref, []).append(v)
            elif kind == 'in':
                on_in.setdefault(ref, []).append(v)
            elif kind == 'line' and lines[ref].level is not None:
                on_line.setdefault(ref, []).append(v)
    lvl = np.zeros(nv)
    over = np.full(nv, np.nan)
    for ri, r in enumerate(regions):
        if r.level is None:
            continue
        for v in on_out.get(ri, ()):
            if np.isnan(over[v]):
                over[v] = lvl[v]
        mo = pip(V, r.out)
        mi = pip(V, r.inn) if r.ramped else mo
        rg = mo & ~mi
        if r.ramped and rg.any():
            dO, dI = dist_poly(V[rg], r.out), dist_poly(V[rg], r.inn)
            t = dO / np.maximum(dO + dI, 1e-12)
            lvl[rg] = lvl[rg] + (r.level - lvl[rg]) * t
        lvl[mi] = r.level
        for v in on_in.get(ri, ()):
            over[v] = r.level
    under = np.where(np.isnan(over), lvl, over)
    for li, vs in on_line.items():
        for v in vs:
            over[v] = under[v] + lines[li].level if lines[li].rel else lines[li].level
    lvl = np.where(np.isnan(over), lvl, over)
    T = []
    for f in f2:
        if len(f) == 3:
            T.append(f)
        else:
            for k in range(1, len(f) - 1):
                T.append((f[0], f[k], f[k + 1]))
    T = np.array(T, int).reshape(-1, 3)
    C = (V[T[:, 0]] + V[T[:, 1]] + V[T[:, 2]]) / 3.0
    keep = pip(C, bnd)
    # drop slivers along a straight stretch of the border
    e1, e2 = V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]]
    on_bnd = np.array([0 in s for s in vl], bool)
    keep &= ~(on_bnd[T].all(axis=1) & (np.abs(e1[:, 0] * e2[:, 1] - e1[:, 1] * e2[:, 0]) < 2e-6))
    names = [base_mat]
    mat = np.zeros(len(T), int)
    tag = np.full(len(T), -1, int)
    tags = []
    for ri, r in enumerate(regions):
        mo = pip(C, r.out)
        mi = pip(C, r.inn) if r.ramped else mo
        if r.ramped and r.ramp_mat:
            if r.ramp_mat not in names:
                names.append(r.ramp_mat)
            mat[mo & ~mi] = names.index(r.ramp_mat)
        if r.ramped:
            tag[mo & ~mi] = -1 if r.name is None else _tag(tags, r.name + "~")
        if r.hole:
            keep &= ~mi
            continue
        if r.mat:
            if r.mat not in names:
                names.append(r.mat)
            mat[mi] = names.index(r.mat)
        if r.name is not None:
            tag[mi] = _tag(tags, r.name)
    a = V[T[:, 0]]
    b = V[T[:, 1]]
    c = V[T[:, 2]]
    cw = ((b[:, 0] - a[:, 0]) * (c[:, 1] - a[:, 1]) - (b[:, 1] - a[:, 1]) * (c[:, 0] - a[:, 0])) < 0
    T[cw] = T[cw][:, ::-1]
    out = Patch()
    out.name = name
    out.tris = [tuple(int(i) for i in t) for t, k in zip(T, keep) if k]
    out.mats = [names[m] for m, k in zip(mat, keep) if k]
    out.tags = [tags[t] if t >= 0 else None for t, k in zip(tag, keep) if k]
    used = sorted({i for t in out.tris for i in t})
    out.co = {i: fP(V[i, 0], V[i, 1], float(lvl[i])) for i in used}
    out.uv = {i: (float(V[i, 0]), float(V[i, 1])) for i in used}
    out.sharp = [(a, b) for a, b in sharp if a in out.co and b in out.co]
    out.bnd = {i: inv[i] for i in range(len(bnd)) if i in inv and inv[i] in out.co}
    out.level = lvl
    print("PATCH %-10s verts %5d tris %5d (grid %d, outlines %d)" % (name, len(used), len(out.tris), len(G), len(polys)))
    return out


def _tag(tags, name):
    if name not in tags:
        tags.append(name)
    return tags.index(name)


def emit(geo, patch):
    bv = {i: geo.bm.verts.new(co) for i, co in patch.co.items()}
    by_tag = {}
    panel = getattr(patch, "panel", None) or [None] * len(patch.tris)
    for t, m, tg, pn in zip(patch.tris, patch.mats, patch.tags, panel):
        f = geo._face((bv[t[0]], bv[t[1]], bv[t[2]]), m, True)
        if f is None:
            continue
        if tg is not None:
            by_tag.setdefault(tg, []).append(f)
        if pn is not None:
            by_tag.setdefault(pn, []).append(f)
    for a, b in patch.sharp:
        e = geo.bm.edges.get((bv[a], bv[b]))
        if e:
            e.smooth = False
    patch.bv = bv
    return by_tag


def weld(geo, dist=3e-5, tiny=1e-4):
    """Joins the patches' shared vertices, then takes out what two outlines that all but touch leave behind: edges
    under a tenth of a millimetre and faces without area."""
    bmesh.ops.remove_doubles(geo.bm, verts=list(geo.bm.verts), dist=dist)
    bmesh.ops.dissolve_degenerate(geo.bm, edges=list(geo.bm.edges), dist=tiny)


def mirrored(geo, tags=None):
    """A new Geo: geo and its mirror image (x -> -x). tags {name: faces} -> ({name: faces}, {name: mirrored faces})."""
    order = {f: i for i, f in enumerate(geo.bm.faces)}
    out = Geo()
    a = out.stamp(geo)
    b = out.stamp(geo, mirror=True)
    ta, tb = {}, {}
    for name, fs in (tags or {}).items():
        ta[name] = [a[order[f]] for f in fs if f.is_valid and f in order]
        tb[name] = [b[order[f]] for f in fs if f.is_valid and f in order]
    return out, ta, tb


def split_off(geo, faces, name, parent, mat_name="Glass", uv_scale=1.0):
    """Moves faces out of geo into an object of their own (a window pane), with UVs in metres."""
    faces = [f for f in faces if f is not None and f.is_valid]
    if not faces:
        return None
    n = Vector((0, 0, 0))
    c = Vector((0, 0, 0))
    area = 0.0
    for f in faces:
        f.normal_update()
        ar = f.calc_area()
        n += f.normal * ar
        c += f.calc_center_median() * ar
        area += ar
    n.normalize()
    c /= area
    u_ax = Vector((0, 0, 1)).cross(n)
    if u_ax.length < 0.2:
        u_ax = Vector((1, 0, 0))
    u_ax.normalize()
    v_ax = n.cross(u_ax).normalized()
    pg = Geo()
    pg.slots = [mat_name]
    uvl = pg.bm.loops.layers.uv.new("UVMap")
    vmap = {}
    for f in faces:
        vs = []
        for v in f.verts:
            if v not in vmap:
                vmap[v] = pg.bm.verts.new(v.co)
            vs.append(vmap[v])
        try:
            nf = pg.bm.faces.new(vs)
        except ValueError:
            continue
        nf.smooth = True
        for lp in nf.loops:
            d = lp.vert.co - c
            lp[uvl].uv = (0.5 + d.dot(u_ax) * uv_scale, 0.5 + d.dot(v_ax) * uv_scale)
    bmesh.ops.delete(geo.bm, geom=faces, context='FACES')
    return pg.to_object(name, parent)


LININGS = []        # (Geo, material) of every lining() made: window_strips clears it where a door takes the skin away


def lining(geo, faces, into, thickness=0.02, mat_name="Interior"):
    """The inside of a shell: copies of the faces, turned round and set 'thickness' in, written into another Geo."""
    geo.bm.normal_update()
    vmap = {}
    out = []
    for f in faces:
        if not f.is_valid:
            continue
        vs = []
        for v in f.verts:
            if v not in vmap:
                vmap[v] = into.bm.verts.new(v.co - v.normal * thickness)
            vs.append(vmap[v])
        nf = into._face(list(reversed(vs)), mat_name, True)
        if nf:
            out.append(nf)
    LININGS.append((into, mat_name))
    return out


def stations(G, step=0.072, corner=0.036, at=()):
    """Stations along a guide: about 'step' apart, 'corner' apart where the outline turns; 'at': u values that are
    to be stations themselves (the ends of a step in the sections)."""
    us, u = [], 0.0
    while u < G.U - 0.03:
        us.append(u)
        e = 0.01
        t0, t1 = G.at(max(0.0, u - e)), G.at(min(G.U, u + e))
        kap = math.hypot(t1[2] - t0[2], t1[3] - t0[3]) / (2 * e)
        u += corner if kap > 0.8 else step
    us.append(G.U)
    at = sorted(at)
    us = [v for v in us if all(abs(v - a) > 0.02 for a in at)] + at
    return sorted(us)


class Shell:
    """A car's skin from a Side, a lower deck and a canopy (height functions f(x, y)): the rounded edge between
    side and top, both patches' borders and grids, the creases where the canopy stands on the deck (creases[0] the
    windscreen's foot, creases[1] the rear window's / the sail panels'), and build() - both halves meshed with the
    regions drawn on them, mirrored and welded. zrows: the side grid's heights. crease_x: extra x samples for each
    crease (the walls of a tunnel)."""

    def __init__(self, side, t_low, t_can, us, setback, k=3, cuts=(), zrows=(), top_step=0.075, top_w=1.1, crease_x=((), ())):
        self.side, self.G, self.U = side, side.g, side.g.U
        self.t_low, self.t_can = t_low, t_can
        self.top = Top(t_low, t_can)
        self.seam = Seam(side, self.top, us, setback, k=k, cuts=cuts)
        self.us, self.ZA, self.B = self.seam.us, self.seam.zA, self.seam.B
        self.cuts = self.seam.cut_pairs
        skip = {i for pair in self.cuts for i in pair}
        U = self.U

        def rows(zb, zt):
            return [z for z in zrows if zb + 0.02 < z < zt - 0.02]
        self.bnd_side = ([(u, side.zbot(u)) for u in self.us] + [(U, z) for z in rows(side.zbot(U), self.ZA[-1])]
                         + [(u, z) for u, z in zip(reversed(self.us), reversed(self.ZA))]
                         + [(0.0, z) for z in reversed(rows(side.zbot(0.0), self.ZA[0]))])
        self.grid_side = [(u, z) for i, u in enumerate(self.us) if 0 < i < len(self.us) - 1 and i not in skip for z in zrows]
        self.kinks = sorted(self.seam.kinks)
        self.creases = []
        for n, uk in enumerate(self.kinks):
            bx, by = self.B[self.us.index(uk)]
            extra = crease_x[n] if n < len(crease_x) else ()
            xs = sorted({bx * (1 - j / 12) for j in range(1, 13)} | {x for x in extra if x < bx - 0.01}, reverse=True)
            pts = [(bx, by)]
            for x in xs:
                lo, hi = by - 0.7, by + 0.7
                s0 = t_can(x, lo) - t_low(x, lo)
                for _ in range(50):
                    mid = 0.5 * (lo + hi)
                    if (t_can(x, mid) - t_low(x, mid)) * s0 > 0:
                        lo = mid
                    else:
                        hi = mid
                pts.append((x, 0.5 * (lo + hi)))
            self.creases.append(pts)
        self.feet = [c[-1][1] for c in self.creases]
        B = self.B
        cl = [y for y in np.arange(B[0][1] + 0.07, B[-1][1] - 0.05, top_step) if all(abs(y - f) > 0.03 for f in self.feet)]
        self.bnd_top = list(B) + [(0.0, y) for y in reversed(sorted(cl + self.feet))]
        self.grid_top = [(x, y) for x in np.arange(top_step, top_w, top_step) for y in np.arange(B[0][1], B[-1][1], top_step)]
        self.Bx, self.By = np.array([b[0] for b in B]), np.array([b[1] for b in B])
        print("STATIONS", len(self.us), "kinks at y", [round(self.G.at(k)[1], 3) for k in self.kinks], "feet y", [round(f, 3) for f in self.feet])

    def z_top(self, u):
        return float(np.interp(u, self.us, self.ZA))

    def xB(self, y):
        return float(np.interp(y, self.By, self.Bx))

    def ycr(self, n, x):
        c = self.creases[n]
        return float(np.interp(abs(x), [p[0] for p in reversed(c)], [p[1] for p in reversed(c)]))

    def cut_ends(self, n=0):
        """The border vertices a gap crossing the edge stands on: ((side patch pair), (top patch pair))."""
        i0, i1 = self.cuts[n]
        return ((self.us[i0], self.ZA[i0]), (self.us[i1], self.ZA[i1])), (self.B[i0], self.B[i1])

    def build(self, side_regions, top_regions, panels=()):
        """side_regions(left) -> (regions, lines) and top_regions() -> (regions, lines) give what is drawn on the
        patches. panels: [Panel] - the parts finish() cuts out of the skin. Returns (skin Geo, tags {"L:name" /
        "R:name": faces}); floor_pts is the left side's lower rim."""
        U = self.U
        self.panels = list(panels)
        skin, T = Geo(), {}
        for left in (True, False):
            g, tags = Geo(), {}
            R, L = side_regions(left)
            for r in R:
                tol = -0.0008 if r.level is None else 0.004        # a gap's strip may end on it, not cross it
                for p in r.out:
                    if 0.0 < p[0] < U and p[1] > self.z_top(p[0]) - tol:
                        print("WARN region %s touches the upper border at u %.3f z %.3f" % (r.name, p[0], p[1]))
                        break
            def on_side(p, q, l):
                v = self.side.P(p, q, l)
                if p == 0.0 or p == U:      # centre line stays in the mirror plane or the halves would not weld
                    v.x = 0.0
                return v
            ps = mesh_patch(self.bnd_side, on_side, R, L, self.grid_side, name="side",
                            snap=lambda p, q: (0.0 if abs(p) < 1e-4 else U if abs(p - U) < 1e-4 else p, q))
            self._claim(ps, "side")
            tags.update(emit(g, ps))
            self.seam.emit(g)
            claim_seam(tags, self.seam, self.panels)
            R, L = top_regions()
            pt = mesh_patch(self.bnd_top, lambda p, q, l: self.top.P(p, q, l), R, L, self.grid_top, name="top",
                            snap=lambda p, q: (0.0 if abs(p) < 1e-4 else p, q))
            self._claim(pt, "top")
            for k, v in emit(g, pt).items():
                tags.setdefault(k, []).extend(v)
            weld(g)
            order = {f: i for i, f in enumerate(g.bm.faces)}
            new = skin.stamp(g, mirror=not left)
            for name, fs in tags.items():
                T[("L:" if left else "R:") + name] = [new[order[f]] for f in fs if f.is_valid]
            if left:
                self.floor_pts = [ps.co[ps.bnd[i]].copy() if i in ps.bnd else None for i in range(len(self.us))]
            g.bm.free()
        weld(skin)
        self.skin, self.T = skin, T
        return skin, T

    def _claim(self, patch, which):
        claim(patch, which, self.panels)

    def tagged(self, side_, *names):
        return [f for n in names for f in self.T.get(side_ + ":" + n, []) if f.is_valid]

    def lining(self, into, z_foot, y0, y1, thickness=0.022):
        """The cabin's inside: the skin above the glass's foot z_foot(y) between y0 and y1, where the canopy is the
        top, copied turned round into another Geo."""
        skin = self.skin
        skin.bm.normal_update()
        gi = skin.slots.index("Glass") if "Glass" in skin.slots else -1
        inner = []
        for f in skin.bm.faces:
            if f.material_index == gi:
                continue
            c = f.calc_center_median()
            if y0 < c.y < y1 and c.z > z_foot(c.y) + 0.004 and self.t_can(c.x, c.y) > self.t_low(c.x, c.y) + 0.004:
                inner.append(f)
        return lining(skin, inner, into, thickness)

    def finish(self, root, panes):
        """panes: [(tag, sides "LR" / "L" / "R", object name)]: the glass split off as objects of its own, the skin
        made the 'body' object. Returns (body, pane objects)."""
        skin = self.skin
        objs = [split_off(skin, [f for s in sides for f in self.tagged(s, tag)], name, None) for tag, sides, name in panes]
        cut = self.cut_panels()
        bmesh.ops.delete(skin.bm, geom=[v for v in skin.bm.verts if not v.link_faces], context='VERTS')
        body = skin.to_object("body", root)
        objs = [o for o in objs if o]
        for o in objs + cut:
            o.parent = body
        print("SKIN tris", sum(len(p.vertices) - 2 for p in body.data.polygons), "panes", [o.name for o in objs])
        return body, objs

    def cut_panels(self):
        """The panels given to build() made objects of their own (cut_panels); their cavities stay in the skin.
        self.panel_objs: {object name: object}."""
        self.panel_objs = cut_panels(self.skin, self.T, getattr(self, "panels", ()))
        return list(self.panel_objs.values())

    def underside(self, geo, wells, x_in, z_in, mat="Underbody"):
        """Wheel wells and floor for the car's left (mirror it with Geo.both): wells [(rim points, (yc, zc))] - the
        opening's inner rim as 3D points - closed off at x_in; the floor from the lower rim to the centre line."""
        for rim, (yc, zc) in wells:
            back = [(x_in, p[1], p[2]) for p in rim]
            geo.grid([rim, back], mat, lambda c, yc=yc, zc=zc: Vector((0.0, yc - c.y, zc - c.z)))
            geo.poly(back, mat, (1, 0, 0), smooth=False)
        for i in range(len(self.us) - 1):
            a, b = self.floor_pts[i], self.floor_pts[i + 1]
            a = a if a is not None else Vector((x_in, self.G.at(self.us[i])[1], z_in))
            b = b if b is not None else Vector((x_in, self.G.at(self.us[i + 1])[1], z_in))
            if abs(b.y - a.y) < 1e-4:
                continue
            geo.poly([a, b, (0.0, b.y, b.z), (0.0, a.y, a.z)], mat, (0, 0, -1))


class Panel:
    """A crash-detachable part cut out of the skin (ARABA_MODELI_TEKNIK.md 13), the object body_panel_<name> (per_side:
    body_panel_<name>_L / _R, from the car's left (+X) and right half). It takes the faces whose middle lies inside
    'side' (an outline in the side patch's (u, z); the right half uses the same outline) or 'top' (the top patch's
    (x, y), both halves), the seam strips whose middle u lies in 'seam' (u0, u1), and the faces of the regions named
    in 'tags' (with their chamfers). sides: the halves it is cut from, "LR", "L" or "R" (a sliding door on one side
    only). Draw the outlines along the middle of the groove round the part: the cut then runs in the groove's bottom
    and nothing shows while the car is whole. A face goes to the first panel that claims it. thickness: the part's
    back lies that far in (dark PanelCavity, edges in the face's own material). cavity: what the body keeps behind
    it - a number: a copy of the part that far in, joined to the opening's rim; a Tub: walls from the opening down to
    a floor (engine bay, boot); a Box: walls straight along the car to an upright back wall (grille, tailgate); None:
    nothing; a Doorway: the open cabin, with the sill and the posts round it. limit: the angle (degrees) under which the hidden back and the cavity copy are merged into bigger faces.
    cavity_mat: the material of a number cavity."""

    def __init__(self, name, side=None, top=None, seam=None, tags=(), per_side=False, sides="LR", thickness=0.012, cavity=0.04,
                 limit=30.0, cavity_mat="PanelCavity"):
        self.name = name
        self.side = None if side is None else as_poly(side)
        self.top = None if top is None else as_poly(top)
        self.seam, self.tags, self.per_side, self.sides = seam, tuple(tags), per_side, sides
        self.thickness, self.cavity, self.limit, self.cavity_mat = thickness, cavity, limit, cavity_mat

    def objname(self, s_=None):
        return "body_panel_" + self.name + ("_" + s_ if s_ else "")


class Tub:
    """The body behind a lid: walls from the opening's edge, first 'rim' straight in along the skin's normal, then
    to a level floor at z 'floor' whose outline is the opening's held inside x in [-x, x], y in [y0, y1] (keep it
    clear of the wheel wells and the cabin). wall / floor_mat: materials (EngineBay for an engine bay, BootLiner for
    a boot). ledge: "y" - after the rim the walls first go level into the floor's y range, then straight down (a
    ledge over lamps under the lid's edge instead of a slope through them); "xy": into its x range too."""

    def __init__(self, floor, x, y0, y1, wall="EngineBay", floor_mat=None, rim=0.03, ledge=None):
        self.floor, self.x, self.y0, self.y1, self.rim, self.ledge = floor, x, y0, y1, rim, ledge
        self.wall, self.floor_mat = wall, floor_mat or wall


class Box:
    """The body behind an upright opening (grille, tailgate, a nose lid): walls from the opening's edge, first 'rim'
    in along the skin's normal, then straight along the car to an upright back wall at y 'at'. at None: only the rim
    walls (a frame round an opening into the cabin, which a back wall would hide behind the panel's window). wall /
    back: materials."""

    def __init__(self, at, wall="PanelCavity", back=None, rim=0.01):
        self.at, self.rim, self.wall, self.back = at, rim, wall, back or wall


class Doorway:
    """The body behind a door: nothing but the opening's own sides, so the cabin shows once the door is gone. From the
    foot and the ends they go level, 'rim' and then on to 'depth' inboard, the foot to 'sill' (it laps
    the edge of the cabin's floor), the front end to 'toe' (behind the dash); the top gets the rim only, along the skin's normal. Between two doors they start 'post' to either side of the cut,
    behind the doors: the post the front door shuts against. The panel also takes the strip between its top edge and
    the foot of its own window (body_panel_<name>_glass), which would be left hanging across the opening.
    rise: the height of a cabin floor that lies well over the sill: a step from the sill's inner edge up to it."""

    def __init__(self, rim=0.02, depth=0.15, sill=0.30, post=0.035, wall="PanelCavity", strip=True, rise=None, toe=0.30):
        self.rise, self.toe = rise, toe
        self.rim, self.depth, self.sill, self.post, self.wall, self.strip = rim, depth, sill, post, wall, strip


TILT = 0.003        # a cavity's rim wall leans out under the skin this far (at most 10 % of its depth): off the part's edge strip


def claim(patch, which, panels):
    """Which panel each triangle of a patch belongs to (the first whose outline holds its middle): patch.panel.
    which: "side" or "top"."""
    out = [None] * len(patch.tris)
    if panels and patch.tris:
        C = np.array([[sum(patch.uv[i][k] for i in t) / 3.0 for k in (0, 1)] for t in patch.tris])
        for pn in panels:
            poly = pn.side if which == "side" else pn.top
            if poly is None:
                continue
            for k in np.nonzero(pip(C, poly))[0]:
                if out[k] is None:
                    out[k] = "@" + pn.name
    patch.panel = out


def claim_seam(tags, seam, panels):
    """The seam's strips (Seam.emit) whose middle u lies in a panel's 'seam' range added to tags["@<name>"]."""
    for i, col in enumerate(seam.cols):
        um = 0.5 * (seam.us[i] + seam.us[i + 1])
        for pn in panels:
            if pn.seam and pn.seam[0] < um < pn.seam[1]:
                tags.setdefault("@" + pn.name, []).extend(col)
                break


def cut_panels(skin, T, panels):
    """The panels cut out of a skin Geo whose faces are tagged in T ({"L:name" / "R:name": faces}, as Shell.build
    returns; claim / claim_seam put the "@<panel>" tags there): {object name: object}, each listed in
    carparts.PROTECT. For a car that builds its own skin; Shell.finish does this itself."""
    def tagged(side_, names):
        return [f for n in names for f in T.get(side_ + ":" + n, []) if f.is_valid]
    objs, taken = {}, set()
    strips = window_strips(skin, T, panels)
    doors = {f for pn in panels if isinstance(pn.cavity, Doorway) for side_ in pn.sides for f in tagged(side_, ["@" + pn.name])}
    doors |= {f for fs in strips.values() for f in fs}
    for pn in panels:
        if isinstance(pn.cavity, Doorway):
            for side_ in pn.sides:
                P = np.array([tuple(v.co) for f in tagged(side_, ["@" + pn.name]) for v in f.verts])
                if len(P) and strips.get(pn.objname(side_)):       # where the window stays on the body, so does the wall under it
                    DOORS.append((1.0 if side_ == "L" else -1.0, P))
    posts = {}
    for pn in panels:
        if isinstance(pn.cavity, Doorway):
            pn.cavity.doors, pn.cavity.posts = doors, posts
        names = ["@" + pn.name] + [t for tg in pn.tags for t in (tg, tg + "~")]
        for s_ in (tuple(pn.sides) if pn.per_side else (None,)):
            fs = [f for side_ in ((s_,) if s_ else tuple(pn.sides)) for f in tagged(side_, names)]
            fs = [f for f in dict.fromkeys(fs + strips.get(pn.objname(s_), [])) if f.is_valid and f not in taken]
            taken.update(fs)
            ob = cut_panel(skin, fs, pn.objname(s_), pn.thickness, pn.cavity, limit=pn.limit, cavity_mat=pn.cavity_mat)
            if ob is not None:
                objs[ob.name] = ob
                cp.PROTECT.append(ob.name)
    return objs


DOORS = []          # (side sign, points of the door's skin) of every Doorway panel cut: open_sides


def open_sides(it):
    """Takes the cabin's own side walls and their capping out of 'it' along every Doorway: the door's back is the wall
    there, and with the door gone nothing is left standing in the opening. Call before 'it' becomes an object."""
    bm, mi, gone = it.bm, it.mi("Interior"), 0
    for sg, P in DOORS:
        y0, y1, zb, zt = P[:, 1].min(), P[:, 1].max(), P[:, 2].min(), P[:, 2].max()
        low = P[P[:, 2] < zb + 0.15]        # a back door's foot ends before the wheel arch: the wall stays over the arch
        high = P[P[:, 2] > 0.5 * (zb + zt)]
        full = P[P[:, 2] > zt - 0.07]       # where the door's top edge dips (a wing's end over it) only the wall closes the gap
        y0, y1 = max(high[:, 1].min(), full[:, 1].min()), high[:, 1].max()
        spans = ((max(y0, low[:, 1].min()), min(y1, low[:, 1].max()), False), (y0, y1, True))

        def edge(y):
            q = P[abs(P[:, 1] - y) < 0.06]
            if not len(q):
                return 9.0, 9.0
            i = q[:, 2].argmax()
            return abs(q[i, 0]), q[i, 2]

        def of_wall(f, cap):
            if f.material_index != mi:
                return False
            c = f.calc_center_median()
            f.normal_update()
            x, z = edge(min(max(c.y, y0), y1))
            if min(v.co.x * sg for v in f.verts) < x - 0.17:
                return False
            if cap:
                return f.normal.z > 0.7 and z - 0.08 < c.z < z + 0.06
            return f.normal.x * sg < -0.6 and zb - 0.1 < c.z < z + 0.03
        for a, b, cap in spans:
            for y in (a, b):
                fs = [f for f in bm.faces if of_wall(f, cap) and min(v.co.y for v in f.verts) < y < max(v.co.y for v in f.verts)]
                bmesh.ops.bisect_plane(bm, geom=fs + list({e for f in fs for e in f.edges}) + list({v for f in fs for v in f.verts}),
                                       dist=0.0012, plane_co=(0, y, 0), plane_no=(0, 1, 0))
            bad = [f for f in bm.faces if of_wall(f, cap) and a < f.calc_center_median().y < b]
            gone += len(bad)
            bmesh.ops.delete(bm, geom=bad, context='FACES')
    print("OPEN SIDES %d doors, %d wall faces off" % (len(DOORS), gone))


def window_strips(skin, T, panels):
    """The faces between a Doorway panel's top edge and the foot of its window, cut off square at the door's ends:
    {panel object name: [faces]}. The cabin's lining is cleared there too. Where the window is not the door's own
    object there is no strip."""
    out = {}
    bm = skin.bm
    for pn in panels:
        if not (isinstance(pn.cavity, Doorway) and pn.cavity.strip and pn.per_side):
            continue
        for s_ in pn.sides:
            name, sg = pn.objname(s_), 1.0 if s_ == "L" else -1.0
            pane = bpy.data.objects.get(name + "_glass")
            door = [f for f in T.get(s_ + ":@" + pn.name, []) if f.is_valid]
            if pane is None or not door:
                print("STRIP %s: no window of its own" % name)
                continue
            co_ = np.array([tuple(pane.matrix_world @ v.co) for v in pane.data.vertices])
            G_ = np.array([co_[a] + (co_[b] - co_[a]) * t for a, b in (e.vertices for e in pane.data.edges) for t in np.linspace(0, 1, 9)])
            foot = _foot_line(G_)
            D_ = np.array([tuple(v.co) for f in door for v in f.verts])
            # the door's ends just under its top edge (an end may lean, or run round a wheel arch)
            y0, y1 = D_[:, 1].min(), D_[:, 1].max()
            ztop = max(foot(y0), foot(y1))
            near = D_[(D_[:, 2] > np.array([foot(y) for y in D_[:, 1]]) - 0.30)]
            if len(near):
                y0, y1 = near[:, 1].min(), near[:, 1].max()
            # the door's own top edge (z, x) along y: what counts as the strip starts there and does not reach inboard
            by, bz, bx = [], [], []
            for a, b in zip(np.linspace(y0, y1, 19)[:-1], np.linspace(y0, y1, 19)[1:]):
                q = D_[(D_[:, 1] >= a - 1e-4) & (D_[:, 1] <= b + 1e-4)]
                if len(q):
                    i = q[:, 2].argmax()
                    by.append(q[i, 1]), bz.append(q[i, 2]), bx.append(abs(q[i, 0]))
            k_ = np.argsort(by)
            by, bz, bx = np.array(by)[k_], np.array(bz)[k_], np.array(bx)[k_]

            def beside(c):
                return c.x * sg > np.interp(c.y, by, bx) - 0.13 and c.z > np.interp(c.y, by, bz) - 0.05
            others = {f for k, fs in T.items() if k.split(":", 1)[1].startswith("@") for f in fs if f.is_valid}
            z0, z1 = foot(y0), foot(y1)
            planes = [((0, y0, 0), (0, 1, 0)), ((0, y1, 0), (0, 1, 0)), ((0, y0, z0), (0, -(z1 - z0), y1 - y0))]

            def near_by(f):
                c = f.calc_center_median()
                return y0 - 0.3 < c.y < y1 + 0.3 and c.z < ztop + 0.3 and beside(c)

            on_foot = G_[G_[:, 2] < np.array([foot(y) for y in G_[:, 1]]) + 0.01]
            g0, g1 = on_foot[:, 1].min(), on_foot[:, 1].max()       # beside the window stand the pillars: 'up' is not for them

            def within(f, up=0.0):
                c = f.calc_center_median()
                return y0 < c.y < y1 and c.z < foot(c.y) + (up if g0 < c.y < g1 else 0.0) and beside(c)
            for co, no in planes:
                fs = [f for f in bm.faces if f not in others and near_by(f)]
                bmesh.ops.bisect_plane(bm, geom=fs + list({e for f in fs for e in f.edges}) + list({v for f in fs for v in f.verts}),
                                       dist=0.0012, plane_co=co, plane_no=Vector(no).normalized())
            ng = [f for f in bm.faces if len(f.verts) > 4]
            if ng:
                keep = {}
                for k, fs in T.items():
                    for f in fs:
                        if f.is_valid:
                            keep.setdefault(f, []).append(k)
                got = bmesh.ops.triangulate(bm, faces=ng, quad_method='BEAUTY', ngon_method='BEAUTY')
                for new, old in got["face_map"].items():
                    for k in keep.get(old, ()):
                        if new is not old:
                            T[k].append(new)
            others = {f for k, fs in T.items() if k.split(":", 1)[1].startswith("@") for f in fs if f.is_valid}
            out[name] = [f for f in bm.faces if f not in others and within(f)]
            gone = 0
            for g, mat in LININGS:
                if not g.bm.is_valid:
                    continue
                up = 0.03               # the lining stands 'thickness' in along the normals: over the window's foot, that is up
                for co, no in planes + [((0, g0, 0), (0, 1, 0)), ((0, g1, 0), (0, 1, 0)), ((0, y0, z0 + up), planes[2][1])]:
                    fs = [f for f in g.bm.faces if near_by(f)]
                    bmesh.ops.bisect_plane(g.bm, geom=fs + list({e for f in fs for e in f.edges}) + list({v for f in fs for v in f.verts}),
                                           dist=0.0012, plane_co=co, plane_no=Vector(no).normalized())
                mi = g.mi(mat)
                wide = min(abs(p[0]) for p in G_) - 0.05       # the lining hangs just inside the glass; the rest of the cabin stays
                bad = [f for f in g.bm.faces if f.material_index == mi and within(f, up) and abs(f.calc_center_median().x) > wide]
                gone += len(bad)
                bmesh.ops.delete(g.bm, geom=bad, context='FACES')
            print("STRIP %s: %d faces, y %.3f to %.3f, up to z %.3f / %.3f; lining %d faces off" % (name, len(out[name]), y0, y1, z0, z1, gone))
    return out


def _foot_line(P):
    """The line z(y) along the lower edge of a window's points, just above that edge."""
    y0, y1 = P[:, 1].min(), P[:, 1].max()
    ys, zs = [], []
    for a, b in zip(np.linspace(y0, y1, 13)[:-1], np.linspace(y0, y1, 13)[1:]):
        q = P[(P[:, 1] >= a) & (P[:, 1] <= b)]
        if len(q):
            i = q[:, 2].argmin()
            ys.append(q[i, 1]), zs.append(q[i, 2])
    ys, zs = np.array(ys), np.array(zs)
    k = slice(2, -2) if len(ys) > 7 else slice(None)
    m, c = np.polyfit(ys[k], zs[k], 1)
    c += max(0.0, float((zs[k] - (m * ys[k] + c)).max())) + 0.0015
    return lambda y: m * y + c


def _doorway(skin, cut_e, nrm, out_v, out_e, ab, way, own):
    """The sides of a door's opening (Doorway)."""
    bm = skin.bm
    post_e = {e for e in cut_e if abs(out_e[e].y) > 0.7 and (e in way.posts or any(g.is_valid and g not in own and g in way.doors for g in e.link_faces))}
    way.posts.update(dict.fromkeys(post_e))         # the other door finds its neighbour's faces gone
    post_v = {v for e in post_e for v in e.verts}
    side_e = {e for e in cut_e if out_e[e].z < 0.6}
    side_v = {v for e in side_e for v in e.verts}
    mid, far, n = {}, {}, 0
    ym = sum(v.co.y for v in out_v) / max(1, len(out_v))
    # which way the edge runs, evened out along it: the cut zigzags in the groove, and a wall whose depth followed every
    # small edge would have teeth
    by_v = {}
    for e in cut_e:
        for v in e.verts:
            by_v.setdefault(v, []).append(e)
    even = {v: d.copy() for v, d in out_v.items()}
    for _ in range(6):
        even = {v: (even[v] + sum((even[e.other_vert(v)] for e in by_v[v]), Vector())).normalized() for v in even}
    foot_v = {v for v in side_v - post_v if even[v].z < -0.6}
    toe_v = {v for v in side_v - post_v if v.co.y < ym}
    for e in cut_e:
        for v in e.verts:
            if v not in mid:
                p = _lean(v, nrm, out_v, way.rim)
                if v in side_v:         # level: the normals in a groove's corner would bend the post and the sill
                    p = v.co + out_v.get(v, Vector()) * TILT
                    p.x = v.co.x - math.copysign(way.rim, v.co.x)
                if v in post_v:
                    s = 1.0 if sum(out_e[k].y for k in post_e if v in k.verts) > 0 else -1.0
                    p.y -= s * way.post
                mid[v] = bm.verts.new(p)
        if e in side_e:
            for v in e.verts:
                if v not in far:
                    m = mid[v].co
                    far[v] = bm.verts.new((m.x - math.copysign((way.sill if v in foot_v else way.toe if v in toe_v else way.depth) - way.rim, m.x), m.y, m.z))
    for e in cut_e:
        a, b = ab(e)
        f = _rim_wall(skin, e, a, b, mid[a], mid[b], way.wall, out_e)
        if f and e in post_e:           # the post's face looks out of the car, and has one that looks into it
            Geo._orient(f, (math.copysign(1.0, a.co.x), 0, 0))
            q = [bm.verts.new(v.co - Vector((math.copysign(0.004, v.co.x), 0, 0))) for v in (a, b, mid[b], mid[a])]
            g = skin._face(q, way.wall, False)
            if g:
                Geo._orient(g, (-math.copysign(1.0, a.co.x), 0, 0))
        n += bool(f)
        if e in side_e:
            f = skin._face((mid[a], mid[b], far[b], far[a]), way.wall, False)
            if f:
                Geo._orient(f, -out_e[e])
                n += 1
            if way.rise is not None and a in foot_v and b in foot_v:
                up = [bm.verts.new((far[v].co.x, far[v].co.y, max(way.rise, far[v].co.z + 0.001))) for v in (a, b)]
                f = skin._face((far[a], far[b], up[1], up[0]), way.wall, False)
                if f:
                    Geo._orient(f, (math.copysign(1.0, a.co.x), 0, 0))
                    n += 1
    return "doorway (%d faces, post %d edges)" % (n, len(post_e))


def _loops(edges):
    """Boundary edges grouped by connection: [[edge, ...], ...]."""
    by_v = {}
    for e in edges:
        for v in e.verts:
            by_v.setdefault(v, []).append(e)
    seen, out = set(), []
    for e in edges:
        if e in seen:
            continue
        comp, todo = [], [e]
        seen.add(e)
        while todo:
            x = todo.pop()
            comp.append(x)
            for v in x.verts:
                for y in by_v[v]:
                    if y not in seen:
                        seen.add(y)
                        todo.append(y)
        out.append(comp)
    return out


def _thin_out(bm, faces, keep, limit, hold=()):
    """Merges the nearly flat stretches of a copied surface (its boundary 'keep' untouched, the edges 'hold' kept)."""
    fs = set(f for f in faces if f is not None and f.is_valid)
    hold = set(hold)
    edges = [e for e in {e for f in fs for e in f.edges} if len(e.link_faces) == 2 and all(g in fs for g in e.link_faces) and e not in hold]
    verts = [v for v in {v for f in fs for v in f.verts} if v not in keep and all(g in fs for g in v.link_faces)]
    if edges:
        bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(limit), use_dissolve_boundaries=False, verts=verts, edges=edges, delimit=set())


def _relax(bm, verts, n, factor=0.5):
    verts = [v for v in verts if v.is_valid]
    for _ in range(n):
        bmesh.ops.smooth_vert(bm, verts=verts, factor=factor, use_axis_x=True, use_axis_y=True, use_axis_z=True)


def _outward(e, face):
    """The direction from a face across its edge e, square to the edge and to the skin's normal there: toward the
    face on the other side where there is one (a cut along a groove's wall would leave the face's own plane no
    side to tell), else away from the face's middle."""
    a, b = e.verts[0].co, e.verts[1].co
    t = (b - a).normalized()
    n = (e.verts[0].normal + e.verts[1].normal).normalized()
    other = [g for g in e.link_faces if g is not face]
    d = (sum((g.calc_center_median() for g in other), Vector()) / len(other) if other else 0.5 * (a + b)) - face.calc_center_median()
    for k in (t, n):
        if k.length > 1e-9:
            d -= k * d.dot(k)
    return d.normalized() if d.length > 1e-9 else d


def _ring(cut_e, ab):
    """The opening's edge as one loop of vertices in the part's winding, and {vertex: next vertex}."""
    nxt = {}
    for e in cut_e:
        a, b = ab(e)
        nxt[a] = b
    if not nxt:
        return [], nxt
    start = next(iter(nxt))
    ring, v = [], start
    while True:
        ring.append(v)
        v = nxt.get(v)
        if v is None or v is start or len(ring) > len(nxt):
            break
    if v is not start:
        print("WARN cavity: the opening's edge is not one closed loop (%d of %d edges)" % (len(ring), len(nxt)))
    return ring, nxt


def cut_panel(skin, faces, name, thickness=0.012, cavity=0.04, back_mat="PanelCavity", limit=30.0, cavity_mat="PanelCavity"):
    """Moves faces of the skin Geo into an object of their own: the part (its faces as they were), a back 'thickness'
    in along the skin's normals, and edges joining the two round every border (the opening's and a window's hole
    alike), each facing away from the part. The skin keeps a cavity (see Panel) whose rim stands on the opening's
    vertices and leans out under the skin. limit: see Panel. Prints a PANEL line. Returns the object (no parent)."""
    faces = [f for f in dict.fromkeys(faces) if f is not None and f.is_valid]
    if not faces:
        print("WARN panel %s: no faces" % name)
        return None
    bm = skin.bm
    bm.normal_update()
    fset = set(faces)
    verts = list(dict.fromkeys(v for f in faces for v in f.verts))
    nrm = {v: v.normal.copy() for v in verts}
    bnd = [e for e in dict.fromkeys(e for f in faces for e in f.edges) if sum(g in fset for g in e.link_faces) == 1]
    own = {e: next(g for g in e.link_faces if g in fset) for e in bnd}
    loops = _loops(bnd)
    outer = [l for l in loops if any(len(e.link_faces) > 1 for e in l)]     # loops on the opening (not a hole of the part)
    holes = [l for l in loops if l not in outer]
    cut_e = [e for e in bnd if len(e.link_faces) > 1]
    rim_v = {v for l in outer for e in l for v in e.verts}
    bnd_v = {v for e in bnd for v in e.verts}
    out_e = {e: _outward(e, own[e]) for e in bnd}
    out_v = {}
    for e in cut_e:
        for v in e.verts:
            out_v[v] = out_v.get(v, Vector()) + out_e[e]
    for v, d in out_v.items():
        d -= nrm[v] * d.dot(nrm[v])
        out_v[v] = d.normalized() if d.length > 1e-9 else d

    def ab(e):
        """The edge's vertices in the order the part's face runs along it."""
        a, b = e.verts
        for lp in own[e].loops:
            if lp.vert is a and lp.link_loop_next.vert is b:
                return a, b
        return b, a

    P = Geo()
    fv = {v: P.bm.verts.new(v.co) for v in verts}
    for f in faces:
        P._face([fv[v] for v in f.verts], skin.slots[f.material_index], f.smooth)
    for e in {e for f in faces for e in f.edges}:
        if not e.smooth:
            ne = P.bm.edges.get((fv[e.verts[0]], fv[e.verts[1]]))
            if ne:
                ne.smooth = False
    front_tris = P.tris()
    bv = {v: P.bm.verts.new(v.co - nrm[v] * thickness) for v in verts}
    back = [P._face([bv[v] for v in reversed(f.verts)], back_mat, True) for f in faces]
    for e in bnd:
        a, b = ab(e)
        q = P._face((fv[b], fv[a], bv[a], bv[b]), skin.slots[own[e].material_index], False)
        if q:
            Geo._orient(q, out_e[e])
    _relax(P.bm, [bv[v] for v in verts if v not in bnd_v], 3)
    _thin_out(P.bm, back, {bv[v] for v in bnd_v}, limit)
    ng = [f for f in P.bm.faces if len(f.verts) > 4]
    if ng:
        bmesh.ops.triangulate(P.bm, faces=ng, quad_method='BEAUTY', ngon_method='BEAUTY')
    mn = Vector((min(v.co.x for v in verts), min(v.co.y for v in verts), min(v.co.z for v in verts)))
    mx = Vector((max(v.co.x for v in verts), max(v.co.y for v in verts), max(v.co.z for v in verts)))
    tris = P.tris()
    t0 = skin.tris() - sum(len(f.verts) - 2 for f in faces)
    if cavity is None:
        kind = "none"
    elif isinstance(cavity, Doorway):
        kind = _doorway(skin, cut_e, nrm, out_v, out_e, ab, cavity, fset)
    elif isinstance(cavity, Tub):
        kind = _tub(skin, cut_e, nrm, out_v, out_e, ab, cavity)
    elif isinstance(cavity, Box):
        kind = _box(skin, cut_e, nrm, out_v, out_e, ab, cavity)
    else:
        kind = _cavity(skin, faces, verts, nrm, out_v, out_e, rim_v, cut_e, holes, ab, cavity, limit, cavity_mat, thickness)
    bmesh.ops.delete(bm, geom=faces, context='FACES')
    ob = P.to_object(name, None)
    print("PANEL %-24s tris %5d (face %d, back and edges %d)  size %.2f x %.2f x %.2f m  centre (%.2f %.2f %.2f)  "
          "rim %d edges (%d on the opening), holes %d; cavity %s, %d tris" % (
              name, tris, front_tris, tris - front_tris, mx.x - mn.x, mx.y - mn.y, mx.z - mn.z,
              (mn.x + mx.x) / 2, (mn.y + mx.y) / 2, (mn.z + mx.z) / 2, len(bnd), len(cut_e), len(holes), kind, skin.tris() - t0))
    return ob


def _lean(v, nrm, out_v, depth):
    """Where a cavity's rim wall reaches 'depth' in from the opening's vertex v: along the normal, leaning out (TILT)."""
    return v.co - nrm[v] * depth + out_v.get(v, Vector()) * min(TILT, 0.1 * depth)


def _rim_wall(skin, e, a, b, a2, b2, mat, out_e):
    """A quad of a cavity's wall from the opening's edge e (a, b) in to (a2, b2), facing into the opening."""
    f = skin._face((a, b, b2, a2), mat, False)
    if f:
        Geo._orient(f, -out_e[e])
    return f


def _cavity(skin, faces, verts, nrm, out_v, out_e, rim_v, cut_e, holes, ab, cavity, limit, mat, thickness):
    bm = skin.bm
    cv = {v: bm.verts.new(_lean(v, nrm, out_v, cavity)) for v in verts}
    fs = [skin._face([cv[v] for v in f.verts], mat, True) for f in faces]
    hole_e = []
    for l in holes:
        for e in l:
            ne = bm.edges.get((cv[e.verts[0]], cv[e.verts[1]]))
            if ne:
                hole_e.append(ne)
    if hole_e:
        got = bmesh.ops.holes_fill(bm, edges=hole_e, sides=0)
        mi = skin.mi(mat)
        for f in got["faces"]:
            f.material_index = mi
            fs.append(f)
    _relax(bm, [cv[v] for v in verts if v not in rim_v], 6)
    least = min(cavity, thickness + 0.006)
    for v in verts:         # smoothed, but still behind the part's back (a deep recess in the part would come through)
        d = (v.co - cv[v].co).dot(nrm[v])
        if v not in rim_v and d < least:
            cv[v].co -= nrm[v] * (least - d)
    walls = []
    for e in cut_e:
        a, b = ab(e)
        walls.append(_rim_wall(skin, e, a, b, cv[a], cv[b], mat, out_e))
    kept = _sparse(cut_e, ab, cv)
    hold = [bm.edges.get((v, cv[v])) for v in kept]
    _thin_out(bm, fs + walls, set(rim_v) | {cv[v] for v in rim_v if v in kept or v not in out_v}, limit, hold)
    _triangulate(bm, _new_faces(bm, mat, skin))
    return "%.0f mm" % (1000 * cavity)


SPARSE = (0.20, 15.0)       # a cavity's rim wall keeps a vertex at its foot at least every 200 mm and wherever it turns 15 degrees


def _sparse(cut_e, ab, cv, step=SPARSE[0], turn=SPARSE[1]):
    """The opening's vertices where a cavity's rim wall keeps its foot (cv: the foot of each); the feet between two
    of them are laid on the straight line from one to the other, so thinning the wall merges it into strips no
    longer than 'step' that bend no more than 'turn' degrees, at the foot or at the top (a long or bent strip's
    triangles would cut corners or fold over)."""
    nxt, prv = {}, {}
    for e in cut_e:
        a, b = ab(e)
        nxt[a], prv[b] = b, a
    deg = {}
    for e in cut_e:
        for v in e.verts:
            deg[v] = deg.get(v, 0) + 1
    kept, seen = set(), set()
    cos_t = math.cos(math.radians(turn))
    for s0 in [v for v in nxt if v not in prv] + list(nxt):
        if s0 in seen:
            continue
        chain, v = [s0], nxt.get(s0)
        seen.add(s0)
        while v is not None and v not in seen:
            chain.append(v)
            seen.add(v)
            v = nxt.get(v)
        closed = v is s0
        if closed:
            chain.append(s0)
        anchor = {0, len(chain) - 1} | {i for i, v in enumerate(chain) if deg.get(v, 0) != 2}
        k, i = 0, 1
        def straight(pts, k, i):
            d, d0 = pts(i) - pts(k), pts(k + 1) - pts(k)
            return d.length < 1e-9 or d0.length < 1e-9 or d.normalized().dot(d0.normalized()) >= cos_t
        while i < len(chain):
            foot = lambda j: cv[chain[j]].co
            top = lambda j: chain[j].co
            ok = (foot(i) - foot(k)).length <= step and straight(foot, k, i) and straight(top, k, i)
            if i in anchor or not ok:
                j = i if (i in anchor and ok) or i == k + 1 else i - 1
                _lay(chain[k:j + 1], cv)
                kept.add(chain[k])
                kept.add(chain[j])
                k = j
                i = j + 1
            else:
                i += 1
    return kept


def _lay(run, cv):
    """The feet between run[0] and run[-1] laid on the straight line between them (spaced as they were)."""
    if len(run) < 3:
        return
    P = [cv[v].co.copy() for v in run]
    L = [0.0]
    for i in range(1, len(P)):
        L.append(L[-1] + (P[i] - P[i - 1]).length)
    if L[-1] < 1e-9:
        return
    for v, l in zip(run[1:-1], L[1:-1]):
        cv[v].co = P[0].lerp(P[-1], l / L[-1])


def _new_faces(bm, mat, skin):
    """The skin's n-gons of a cavity's material (thinning leaves them; the faces it merged are new ones)."""
    mi = skin.slots.index(mat)
    return [f for f in bm.faces if f.material_index == mi and len(f.verts) > 4]


def _triangulate(bm, faces):
    """N-gons split into triangles that all face the way the n-gon did (a bent n-gon's split may fold one over)."""
    ng = [f for f in dict.fromkeys(faces) if f.is_valid and len(f.verts) > 4]
    if not ng:
        return
    for f in ng:
        f.normal_update()
    want = {f: f.normal.copy() for f in ng}
    got = bmesh.ops.triangulate(bm, faces=ng, quad_method='BEAUTY', ngon_method='BEAUTY')
    for t, f in got["face_map"].items():
        t.normal_update()
        if f in want and t.normal.dot(want[f]) < 0:
            t.normal_flip()


def _floor(skin, q, z, mat):
    """A level floor at z over the outline q [(x, y)]: (its vertices for each point of q, its triangle count)."""
    bm = skin.bm
    n = len(q)
    v2, _e2, f2, ov, _oe, _of = delaunay_2d_cdt([Vector(p) for p in q], [(i, (i + 1) % n) for i in range(n)], [], 0, 1e-5)
    fl = [bm.verts.new((p.x, p.y, z)) for p in v2]
    inv = {}
    for o, ivs in enumerate(ov):
        for iv in ivs:
            inv[iv] = o
    poly = as_poly(q)
    nfl = 0
    for f in f2:
        for k in range(1, len(f) - 1):
            t = (f[0], f[k], f[k + 1])
            cx = sum(v2[i].x for i in t) / 3.0
            cy = sum(v2[i].y for i in t) / 3.0
            if pip(np.array([(cx, cy)]), poly)[0]:
                nf = skin._face([fl[i] for i in t], mat, False)
                if nf:
                    Geo._orient(nf, (0, 0, 1))
                    nfl += 1
    return [fl[inv[i]] for i in range(n)], fl, nfl


def _tub(skin, cut_e, nrm, out_v, out_e, ab, tub):
    """Walls from the opening's edge to a floor (Tub)."""
    bm = skin.bm
    ring, nxt = _ring(cut_e, ab)
    if not ring:
        return "none"
    n = len(ring)
    q = [(clamp(v.co.x, -tub.x, tub.x), clamp(v.co.y, tub.y0, tub.y1)) for v in ring]
    bot, fl, nfl = _floor(skin, q, tub.floor, tub.floor_mat)
    if not nfl:
        print("WARN tub: no floor (the opening's outline held in the floor's range has no area; an upright opening takes a Box)")
    mid = [bm.verts.new(_lean(v, nrm, out_v, tub.rim)) for v in ring]
    lvl = mid
    if tub.ledge:
        lvl = []
        for m in mid:
            c = m.co
            p = Vector((clamp(c.x, -tub.x, tub.x) if tub.ledge == "xy" else c.x, clamp(c.y, tub.y0, tub.y1), c.z))
            lvl.append(m if (p - c).length < 0.002 else bm.verts.new(p))
    for i in range(n):
        j = (i + 1) % n
        if ring[j] is not nxt.get(ring[i]):
            continue
        e = bm.edges.get((ring[i], ring[j]))
        _rim_wall(skin, e, ring[i], ring[j], mid[i], mid[j], tub.wall, out_e)
        if lvl[i] is not mid[i] or lvl[j] is not mid[j]:
            skin._face((mid[i], mid[j], lvl[j], lvl[i]), tub.wall, False)
        skin._face((lvl[i], lvl[j], bot[j], bot[i]), tub.wall, False)
    for p in fl:
        if not p.link_faces:
            bm.verts.remove(p)
    return "%stub (floor z %.2f, %d floor tris)" % ("ledge " if tub.ledge else "", tub.floor, nfl)


def _box(skin, cut_e, nrm, out_v, out_e, ab, box):
    """Walls from the opening's edge straight along the car to an upright back wall (Box)."""
    bm = skin.bm
    ring, nxt = _ring(cut_e, ab)
    if not ring:
        return "none"
    n = len(ring)
    mid = [bm.verts.new(_lean(v, nrm, out_v, box.rim)) for v in ring]
    if box.at is None:
        for i in range(n):
            j = (i + 1) % n
            if ring[j] is nxt.get(ring[i]):
                _rim_wall(skin, bm.edges.get((ring[i], ring[j])), ring[i], ring[j], mid[i], mid[j], box.wall, out_e)
        return "frame %.0f mm deep" % (1000 * box.rim)
    q = [(m.co.x, m.co.z) for m in mid]
    v2, _e2, f2, ov, _oe, _of = delaunay_2d_cdt([Vector(p) for p in q], [(i, (i + 1) % n) for i in range(n)], [], 0, 1e-5)
    bk = [bm.verts.new((p.x, box.at, p.y)) for p in v2]
    inv = {iv: o for o, ivs in enumerate(ov) for iv in ivs}
    poly = as_poly(q)
    face_y = -1.0 if box.at > sum(m.co.y for m in mid) / n else 1.0
    nb = 0
    for f in f2:
        for k in range(1, len(f) - 1):
            t = (f[0], f[k], f[k + 1])
            c = (sum(v2[i].x for i in t) / 3.0, sum(v2[i].y for i in t) / 3.0)
            if pip(np.array([c]), poly)[0]:
                nf = skin._face([bk[i] for i in t], box.back, False)
                if nf:
                    Geo._orient(nf, (0, face_y, 0))
                    nb += 1
    back = [bk[inv[i]] for i in range(n)]
    for i in range(n):
        j = (i + 1) % n
        if ring[j] is not nxt.get(ring[i]):
            continue
        e = bm.edges.get((ring[i], ring[j]))
        _rim_wall(skin, e, ring[i], ring[j], mid[i], mid[j], box.wall, out_e)
        skin._face((mid[i], mid[j], back[j], back[i]), box.wall, False)
    for p in bk:
        if not p.link_faces:
            bm.verts.remove(p)
    return "box to y %.2f (%d back tris)" % (box.at, nb)


def clip_poly(pts, axis, value, keep_below=True):
    """The part of a closed outline on one side of the line p[axis] = value (a door's outline cut where the next
    door begins)."""
    P = [(float(p[0]), float(p[1])) for p in pts]
    out = []
    s = 1.0 if keep_below else -1.0
    for i in range(len(P)):
        a, b = P[i], P[(i + 1) % len(P)]
        da, db = s * (value - a[axis]), s * (value - b[axis])
        if da >= 0:
            out.append(a)
        if (da >= 0) != (db >= 0):
            t = da / (da - db)
            out.append((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t))
    return out
