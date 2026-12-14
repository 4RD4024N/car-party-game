# Shared kit of the capture-the-flag fields modelled as whole scenes (CtfGolfMap.py, CtfForestMap.py):
# mesh helpers (as PaintIceLake.py's), the ground as one triangulation of every mark lifted onto a height function, the far land's coarse grid,
# the containment collider (a wall on the field's outline and a lid over the land outside), plants and rocks, export.
# Blender (x, y, z) is Unity (-x, z, -y): red's half (Unity -x) is Blender +x.
import sys, os, math, random, json, bisect
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Arenas", "_build"))
import bpy, bmesh
from mathutils import Vector, Matrix
from mathutils.geometry import delaunay_2d_cdt
import arena_lib as L
from arena_lib import MB, mk

_orig_cell_of = L.cell_of
def _strict_cell_of(hexstr):
    c = _orig_cell_of(hexstr)
    if L._P["new"]:
        raise RuntimeError("colour %s is not a palette cell" % hexstr)
    return c
L.cell_of = _strict_cell_of

UP, DOWN = (0, 0, 1), (0, 0, -1)
PI = math.pi

# helpers

class X:
    """A mesh builder seen through a transform: the same face() as MB, in the part's own space."""
    def __init__(self, mb, M):
        self.mb, self.M, self.R = mb, M, M.to_3x3()
    def face(self, pts, col, hint=None, away=None):
        P = [self.M @ Vector(p) for p in pts]
        return self.mb.face(P, col, hint=tuple(self.R @ Vector(hint)) if hint is not None else None,
                            away=tuple(self.M @ Vector(away)) if away is not None else None)
    def at(self, p):
        return tuple(self.M @ Vector(p))

def place(x, y, z, rot_deg=0.0):
    return Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.radians(rot_deg), 4, "Z")

def circle(n, r, cx=0.0, cy=0.0, a0=0.0):
    return [(cx + r * math.cos(a0 + 2 * PI * i / n), cy + r * math.sin(a0 + 2 * PI * i / n)) for i in range(n)]

def rect_poly(cx, cy, w, d, rot_deg=0.0):
    ca, sa = math.cos(math.radians(rot_deg)), math.sin(math.radians(rot_deg))
    return [(cx + ca * px - sa * py, cy + sa * px + ca * py) for px, py in ((-w / 2, -d / 2), (w / 2, -d / 2), (w / 2, d / 2), (-w / 2, d / 2))]

def area2(poly):
    return sum(poly[i][0] * poly[(i + 1) % len(poly)][1] - poly[(i + 1) % len(poly)][0] * poly[i][1] for i in range(len(poly)))

def ccw(poly):
    return list(poly) if area2(poly) > 0 else list(reversed(poly))

def box(mb, x0, x1, y0, y1, z0, z1, col, top=None, skip=()):
    c = ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)
    if "+z" not in skip:
        mb.face([(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)], top or col, away=c)
    if "-z" not in skip:
        mb.face([(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)], col, away=c)
    if "+x" not in skip:
        mb.face([(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)], col, away=c)
    if "-x" not in skip:
        mb.face([(x0, y0, z0), (x0, y1, z0), (x0, y1, z1), (x0, y0, z1)], col, away=c)
    if "+y" not in skip:
        mb.face([(x0, y1, z0), (x1, y1, z0), (x1, y1, z1), (x0, y1, z1)], col, away=c)
    if "-y" not in skip:
        mb.face([(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)], col, away=c)

def prism(mb, poly, z0, z1, col, top=None, bottom=None):
    n = len(poly)
    for i in range(n):
        a, b = poly[i], poly[(i + 1) % n]
        mb.face([(a[0], a[1], z0), (b[0], b[1], z0), (b[0], b[1], z1), (a[0], a[1], z1)], col, hint=(b[1] - a[1], -(b[0] - a[0]), 0))
    if top:
        mb.face([(x, y, z1) for x, y in poly], top, hint=UP)
    if bottom:
        mb.face([(x, y, z0) for x, y in poly], bottom, hint=DOWN)

def cylinder(mb, cx, cy, r, z0, z1, n, col, top=None, bottom=None, a0=None):
    prism(mb, circle(n, r, cx, cy, PI / n if a0 is None else a0), z0, z1, col, top=top, bottom=bottom)

def lathe(mb, prof, n, cols, cx=0.0, cy=0.0, cap0=None, cap1=None, inward=False, a0=None):
    """Surface of revolution about the vertical through (cx, cy): prof is [(r, z)] bottom to top, cols one per band."""
    a0 = PI / n if a0 is None else a0
    rings = [[(cx + r * math.cos(a0 + 2 * PI * i / n), cy + r * math.sin(a0 + 2 * PI * i / n), z) for i in range(n)] for r, z in prof]
    for k in range(len(rings) - 1):
        col = cols[k % len(cols)]
        for i in range(n):
            j = (i + 1) % n
            q = [rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]]
            m = ((q[0][0] + q[1][0] + q[2][0] + q[3][0]) / 4 - cx, (q[0][1] + q[1][1] + q[2][1] + q[3][1]) / 4 - cy)
            dz = prof[k + 1][1] - prof[k][1]
            dr = prof[k + 1][0] - prof[k][0]
            l = math.hypot(m[0], m[1]) or 1.0
            nx, ny, nz = m[0] / l * dz, m[1] / l * dz, -dr
            if inward:
                nx, ny, nz = -nx, -ny, -nz
            mb.face(q, col, hint=(nx, ny, nz))
    if cap0:
        mb.face(rings[0], cap0, hint=DOWN if not inward else UP)
    if cap1:
        mb.face(rings[-1], cap1, hint=UP if not inward else DOWN)

def beam(mb, p0, p1, t, col, caps=(True, True), tw=None):
    p0, p1 = Vector(p0), Vector(p1)
    d = (p1 - p0).normalized()
    ref = Vector((0, 0, 1)) if abs(d.z) < 0.95 else Vector((1, 0, 0))
    u = d.cross(ref).normalized()
    v = d.cross(u).normalized()
    hu, hv = t / 2, (tw or t) / 2
    cs = [(-1, -1), (1, -1), (1, 1), (-1, 1)]
    A = [p0 + u * (a * hu) + v * (b * hv) for a, b in cs]
    B = [p1 + u * (a * hu) + v * (b * hv) for a, b in cs]
    mid = (p0 + p1) / 2
    for i in range(4):
        j = (i + 1) % 4
        mb.face([A[i], A[j], B[j], B[i]], col, away=mid)
    if caps[0]:
        mb.face(A, col, hint=tuple(-d))
    if caps[1]:
        mb.face(B, col, hint=tuple(d))

def tube(mb, pts, r, n, col, caps=(True, True), rs=None, cols=None):
    """Round pipe along a polyline (n sides), mitred at the bends."""
    P = [Vector(p) for p in pts]
    m = len(P)
    T = []
    for i in range(m):
        if i == 0:
            t = P[1] - P[0]
        elif i == m - 1:
            t = P[-1] - P[-2]
        else:
            t = (P[i + 1] - P[i]).normalized() + (P[i] - P[i - 1]).normalized()
            if t.length < 1e-6:
                t = P[i + 1] - P[i]
        T.append(t.normalized())
    ref = Vector((0, 0, 1)) if abs(T[0].z) < 0.9 else Vector((1, 0, 0))
    u = T[0].cross(ref).normalized()
    rings = []
    for i in range(m):
        u = (u - T[i] * u.dot(T[i]))
        u = u.normalized() if u.length > 1e-6 else T[i].cross(Vector((1, 0, 0))).normalized()
        v = T[i].cross(u).normalized()
        ri = rs[i] if rs else r
        rings.append([P[i] + (u * math.cos(2 * PI * k / n) + v * math.sin(2 * PI * k / n)) * ri for k in range(n)])
    for i in range(m - 1):
        c = (P[i] + P[i + 1]) / 2
        cc = cols[i % len(cols)] if cols else col
        for k in range(n):
            j = (k + 1) % n
            mb.face([rings[i][k], rings[i][j], rings[i + 1][j], rings[i + 1][k]], cc, away=c)
    if caps[0]:
        mb.face(rings[0], col, hint=tuple(-T[0]))
    if caps[1]:
        mb.face(rings[-1], col, hint=tuple(T[-1]))

def loft(mb, rings, cols, cap0=None, cap1=None):
    """Skin over closed rings of equal count; faces look away from the rings' middles."""
    for k in range(len(rings) - 1):
        r0, r1 = rings[k], rings[k + 1]
        n = len(r0)
        c = sum((Vector(p) for p in r0 + r1), Vector()) / (2 * n)
        col = cols[k % len(cols)]
        for i in range(n):
            j = (i + 1) % n
            mb.face([r0[i], r0[j], r1[j], r1[i]], col, away=c)
    if cap0:
        c = sum((Vector(p) for p in rings[0]), Vector()) / len(rings[0])
        c2 = sum((Vector(p) for p in rings[1]), Vector()) / len(rings[1])
        mb.face(rings[0], cap0, hint=tuple(c - c2))
    if cap1:
        c = sum((Vector(p) for p in rings[-1]), Vector()) / len(rings[-1])
        c2 = sum((Vector(p) for p in rings[-2]), Vector()) / len(rings[-2])
        mb.face(rings[-1], cap1, hint=tuple(c - c2))

def pbox(mb, P, s0, s1, o0, o1, z0, z1, col, top=None):
    """A box standing off a wall: P(s, o, z) with o out from the wall's face; no back."""
    c = P((s0 + s1) / 2, (o0 + o1) / 2, (z0 + z1) / 2)
    f = lambda pts, cc=col: mb.face(pts, cc, away=c)
    f([P(s0, o0, z1), P(s1, o0, z1), P(s1, o1, z1), P(s0, o1, z1)], top or col)
    f([P(s0, o0, z0), P(s1, o0, z0), P(s1, o1, z0), P(s0, o1, z0)])
    f([P(s0, o1, z0), P(s1, o1, z0), P(s1, o1, z1), P(s0, o1, z1)])
    f([P(s0, o0, z0), P(s0, o1, z0), P(s0, o1, z1), P(s0, o0, z1)])
    f([P(s1, o0, z0), P(s1, o1, z0), P(s1, o1, z1), P(s1, o0, z1)])

def ball(mb, c, r, cols, n=8, m=5, squash=1.0):
    prof = [(max(r * math.sin(PI * k / m), r * 0.02), c[2] - r * squash * math.cos(PI * k / m)) for k in range(m + 1)]
    lathe(mb, prof, n, cols, cx=c[0], cy=c[1], cap0=cols[0], cap1=cols[(m - 1) % len(cols)])

def icicle(mb, p, length, r, col):
    p = Vector(p)
    base = [p + Vector((r * math.cos(a), r * math.sin(a), 0)) for a in (0.3, 0.3 + 2 * PI / 3, 0.3 + 4 * PI / 3)]
    tip = p - Vector((0, 0, length))
    for i in range(3):
        mb.face([base[i], base[(i + 1) % 3], tip], col, away=tuple(p - Vector((0, 0, length * 0.3))))

def h2(i, j, seed=0):
    n = (i * 374761393 + j * 668265263 + seed * 982451653) & 0xffffffff
    n = ((n ^ (n >> 13)) * 1274126177) & 0xffffffff
    return ((n ^ (n >> 16)) & 0xffff) / 65535.0

def vnoise(x, y, seed=0):
    xi, yi = math.floor(x), math.floor(y)
    fx, fy = x - xi, y - yi
    fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
    a, b, c, d = h2(xi, yi, seed), h2(xi + 1, yi, seed), h2(xi, yi + 1, seed), h2(xi + 1, yi + 1, seed)
    return a + (b - a) * fx + (c - a) * fy + (a - b - c + d) * fx * fy

def fbm(x, y, seed=0):
    """Three octaves, about -1..1."""
    return (vnoise(x, y, seed) + 0.5 * vnoise(x * 2.03, y * 2.03, seed + 1) + 0.25 * vnoise(x * 4.1, y * 4.1, seed + 2)) / 0.875 - 1.0

def sstep(a, b, v):
    t = max(0.0, min(1.0, (v - a) / (b - a)))
    return t * t * (3 - 2 * t)

def blob_fn(rnd, lobes=5, rough=0.22):
    """Star-shaped outline factor: f(angle) about 1."""
    ks = [(k, rnd.uniform(0, 2 * PI), rnd.uniform(0.3, 1.0) * rough / (1 + 0.5 * i)) for i, k in enumerate(rnd.sample(range(2, 9), lobes))]
    def f(a):
        return 1.0 + sum(amp * math.cos(k * a + ph) for k, ph, amp in ks)
    return f

def blob_poly(cx, cy, r, rnd, n=14, sx=1.0, sy=1.0, rot=0.0, rough=0.22):
    f = blob_fn(rnd, rough=rough)
    ca, sa = math.cos(rot), math.sin(rot)
    out = []
    for i in range(n):
        t = 2 * PI * i / n
        px, py = r * f(t) * math.cos(t) * sx, r * f(t) * math.sin(t) * sy
        out.append((cx + ca * px - sa * py, cy + sa * px + ca * py))
    return out

def in_poly(x, y, poly):
    ins = False
    n = len(poly)
    for i in range(n):
        x0, y0 = poly[i]
        x1, y1 = poly[(i + 1) % n]
        if (y0 > y) != (y1 > y) and x < x0 + (y - y0) * (x1 - x0) / (y1 - y0):
            ins = not ins
    return ins

def seg_dist(x, y, a, b):
    dx, dy = b[0] - a[0], b[1] - a[1]
    l2 = dx * dx + dy * dy
    t = 0.0 if l2 < 1e-12 else max(0.0, min(1.0, ((x - a[0]) * dx + (y - a[1]) * dy) / l2))
    return math.hypot(x - a[0] - dx * t, y - a[1] - dy * t)

# outlines

class Poly:
    """A closed outline (counter-clockwise) with a quick signed distance: negative inside."""
    def __init__(self, pts):
        self.pts = ccw([tuple(p[:2]) for p in pts])
        a = np.array(self.pts, dtype=float)
        self.x0, self.y0 = a[:, 0], a[:, 1]
        self.x1, self.y1 = np.roll(self.x0, -1), np.roll(self.y0, -1)
        self.dx, self.dy = self.x1 - self.x0, self.y1 - self.y0
        self.l2 = np.maximum(self.dx ** 2 + self.dy ** 2, 1e-12)
        self.dyq = np.where(np.abs(self.dy) < 1e-12, 1e-12, self.dy)
        self.bb = (float(self.x0.min()), float(self.y0.min()), float(self.x0.max()), float(self.y0.max()))

    def dist(self, x, y):
        px, py = x - self.x0, y - self.y0
        t = np.clip((px * self.dx + py * self.dy) / self.l2, 0.0, 1.0)
        return math.sqrt(float(np.min((px - self.dx * t) ** 2 + (py - self.dy * t) ** 2)))

    def inside(self, x, y):
        b = self.bb
        if x < b[0] or x > b[2] or y < b[1] or y > b[3]:
            return False
        cross = ((self.y0 > y) != (self.y1 > y)) & (x < self.x0 + (y - self.y0) * self.dx / self.dyq)
        return bool(np.count_nonzero(cross) & 1)

    def sd(self, x, y, reach=None):
        """Signed distance; with `reach`, points further than that outside the bounds just get `reach`."""
        if reach is not None:
            b = self.bb
            if x < b[0] - reach or x > b[2] + reach or y < b[1] - reach or y > b[3] + reach:
                return reach
        d = self.dist(x, y)
        return -d if self.inside(x, y) else d

    def area(self):
        return 0.5 * area2(self.pts)


class Line:
    def __init__(self, pts):
        self.pts = [tuple(p[:2]) for p in pts]
        a = np.array(self.pts, dtype=float)
        self.x0, self.y0 = a[:-1, 0], a[:-1, 1]
        self.dx, self.dy = a[1:, 0] - self.x0, a[1:, 1] - self.y0
        self.l2 = np.maximum(self.dx ** 2 + self.dy ** 2, 1e-12)
        self.bb = (float(a[:, 0].min()), float(a[:, 1].min()), float(a[:, 0].max()), float(a[:, 1].max()))

    def dist(self, x, y, reach=None):
        if reach is not None:
            b = self.bb
            if x < b[0] - reach or x > b[2] + reach or y < b[1] - reach or y > b[3] + reach:
                return reach
        px, py = x - self.x0, y - self.y0
        t = np.clip((px * self.dx + py * self.dy) / self.l2, 0.0, 1.0)
        return math.sqrt(float(np.min((px - self.dx * t) ** 2 + (py - self.dy * t) ** 2)))


def spline(pts, closed=True, sub=6):
    P = [Vector((p[0], p[1])) for p in pts]
    n = len(P)
    out = []
    for i in (range(n) if closed else range(n - 1)):
        p1, p2 = P[i], P[(i + 1) % n]
        p0 = P[(i - 1) % n] if (closed or i > 0) else p1 * 2 - p2
        p3 = P[(i + 2) % n] if (closed or i + 2 < n) else p2 * 2 - p1
        for k in range(sub):
            t = k / sub
            q = 0.5 * ((2 * p1) + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (3 * p1 - p0 - 3 * p2 + p3) * t ** 3)
            out.append((q.x, q.y))
    if not closed:
        out.append((P[-1].x, P[-1].y))
    return out


def resample(pts, max_len, closed=True):
    out = []
    n = len(pts)
    for i in range(n if closed else n - 1):
        a, b = pts[i], pts[(i + 1) % n]
        k = max(1, int(math.ceil(math.hypot(b[0] - a[0], b[1] - a[1]) / max_len)))
        for j in range(k):
            out.append((a[0] + (b[0] - a[0]) * j / k, a[1] + (b[1] - a[1]) * j / k))
    if not closed:
        out.append(tuple(pts[-1][:2]))
    return out


def offset_closed(poly, d):
    """A counter-clockwise outline moved out by d (in by a negative d), mitred."""
    n = len(poly)
    out = []
    for i in range(n):
        a, b, c = poly[i - 1], poly[i], poly[(i + 1) % n]
        l1 = math.hypot(b[0] - a[0], b[1] - a[1]) or 1.0
        l2 = math.hypot(c[0] - b[0], c[1] - b[1]) or 1.0
        n1 = ((b[1] - a[1]) / l1, -(b[0] - a[0]) / l1)
        n2 = ((c[1] - b[1]) / l2, -(c[0] - b[0]) / l2)
        s = max(0.35, 1.0 + n1[0] * n2[0] + n1[1] * n2[1])
        out.append((b[0] + (n1[0] + n2[0]) / s * d, b[1] + (n1[1] + n2[1]) / s * d))
    return out


def offset_open(pts, d):
    """An open polyline moved to the left of travel by d."""
    return L.offset_path([tuple(p[:2]) for p in pts], d)


def band(pts, w0, w1=None):
    """The closed outline of a ribbon along an open polyline: half widths w0 (start) to w1 (end)."""
    w1 = w0 if w1 is None else w1
    n = len(pts)
    left, right = [], []
    for i in range(n):
        a, b = pts[max(0, i - 1)], pts[min(n - 1, i + 1)]
        l = math.hypot(b[0] - a[0], b[1] - a[1]) or 1.0
        nx, ny = -(b[1] - a[1]) / l, (b[0] - a[0]) / l
        w = w0 + (w1 - w0) * i / (n - 1)
        left.append((pts[i][0] + nx * w, pts[i][1] + ny * w))
        right.append((pts[i][0] - nx * w, pts[i][1] - ny * w))
    return left + right[::-1]


def path_points(pts, spacing, closed=False):
    """Points every `spacing` along a polyline: [(x, y, heading dx, dy)]."""
    out = []
    n = len(pts)
    carry = 0.0
    for i in range(n if closed else n - 1):
        a, b = pts[i], pts[(i + 1) % n]
        l = math.hypot(b[0] - a[0], b[1] - a[1])
        if l < 1e-9:
            continue
        s = carry
        while s < l:
            out.append((a[0] + (b[0] - a[0]) * s / l, a[1] + (b[1] - a[1]) * s / l, (b[0] - a[0]) / l, (b[1] - a[1]) / l))
            s += spacing
        carry = s - l
    return out


# the ground

class Region:
    """
    A mark on the ground. colour: a palette hex, or f(x, y, r) with r a 0..1 hash of the triangle (None from it: not this mark's, the one under shows),
    or None for a cut: the ground there is left out of the collider (something solid stands over it), and not drawn at all unless `drawn`.
    """
    def __init__(self, pts, colour, drawn=True, name=""):
        self.poly = pts if isinstance(pts, Poly) else Poly(pts)
        self.colour, self.drawn, self.name = colour, drawn, name

    def col(self, x, y, r):
        return self.colour(x, y, r) if callable(self.colour) else self.colour


def build_ground(root, n_, height, outline, regions, lines, rect, grid, colour_in, colour_out, step_in=2.6, step_out=4.6, seed=7, solid_out=0.0):
    """
    The land inside `rect` (half sizes, multiples of `grid`): the field inside `outline` is SOLID_ (drawn, and the collider the cars drive on),
    the land outside DECO_. Region outlines and `lines` (polylines: mown stripes and the like) are edges of the triangulation, so no mark is laid over another.
    solid_out: the land this far outside the outline is in the collider too (under the hedge, so nothing shows a seam).
    """
    rnd = random.Random(seed)
    RX, RY = rect
    verts, edges = [], []

    def add(pts, closed):
        i0 = len(verts)
        verts.extend(Vector((p[0], p[1])) for p in pts)
        m = len(pts)
        for i in range(m - (0 if closed else 1)):
            edges.append((i0 + i, i0 + (i + 1) % m))

    nx, ny = int(round(2 * RX / grid)), int(round(2 * RY / grid))
    add([(-RX + grid * i, -RY) for i in range(nx)] + [(RX, -RY + grid * j) for j in range(ny)]
        + [(RX - grid * i, RY) for i in range(nx)] + [(-RX, RY - grid * j) for j in range(ny)], True)
    add(resample(outline.pts, step_in), True)
    for r in regions:
        add(resample(r.poly.pts, step_in), True)
    for ln in lines:
        add(resample(ln, step_in, closed=False), False)

    ea = np.array([(verts[a].x, verts[a].y) for a, b in edges])
    ed = np.array([(verts[b].x - verts[a].x, verts[b].y - verts[a].y) for a, b in edges])
    el2 = np.maximum((ed ** 2).sum(axis=1), 1e-12)

    def clear(x, y, room):
        px, py = x - ea[:, 0], y - ea[:, 1]
        t = np.clip((px * ed[:, 0] + py * ed[:, 1]) / el2, 0.0, 1.0)
        return float(np.min((px - ed[:, 0] * t) ** 2 + (py - ed[:, 1] * t) ** 2)) > room * room

    b = outline.bb
    free = []
    j = 0
    y = b[1]
    while y < b[3]:
        x = b[0] + (step_in * 0.5 if j % 2 else 0.0)
        while x < b[2]:
            px, py = x + rnd.uniform(-0.22, 0.22) * step_in, y + rnd.uniform(-0.22, 0.22) * step_in
            if outline.inside(px, py) and clear(px, py, step_in * 0.42):
                free.append((px, py))
            x += step_in
        y += step_in * 0.866
        j += 1
    j = 0
    y = -RY + step_out * 0.5
    while y < RY:
        x = -RX + step_out * (0.75 if j % 2 else 0.25)
        while x < RX:
            px, py = x + rnd.uniform(-0.25, 0.25) * step_out, y + rnd.uniform(-0.25, 0.25) * step_out
            if abs(px) < RX - 1.0 and abs(py) < RY - 1.0 and not outline.inside(px, py) and clear(px, py, step_out * 0.4):
                free.append((px, py))
            x += step_out
        y += step_out * 0.866
        j += 1
    verts.extend(Vector(p) for p in free)

    out_v, _, out_f, _, _, _ = delaunay_2d_cdt(verts, edges, [], 0, 1e-4)
    zs = [height(v.x, v.y) for v in out_v]
    solid, under, land = MB(), MB(), MB()
    count = dict(solid=0, under=0, land=0)
    tris = []
    for f in out_f:
        tri = [Vector((out_v[i].x, out_v[i].y, zs[i])) for i in f]
        c = (tri[0] + tri[1] + tri[2]) / 3
        nrm = (tri[1] - tri[0]).cross(tri[2] - tri[0])
        if nrm.length < 1e-9:
            continue
        nrm.normalize()
        if nrm.z < 0:
            nrm = -nrm
        r = h2(int(c.x * 7.3) + 900, int(c.y * 7.3) + 900, seed)
        col, cut, drawn = None, False, True
        for reg in regions:
            if reg.poly.inside(c.x, c.y):
                if reg.colour is None:
                    cut, drawn = True, drawn and reg.drawn
                else:
                    col = reg.col(c.x, c.y, r) or col
        if not drawn:
            continue
        inside = outline.inside(c.x, c.y)
        if col is None:
            col = colour_in(c.x, c.y, r, nrm) if inside else colour_out(c.x, c.y, r, nrm)
        is_solid = not cut and (inside or outline.dist(c.x, c.y) < solid_out)
        key = "solid" if is_solid else ("under" if inside else "land")
        if (solid if is_solid else under if inside else land).face(tri, col, hint=UP):
            count[key] += 1
            if is_solid:
                tris.append(tri)
    objs = [solid.build("SOLID_%s_ground" % n_, parent=root)]
    if count["under"]:
        objs.append(under.build("DECO_%s_ground_under" % n_, parent=root))
    objs.append(land.build("DECO_%s_terrain_near" % n_, parent=root))
    return objs, count, tris


def grid_lines(limit, grid, near, grow=1.22):
    out, v, step = [0.0], 0.0, grid
    while v < near - 1e-6:
        v += grid
        out.append(v)
    while v < limit:
        step *= grow
        v += step
        out.append(v)
    return sorted({-q for q in out} | set(out))


def build_far(root, n_, height, rect, grid, extent, colour, near=None):
    """The far land: a grid of the same height function, coarser with distance; nothing inside `rect` (build_ground's)."""
    RX, RY = rect
    xs, ys = grid_lines(extent[0], grid, near or RX), grid_lines(extent[1], grid, near or RY)
    assert any(abs(v - RX) < 1e-6 for v in xs) and any(abs(v - RY) < 1e-6 for v in ys), "rect is not on the far grid"
    hz = [[height(x, y) for x in xs] for y in ys]
    mb = MB()
    n = 0
    for j in range(len(ys) - 1):
        for i in range(len(xs) - 1):
            x0, x1, y0, y1 = xs[i], xs[i + 1], ys[j], ys[j + 1]
            if max(abs(x0), abs(x1)) <= RX + 1e-6 and max(abs(y0), abs(y1)) <= RY + 1e-6:
                continue
            q = [Vector((x0, y0, hz[j][i])), Vector((x1, y0, hz[j][i + 1])), Vector((x1, y1, hz[j + 1][i + 1])), Vector((x0, y1, hz[j + 1][i]))]
            tris = ((q[0], q[1], q[2]), (q[0], q[2], q[3])) if (i + j) % 2 == 0 else ((q[0], q[1], q[3]), (q[1], q[2], q[3]))
            nq = sum(((t[1] - t[0]).cross(t[2] - t[0]).normalized() for t in tris), Vector()).normalized()
            if nq.z < 0:
                nq = -nq
            c = (q[0] + q[1] + q[2] + q[3]) / 4
            for k, t in enumerate(tris):
                if mb.face(t, colour(c, nq, i * 2 + k, j), hint=UP):
                    n += 1
    return mb.build("DECO_%s_terrain" % n_, parent=root), n


def build_containment(root, n_, outline_pts, rect, z0=-5.0, top=14.0, col="6FAE59"):
    """No car leaves: a wall standing on the field's outline, a lid over the land outside it, and the box's sides."""
    mb = MB()
    pts = [tuple(p) for p in outline_pts]
    m = len(pts)
    for i in range(m):
        a, b = pts[i], pts[(i + 1) % m]
        l = math.hypot(b[0] - a[0], b[1] - a[1]) or 1.0
        mb.face([(a[0], a[1], z0), (b[0], b[1], z0), (b[0], b[1], top), (a[0], a[1], top)], col, hint=(-(b[1] - a[1]) / l, (b[0] - a[0]) / l, 0.0))
    E = (rect[0], rect[1])
    box_ = [(-E[0], -E[1]), (E[0], -E[1]), (E[0], E[1]), (-E[0], E[1])]
    out_v, _, out_f, _, _, orig = delaunay_2d_cdt([Vector(q) for q in box_ + pts], [], [[0, 1, 2, 3], list(range(4, 4 + m))], 1, 1e-4)
    for f, o in zip(out_f, orig):
        if 0 in o and 1 not in o:
            mb.face([(out_v[i].x, out_v[i].y, top) for i in f], col, hint=UP)
    for a, b in zip(box_, box_[1:] + box_[:1]):
        mb.face([(a[0], a[1], z0), (b[0], b[1], z0), (b[0], b[1], top), (a[0], a[1], top)], col, hint=(-(b[1] - a[1]), (b[0] - a[0]), 0.0))
    return mb.build("COL_%s_bounds" % n_, parent=root)


# plants and rocks

LIGHT = Vector((0.35, -0.25, 0.9)).normalized()

def blob(mb, c, rx, ry, rz, cols, rnd, n=7, m=4, rough=0.16, light=None):
    """A lumpy low-poly ball about c; cols (shade, mid, lit) go by how a facet faces the light."""
    light = light or LIGHT
    cv = Vector(c)
    rings = []
    for k in range(1, m):
        t = PI * k / m
        ring = []
        for i in range(n):
            a = 2 * PI * (i + 0.5 * (k % 2)) / n
            f = 1.0 + rnd.uniform(-rough, rough)
            ring.append(cv + Vector((rx * f * math.sin(t) * math.cos(a), ry * f * math.sin(t) * math.sin(a), -rz * math.cos(t) * (1.0 + 0.5 * rnd.uniform(-rough, rough)))))
        rings.append(ring)
    bot, top = cv + Vector((0, 0, -rz)), cv + Vector((0, 0, rz * (1.0 + rnd.uniform(-rough, rough) * 0.5)))

    def tri(a, b, c_):
        nrm = (b - a).cross(c_ - a)
        if nrm.length < 1e-9:
            return
        nrm.normalize()
        mid = (a + b + c_) / 3
        if nrm.dot(mid - cv) < 0:
            nrm = -nrm
        d = nrm.dot(light)
        mb.face([a, b, c_], cols[0] if d < 0.05 else cols[2] if d > 0.62 else cols[1], hint=tuple(nrm))

    for i in range(n):
        tri(bot, rings[0][i], rings[0][(i + 1) % n])
        tri(top, rings[-1][i], rings[-1][(i + 1) % n])
    for k in range(len(rings) - 1):
        r0, r1 = rings[k], rings[k + 1]
        for i in range(n):
            j = (i + 1) % n
            if k % 2 == 0:
                tri(r0[i], r0[j], r1[i])
                tri(r0[j], r1[j], r1[i])
            else:
                tri(r0[i], r0[j], r1[j])
                tri(r0[i], r1[j], r1[i])


def trunk(mb, x, y, z0, z1, r0, r1, col, n=5, lean=(0.0, 0.0)):
    a = [(x + r0 * math.cos(2 * PI * i / n), y + r0 * math.sin(2 * PI * i / n), z0) for i in range(n)]
    b = [(x + lean[0] + r1 * math.cos(2 * PI * i / n), y + lean[1] + r1 * math.sin(2 * PI * i / n), z1) for i in range(n)]
    c = (x + lean[0] * 0.5, y + lean[1] * 0.5, (z0 + z1) / 2)
    for i in range(n):
        j = (i + 1) % n
        mb.face([a[i], a[j], b[j], b[i]], col, away=c)


class _NoMesh:
    def face(self, *a, **k):
        pass


def conifer_crown(mb, x, y, zb, zt, R, rnd, cols, tiers=3, n=7):
    """Stacked sharp cones from zb up to the tip at zt, the lowest R wide; cols (shade, mid, lit)."""
    span = zt - zb
    a0 = rnd.uniform(0, 2 * PI)
    for t in range(tiers):
        f = t / tiers
        z0 = zb + span * 0.78 * f
        z1 = zt if t == tiers - 1 else z0 + span * (0.52 - 0.08 * f)
        r = R * (1.0 - 0.72 * f) * rnd.uniform(0.92, 1.06)
        a = a0 + t * 0.45
        ring = [Vector((x + r * math.cos(a + 2 * PI * i / n), y + r * math.sin(a + 2 * PI * i / n), z0 + rnd.uniform(-0.04, 0.04) * span)) for i in range(n)]
        tip = Vector((x, y, z1))
        for i in range(n):
            p, q = ring[i], ring[(i + 1) % n]
            nrm = (q - p).cross(tip - p)
            if nrm.z < 0:
                nrm = -nrm
            d = nrm.normalized().dot(LIGHT)
            mb.face([p, q, tip], cols[0] if d < 0.2 else cols[2] if d > 0.66 else cols[1], hint=tuple(nrm))
        mb.face(ring, cols[0], hint=DOWN)


def tree_round(mb, x, y, z, h, rnd, cols, bark, spread=1.0):
    """Once a broad-leaf tree, now a conifer of the same height and spread (docs/ART_DIRECTION.md: no round trees).
    It takes from rnd exactly what the round tree did, so everything drawn after it stays where it was."""
    own = random.Random()
    own.setstate(rnd.getstate())
    th = h * rnd.uniform(0.2, 0.28)
    lean = (rnd.uniform(-0.03, 0.03) * h, rnd.uniform(-0.03, 0.03) * h)
    trunk(mb, x, y, z - 0.3, z + th + h * 0.16, h * 0.05, h * 0.03, bark, lean=lean)
    r = h * 0.36 * spread
    cx, cy = x + lean[0], y + lean[1]
    conifer_crown(mb, cx, cy, z + th, z + h, r * 0.8, own, cols, tiers=own.choice((3, 3, 4)))
    mb = _NoMesh()
    blob(mb, (cx, cy, z + th + r * 0.9), r, r, r * 0.9, cols, rnd)
    for k in range(rnd.choice((1, 2, 2))):
        a = rnd.uniform(0, 2 * PI)
        q = r * rnd.uniform(0.55, 0.72)
        blob(mb, (cx + math.cos(a) * r * 0.66, cy + math.sin(a) * r * 0.66, z + th + r * rnd.uniform(0.45, 0.85)), q, q, q * 0.85, cols, rnd, n=6, m=4)


def poplar(mb, x, y, z, h, rnd, cols, bark):
    trunk(mb, x, y, z - 0.3, z + h * 0.2, h * 0.022, h * 0.018, bark)
    r = h * rnd.uniform(0.1, 0.125)
    n = 6
    prof = [(r * 0.45, h * 0.12), (r, h * 0.3), (r * 0.94, h * 0.55), (r * 0.6, h * 0.82), (r * 0.08, h)]
    a0 = rnd.uniform(0, PI)
    rings = [[Vector((x + pr * math.cos(a0 + 2 * PI * i / n), y + pr * math.sin(a0 + 2 * PI * i / n), z + pz)) for i in range(n)] for pr, pz in prof]
    cv = Vector((x, y, z + h * 0.5))
    for k in range(len(rings) - 1):
        for i in range(n):
            j = (i + 1) % n
            q = [rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]]
            nrm = (q[1] - q[0]).cross(q[3] - q[0])
            mid = (q[0] + q[1] + q[2] + q[3]) / 4
            if nrm.dot(mid - cv) < 0:
                nrm = -nrm
            d = nrm.normalized().dot(LIGHT)
            mb.face(q, cols[0] if d < 0.0 else cols[2] if d > 0.5 else cols[1], hint=tuple(nrm))
    mb.face(rings[0], cols[0], hint=DOWN)


def pine(mb, x, y, z, h, rnd, cols, bark, tiers=3, n=7):
    """A conifer: stacked cones, cols (shade, mid, lit)."""
    trunk(mb, x, y, z - 0.3, z + h * 0.3, h * 0.035, h * 0.025, bark)
    a0 = rnd.uniform(0, PI)
    for t in range(tiers):
        f = t / tiers
        zb = z + h * (0.16 + 0.26 * t * (3.0 / tiers))
        zt = min(z + h, zb + h * (0.46 - 0.05 * t))
        if t == tiers - 1:
            zt = z + h
        r = h * (0.24 - 0.055 * t * (3.0 / tiers)) * rnd.uniform(0.92, 1.08)
        ring = [Vector((x + r * math.cos(a0 + t * 0.4 + 2 * PI * i / n), y + r * math.sin(a0 + t * 0.4 + 2 * PI * i / n), zb + rnd.uniform(-0.03, 0.03) * h)) for i in range(n)]
        tip = Vector((x, y, zt))
        for i in range(n):
            a, b = ring[i], ring[(i + 1) % n]
            nrm = (b - a).cross(tip - a)
            if nrm.z < 0:
                nrm = -nrm
            d = nrm.normalized().dot(LIGHT)
            mb.face([a, b, tip], cols[0] if d < 0.2 else cols[2] if d > 0.66 else cols[1], hint=tuple(nrm))
        mb.face(ring, cols[0], hint=DOWN)


def bush(mb, x, y, z, r, rnd, cols):
    blob(mb, (x, y, z + r * 0.45), r, r * rnd.uniform(0.8, 1.1), r * 0.62, cols, rnd, n=6, m=3, rough=0.2)


def rock(mb, x, y, z, s, rnd, cols):
    blob(mb, (x, y, z + s * 0.22), s, s * rnd.uniform(0.6, 0.95), s * rnd.uniform(0.45, 0.7), cols, rnd, n=6, m=3, rough=0.3)


def tuft(mb, x, y, z, r, h, col, rnd, n=3):
    """A spike of grass, a reed, a flower: a small pyramid."""
    a0 = rnd.uniform(0, 2 * PI)
    base = [(x + r * math.cos(a0 + 2 * PI * i / n), y + r * math.sin(a0 + 2 * PI * i / n), z - 0.05) for i in range(n)]
    tip = (x + rnd.uniform(-0.3, 0.3) * r, y + rnd.uniform(-0.3, 0.3) * r, z + h)
    for i in range(n):
        mb.face([base[i], base[(i + 1) % n], tip], col, away=(x, y, z))


# what the water's shader reads off a sheet

def water_data(ob, line_pts, flow=None, foam=None, swell=None):
    """The sheet's second UV set "Flow" (metres across the line, metres along it: the water runs toward the line's end) and its vertex colours
    (red: foam, green: how much of it flows, blue: share of the swell), each a function of (x, y); CarParty/Map Water reads both."""
    me = ob.data
    a = np.array([p[:2] for p in line_pts], dtype=float)
    seg = a[1:] - a[:-1]
    l = np.maximum(np.hypot(seg[:, 0], seg[:, 1]), 1e-9)
    start = np.concatenate([[0.0], np.cumsum(l)[:-1]])
    uv = me.uv_layers.new(name="Flow")
    col = me.color_attributes.new(name="Col", type="BYTE_COLOR", domain="CORNER")
    seen = {}
    for loop in me.loops:
        vi = loop.vertex_index
        if vi not in seen:
            x, y = me.vertices[vi].co.x, me.vertices[vi].co.y
            px, py = x - a[:-1, 0], y - a[:-1, 1]
            t = np.clip((px * seg[:, 0] + py * seg[:, 1]) / (l * l), 0.0, 1.0)
            k = int(np.argmin((px - seg[:, 0] * t) ** 2 + (py - seg[:, 1] * t) ** 2))
            across = float((px[k] * seg[k, 1] - py[k] * seg[k, 0]) / l[k])
            tint = (foam(x, y) if foam else 0.0, flow(x, y) if flow else 1.0, swell(x, y) if swell else 0.0, 1.0)
            seen[vi] = ((across, float(start[k] + t[k] * l[k])), tuple(min(max(c, 0.0), 1.0) for c in tint))
        uv.data[loop.index].uv = seen[vi][0]
        col.data[loop.index].color_srgb = seen[vi][1]
    me.uv_layers["UVMap"].active_render = True
    me.uv_layers.active = me.uv_layers["UVMap"]
    return ob


# markers, checks, export

def marker(name, x, y, z, root, dx=0.0, dy=-1.0):
    """An MK_ empty; Unity's forward (+Z) is its local -Y, turned to look along (dx, dy)."""
    return mk(name, (x, y, z), rotz_deg=L.face_dir_deg(dx, dy), parent=root)


def slope_deg(height, x, y, e=0.6):
    return math.degrees(math.atan(math.hypot(height(x + e, y) - height(x - e, y), height(x, y + e) - height(x, y - e)) / (2 * e)))


def flood(open_cells, start):
    seen, todo = {start}, [start]
    while todo:
        cx, cy = todo.pop()
        for q in ((cx + 1, cy), (cx - 1, cy), (cx, cy + 1), (cx, cy - 1)):
            if q in open_cells and q not in seen:
                seen.add(q)
                todo.append(q)
    return seen


def export_fbx(path):
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in bpy.data.objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'EMPTY', 'MESH'}, apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                             use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='AUTO')
