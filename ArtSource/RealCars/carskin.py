"""
Body skins from designed surfaces (used by gen_sedan_sports.py; runs inside Blender with carparts).

Where carparts.loft() smooths a coarse cage, this module evaluates the car's surfaces exactly and draws the parts
INTO them:

  Guide     the body's outline in the top view (half of it, nose to tail), with its arc length u
  Side      everything that looks sideways, forward or back: a section (inward offset a over height z) swept along
            the guide, so bumper lines run round the corners. Domain (u, z).
  Top       everything that looks up: bonnet, screens, roof, boot lid as a height z over (x, y)
  Seam      the edge between the two (wing top, screen pillar, roof rail, rear pillar, boot edge), found as their
            intersection and rounded with a conic blend strip; its stations are the shared border of both patches
  Region    a closed outline drawn in a patch's domain: its own material, raised or sunk ('level') with a chamfer
            ('ramp') - a wheel arch flare, a lamp lens, a window pane, a grille mouth
  Line      a polyline drawn in a patch: a crease, or (with a level) the bottom of a panel gap
  mesh_patch()   triangulates a domain with all its outlines as mesh edges (constrained Delaunay) and lifts it
                 onto the surface; emit() writes it into a carparts.Geo

Blender space as in carparts: Z up, front toward -Y, the car's left +X, metres.
"""
import bpy, bmesh, math, bisect
import numpy as np
from mathutils import Vector
from mathutils.geometry import delaunay_2d_cdt
import carparts as cp
from carparts import Geo, lerp, clamp, smooth01


# ====================================================================================================== curves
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
    """y = f(x) through a rounded polyline (x rising); straight beyond its ends."""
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
        """u of the point at |x| on the nose (before the widest point)."""
        k = int(np.argmax(self.P[:, 0]))
        return float(np.interp(x, self.P[:k, 0], self.s[:k]))

    def u_rear(self, x):
        k = int(np.argmax(self.P[:, 0]))
        return float(np.interp(x, self.P[:k:-1, 0], self.s[:k:-1]))


# ====================================================================================================== surfaces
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
        self.mat = None                 # mat(i) -> the material of the strip between stations i and i + 1 (None: the skin's)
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
        # a station too close to a kink would make a sliver
        us = [u for u in us if all(abs(u - e) > 0.02 for e in extra)] + extra
        for uc, wd in cuts:
            us = [u for u in us if abs(u - uc) > 0.03 or u in extra] + [uc - wd / 2, uc + wd / 2]
        self.us = sorted(us)
        self.cut_pairs = [(self.us.index(uc - wd / 2), self.us.index(uc + wd / 2)) for uc, wd in cuts]
        self.rows = [self._station(u) for u in self.us]
        self.zA = [r[0].z for r in self.rows]
        self.B = [(r[-1].x, r[-1].y) for r in self.rows]

    def corner(self, u):
        """Height at which the section, followed upward, first meets the top surface."""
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
        for i in range(len(vr) - 1):
            m = self.cut_mat if i in cols else (self.mat(i) if self.mat else None) or mat_name
            for j in range(self.k):
                f = geo._face((vr[i][j], vr[i + 1][j], vr[i + 1][j + 1], vr[i][j + 1]), m, True)
                if f:
                    fs.append(f)
            if i in cols:
                for row in (vr[i], vr[i + 1]):
                    for j in range(self.k):
                        e = geo.bm.edges.get((row[j], row[j + 1]))
                        if e:
                            e.smooth = False
        return fs


# ====================================================================================================== 2D helpers
def area2(P):
    x, y = P[:, 0], P[:, 1]
    return 0.5 * float(np.sum(x * np.roll(y, -1) - np.roll(x, -1) * y))


def as_poly(pts):
    """A closed outline as an (n, 2) array, counter-clockwise, without doubled points."""
    P = np.array([(p[0], p[1]) for p in pts], float)
    keep = np.linalg.norm(P - np.roll(P, 1, 0), axis=1) > 1e-7
    P = P[keep]
    if area2(P) < 0:
        P = P[::-1].copy()
    return P


def offset_poly(pts, d):
    """A closed outline moved outward by d (inward when negative)."""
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
    """An open polyline moved to its right (d > 0) or left."""
    P = np.array([(p[0], p[1]) for p in pts], float)
    e = np.diff(P, axis=0)
    e /= np.linalg.norm(e, axis=1)[:, None]
    n = np.stack([e[:, 1], -e[:, 0]], 1)
    nn = np.vstack([n[:1], (n[:-1] + n[1:]), n[-1:]])
    den = np.concatenate(([1.0], 1.0 + np.sum(n[:-1] * n[1:], axis=1), [1.0]))
    nn[1:-1] /= np.maximum(den[1:-1], 0.3)[:, None]
    return P + nn * d


def strip(pts, width):
    """The closed outline of a band 'width' wide along an open polyline."""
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
    """Points added along the edges so none is longer than step."""
    return [(p.x, p.y) for p in cp.resample([(p[0], p[1]) for p in pts], step, closed)]


def rrect(p0, q0, p1, q1, r=0.01, n=3):
    """A rounded rectangle between two corners."""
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
    """Which of the points P (n, 2) lie inside the polygon (m, 2)."""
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
    """Distance of each point P (n, 2) to the nearest of the segments A-B (m, 2)."""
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


# ====================================================================================================== regions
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
    polys = []                                   # (points, closed, kind, ref, sharp)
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
    # which outlines every vertex lies on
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
    # levels, painted in order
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
    # triangles: inside the border, their material by the innermost region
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
    # a sliver along a nearly straight stretch of the border (three border vertices in line) is not part of the patch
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
    # orientation: counter-clockwise in the domain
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
    """Writes a patch into a Geo. Returns {tag: [faces]}."""
    bv = {i: geo.bm.verts.new(co) for i, co in patch.co.items()}
    by_tag = {}
    for t, m, tg in zip(patch.tris, patch.mats, patch.tags):
        f = geo._face((bv[t[0]], bv[t[1]], bv[t[2]]), m, True)
        if f is None:
            continue
        if tg is not None:
            by_tag.setdefault(tg, []).append(f)
    for a, b in patch.sharp:
        e = geo.bm.edges.get((bv[a], bv[b]))
        if e:
            e.smooth = False
    patch.bv = bv
    return by_tag


# ====================================================================================================== after the skin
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
    return out


# ====================================================================================================== the whole shell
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
        """Half width of the top patch's border at y (along the car's side)."""
        return float(np.interp(y, self.By, self.Bx))

    def ycr(self, n, x):
        """y of crease n at |x|."""
        c = self.creases[n]
        return float(np.interp(abs(x), [p[0] for p in reversed(c)], [p[1] for p in reversed(c)]))

    def cut_ends(self, n=0):
        """The border vertices a gap crossing the edge stands on: ((side patch pair), (top patch pair))."""
        i0, i1 = self.cuts[n]
        return ((self.us[i0], self.ZA[i0]), (self.us[i1], self.ZA[i1])), (self.B[i0], self.B[i1])

    def build(self, side_regions, top_regions):
        """side_regions(left) -> (regions, lines) and top_regions() -> (regions, lines) give what is drawn on the
        patches. Returns (skin Geo, tags {"L:name" / "R:name": faces}); floor_pts is the left side's lower rim."""
        U = self.U
        skin, T = Geo(), {}
        for left in (True, False):
            g, tags = Geo(), {}
            R, L = side_regions(left)
            for r in R:     # nothing may reach the rounded edge above (its vertices are shared with the blend strip);
                tol = -0.0008 if r.level is None else 0.004        # a gap's strip may end on it, not cross it
                for p in r.out:
                    if 0.0 < p[0] < U and p[1] > self.z_top(p[0]) - tol:
                        print("WARN region %s touches the upper border at u %.3f z %.3f" % (r.name, p[0], p[1]))
                        break
            def on_side(p, q, l):
                v = self.side.P(p, q, l)
                if p == 0.0 or p == U:      # the centre line's vertices lie in the mirror plane (lifted out of the
                    v.x = 0.0               # skin, one stands a hair off it and the two halves would not weld)
                return v
            ps = mesh_patch(self.bnd_side, on_side, R, L, self.grid_side, name="side",
                            snap=lambda p, q: (0.0 if abs(p) < 1e-4 else U if abs(p - U) < 1e-4 else p, q))
            tags.update(emit(g, ps))
            self.seam.emit(g)
            R, L = top_regions()
            pt = mesh_patch(self.bnd_top, lambda p, q, l: self.top.P(p, q, l), R, L, self.grid_top, name="top",
                            snap=lambda p, q: (0.0 if abs(p) < 1e-4 else p, q))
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
        bmesh.ops.delete(skin.bm, geom=[v for v in skin.bm.verts if not v.link_faces], context='VERTS')
        body = skin.to_object("body", root)
        objs = [o for o in objs if o]
        for o in objs:
            o.parent = body
        print("SKIN tris", sum(len(p.vertices) - 2 for p in body.data.polygons), "panes", [o.name for o in objs])
        return body, objs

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
