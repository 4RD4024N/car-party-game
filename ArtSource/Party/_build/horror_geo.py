# Geometry helpers for the "GECE AVI" (horror) models. Builder-agnostic: every helper only calls
# mb.face(points, color_key, hint=..., away=...) so it works with arena_lib.MB (palette colours) and with the
# creature car builder (material names).
import math
import bpy
from mathutils import Vector, Matrix


def euler_m(rx=0.0, ry=0.0, rz=0.0):
    return (Matrix.Rotation(math.radians(rz), 3, 'Z') @ Matrix.Rotation(math.radians(ry), 3, 'Y')
            @ Matrix.Rotation(math.radians(rx), 3, 'X'))


class Xf:
    """Transforming proxy: rotate (M), scale (sc, applied first), translate (off) every point the helpers emit."""
    def __init__(self, mb, M=None, off=(0, 0, 0), sc=(1, 1, 1)):
        self.mb = mb
        self.M = M if M is not None else Matrix.Identity(3)
        self.off = Vector(off)
        self.sc = sc

    def p(self, q):
        v = Vector((q[0] * self.sc[0], q[1] * self.sc[1], q[2] * self.sc[2]))
        v = self.M @ v + self.off
        return (v.x, v.y, v.z)

    def face(self, pts, color, hint=None, away=None):
        h = None
        if hint is not None:
            hv = self.M @ Vector((hint[0] * self.sc[0], hint[1] * self.sc[1], hint[2] * self.sc[2]))
            h = (hv.x, hv.y, hv.z)
        a = self.p(away) if away is not None else None
        return self.mb.face([self.p(q) for q in pts], color, hint=h, away=a)


def pivot_rot(mb, pivot, rx=0.0, ry=0.0, rz=0.0, shift=(0, 0, 0)):
    """Rotate about a pivot point (world coords of the local frame) and then shift."""
    M = euler_m(rx, ry, rz)
    pv = Vector(pivot)
    off = pv - M @ pv + Vector(shift)
    return Xf(mb, M, off)


def _h(x, y, z, k=0):
    v = math.sin(x * 12.9898 + y * 78.233 + z * 37.719 + k * 4.1) * 43758.5453
    return v - math.floor(v) - 0.5


class Jit:
    """Deterministic per-position vertex noise (shared vertices stay shared)."""
    def __init__(self, mb, amp, k=0, axes=(1, 1, 1)):
        self.mb, self.amp, self.k, self.axes = mb, amp, k, axes

    def p(self, q):
        return (q[0] + _h(q[0], q[1], q[2], self.k) * self.amp * self.axes[0],
                q[1] + _h(q[0], q[1], q[2], self.k + 1) * self.amp * self.axes[1],
                q[2] + _h(q[0], q[1], q[2], self.k + 2) * self.amp * self.axes[2])

    def face(self, pts, color, hint=None, away=None):
        return self.mb.face([self.p(q) for q in pts], color, hint=hint, away=away)


def hexa(mb, bot, top, color, top_color=None, bottom=True):
    pts = [Vector(p) for p in list(bot) + list(top)]
    c = sum(pts, Vector()) / len(pts)
    cc = (c.x, c.y, c.z)
    mb.face(top, top_color or color, away=cc)
    if bottom:
        mb.face(bot, color, away=cc)
    n = len(bot)
    for i in range(n):
        j = (i + 1) % n
        mb.face([bot[i], bot[j], top[j], top[i]], color, away=cc)


def obox(mb, c, s, color, rx=0.0, ry=0.0, rz=0.0, top=None, taper=1.0, bottom=True, shear=(0.0, 0.0)):
    M = euler_m(rx, ry, rz)
    hx, hy, hz = s[0] / 2.0, s[1] / 2.0, s[2] / 2.0

    def P(x, y, z):
        v = M @ Vector((x, y, z))
        return (v.x + c[0], v.y + c[1], v.z + c[2])
    t = taper
    sx, sy = shear
    bot = [P(-hx, -hy, -hz), P(hx, -hy, -hz), P(hx, hy, -hz), P(-hx, hy, -hz)]
    tp = [P(-hx * t + sx, -hy * t + sy, hz), P(hx * t + sx, -hy * t + sy, hz),
          P(hx * t + sx, hy * t + sy, hz), P(-hx * t + sx, hy * t + sy, hz)]
    hexa(mb, bot, tp, color, top, bottom)


def beam(mb, p0, p1, w0, w1, color, cap0=True, tipcolor=None):
    """Tapered rectangular beam p0 -> p1. w may be a number or (wu, wv)."""
    p0 = Vector(p0)
    p1 = Vector(p1)
    d = p1 - p0
    L = d.length
    if L < 1e-6:
        return
    d = d / L
    ref = Vector((0, 0, 1)) if abs(d.z) < 0.95 else Vector((1, 0, 0))
    u = d.cross(ref).normalized()
    v = d.cross(u).normalized()
    w0 = (w0, w0) if not isinstance(w0, (tuple, list)) else w0
    w1 = (w1, w1) if not isinstance(w1, (tuple, list)) else w1

    def ring(p, w):
        a, b = w[0] / 2.0, w[1] / 2.0
        return [tuple(p + u * a + v * b), tuple(p - u * a + v * b), tuple(p - u * a - v * b), tuple(p + u * a - v * b)]
    hexa(mb, ring(p0, w0), ring(p1, w1), color, tipcolor, cap0)


def prof_prism(mb, prof, axis, a0, a1, color, caps=(True, True), side=None, cap_color=None):
    """Extrude a 2D profile along an axis. axis 'x': profile=(y,z); 'y': (x,z); 'z': (x,y)."""
    pts = [tuple(p) for p in prof]
    n = len(pts)
    area = sum(pts[i][0] * pts[(i + 1) % n][1] - pts[(i + 1) % n][0] * pts[i][1] for i in range(n)) / 2.0
    if area < 0:
        pts.reverse()

    def P(u, v, w):
        if axis == 'x':
            return (w, u, v)
        if axis == 'y':
            return (u, w, v)
        return (u, v, w)
    ax = {'x': (1, 0, 0), 'y': (0, 1, 0), 'z': (0, 0, 1)}[axis]
    cc = cap_color or color
    if caps[0]:
        mb.face([P(u, v, a0) for (u, v) in pts], cc, hint=(-ax[0], -ax[1], -ax[2]))
    if caps[1]:
        mb.face([P(u, v, a1) for (u, v) in pts], cc, hint=ax)
    for i in range(n):
        ui, vi = pts[i]
        uj, vj = pts[(i + 1) % n]
        du, dv = uj - ui, vj - vi
        if abs(du) < 1e-9 and abs(dv) < 1e-9:
            continue
        hint = P(dv, -du, 0)
        mb.face([P(ui, vi, a0), P(uj, vj, a0), P(uj, vj, a1), P(ui, vi, a1)], side or color, hint=hint)


def ring_pts(cx, cy, z, r, n, rot=0.0, jit=0.0, k=0, sx=1.0, sy=1.0):
    out = []
    for i in range(n):
        a = math.radians(rot) + 2 * math.pi * i / n
        rr = r * (1.0 + jit * _h(i, z, r, k))
        out.append((cx + math.cos(a) * rr * sx, cy + math.sin(a) * rr * sy, z))
    return out


def cyl(mb, cx, cy, r, z0, z1, n, color, r1=None, top=None, rot=0.0, jit=0.0, k=0, cap_bottom=True, cap_top=True):
    r1 = r if r1 is None else r1
    b = ring_pts(cx, cy, z0, r, n, rot, jit, k)
    t = ring_pts(cx, cy, z1, r1, n, rot, jit, k + 7)
    zc = (z0 + z1) / 2.0
    for i in range(n):
        j = (i + 1) % n
        mb.face([b[i], b[j], t[j], t[i]], color, away=(cx, cy, zc))
    if cap_bottom and r > 1e-6:
        mb.face(b, color, hint=(0, 0, -1))
    if cap_top and r1 > 1e-6:
        mb.face(t, top or color, hint=(0, 0, 1))


def frame_loft(mb, rings, color_fn, center_fn=None, cap_first=None, cap_last=None):
    """Loft closed rings (each a list of 3D points, same count). color_fn(k, i) -> colour of quad i of band k."""
    for k in range(len(rings) - 1):
        r0, r1 = rings[k], rings[k + 1]
        n = len(r0)
        c0 = sum((Vector(p) for p in r0), Vector()) / n
        c1 = sum((Vector(p) for p in r1), Vector()) / n
        c = (c0 + c1) / 2.0
        for i in range(n):
            j = (i + 1) % n
            mb.face([r0[i], r0[j], r1[j], r1[i]], color_fn(k, i), away=(c.x, c.y, c.z))
    if cap_first:
        c0 = sum((Vector(p) for p in rings[0]), Vector()) / len(rings[0])
        c1 = sum((Vector(p) for p in rings[-1]), Vector()) / len(rings[-1])
        mb.face(rings[0], cap_first, away=tuple(c1))
    if cap_last:
        c0 = sum((Vector(p) for p in rings[0]), Vector()) / len(rings[0])
        c1 = sum((Vector(p) for p in rings[-1]), Vector()) / len(rings[-1])
        mb.face(rings[-1], cap_last, away=tuple(c0))


def sheet(mb, xs, ys, ztop, thick, holes=(), ctop='', cbot='', cwall=''):
    """Thick height-field sheet over a grid. ztop(x,y) = top surface. Cells in `holes` are missing (walls added)."""
    nx, ny = len(xs) - 1, len(ys) - 1

    def present(i, j):
        return 0 <= i < nx and 0 <= j < ny and (i, j) not in holes

    def col(c, i, j):
        return c(i, j) if callable(c) else c
    for i in range(nx):
        for j in range(ny):
            if not present(i, j):
                continue
            q = [(xs[i], ys[j]), (xs[i + 1], ys[j]), (xs[i + 1], ys[j + 1]), (xs[i], ys[j + 1])]
            top = [(x, y, ztop(x, y)) for x, y in q]
            bot = [(x, y, ztop(x, y) - thick) for x, y in q]
            mb.face(top, col(ctop, i, j), hint=(0, 0, 1))
            mb.face(bot, col(cbot or ctop, i, j), hint=(0, 0, -1))
            for (di, dj, a, b) in ((1, 0, 1, 2), (-1, 0, 3, 0), (0, 1, 2, 3), (0, -1, 0, 1)):
                if not present(i + di, j + dj):
                    mb.face([bot[a], bot[b], top[b], top[a]], col(cwall or cbot or ctop, i, j), hint=(di, dj, 0))
