
import sys, math, random
sys.path.insert(0, r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Tracks\_build")
import numpy as np
import bpy
import arena_lib as L
from arena_lib import MB, mk, face_dir_deg
from mathutils import Vector, kdtree
from mathutils.bvhtree import BVHTree

def gsmooth(a, sigma_m, ds):
    """circular gaussian smoothing"""
    if sigma_m <= 0: return a.copy()
    n = len(a)
    k = int(min(n // 2 - 1, math.ceil(4 * sigma_m / ds)))
    x = np.arange(-k, k + 1) * ds
    w = np.exp(-0.5 * (x / sigma_m) ** 2); w /= w.sum()
    ext = np.concatenate([a[-k:], a, a[:k]])
    return np.convolve(ext, w, mode="valid")

def interp_periodic(ctrl, s, Ltot):
    ps = [c[0] for c in ctrl] + [Ltot]
    pv = [c[1] for c in ctrl] + [ctrl[0][1]]
    return np.interp(s, ps, pv)

class Track:
    def __init__(self, segs, z_ctrl, w_ctrl, bank_max=6.0, bank_gain=600.0, bank_zones=None, ds=1.0, ksig=12.0, zsig=70.0, wsig=25.0):
        tot = sum(sg[1] if sg[0] == "S" else sg[1] * math.radians(abs(sg[2])) for sg in segs)
        N = int(round(tot / ds)); ds = tot / N
        self.N, self.ds, self.L = N, ds, tot
        k = np.zeros(N)
        pos = 0.0; target = 0.0
        s_i = (np.arange(N) + 0.5) * ds
        for sg in segs:
            if sg[0] == "S":
                ln = sg[1]
            else:
                ln = sg[1] * math.radians(abs(sg[2]))
                sign = 1 if sg[2] > 0 else -1
                m = (s_i >= pos) & (s_i < pos + ln)
                k[m] = sign / sg[1]
                target += math.radians(sg[2])
            pos += ln
        k = gsmooth(k, ksig, ds)
        k += (target - k.sum() * ds) / tot
        th = np.concatenate([[0.0], np.cumsum(k) * ds])[:N]
        x = np.concatenate([[0.0], np.cumsum(np.cos(th)) * ds])[:N + 1]
        y = np.concatenate([[0.0], np.cumsum(np.sin(th)) * ds])[:N + 1]
        x = np.cumsum(np.concatenate([[0.0], np.cos(th) * ds]))
        y = np.cumsum(np.concatenate([[0.0], np.sin(th) * ds]))
        ex, ey = x[N] - x[0], y[N] - y[0]
        self.closure_err = (ex, ey)
        f = np.arange(N + 1) / N
        x = x - ex * f; y = y - ey * f
        self.x, self.y = x[:N], y[:N]
        self.s = np.arange(N) * ds
        # tangent / normal
        tx = np.roll(self.x, -1) - np.roll(self.x, 1); ty = np.roll(self.y, -1) - np.roll(self.y, 1)
        l = np.hypot(tx, ty); self.tx, self.ty = tx / l, ty / l
        self.nx, self.ny = -self.ty, self.tx
        h = np.unwrap(np.arctan2(self.ty, self.tx))
        dh = np.roll(h, -1) - np.roll(h, 1)
        dh = (dh + np.pi) % (2 * np.pi) - np.pi
        self.kappa = gsmooth(dh / (2 * ds), 6.0, ds)
        # elevation, width
        self.z = gsmooth(interp_periodic(z_ctrl, self.s, tot), zsig, ds)
        self.w = gsmooth(interp_periodic(w_ctrl, self.s, tot), wsig, ds)
        gain = np.full(N, bank_gain)
        for (a, b, g) in (bank_zones or []):
            gain[(self.s >= a) & (self.s < b)] = g
        bank = -np.clip(self.kappa * gain, -bank_max, bank_max)
        self.bank = np.radians(gsmooth(bank, 20.0, ds))
        self.bank_max = bank_max

    def idx(self, s):
        return int(round((s % self.L) / self.ds)) % self.N

    def pt(self, s, lat=0.0):
        i = self.idx(s)
        return (self.x[i] + self.nx[i] * lat, self.y[i] + self.ny[i] * lat, self.z[i] + math.tan(self.bank[i]) * lat)

    def stats(self):
        dz = (np.roll(self.z, -1) - self.z) / self.ds
        g = dz
        curv = (np.roll(g, -1) - np.roll(g, 1)) / (2 * self.ds)
        Rv = 1.0 / np.maximum(np.abs(curv), 1e-9)
        return dict(L=round(self.L, 1), zmin=round(float(self.z.min()), 2), zmax=round(float(self.z.max()), 2), max_grade_pct=round(float(np.abs(g).max() * 100), 2),
                    min_Rv=round(float(Rv.min()), 1), min_R=round(float(1 / max(np.abs(self.kappa).max(), 1e-9)), 1), closure=[round(self.closure_err[0], 1), round(self.closure_err[1], 1)],
                    bbox=[round(float(self.x.min()), 0), round(float(self.x.max()), 0), round(float(self.y.min()), 0), round(float(self.y.max()), 0)],
                    w_min=round(float(self.w.min()), 2), w_max=round(float(self.w.max()), 2), bank_max_deg=round(float(np.degrees(np.abs(self.bank)).max()), 2))

    def self_distance(self, min_sep_s=150.0, step=4):
        pts = np.stack([self.x, self.y], 1)[::step]
        ss = self.s[::step]
        n = len(pts)
        best = 1e9; arg = None
        d = np.hypot(pts[:, None, 0] - pts[None, :, 0], pts[:, None, 1] - pts[None, :, 1])
        sd = np.abs(ss[:, None] - ss[None, :]); sd = np.minimum(sd, self.L - sd)
        d[sd < min_sep_s] = 1e9
        i, j = np.unravel_index(np.argmin(d), d.shape)
        return float(d[i, j]), (float(ss[i]), float(ss[j]))

    def ascii(self, W=110, H=52, marks=None):
        x0, x1, y0, y1 = self.x.min(), self.x.max(), self.y.min(), self.y.max()
        sc = max((x1 - x0) / (W - 1), (y1 - y0) / (H - 1) * 0.5)
        g = [[" "] * W for _ in range(H)]
        for i in range(self.N):
            cx = int((self.x[i] - x0) / sc); cy = int((self.y[i] - y0) / (sc * 2))
            if 0 <= cx < W and 0 <= cy < H:
                g[H - 1 - cy][cx] = "." if g[H - 1 - cy][cx] == " " else g[H - 1 - cy][cx]
        for (s, ch) in (marks or []):
            i = self.idx(s); cx = int((self.x[i] - x0) / sc); cy = int((self.y[i] - y0) / (sc * 2))
            if 0 <= cx < W and 0 <= cy < H: g[H - 1 - cy][cx] = ch
        return "\n".join("".join(r) for r in g) + "\n scale %.1f m/char" % sc


def raw_end(segs):
    x = y = h = 0.0
    for sg in segs:
        if sg[0] == "S":
            x += sg[1] * math.cos(h); y += sg[1] * math.sin(h)
        else:
            R, a = sg[1], math.radians(sg[2])
            sgn = 1 if a > 0 else -1
            cx, cy = x - sgn * R * math.sin(h), y + sgn * R * math.cos(h)
            h2 = h + a
            x, y = cx + sgn * R * math.sin(h2), cy - sgn * R * math.cos(h2)
            h = h2
    return x, y, h

def solve_closure(segs, free, iters=30):
    segs = [list(s) for s in segs]
    p = np.array([segs[i][1] for i in free], float)
    for _ in range(iters):
        for k, i in enumerate(free): segs[i][1] = p[k]
        ex, ey, _ = raw_end(segs)
        r = np.array([ex, ey])
        if np.hypot(*r) < 0.05: break
        J = np.zeros((2, len(free)))
        for k, i in enumerate(free):
            q = p.copy(); q[k] += 0.5
            for kk, ii in enumerate(free): segs[ii][1] = q[kk]
            e2 = raw_end(segs)
            J[:, k] = (np.array([e2[0], e2[1]]) - r) / 0.5
        d = np.linalg.lstsq(J, -r, rcond=None)[0]
        p = p + d
    for k, i in enumerate(free): segs[i][1] = float(p[k])
    return [tuple(s) for s in segs], raw_end(segs)


def raw_poly(segs, step=5.0):
    x = y = h = 0.0
    P = [(0.0, 0.0)]
    for sg in segs:
        if sg[0] == "S":
            n = max(1, int(sg[1] / step))
            for i in range(1, n + 1):
                P.append((x + sg[1] * i / n * math.cos(h), y + sg[1] * i / n * math.sin(h)))
            x += sg[1] * math.cos(h); y += sg[1] * math.sin(h)
        else:
            R, a = sg[1], math.radians(sg[2])
            sgn = 1 if a > 0 else -1
            cx, cy = x - sgn * R * math.sin(h), y + sgn * R * math.cos(h)
            n = max(2, int(abs(a) * R / step))
            for i in range(1, n + 1):
                h2 = h + a * i / n
                P.append((cx + sgn * R * math.sin(h2), cy - sgn * R * math.cos(h2)))
            h += a
            x, y = P[-1]
    return np.array(P)

def poly_selfdist(P, step=5.0, min_sep=200.0):
    n = len(P)
    s = np.arange(n) * step
    d = np.hypot(P[:, None, 0] - P[None, :, 0], P[:, None, 1] - P[None, :, 1])
    sd = np.abs(s[:, None] - s[None, :]); sd = np.minimum(sd, s[-1] - sd)
    d[sd < min_sep] = 1e9
    return float(d.min())


def spline_xy(pts, ds=1.0, alpha=0.5):
    P = [np.array(p, float) for p in pts]
    n = len(P)
    dense = []
    for i in range(n):
        p0, p1, p2, p3 = P[(i - 1) % n], P[i], P[(i + 1) % n], P[(i + 2) % n]
        t0 = 0.0
        t1 = t0 + np.linalg.norm(p1 - p0) ** alpha
        t2 = t1 + np.linalg.norm(p2 - p1) ** alpha
        t3 = t2 + np.linalg.norm(p3 - p2) ** alpha
        for t in np.linspace(t1, t2, 60, endpoint=False):
            A1 = (t1 - t) / (t1 - t0) * p0 + (t - t0) / (t1 - t0) * p1
            A2 = (t2 - t) / (t2 - t1) * p1 + (t - t1) / (t2 - t1) * p2
            A3 = (t3 - t) / (t3 - t2) * p2 + (t - t2) / (t3 - t2) * p3
            B1 = (t2 - t) / (t2 - t0) * A1 + (t - t0) / (t2 - t0) * A2
            B2 = (t3 - t) / (t3 - t1) * A2 + (t - t1) / (t3 - t1) * A3
            dense.append((t2 - t) / (t2 - t1) * B1 + (t - t1) / (t2 - t1) * B2)
    D = np.array(dense + [dense[0]])
    seg = np.hypot(np.diff(D[:, 0]), np.diff(D[:, 1]))
    cum = np.concatenate([[0], np.cumsum(seg)])
    Ltot = cum[-1]
    N = int(round(Ltot / ds)); ds2 = Ltot / N
    sn = np.arange(N) * ds2
    return np.interp(sn, cum, D[:, 0]), np.interp(sn, cum, D[:, 1]), Ltot, ds2

class TrackXY(Track):
    def __init__(self, pts, z_ctrl, w_ctrl, bank_max=6.0, bank_gain=600.0, bank_zones=None, ds=1.0, zsig=70.0, wsig=25.0, alpha=0.5):
        x, y, tot, ds = spline_xy(pts, ds, alpha)
        N = len(x)
        self.N, self.ds, self.L = N, ds, tot
        self.closure_err = (0.0, 0.0)
        self.x, self.y = x, y
        self.s = np.arange(N) * ds
        tx = np.roll(x, -1) - np.roll(x, 1); ty = np.roll(y, -1) - np.roll(y, 1)
        l = np.hypot(tx, ty); self.tx, self.ty = tx / l, ty / l
        self.nx, self.ny = -self.ty, self.tx
        h = np.unwrap(np.arctan2(self.ty, self.tx))
        dh = np.roll(h, -1) - np.roll(h, 1)
        dh = (dh + np.pi) % (2 * np.pi) - np.pi
        self.kappa = gsmooth(dh / (2 * ds), 6.0, ds)
        zc = [(f * tot, v) for f, v in z_ctrl]; wc = [(f * tot, v) for f, v in w_ctrl]
        self.z = gsmooth(interp_periodic(zc, self.s, tot), zsig, ds)
        self.w = gsmooth(interp_periodic(wc, self.s, tot), wsig, ds)
        gain = np.full(N, bank_gain)
        for (a, b, g) in (bank_zones or []):
            gain[(self.s >= a * tot) & (self.s < b * tot)] = g
        bank = -np.clip(self.kappa * gain, -bank_max, bank_max)
        self.bank = np.radians(gsmooth(bank, 20.0, ds))
        self.bank_max = bank_max
