# Hedge garden maze kit (GDN, "Cit Labirenti"): the modular walls, nodes, floor, exit and dead-end props of docs/MazeKitSpec.md.
#   blender -b --factory-startup -t 4 --python ArtSource/Maze/_build/MazeKit_Garden.py [-- tex] [only=WallA,NodeEnd]
# Writes the textures (MazeKit_Garden_tex.py), one FBX per piece, ArtSource/Maze/MazeKit_Garden.blend and MazeKit_Garden_report.json.
# "tex" regenerates the textures even when they exist. Blender axes: +X east, +Y north, +Z up; long pieces run along Y.
import json
import math
import os
import random
import sys

import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import MazeKit_Garden_tex as TX  # noqa: E402

ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
FBX_REL = "Assets/_Game/Art/Resources/MazeKit/Garden"
TEX_REL = "Assets/_Game/Art/Maze/Garden/Textures"
FBX_DIR = os.path.join(ROOT, *FBX_REL.split("/"))
TEX_DIR = os.path.join(ROOT, *TEX_REL.split("/"))
BLEND = os.path.join(ROOT, "ArtSource", "Maze", "MazeKit_Garden.blend")
REPORT = os.path.join(HERE, "MazeKit_Garden_report.json")

H = 14.0
HW = 0.40  # the opaque hedge core's face; the leaf cards fill the 0.2 m outside it
PUFF = 0.597  # nothing leafy past this (collider face 0.5 + 0.1 puff)
LIM = PUFF - HW
PL_X, PL_H = 0.58, 0.30  # limestone plinth
ZB = 0.22  # the core starts behind the plinth
S = float(TX.S)
UP = Vector((0.0, 0.0, 1.0))

BUDGET = {"WallA": 6000, "WallB": 6000, "WallC": 6000, "WallBroken": 4000, "NodeEnd": 1500, "NodeStraight": 1500, "NodeCorner": 1500,
          "NodeTee": 1500, "NodeCross": 1500, "FloorA": 3000, "FloorB": 3000, "Rim": 1500, "RimCorner": 400, "ExitFloor": 1500,
          "ExitBeacon": 2500, "Fountain": 8000, "Topiary": 8000, "Bench": 8000}
EXACT = {"Fountain": (3.0, 3.0, 2.2), "Topiary": (1.8, 1.8, 3.2), "Bench": (2.6, 0.9, 1.1), "ExitFloor": (6.3, 6.3, 0.06),
         "Rim": (1.0, 7.0, 5.0), "RimCorner": (1.2, 1.2, 5.4), "FloorA": (14.0, 14.0, None), "FloorB": (14.0, 14.0, None)}


def smooth(a, b, x):
    t = min(max((x - a) / (b - a), 0.0), 1.0)
    return t * t * (3.0 - 2.0 * t)


def V3(x, y, z):
    return Vector((x, y, z))


# ---------------------------------------------------------------- mesh builder

class MB:
    """Faces with their own corner positions, UVs and normals; welded when the mesh is made."""

    def __init__(self):
        self.faces = []

    def face(self, pts, uvs, mat, normals=None, out=None):
        pts = [Vector(p) for p in pts]
        n = len(pts)
        g = Vector((0.0, 0.0, 0.0))
        for i in range(n):
            a, b = pts[i], pts[(i + 1) % n]
            g += Vector(((a.y - b.y) * (a.z + b.z), (a.z - b.z) * (a.x + b.x), (a.x - b.x) * (a.y + b.y)))
        if g.length < 1e-12:
            return
        g.normalize()
        if normals is not None:
            normals = [Vector(x).normalized() for x in normals]
        ref = Vector(out) if out is not None else (sum(normals, Vector((0, 0, 0))) if normals is not None else None)
        uvs = list(uvs)
        if ref is not None and g.dot(ref) < 0.0:
            pts.reverse()
            uvs.reverse()
            if normals is not None:
                normals.reverse()
            g = -g
        if normals is None:
            normals = [g] * n
        self.faces.append((pts, uvs, mat, normals))

    def merge(self, other, m=None):
        if m is None:
            self.faces.extend(other.faces)
            return
        m3 = m.to_3x3()
        flip = m3.determinant() < 0.0
        nm = m3.inverted().transposed()
        for pts, uvs, mat, normals in other.faces:
            p = [m @ q for q in pts]
            nn = [(nm @ q).normalized() for q in normals]
            u = list(uvs)
            if flip:
                p.reverse()
                u.reverse()
                nn.reverse()
            self.faces.append((p, u, mat, nn))

    def tris(self):
        return sum(len(f[0]) - 2 for f in self.faces)

    def bounds(self):
        lo, hi = [1e9] * 3, [-1e9] * 3
        for pts, _, _, _ in self.faces:
            for p in pts:
                for i in range(3):
                    lo[i], hi[i] = min(lo[i], p[i]), max(hi[i], p[i])
        return lo, hi

    def scale_to(self, size):
        """Fit the bounds to an exact box (props): scale about the pivot's XY and the floor."""
        for pts, _, _, _ in self.faces:
            for p in pts:
                if -0.02 < p.z < 0.0:
                    p.z = 0.0
        lo, hi = self.bounds()
        cx, cy = (lo[0] + hi[0]) * 0.5, (lo[1] + hi[1]) * 0.5
        sx, sy, sz = size[0] / (hi[0] - lo[0]), size[1] / (hi[1] - lo[1]), size[2] / hi[2]
        assert max(abs(sx - 1), abs(sy - 1), abs(sz - 1)) < 0.06 and abs(lo[2]) < 1e-6, (sx, sy, sz, lo, hi)
        m = Matrix.Diagonal((sx, sy, sz, 1.0)) @ Matrix.Translation((-cx, -cy, 0.0))
        other = MB()
        other.faces, self.faces = self.faces, []
        self.merge(other, m)


def quad_uv(rect):
    u0, v0, u1, v1 = rect
    return [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]


def cut_rect(name, inset=2.0):
    x, y, w, h = TX.CUT[name]
    return ((x + inset) / S, (y + inset) / S, (x + w - inset) / S, (y + h - inset) / S)


def trim_rect(name, inset=6.0):
    x, y, w, h = TX.TRIM[name]
    return ((x + inset) / 1024.0, (y + inset) / 1024.0, (x + w - inset) / 1024.0, (y + h - inset) / 1024.0)


# stone sheet: metres up a band -> V
def pl_v(t):
    return min(max(t, 0.0), 0.5) / 7.0


def dr_v(t):
    return (0.5 + min(max(t, 0.015), 0.485)) / 7.0


def as_v(t):
    return (1.0 + t) / 7.0


def hedge_v(z, band):
    if band == 0:
        return z / 7.0
    return (TX.HEDGE_BASE_M + z - (7.0 if band == 1 else 12.25)) / 7.0


# ---------------------------------------------------------------- generic solids

def ring_loft(mb, rings, us, vs, mat, soft=None, cap_top=None, cap_uv=None, facing=None):
    """Quads between closed rings (lists of points, same count). us: U per ring corner (n + 1 values), vs: V per ring.
    soft[i]: shade smoothly across ring i (weighted by face size); corners between sides stay sharp."""
    n = len(rings[0])
    soft = soft or [False] * len(rings)
    fn, fa = [], []
    for i in range(len(rings) - 1):
        cen = sum(rings[i] + rings[i + 1], Vector((0, 0, 0))) / (2 * n)
        row_n, row_a = [], []
        for j in range(n):
            a, b, c, d = rings[i][j], rings[i][(j + 1) % n], rings[i + 1][(j + 1) % n], rings[i + 1][j]
            g = (c - a).cross(d - b)
            area = g.length * 0.5
            g = g.normalized() if area > 1e-12 else Vector((0, 0, 1))
            mid = (a + b + c + d) / 4.0 - cen
            want = (facing or {}).get(i)  # "up", "down" or "in" for a band the centre test cannot orient
            if want == "up":
                mid = UP
            elif want == "down":
                mid = -UP
            elif want == "in":
                mid = -mid
            if g.dot(mid) < 0.0:
                g = -g
            row_n.append(g)
            row_a.append(area)
        fn.append(row_n)
        fa.append(row_a)
    for i in range(len(rings) - 1):
        for j in range(n):
            lo = fn[i][j]
            if soft[i] and i > 0:
                lo = (fn[i][j] * fa[i][j] + fn[i - 1][j] * fa[i - 1][j]).normalized()
            hi = fn[i][j]
            if soft[i + 1] and i + 2 < len(rings):
                hi = (fn[i][j] * fa[i][j] + fn[i + 1][j] * fa[i + 1][j]).normalized()
            pts = [rings[i][j], rings[i][(j + 1) % n], rings[i + 1][(j + 1) % n], rings[i + 1][j]]
            uv = [(us[j], vs[i]), (us[j + 1], vs[i]), (us[j + 1], vs[i + 1]), (us[j], vs[i + 1])]
            mb.face(pts, uv, mat, [lo, lo, hi, hi], out=fn[i][j])
    if cap_top is not None:
        mb.face(rings[-1], [cap_uv(p) for p in rings[-1]], mat, out=cap_top)


def rect_ring(x0, x1, y0, y1, z):
    return [V3(x0, y0, z), V3(x1, y0, z), V3(x1, y1, z), V3(x0, y1, z)]


def rect_us(x0, x1, y0, y1, u0=0.0):
    w, d = x1 - x0, y1 - y0
    return [u0, u0 + w / 7.0, u0 + (w + d) / 7.0, u0 + (2 * w + d) / 7.0, u0 + (2 * w + 2 * d) / 7.0]


def lathe(mb, prof, segs, mat, center=(0.0, 0.0), a0=0.0, sweep=2.0 * math.pi, u0=0.0, uspan=1.0):
    """prof: [(r, z, v[, sharp])] traced up the outside (and back down an inside). Smooth shading."""
    cx, cy = center
    m = len(prof)
    seg_n = []
    for i in range(m - 1):
        dr, dz = prof[i + 1][0] - prof[i][0], prof[i + 1][1] - prof[i][1]
        ln = math.hypot(dr, dz) or 1e-9
        seg_n.append((dz / ln, -dr / ln, ln))
    vert_n = []
    for i in range(m):
        sharp = len(prof[i]) > 3 and prof[i][3]
        below = seg_n[i - 1] if i > 0 else None
        above = seg_n[i] if i < m - 1 else None
        if sharp or below is None or above is None:
            vert_n.append((below or above, above or below))
        else:
            nr, nz = below[0] * below[2] + above[0] * above[2], below[1] * below[2] + above[1] * above[2]
            ln = math.hypot(nr, nz) or 1e-9
            avg = (nr / ln, nz / ln, 0)
            vert_n.append((avg, avg))
    for i in range(m - 1):
        (r0, z0, v0), (r1, z1, v1) = prof[i][:3], prof[i + 1][:3]
        n_lo, n_hi = vert_n[i][1], vert_n[i + 1][0]
        for k in range(segs):
            aa, ab = a0 + sweep * k / segs, a0 + sweep * (k + 1) / segs
            ua, ub = u0 + uspan * k / segs, u0 + uspan * (k + 1) / segs
            pts, uvs, nrm = [], [], []
            for (r, z, v, nn, ang, u) in ((r0, z0, v0, n_lo, aa, ua), (r0, z0, v0, n_lo, ab, ub), (r1, z1, v1, n_hi, ab, ub), (r1, z1, v1, n_hi, aa, ua)):
                c, s = math.cos(ang), math.sin(ang)
                p = V3(cx + r * c, cy + r * s, z)
                if pts and (p - pts[-1]).length < 1e-7:
                    continue
                pts.append(p)
                uvs.append((u, v))
                nrm.append(V3(nn[0] * c, nn[0] * s, nn[1]))
            if len(pts) >= 2 and (pts[0] - pts[-1]).length < 1e-7:
                pts.pop(), uvs.pop(), nrm.pop()
            if len(pts) >= 3:
                am = (aa + ab) * 0.5
                mb.face(pts, uvs, mat, nrm, out=V3(seg_n[i][0] * math.cos(am), seg_n[i][0] * math.sin(am), seg_n[i][1]))


def band_prof(pts, vfun, t0=0.0, fit=None):
    """(r, z) points -> (r, z, v) with V running up the profile's true length (or squeezed into 'fit' metres)."""
    lens = [0.0]
    for a, b in zip(pts, pts[1:]):
        lens.append(lens[-1] + math.hypot(b[0] - a[0], b[1] - a[1]))
    k = 1.0 if fit is None or lens[-1] <= fit else fit / lens[-1]
    return [(p[0], p[1], vfun(t0 + ln * k)) + tuple(p[2:]) for p, ln in zip(pts, lens)]


def tube(mb, pts, radii, mat, rect, sides=6, flat=False, up=(0.0, 0.0, 1.0), section=None, caps=True, along_u=True):
    """Sweep a section along a polyline. radii: one number or (a, b) per point. rect: uv rectangle; the length runs
    along U (bark) unless along_u is False."""
    pts = [Vector(p) for p in pts]
    n = len(pts)
    up = Vector(up)
    if section is None:
        off = math.pi / sides if (flat and sides == 4) else 0.0
        section = [(math.cos(off + 2 * math.pi * k / sides), math.sin(off + 2 * math.pi * k / sides)) for k in range(sides)]
        if flat and sides == 4:
            section = [(x * math.sqrt(2), y * math.sqrt(2)) for x, y in section]
    sides = len(section)
    rings, cum = [], [0.0]
    for i in range(n):
        t = (pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized()
        n1 = up.cross(t)
        if n1.length < 1e-4:
            n1 = Vector((1.0, 0.0, 0.0)).cross(t)
        n1.normalize()
        n2 = t.cross(n1)
        r = radii[i] if isinstance(radii, list) else radii  # a list is per point; a number or an (a, b) tuple is constant
        ra, rb = (r, r) if isinstance(r, (int, float)) else r
        rings.append([pts[i] + n1 * (sx * ra) + n2 * (sy * rb) for sx, sy in section])
        if i:
            cum.append(cum[-1] + (pts[i] - pts[i - 1]).length)
    u0, v0, u1, v1 = rect
    total = cum[-1] or 1.0
    for i in range(n - 1):
        for k in range(sides):
            k2 = (k + 1) % sides
            quad = [rings[i][k], rings[i][k2], rings[i + 1][k2], rings[i + 1][k]]
            la, lb = cum[i] / total, cum[i + 1] / total
            ka, kb = k / sides, (k + 1) / sides
            if along_u:
                uv = [(u0 + (u1 - u0) * la, v0 + (v1 - v0) * ka), (u0 + (u1 - u0) * la, v0 + (v1 - v0) * kb),
                      (u0 + (u1 - u0) * lb, v0 + (v1 - v0) * kb), (u0 + (u1 - u0) * lb, v0 + (v1 - v0) * ka)]
            else:
                uv = [(u0 + (u1 - u0) * ka, v0 + (v1 - v0) * la), (u0 + (u1 - u0) * kb, v0 + (v1 - v0) * la),
                      (u0 + (u1 - u0) * kb, v0 + (v1 - v0) * lb), (u0 + (u1 - u0) * ka, v0 + (v1 - v0) * lb)]
            mid = (quad[0] + quad[1] + quad[2] + quad[3]) / 4.0 - (pts[i] + pts[i + 1]) / 2.0
            if flat:
                mb.face(quad, uv, mat, out=mid)
            else:
                nr = [quad[0] - pts[i], quad[1] - pts[i], quad[2] - pts[i + 1], quad[3] - pts[i + 1]]
                mb.face(quad, uv, mat, nr, out=mid)
    if caps:
        um, vm = (u0 + u1) * 0.5, (v0 + v1) * 0.5
        mb.face(rings[0], [(um, vm)] * sides, mat, out=pts[0] - pts[1])
        mb.face(rings[-1], [(um, vm)] * sides, mat, out=pts[-1] - pts[-2])


def obox(mb, c, ax, ay, az, hx, hy, hz, mat, rect, faces="xXyYzZ"):
    """Oriented box; the long faces carry 'rect' with U along ax."""
    c, ax, ay, az = Vector(c), Vector(ax).normalized(), Vector(ay).normalized(), Vector(az).normalized()
    u0, v0, u1, v1 = rect

    def corner(sx, sy, sz):
        return c + ax * (sx * hx) + ay * (sy * hy) + az * (sz * hz)

    full = [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]
    um = u0 + (u1 - u0) * 0.08
    end = [(u0, v0), (um, v0), (um, v1), (u0, v1)]
    if "z" in faces:
        mb.face([corner(-1, -1, -1), corner(1, -1, -1), corner(1, 1, -1), corner(-1, 1, -1)], full, mat, out=-az)
    if "Z" in faces:
        mb.face([corner(-1, -1, 1), corner(1, -1, 1), corner(1, 1, 1), corner(-1, 1, 1)], full, mat, out=az)
    if "y" in faces:
        mb.face([corner(-1, -1, -1), corner(1, -1, -1), corner(1, -1, 1), corner(-1, -1, 1)], full, mat, out=-ay)
    if "Y" in faces:
        mb.face([corner(-1, 1, -1), corner(1, 1, -1), corner(1, 1, 1), corner(-1, 1, 1)], full, mat, out=ay)
    if "x" in faces:
        mb.face([corner(-1, -1, -1), corner(-1, 1, -1), corner(-1, 1, 1), corner(-1, -1, 1)], end, mat, out=-ax)
    if "X" in faces:
        mb.face([corner(1, -1, -1), corner(1, 1, -1), corner(1, 1, 1), corner(1, -1, 1)], end, mat, out=ax)


def stone_block(mb, x0, x1, y0, y1, z0, z1, chamfer=0.02, band="dress", u0=0.0, top=True, zref=None):
    """A dressed block with a chamfered top edge."""
    us = rect_us(x0, x1, y0, y1, u0)
    c = chamfer
    rings = [rect_ring(x0, x1, y0, y1, z0), rect_ring(x0, x1, y0, y1, z1 - c), rect_ring(x0 + c, x1 - c, y0 + c, y1 - c, z1)]
    if band == "dress":
        k = min(1.0, 0.44 / max(z1 - z0, 1e-6))
        vs = [dr_v(0.02), dr_v(0.02 + (z1 - z0 - c) * k), dr_v(0.02 + (z1 - z0) * k)]
    elif band == "plinth":
        k = 0.29 / max(z1 - z0, 0.29)
        vs = [pl_v(0.0), pl_v((z1 - z0 - c) * k), pl_v((z1 - z0) * k)]
    else:
        zr = z0 if zref is None else zref
        vs = [as_v(z0 - zr), as_v(z1 - c - zr), as_v(z1 - zr)]
    long_x = (x1 - x0) >= (y1 - y0)

    def cap(p):
        a, b = (p.x, p.y - y0) if long_x else (p.y, p.x - x0)
        span = (y1 - y0) if long_x else (x1 - x0)
        if span <= 0.47:
            return (u0 + a / 7.0, dr_v(0.02 + b))
        return (u0 + a / 7.0, as_v(b % 6.0))

    ring_loft(mb, rings, us, vs, "Stone", soft=[False, True, False], cap_top=UP if top else None, cap_uv=cap)


# ---------------------------------------------------------------- hedge surfaces

class Path:
    """A plan curve a hedge face follows: s in 0..1 -> (position, outward normal, U)."""

    def __init__(self, fn, length):
        self.fn, self.L = fn, length

    def __call__(self, s):
        return self.fn(s)


def line_path(p0, p1, n, u0, u1):
    p0, p1, n = Vector(p0), Vector(p1), Vector(n)
    return Path(lambda s: (p0.lerp(p1, s), n, u0 + (u1 - u0) * s), (p1 - p0).length)


def arc_path(c, r, a0, a1, u0, u1, ufn=None):
    def fn(s):
        a = a0 + (a1 - a0) * s
        return Vector((c[0] + r * math.cos(a), c[1] + r * math.sin(a))), Vector((math.cos(a), math.sin(a))), (ufn(s) if ufn else u0 + (u1 - u0) * s)
    return Path(fn, abs(a1 - a0) * r)


def chamfer_path(p0, n0, p1, n1, u0, u1):
    p0, p1, n0, n1 = Vector(p0), Vector(p1), Vector(n0), Vector(n1)
    return Path(lambda s: (p0.lerp(p1, s), n0.lerp(n1, s).normalized(), u0 + (u1 - u0) * s), (p1 - p0).length)


def make_lump(rng):
    terms = []
    for _ in range(6):
        wl = rng.uniform(0.9, 2.8)
        a = rng.uniform(0.0, math.pi)
        terms.append((math.cos(a) * 2 * math.pi / wl, math.sin(a) * 2 * math.pi / wl * 0.8, rng.uniform(0, 6.28), rng.uniform(0.5, 1.0)))
    norm = sum(t[3] for t in terms) * 0.6
    return lambda a, z: max(-1.0, min(1.0, sum(w * math.sin(ka * a + kz * z + ph) for ka, kz, ph, w in terms) / norm))


class Face:
    """One hedge face: the lumpy opaque core along a path and the leaf cards over it."""

    def __init__(self, path, lump, amp=0.04, extra=None):
        self.path, self.lump, self.amp, self.extra = path, lump, amp, extra
        self.fade = 0.6 if path.L > 1.3 else 0.22

    def d(self, s, z):
        w = smooth(0.0, self.fade, min(s, 1.0 - s) * self.path.L)
        v = self.amp * self.lump(s * self.path.L, z) * w * (1.0 - smooth(8.0, 8.75, z))
        if self.extra:
            v += self.extra(s, z)
        return v

    def P(self, s, z):
        pos, n, _ = self.path(s)
        dd = self.d(s, z)
        return V3(pos.x + n.x * dd, pos.y + n.y * dd, z)

    def N(self, s, z):
        e = 0.03 / max(self.path.L, 0.05)
        sa, sb = max(s - e, 0.0), min(s + e, 1.0)
        ts = self.P(sb, z) - self.P(sa, z)
        tz = self.P(s, z + 0.03) - self.P(s, z - 0.03)
        n = ts.cross(tz)
        _, pn, _ = self.path(s)
        if n.length < 1e-9:
            return V3(pn.x, pn.y, 0.0)
        n.normalize()
        return n if n.x * pn.x + n.y * pn.y > 0 else -n

    def core(self, mb, fine, coarse, zmin=ZB, zmax=H, skip=None):
        lo = [ZB, 0.6, 1.0, 1.3125] + [1.75 + 0.4375 * i for i in range(13)]
        mid = [7.0 + 0.4375 * i for i in range(5)]
        for rows, band, cols in ((lo, 0, fine), (mid, 1, fine), ([8.75, 10.5, 12.25], 1, coarse), ([12.25, H], 2, coarse)):
            if zmin >= rows[-1] - 1e-6 or zmax <= rows[0] + 1e-6:
                continue
            if zmin > rows[0]:
                rows = [zmin] + [z for z in rows if z > zmin + 1e-6]
            if zmax < rows[-1]:
                rows = [z for z in rows if z < zmax - 1e-6] + [zmax]
            for i in range(len(rows) - 1):
                za, zb = rows[i], rows[i + 1]
                for j in range(cols):
                    sa, sb = j / cols, (j + 1) / cols
                    if skip and skip(sa, sb, za, zb):
                        continue
                    ua, ub = self.path(sa)[2], self.path(sb)[2]
                    if za == 8.75 and fine == 2 * cols:
                        # two fine quads end under this coarse one: fan from the shared middle point, so no T-junction
                        sm = (sa + sb) * 0.5
                        um = self.path(sm)[2]
                        mid = (self.P(sm, za), (um, hedge_v(za, band)), self.N(sm, za))
                        ring = [(self.P(sb, za), (ub, hedge_v(za, band)), self.N(sb, za)), (self.P(sb, zb), (ub, hedge_v(zb, band)), self.N(sb, zb)),
                                (self.P(sa, zb), (ua, hedge_v(zb, band)), self.N(sa, zb)), (self.P(sa, za), (ua, hedge_v(za, band)), self.N(sa, za))]
                        for q in range(3):
                            tri = [mid, ring[q], ring[q + 1]]
                            mb.face([t[0] for t in tri], [t[1] for t in tri], "Hedge", [t[2] for t in tri])
                        continue
                    mb.face([self.P(sa, za), self.P(sb, za), self.P(sb, zb), self.P(sa, zb)],
                            [(ua, hedge_v(za, band)), (ub, hedge_v(za, band)), (ub, hedge_v(zb, band)), (ua, hedge_v(zb, band))], "Hedge",
                            [self.N(sa, za), self.N(sb, za), self.N(sb, zb), self.N(sa, zb)])

    def plinth(self, mb, div=1, s0=0.0, s1=1.0):
        prof = [(PL_X - HW, 0.0, 0.0), (PL_X - HW, 0.24, 0.24), (PL_X - HW - 0.035, PL_H, 0.31), (-0.08, PL_H, 0.5)]
        for k in range(div):
            sa, sb = s0 + (s1 - s0) * k / div, s0 + (s1 - s0) * (k + 1) / div
            (pa, na, ua), (pb, nb, ub) = self.path(sa), self.path(sb)
            na3, nb3 = V3(na.x, na.y, 0), V3(nb.x, nb.y, 0)
            for i in range(3):
                (o0, z0, t0), (o1, z1, t1) = prof[i], prof[i + 1]
                pts = [V3(pa.x + na.x * o0, pa.y + na.y * o0, z0), V3(pb.x + nb.x * o0, pb.y + nb.y * o0, z0),
                       V3(pb.x + nb.x * o1, pb.y + nb.y * o1, z1), V3(pa.x + na.x * o1, pa.y + na.y * o1, z1)]
                nrm = [[na3, nb3, nb3, na3], [na3, nb3, UP, UP], [UP, UP, UP, UP]][i]
                mb.face(pts, [(ua, pl_v(t0)), (ub, pl_v(t0)), (ub, pl_v(t1)), (ua, pl_v(t1))], "Stone", nrm, out=(na3 + nb3 + UP * (0.2 + i)))

    def skirt(self, mb, div=1, s0=0.0, s1=1.0, inner=0.14, outer=0.6):
        x, y, w, h = TX.CUT["grass"]
        v0, v1 = (y + 5.0) / S, (y + h - 5.0) / S
        for k in range(div):
            sa, sb = s0 + (s1 - s0) * k / div, s0 + (s1 - s0) * (k + 1) / div
            (pa, na, ua), (pb, nb, ub) = self.path(sa), self.path(sb)
            pts = [V3(pa.x + na.x * inner, pa.y + na.y * inner, 0.018), V3(pb.x + nb.x * inner, pb.y + nb.y * inner, 0.018),
                   V3(pb.x + nb.x * outer, pb.y + nb.y * outer, 0.003), V3(pa.x + na.x * outer, pa.y + na.y * outer, 0.003)]
            mb.face(pts, [(ua, v0), (ub, v0), (ub, v1), (ua, v1)], "HedgeCut", [UP] * 4, out=UP)

    def cards(self, mb, rng, z0=0.3, z1=8.9, dens=19.0, keep=None, lo=None, hi=None, top=H, s0=0.0, s1=1.0, shelf=0.55):
        """Tuft cards over the face: 'fins' lean a little off the face, 'shelves' stick out of it (they read from above)."""
        length = self.path.L * (s1 - s0)
        if length < 0.02 or z1 <= z0:
            return
        cell = 1.0 / math.sqrt(dens)
        na, nz = max(1, int(round(length / cell))), max(1, int(round((z1 - z0) / cell)))
        for i in range(na):
            for j in range(nz):
                s = s0 + (s1 - s0) * (i + rng.random()) / na
                z = z0 + (z1 - z0) * (j + rng.random()) / nz
                pos, n2, _ = self.path(s)
                if keep and not keep(s, z):
                    rng.random()
                    continue
                n = V3(n2.x, n2.y, 0.0)
                t = V3(-n2.y, n2.x, 0.0)
                dr = self.d(s, z)
                root = V3(pos.x + n.x * dr, pos.y + n.y * dr, z)
                if rng.random() < shelf:
                    gamma = math.radians(rng.uniform(-28, 42))
                    yaw = math.radians(rng.uniform(-28, 28))
                    out = (n * math.cos(yaw) + t * math.sin(yaw)) * math.cos(gamma) + UP * math.sin(gamma)
                    r = out.cross(UP).normalized()
                    roll = math.radians(rng.uniform(-22, 22))
                    r = (r * math.cos(roll) + out.cross(r) * math.sin(roll)).normalized()
                    w, h = rng.uniform(0.42, 0.58), rng.uniform(0.2, 0.27)
                    c = root - n * 0.04 + out * (h * 0.5)
                    half = True
                    u = out
                else:
                    beta = math.radians(rng.uniform(10, 30)) * rng.choice((-1, 1))
                    yaw = math.radians(rng.uniform(-24, 24))
                    m = (n * math.cos(yaw) + t * math.sin(yaw)) * math.cos(beta) + UP * math.sin(beta)
                    r = UP.cross(m).normalized()
                    u = m.cross(r).normalized()
                    roll = rng.uniform(0, 6.28)
                    r, u = r * math.cos(roll) + u * math.sin(roll), u * math.cos(roll) - r * math.sin(roll)
                    w = rng.uniform(0.44, 0.58)
                    h = w * rng.uniform(0.85, 1.0)
                    c = root + n * 0.06
                    half = False
                put_card(mb, c, r, u, w, h, "tuft%d" % rng.randrange(8), n, rng, half=half, anchor=V3(pos.x, pos.y, z), lo=lo, hi=hi, top=top)
        # the band nobody sees in play: a few big cards
        if z1 >= 8.8 and top > 9.5:
            area = length * (top - 8.9)
            for _ in range(int(round(area * 2.3))):
                s = s0 + (s1 - s0) * rng.random()
                z = rng.uniform(9.1, top - 0.45)
                pos, n2, _ = self.path(s)
                n, t = V3(n2.x, n2.y, 0.0), V3(-n2.y, n2.x, 0.0)
                beta = math.radians(rng.uniform(-14, 14))
                m = n * math.cos(beta) + UP * math.sin(beta)
                r = UP.cross(m).normalized()
                u = m.cross(r).normalized()
                w = rng.uniform(0.85, 1.15)
                put_card(mb, V3(pos.x, pos.y, z) + n * 0.1, r, u, w, w, "big%d" % rng.randrange(4), n, rng, anchor=V3(pos.x, pos.y, z), lo=lo, hi=hi, top=top)


def put_card(mb, c, r, u, w, h, cell, n, rng, half=False, anchor=None, lo=None, hi=None, top=H, limit=LIM, mat="HedgeCut", up_bias=0.45):
    """One leaf card. With an anchor (a point on the hedge's path) it is pushed back along n until nothing reaches
    more than 'limit' out from the path; lo / hi / top keep it inside the piece's box."""
    r, u = r.normalized(), u.normalized()
    pts = [c - r * (w * 0.5) - u * (h * 0.5), c + r * (w * 0.5) - u * (h * 0.5), c + r * (w * 0.5) + u * (h * 0.5), c - r * (w * 0.5) + u * (h * 0.5)]
    if anchor is not None and limit is not None:
        over = max((p - anchor).dot(n) for p in pts) - limit
        if over > 0.0:
            pts = [p - n * over for p in pts]
    shift = Vector((0.0, 0.0, 0.0))
    zmax, zmin = max(p.z for p in pts), min(p.z for p in pts)
    if zmax > top:
        shift.z -= zmax - top
    if zmin < 0.03:
        shift.z += 0.03 - zmin
    for ax in (0, 1):
        if lo is not None and lo[ax] is not None:
            m = min(p[ax] for p in pts)
            if m < lo[ax]:
                shift[ax] += lo[ax] - m
        if hi is not None and hi[ax] is not None:
            m = max(p[ax] for p in pts)
            if m > hi[ax]:
                shift[ax] -= m - hi[ax]
    if shift.length > 0.3:
        return
    pts = [p + shift for p in pts]
    for ax in (0, 1):
        if lo is not None and lo[ax] is not None and min(p[ax] for p in pts) < lo[ax] - 1e-4:
            return
        if hi is not None and hi[ax] is not None and max(p[ax] for p in pts) > hi[ax] + 1e-4:
            return
    u0, v0, u1, v1 = cut_rect(cell)
    if half:
        v0 = (v0 + v1) * 0.5
    if rng.random() < 0.5:
        u0, u1 = u1, u0
    nc = (n + UP * up_bias).normalized()
    nrm = [(nc + (r * sx + u * sy) * 0.45).normalized() for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    mb.faces.append((pts, [(u0, v0), (u1, v0), (u1, v1), (u0, v1)], mat, nrm))


def flat_card(mb, c, w, h, ang, cell, z=None, mat="HedgeCut", tilt=None):
    """A decal lying on the floor (or tilted a little)."""
    c = Vector(c)
    if z is not None:
        c.z = z
    r = V3(math.cos(ang), math.sin(ang), 0.0)
    u = V3(-math.sin(ang), math.cos(ang), 0.0)
    if tilt:
        u = (u + UP * tilt[0]).normalized()
        r = (r + UP * tilt[1]).normalized()
    pts = [c - r * (w * 0.5) - u * (h * 0.5), c + r * (w * 0.5) - u * (h * 0.5), c + r * (w * 0.5) + u * (h * 0.5), c - r * (w * 0.5) + u * (h * 0.5)]
    mb.faces.append((pts, quad_uv(cut_rect(cell)), mat, [UP] * 4))


# ---------------------------------------------------------------- stone ornaments

def urn(mb, cx, cy, z0, scale=1.0, segs=8, a0=math.pi):
    pts = [(0.1, 0.0), (0.1, 0.05), (0.05, 0.12), (0.045, 0.2), (0.1, 0.3), (0.148, 0.48), (0.155, 0.64), (0.13, 0.8), (0.08, 0.92),
           (0.072, 0.97), (0.112, 1.05), (0.112, 1.08), (0.06, 1.12), (0.03, 1.17), (0.0, 1.2)]
    pts = [(r * scale, z0 + z * scale) for r, z in pts]
    lathe(mb, band_prof(pts, dr_v, 0.02, fit=0.46), segs, "Stone", center=(cx, cy), a0=a0, u0=0.15 / 7.0, uspan=0.7 / 7.0)


def ball_finial(mb, cx, cy, z0, r, segs=10, a0=math.pi):
    pts = [(r * 0.62, z0), (r * 0.62, z0 + r * 0.14), (r * 0.36, z0 + r * 0.3), (r * 0.4, z0 + r * 0.42)]
    zc = z0 + r * 0.42 + r * 0.92
    for k in range(1, 8):
        a = -math.pi / 2 + math.pi * (k / 7.0) * 0.999 + 0.38 * (1 - k / 7.0)
        pts.append((r * math.cos(a), zc + r * math.sin(a)))
    pts.append((0.0, zc + r))
    lathe(mb, band_prof(pts, dr_v, 0.02, fit=0.46), segs, "Stone", center=(cx, cy), a0=a0, u0=0.12 / 7.0, uspan=0.76 / 7.0)
    return zc + r


def pier(mb, x0, x1, y0, y1, top, sunk=("Y", "x", "X")):
    """A limestone pier: plinth course, ashlar shaft with sunk panels, moulded cap. Returns the cap's top height."""
    b = 0.06  # how far the plinth and cap stand proud of the shaft
    us = rect_us(x0, x1, y0, y1, 0.3 / 7.0)
    ring_loft(mb, [rect_ring(x0, x1, y0, y1, 0.0), rect_ring(x0, x1, y0, y1, 0.24), rect_ring(x0 + 0.035, x1 - 0.035, y0 + 0.035, y1 - 0.035, PL_H),
                   rect_ring(x0 + b, x1 - b, y0 + b, y1 - b, PL_H + 0.06)], us, [pl_v(0.0), pl_v(0.24), pl_v(0.31), pl_v(0.39)], "Stone",
              soft=[False, True, True, False])
    sx0, sx1, sy0, sy1 = x0 + b, x1 - b, y0 + b, y1 - b
    z0, z1 = PL_H + 0.06, top - 0.46
    us = rect_us(sx0, sx1, sy0, sy1, 0.3 / 7.0)
    # shaft faces, with a sunk panel on the ones that show
    faces = {"y": (V3(sx0, sy0, 0), V3(sx1, sy0, 0), V3(0, -1, 0), us[0], us[1]), "X": (V3(sx1, sy0, 0), V3(sx1, sy1, 0), V3(1, 0, 0), us[1], us[2]),
             "Y": (V3(sx1, sy1, 0), V3(sx0, sy1, 0), V3(0, 1, 0), us[2], us[3]), "x": (V3(sx0, sy1, 0), V3(sx0, sy0, 0), V3(-1, 0, 0), us[3], us[4])}
    for key, (pa, pb, n, ua, ub) in faces.items():
        def pt(f, z, depth=0.0):
            p = pa.lerp(pb, f) - n * depth
            return V3(p.x, p.y, z)

        def uv(f, z):
            return (ua + (ub - ua) * f, as_v(z - z0))

        if key not in sunk:
            mb.face([pt(0, z0), pt(1, z0), pt(1, z1), pt(0, z1)], [uv(0, z0), uv(1, z0), uv(1, z1), uv(0, z1)], "Stone", out=n)
            continue
        m = 0.15 / (pb - pa).length
        za, zb = z0 + 0.55, z1 - 0.3
        fs, zs = [0.0, m, 1.0 - m, 1.0], [z0, za, zb, z1]
        for i in range(3):
            for j in range(3):
                if i == 1 and j == 1:
                    continue
                mb.face([pt(fs[i], zs[j]), pt(fs[i + 1], zs[j]), pt(fs[i + 1], zs[j + 1]), pt(fs[i], zs[j + 1])],
                        [uv(fs[i], zs[j]), uv(fs[i + 1], zs[j]), uv(fs[i + 1], zs[j + 1]), uv(fs[i], zs[j + 1])], "Stone", out=n)
        dp, mi = 0.035, 0.035 / (pb - pa).length
        inner = [(m + mi, za + 0.035), (1 - m - mi, za + 0.035), (1 - m - mi, zb - 0.035), (m + mi, zb - 0.035)]
        outer = [(m, za), (1 - m, za), (1 - m, zb), (m, zb)]
        mb.face([pt(f, z, dp) for f, z in inner], [uv(f, z) for f, z in inner], "Stone", out=n)
        for k in range(4):
            (fa, zaa), (fb, zbb) = outer[k], outer[(k + 1) % 4]
            (fc, zc), (fd, zd) = inner[(k + 1) % 4], inner[k]
            mb.face([pt(fa, zaa), pt(fb, zbb), pt(fc, zc, dp), pt(fd, zd, dp)], [uv(fa, zaa), uv(fb, zbb), uv(fc, zc), uv(fd, zd)], "Stone", out=n)
    # cap: necking, cavetto, slab, weathered top
    rings = [rect_ring(sx0, sx1, sy0, sy1, z1), rect_ring(sx0 - 0.025, sx1 + 0.025, sy0 - 0.025, sy1 + 0.025, z1 + 0.03),
             rect_ring(sx0 - 0.025, sx1 + 0.025, sy0 - 0.025, sy1 + 0.025, z1 + 0.09), rect_ring(sx0, sx1, sy0, sy1, z1 + 0.12),
             rect_ring(sx0 + 0.01, sx1 - 0.01, sy0 + 0.01, sy1 - 0.01, z1 + 0.2), rect_ring(x0, x1, y0, y1, z1 + 0.32), rect_ring(x0, x1, y0, y1, z1 + 0.41),
             rect_ring(x0 + 0.03, x1 - 0.03, y0 + 0.03, y1 - 0.03, z1 + 0.44)]
    vs = [dr_v(t) for t in (0.02, 0.06, 0.12, 0.16, 0.24, 0.37, 0.46, 0.485)]
    cx, cy = (x0 + x1) * 0.5, (y0 + y1) * 0.5
    ring_loft(mb, rings, us, vs, "Stone", soft=[False, True, True, True, True, False, True, False])
    apex = V3(cx, cy, top)
    ring = rings[-1]
    for k in range(4):
        a, bb = ring[k], ring[(k + 1) % 4]
        mb.face([a, bb, apex], [(us[k], pl_v(0.34)), (us[k + 1], pl_v(0.34)), ((us[k] + us[k + 1]) * 0.5, pl_v(0.48))], "Stone", out=UP)
    return top


def flat_stone(mb, rng, cx, cy, rad, top=0.006):
    n = rng.randrange(6, 9)
    a0 = rng.uniform(0, 6.28)
    k = rng.randrange(7)
    ring_o, ring_i, uv_o, uv_i = [], [], [], []
    sx = rng.uniform(0.75, 1.0)
    rot = rng.uniform(0, 3.14)
    for i in range(n):
        a = a0 + 2 * math.pi * (i + rng.uniform(-0.25, 0.25)) / n
        rr = rad * rng.uniform(0.82, 1.08)
        lx, ly = math.cos(a) * rr, math.sin(a) * rr * sx
        px, py = lx * math.cos(rot) - ly * math.sin(rot), lx * math.sin(rot) + ly * math.cos(rot)
        ring_o.append(V3(cx + px, cy + py, -0.006))
        ring_i.append(V3(cx + px * 0.88, cy + py * 0.88, top))

    def uv(p, s=1.0):
        return ((k + 0.5 + (p.x - cx) / (rad * 2.6) * 0.8) / 7.0, dr_v(0.25 + (p.y - cy) / (rad * 2.6) * 0.42))

    mb.face(ring_i, [uv(p) for p in ring_i], "Stone", [UP] * n, out=UP)
    for i in range(n):
        j = (i + 1) % n
        side = (ring_o[i] + ring_o[j]) * 0.5 - V3(cx, cy, 0)
        side.z = 0
        sn = (side.normalized() + UP * 1.2).normalized()
        mb.face([ring_o[i], ring_o[j], ring_i[j], ring_i[i]],
                [((k + 0.5) / 7.0 + 0.01 * i, pl_v(0.03)), ((k + 0.5) / 7.0 + 0.01 * j, pl_v(0.03)), uv(ring_i[j]), uv(ring_i[i])], "Stone", [sn, sn, UP, UP], out=UP)


# ---------------------------------------------------------------- walls

def wall_paths():
    u = lambda y: (y + 3.5) / 7.0  # noqa: E731
    return (line_path((HW, -3.0), (HW, 3.0), (1, 0), u(-3.0), u(3.0)), line_path((-HW, -3.0), (-HW, 3.0), (-1, 0), u(-3.0), u(3.0)))


WALL_LO, WALL_HI = (None, -3.14), (None, 3.14)


def wall_top(mb):
    for k in range(6):
        ya, yb = -3.0 + k, -2.0 + k
        mb.face([V3(-HW, ya, H), V3(HW, ya, H), V3(HW, yb, H), V3(-HW, yb, H)],
                [((ya + 3.5) / 7, 0.55), ((ya + 3.5) / 7, 0.55 + 0.8 / 7), ((yb + 3.5) / 7, 0.55 + 0.8 / 7), ((yb + 3.5) / 7, 0.55)], "Hedge", out=UP)


def build_wall_a():
    mb, rng = MB(), random.Random(101)
    for path in wall_paths():
        f = Face(path, make_lump(rng))
        f.core(mb, 12, 6)
        f.plinth(mb)
        f.skirt(mb)
        f.cards(mb, rng, lo=WALL_LO, hi=WALL_HI)
    wall_top(mb)
    return mb


def arch_outline(hw, z_sill, z_spring, segs=8):
    """Points of an arched opening in (y, z), counter-clockwise from the bottom left."""
    pts = [(-hw, z_sill), (hw, z_sill), (hw, z_spring)]
    for k in range(1, segs):
        a = math.pi * k / segs
        pts.append((hw * math.cos(a), z_spring + hw * math.sin(a)))
    pts.append((-hw, z_spring))
    return pts


def niche(rng):
    """Variant B, +X side: a carved limestone niche with an urn, set into the hedge."""
    mb = MB()
    xp, xa, xb, xf = 0.53, 0.575, 0.30, PUFF
    yw, z0, zc = 1.3, PL_H, 4.75
    ho, hi_, zs, zsp = 0.75, 0.6, 1.25, 3.05
    X = V3(1, 0, 0)

    def uv(y, z):
        return ((y + 3.5) / 7.0, as_v(z - z0))

    mx, my, mw, mh = TX.CUT["moss"]

    def muv(y, z):  # the niche's back wall, grown over with moss
        return ((mx + 8 + (z - zs) / 2.45 * (mw - 16)) / S, (my + 6 + (y + hi_) / (2 * hi_) * (mh - 12)) / S)

    def front(y0, y1, za, zb, x=xp):
        mb.face([V3(x, y0, za), V3(x, y1, za), V3(x, y1, zb), V3(x, y0, zb)], [uv(y0, za), uv(y1, za), uv(y1, zb), uv(y0, zb)], "Stone", out=X)

    for za, zb in ((z0, zs), (zs, zsp), (zsp, zc)):
        front(-yw, -ho, za, zb)
        front(ho, yw, za, zb)
    front(-ho, ho, z0, zs)
    segs = 8
    arc = [(math.cos(math.pi * k / segs), math.sin(math.pi * k / segs)) for k in range(segs + 1)]
    for k in range(segs):
        (c0, s0), (c1, s1) = arc[k], arc[k + 1]
        ya, za, yb, zb = ho * c0, zsp + ho * s0, ho * c1, zsp + ho * s1
        mb.face([V3(xp, ya, za), V3(xp, yb, zb), V3(xp, yb, zc), V3(xp, ya, zc)], [uv(ya, za), uv(yb, zb), uv(yb, zc), uv(ya, zc)], "Stone", out=X)
        # archivolt: face, outer return, soffit
        yi0, zi0, yi1, zi1 = hi_ * c0, zsp + hi_ * s0, hi_ * c1, zsp + hi_ * s1
        ua, ub = (0.2 + k * 0.23) / 7.0, (0.2 + (k + 1) * 0.23) / 7.0
        mb.face([V3(xa, yi0, zi0), V3(xa, ya, za), V3(xa, yb, zb), V3(xa, yi1, zi1)], [(ua, dr_v(0.05)), (ua, dr_v(0.2)), (ub, dr_v(0.2)), (ub, dr_v(0.05))], "Stone", out=X)
        r0, r1 = V3(0, c0, s0), V3(0, c1, s1)
        mb.face([V3(xp, ya, za), V3(xa, ya, za), V3(xa, yb, zb), V3(xp, yb, zb)], [(ua, dr_v(0.2)), (ua, dr_v(0.25)), (ub, dr_v(0.25)), (ub, dr_v(0.2))], "Stone", [r0, r0, r1, r1])
        mb.face([V3(xb, yi0, zi0), V3(xa, yi0, zi0), V3(xa, yi1, zi1), V3(xb, yi1, zi1)], [(ua, dr_v(0.3)), (ua, dr_v(0.48)), (ub, dr_v(0.48)), (ub, dr_v(0.3))], "Stone", [-r0, -r0, -r1, -r1])
        mb.face([V3(xb, 0, zsp), V3(xb, yi0, zi0), V3(xb, yi1, zi1)], [muv(0, zsp), muv(yi0, zi0), muv(yi1, zi1)], "HedgeCut", out=X)
    for sgn in (-1, 1):
        mb.face([V3(xa, sgn * hi_, zs), V3(xa, sgn * ho, zs), V3(xa, sgn * ho, zsp), V3(xa, sgn * hi_, zsp)],
                [(0.05, dr_v(0.05)), (0.05, dr_v(0.2)), (0.3, dr_v(0.2)), (0.3, dr_v(0.05))], "Stone", out=X)
        mb.face([V3(xp, sgn * ho, zs), V3(xa, sgn * ho, zs), V3(xa, sgn * ho, zsp), V3(xp, sgn * ho, zsp)],
                [(0.05, dr_v(0.2)), (0.05, dr_v(0.25)), (0.3, dr_v(0.25)), (0.3, dr_v(0.2))], "Stone", out=V3(0, sgn, 0))
        mb.face([V3(xb, sgn * hi_, zs), V3(xa, sgn * hi_, zs), V3(xa, sgn * hi_, zsp), V3(xb, sgn * hi_, zsp)],
                [(0.35, as_v(zs - z0)), (0.39, as_v(zs - z0)), (0.39, as_v(zsp - z0)), (0.35, as_v(zsp - z0))], "Stone", out=V3(0, -sgn, 0))
        mb.face([V3(HW - 0.02, sgn * yw, z0), V3(xp, sgn * yw, z0), V3(xp, sgn * yw, zc), V3(HW - 0.02, sgn * yw, zc)],
                [(0.6, as_v(0)), (0.62, as_v(0)), (0.62, as_v(zc - z0)), (0.6, as_v(zc - z0))], "Stone", out=V3(0, sgn, 0))
    mb.face([V3(xb, -hi_, zs), V3(xb, hi_, zs), V3(xb, hi_, zsp), V3(xb, -hi_, zsp)], [muv(-hi_, zs), muv(hi_, zs), muv(hi_, zsp), muv(-hi_, zsp)], "HedgeCut", out=X)
    # keystone
    kz0, kz1 = zsp + 0.56, zsp + 0.86
    kp = [V3(xf, -0.1, kz0), V3(xf, 0.1, kz0), V3(xf, 0.15, kz1), V3(xf, -0.15, kz1)]
    mb.face(kp, [(0.44, dr_v(0.05)), (0.47, dr_v(0.05)), (0.475, dr_v(0.35)), (0.435, dr_v(0.35))], "Stone", out=X)
    for sgn in (-1, 1):
        mb.face([V3(xp, sgn * 0.1, kz0), V3(xf, sgn * 0.1, kz0), V3(xf, sgn * 0.15, kz1), V3(xp, sgn * 0.15, kz1)],
                [(0.48, dr_v(0.05)), (0.49, dr_v(0.05)), (0.49, dr_v(0.35)), (0.48, dr_v(0.35))], "Stone", out=V3(0, sgn, 0))
    mb.face([V3(xp, -0.15, kz1), V3(xf, -0.15, kz1), V3(xf, 0.15, kz1), V3(xp, 0.15, kz1)], [(0.44, dr_v(0.36)), (0.44, dr_v(0.42)), (0.48, dr_v(0.42)), (0.48, dr_v(0.36))], "Stone", out=UP)
    mb.face([V3(xp, -0.1, kz0), V3(xf, -0.1, kz0), V3(xf, 0.1, kz0), V3(xp, 0.1, kz0)], [(0.44, dr_v(0.03)), (0.44, dr_v(0.05)), (0.47, dr_v(0.05)), (0.47, dr_v(0.03))], "Stone", out=-UP)
    # sill
    sy = 0.88
    mb.face([V3(xb, -sy, zs), V3(xf, -sy, zs), V3(xf, sy, zs), V3(xb, sy, zs)], [((3.5 - sy) / 7, dr_v(0.12)), ((3.5 - sy) / 7, dr_v(0.42)), ((3.5 + sy) / 7, dr_v(0.42)), ((3.5 + sy) / 7, dr_v(0.12))], "Stone", out=UP)
    mb.face([V3(xf, -sy, zs - 0.1), V3(xf, sy, zs - 0.1), V3(xf, sy, zs), V3(xf, -sy, zs)], [((3.5 - sy) / 7, dr_v(0.02)), ((3.5 + sy) / 7, dr_v(0.02)), ((3.5 + sy) / 7, dr_v(0.12)), ((3.5 - sy) / 7, dr_v(0.12))], "Stone", out=X)
    mb.face([V3(xp, -sy, zs - 0.16), V3(xp, sy, zs - 0.16), V3(xf, sy, zs - 0.1), V3(xf, -sy, zs - 0.1)],
            [((3.5 - sy) / 7, dr_v(0.44)), ((3.5 + sy) / 7, dr_v(0.44)), ((3.5 + sy) / 7, dr_v(0.48)), ((3.5 - sy) / 7, dr_v(0.48))], "Stone", out=V3(0.5, 0, -1))
    for sgn in (-1, 1):
        mb.face([V3(xp, sgn * sy, zs - 0.16), V3(xf, sgn * sy, zs - 0.1), V3(xf, sgn * sy, zs), V3(xp, sgn * sy, zs)],
                [(0.5, dr_v(0.02)), (0.51, dr_v(0.02)), (0.51, dr_v(0.12)), (0.5, dr_v(0.12))], "Stone", out=V3(0, sgn, 0))
    # cornice, its weathered top showing from above
    cy = yw + 0.06
    prof = [(xp, zc, 0.02), (0.558, zc + 0.05, 0.08), (xf, zc + 0.17, 0.2), (xf, zc + 0.27, 0.3)]
    for (xa_, za, ta), (xb_, zb, tb) in zip(prof, prof[1:]):
        mb.face([V3(xa_, -cy, za), V3(xa_, cy, za), V3(xb_, cy, zb), V3(xb_, -cy, zb)],
                [((3.5 - cy) / 7, dr_v(ta)), ((3.5 + cy) / 7, dr_v(ta)), ((3.5 + cy) / 7, dr_v(tb)), ((3.5 - cy) / 7, dr_v(tb))], "Stone", out=V3(1, 0, -0.2))
    mb.face([V3(xf, -cy, zc + 0.27), V3(xf, cy, zc + 0.27), V3(HW - 0.02, cy, zc + 0.36), V3(HW - 0.02, -cy, zc + 0.36)],
            [((3.5 - cy) / 7, pl_v(0.33)), ((3.5 + cy) / 7, pl_v(0.33)), ((3.5 + cy) / 7, pl_v(0.5)), ((3.5 - cy) / 7, pl_v(0.5))], "Stone", out=UP)
    for sgn in (-1, 1):
        cap = [V3(HW - 0.02, sgn * cy, zc), V3(xp, sgn * cy, zc), V3(0.558, sgn * cy, zc + 0.05), V3(xf, sgn * cy, zc + 0.17), V3(xf, sgn * cy, zc + 0.27), V3(HW - 0.02, sgn * cy, zc + 0.36)]
        mb.face(cap, [(0.55 + (p.x - 0.38) * 0.14, dr_v(0.05 + (p.z - zc))) for p in cap], "Stone", out=V3(0, sgn, 0))
    urn(mb, 0.44, 0.0, zs, 1.0)
    # ivy over the cornice and down one flank
    n = V3(1, 0, 0)
    spots = []
    heavy = rng.choice((-1, 1))
    for _ in range(26):
        spots.append((rng.uniform(-1.5, 1.5), zc + 0.3 - abs(rng.gauss(0, 0.42))))
    for _ in range(26):
        z = rng.uniform(0.9, zc + 0.2)
        spots.append((heavy * (yw + rng.gauss(0.0, 0.2) - 0.25 * (z / zc) * rng.random()), z))
    for _ in range(11):
        z = rng.uniform(2.6, zc + 0.2)
        spots.append((-heavy * (yw + rng.gauss(0.05, 0.16)), z))
    for _ in range(8):
        t = rng.random()
        spots.append((heavy * (yw - 0.2 - t * 1.0) + rng.gauss(0, 0.12), zc - 0.3 - t * 1.3 + rng.gauss(0, 0.12)))
    for y, z in spots:
        beta = math.radians(rng.uniform(-16, 16))
        yaw = math.radians(rng.uniform(-14, 14))
        m = (n * math.cos(yaw) + V3(0, 1, 0) * math.sin(yaw)) * math.cos(beta) + UP * math.sin(beta)
        r = UP.cross(m).normalized()
        u = m.cross(r).normalized()
        roll = rng.uniform(0, 6.28)
        r, u = r * math.cos(roll) + u * math.sin(roll), u * math.cos(roll) - r * math.sin(roll)
        w = rng.uniform(0.5, 0.72)
        put_card(mb, V3(0.56, y, z), r, u, w, w, "ivy%d" % rng.randrange(4), n, rng, lo=(None, -3.1), hi=(None, 3.1))
    clamp_puff_x(mb)
    return mb


def clamp_puff_x(mb):
    """Cards of a +X side piece: nothing past the puff."""
    for face in mb.faces:
        if face[2] == "HedgeCut":
            over = max(p.x for p in face[0]) - PUFF
            if over > 0:
                for p in face[0]:
                    p.x -= over


def build_wall_b():
    mb, rng = MB(), random.Random(202)
    mirror = Matrix.Diagonal((-1.0, 1.0, 1.0, 1.0))
    for i, path in enumerate(wall_paths()):
        def extra(s, z):
            y = -3.0 + 6.0 * s
            return -0.14 if abs(y) < 1.05 and z < 4.9 else 0.0

        def keep(s, z):
            y = -3.0 + 6.0 * s
            return not (abs(y) < 1.2 and z < 5.02)

        f = Face(path, make_lump(rng), extra=extra)
        f.core(mb, 12, 6)
        f.plinth(mb)
        f.skirt(mb)
        f.cards(mb, rng, keep=keep, lo=WALL_LO, hi=WALL_HI)
        mb.merge(niche(rng), None if i == 0 else mirror)
    wall_top(mb)
    return mb


def window(rng):
    """Variant C, +X side: an arched window clipped into the hedge, dark inside, a stone sill and urn, a white rose over it."""
    mb = MB()
    xo, xi = HW + 0.03, 0.2
    hw_, zs, zsp = 0.8, 1.25, 3.2
    outline = arch_outline(hw_, zs, zsp, 8)
    cz = 2.5
    inner = [(y * 0.9, cz + (z - cz) * 0.93) for y, z in outline]
    n = len(outline)
    for k in range(n):
        (ya, za), (yb, zb) = outline[k], outline[(k + 1) % n]
        (yc, zc), (yd, zd) = inner[(k + 1) % n], inner[k]
        na = V3(0.55, -(ya), -(za - cz) * 0.8).normalized()
        nb = V3(0.55, -(yb), -(zb - cz) * 0.8).normalized()
        mb.face([V3(xo, ya, za), V3(xo, yb, zb), V3(xi, yc, zc), V3(xi, yd, zd)],
                [((ya + 3.5) / 7, za / 7), ((yb + 3.5) / 7, zb / 7), ((yc + 3.62) / 7, zc / 7), ((yd + 3.62) / 7, zd / 7)], "Hedge", [na, nb, nb, na])
    centre = V3(xi, 0.0, cz)

    def buv(y, z):  # the dark, stemmy foot of the hedge sheet
        return ((y * 0.6 + 3.5) / 7.0, (0.3 + (z - zs) * 0.4) / 7.0)

    for k in range(n):
        (ya, za), (yb, zb) = inner[k], inner[(k + 1) % n]
        mb.face([centre, V3(xi, ya, za), V3(xi, yb, zb)], [buv(0, cz), buv(ya, za), buv(yb, zb)], "Hedge", [V3(1, 0, 0)] * 3)
    # sill and urn
    sy, xf = 0.94, PUFF
    mb.face([V3(xi, -sy, zs), V3(xf, -sy, zs), V3(xf, sy, zs), V3(xi, sy, zs)], [((3.5 - sy) / 7, dr_v(0.1)), ((3.5 - sy) / 7, dr_v(0.46)), ((3.5 + sy) / 7, dr_v(0.46)), ((3.5 + sy) / 7, dr_v(0.1))], "Stone", out=UP)
    mb.face([V3(xf, -sy, zs - 0.11), V3(xf, sy, zs - 0.11), V3(xf, sy, zs), V3(xf, -sy, zs)], [((3.5 - sy) / 7, dr_v(0.02)), ((3.5 + sy) / 7, dr_v(0.02)), ((3.5 + sy) / 7, dr_v(0.13)), ((3.5 - sy) / 7, dr_v(0.13))], "Stone", out=V3(1, 0, 0))
    mb.face([V3(HW, -sy, zs - 0.17), V3(HW, sy, zs - 0.17), V3(xf, sy, zs - 0.11), V3(xf, -sy, zs - 0.11)],
            [((3.5 - sy) / 7, dr_v(0.4)), ((3.5 + sy) / 7, dr_v(0.4)), ((3.5 + sy) / 7, dr_v(0.48)), ((3.5 - sy) / 7, dr_v(0.48))], "Stone", out=V3(0.4, 0, -1))
    for sgn in (-1, 1):
        mb.face([V3(HW, sgn * sy, zs - 0.17), V3(xf, sgn * sy, zs - 0.11), V3(xf, sgn * sy, zs), V3(HW, sgn * sy, zs)],
                [(0.5, dr_v(0.02)), (0.52, dr_v(0.02)), (0.52, dr_v(0.13)), (0.5, dr_v(0.13))], "Stone", out=V3(0, sgn, 0))
    urn(mb, 0.425, 0.0, zs, 1.1)
    # leafy rim round the opening
    nx = V3(1, 0, 0)
    for k in range(n):
        (ya, za), (yb, zb) = outline[k], outline[(k + 1) % n]
        if za == zs and zb == zs:
            continue
        steps = max(1, int(round(math.hypot(yb - ya, zb - za) / 0.24)))
        for q in range(steps):
            f = (q + rng.random()) / steps
            y, z = ya + (yb - ya) * f, za + (zb - za) * f
            away = V3(0, y, (z - cz) * 0.8).normalized()
            m = (nx * 0.8 + away * 0.5 + V3(0, rng.uniform(-0.3, 0.3), rng.uniform(-0.3, 0.3))).normalized()
            r = UP.cross(m)
            r = r.normalized() if r.length > 1e-3 else V3(0, 1, 0)
            u = m.cross(r).normalized()
            w = rng.uniform(0.4, 0.52)
            put_card(mb, V3(HW + 0.05, y, z) + away * 0.1, r, u, w, w, "tuft%d" % rng.randrange(8), nx, rng, anchor=V3(HW, y, z), lo=WALL_LO, hi=WALL_HI)
    # the rose: woody stems up and over, sprays of leaves and white blooms along them
    side = rng.choice((-1, 1))
    stems = [[(-1.5, 0.3), (-1.25, 1.2), (-1.12, 2.4), (-1.05, 3.4), (-0.7, 4.3), (0.0, 4.72), (0.8, 4.6), (1.4, 5.3), (1.7, 6.3)],
             [(-1.75, 0.3), (-1.95, 1.5), (-1.6, 3.0), (-1.9, 4.6), (-1.4, 5.8), (-0.9, 6.9)],
             [(1.35, 0.3), (1.2, 1.4), (1.32, 2.6), (1.75, 3.4), (2.25, 4.3)]]
    bark = cut_rect("bark", 3)
    for stem in stems:
        pts3 = [V3(0.5, side * y, z) for y, z in stem]
        fine = []
        for a, b in zip(pts3, pts3[1:]):
            for t in (0.0, 0.5):
                p = a.lerp(b, t)
                fine.append(V3(p.x + rng.uniform(-0.02, 0.03), p.y + rng.uniform(-0.05, 0.05), p.z))
        fine.append(pts3[-1])
        tube(mb, fine, [0.026 - 0.014 * i / (len(fine) - 1) for i in range(len(fine))], "HedgeCut", bark, sides=4, up=(1, 0, 0), caps=False)
        for a, b in zip(fine, fine[1:]):
            seg = (b - a).length
            for q in range(max(1, int(round(seg / 0.26)))):
                p = a.lerp(b, rng.random())
                off = V3(0, rng.uniform(-0.24, 0.24), rng.uniform(-0.2, 0.2))
                beta = math.radians(rng.uniform(-35, 35))
                yaw = math.radians(rng.uniform(-25, 25))
                m = (nx * math.cos(yaw) + V3(0, 1, 0) * math.sin(yaw)) * math.cos(beta) + UP * math.sin(beta)
                r = UP.cross(m).normalized()
                u = m.cross(r).normalized()
                roll = rng.uniform(0, 6.28)
                r, u = r * math.cos(roll) + u * math.sin(roll), u * math.cos(roll) - r * math.sin(roll)
                w = rng.uniform(0.42, 0.6)
                pick = rng.choice((0, 0, 1, 1, 2, 2, 3))
                c = V3(0.53, p.y, p.z) + off
                put_card(mb, c, r, u, w, w, "rose%d" % pick, nx, rng, lo=(None, -3.1), hi=(None, 3.1), up_bias=0.3)
    clamp_puff_x(mb)
    return mb, (outline, cz)


def build_wall_c():
    mb, rng = MB(), random.Random(303)
    mirror = Matrix.Diagonal((-1.0, 1.0, 1.0, 1.0))
    for i, path in enumerate(wall_paths()):
        def skip(sa, sb, za, zb):
            ya, yb = -3.0 + 6.0 * sa, -3.0 + 6.0 * sb
            return ya > -1.01 and yb < 1.01 and za > 0.99 and zb < 4.38

        def keep(s, z):
            y = -3.0 + 6.0 * s
            if abs(y) > 0.86 or z < 1.1:
                return True
            return z > (3.2 + math.sqrt(max(0.86 ** 2 - y * y, 0.0)))

        f = Face(path, make_lump(rng))
        f.core(mb, 12, 6, skip=skip)
        f.plinth(mb)
        f.skirt(mb)
        f.cards(mb, rng, keep=keep, lo=WALL_LO, hi=WALL_HI, dens=17.5)
        side, (outline, cz) = window(rng)
        # the frame between the grid cells left out and the opening
        outer = [(-1.0 + 0.5 * k, 1.0) for k in range(4)] + [(1.0, z) for z in (1.0, 1.3125, 1.75, 2.1875, 2.625, 3.0625, 3.5, 3.9375)] \
            + [(1.0 - 0.5 * k, 4.375) for k in range(4)] + [(-1.0, z) for z in (4.375, 3.9375, 3.5, 3.0625, 2.625, 2.1875, 1.75, 1.3125)]
        frame = MB()
        ang = lambda p: math.atan2(p[1] - cz, p[0]) % (2 * math.pi)  # noqa: E731
        lo_ = sorted(outer, key=ang)
        li_ = sorted(outline, key=ang)
        a = b = 0
        no, ni = len(lo_), len(li_)
        xo = HW + 0.03

        def pt_o(k):
            y, z = lo_[k % no]
            p = f.P((y + 3.0) / 6.0, z)
            return V3(abs(p.x), y, z)

        def pt_i(k):
            y, z = li_[k % ni]
            return V3(xo, y, z)

        def huv(p):
            return ((p.y + 3.5) / 7.0, p.z / 7.0)

        nx = V3(1, 0, 0)
        while a < no or b < ni:
            next_o = ang(lo_[(a + 1) % no]) + (2 * math.pi if a + 1 >= no else 0.0)
            next_i = ang(li_[(b + 1) % ni]) + (2 * math.pi if b + 1 >= ni else 0.0)
            if b >= ni or (a < no and next_o <= next_i):
                tri = [pt_o(a), pt_o(a + 1), pt_i(b)]
                a += 1
            else:
                tri = [pt_o(a), pt_i(b + 1), pt_i(b)]
                b += 1
            frame.face(tri, [huv(p) for p in tri], "Hedge", [nx] * 3)
        side.merge(frame)
        mb.merge(side, None if i == 0 else mirror)
    wall_top(mb)
    return mb


def build_wall_broken():
    mb, rng = MB(), random.Random(404)
    bark = cut_rect("bark", 3)
    # bare soil along the old line
    x, y, w, h = TX.CUT["soil"]
    r = ((x + 2) / S, (y + 2) / S, (x + w - 2) / S, (y + h - 2) / S)
    mb.faces.append(([V3(-0.66, -3.0, 0.006), V3(-0.66, 3.0, 0.006), V3(0.66, 3.0, 0.006), V3(0.66, -3.0, 0.006)],
                     [(r[0], r[1]), (r[2], r[1]), (r[2], r[3]), (r[0], r[3])], "HedgeCut", [UP] * 4))
    for end in (-1, 1):
        ye, yi = 3.1 * end, 2.74 * end  # the core runs on into the node, like the leaves may
        # what is left standing: a torn wedge of hedge, the plinth broken off beside it
        tl, tr, peak = rng.uniform(1.0, 1.7), rng.uniform(1.0, 1.7), rng.uniform(2.0, 2.5)
        for sx, ts in ((-1, tl), (1, tr)):
            xw = sx * HW
            mb.face([V3(xw, ye, ZB), V3(xw, yi, ZB), V3(xw, yi, ts), V3(xw, ye, 3.0)],
                    [((ye + 3.5) / 7, ZB / 7), ((yi + 3.5) / 7, ZB / 7), ((yi + 3.5) / 7, ts / 7), ((ye + 3.5) / 7, 3.0 / 7)], "Hedge", out=V3(sx, 0, 0))
            mb.face([V3(xw, yi, ts), V3(0, yi, peak), V3(0, ye, 3.0), V3(xw, ye, 3.0)], [(0.3, 0.5), (0.36, 0.5), (0.36, 0.54), (0.3, 0.54)], "Hedge", out=V3(sx * 0.3, -end * 0.3, 1))
            f = Face(line_path((sx * HW, yi), (sx * HW, 3.0 * end), (sx, 0), (yi + 3.5) / 7, (3.0 * end + 3.5) / 7), lambda a, z: 0.0)
            f.plinth(mb)
            pe = [V3(sx * PL_X, yi, 0), V3(sx * PL_X, yi, 0.24), V3(sx * (PL_X - 0.035), yi, PL_H), V3(sx * (HW - 0.08), yi, PL_H), V3(sx * (HW - 0.08), yi, 0)]
            mb.face(pe, [(0.3 + (p.x * sx) * 0.14, dr_v(0.05 + p.z)) for p in pe], "Stone", out=V3(0, -end, 0))
        torn = [V3(-HW, yi, 0.0), V3(HW, yi, 0.0), V3(HW, yi, tr), V3(0.0, yi, peak), V3(-HW, yi, tl)]
        mb.face(torn, [((p.x * 1.6 + 3.5 + end) / 7.0, (0.25 + p.z * 0.55) / 7.0) for p in torn], "Hedge", out=V3(0, -end, 0))
        for _ in range(30):
            z = rng.uniform(0.35, 3.25)
            n = V3(0, -end, 0)
            base = V3(rng.uniform(-0.42, 0.42), rng.uniform(2.8, 2.93) * end, z)
            m = (n + V3(rng.uniform(-0.5, 0.5), 0, rng.uniform(-0.35, 0.35)) + n * 0.6).normalized()
            rr = UP.cross(m).normalized()
            u = m.cross(rr).normalized()
            w = rng.uniform(0.36, 0.5)
            put_card(mb, base, rr, u, w, w * rng.uniform(0.8, 1.0), "tuft%d" % rng.randrange(8), n, rng, lo=(-PUFF, 2.705 if end > 0 else -2.995),
                     hi=(PUFF, 2.995 if end > 0 else -2.705), top=3.6)
        # snapped stems still upright inside the stub
        for _ in range(4):
            bx = rng.uniform(-0.3, 0.3)
            hgt = rng.uniform(1.4, 3.3)
            lean = rng.uniform(-0.12, 0.12)
            pts = [V3(bx, 2.86 * end + rng.uniform(-0.06, 0.06), 0.02), V3(bx + lean * 0.5, 2.86 * end, hgt * 0.5), V3(bx + lean, 2.86 * end + rng.uniform(-0.05, 0.05), hgt)]
            tube(mb, pts, [0.04, 0.03, 0.018], "HedgeCut", bark, sides=5, up=(0, 1, 0))
    # stumps along the line, twigs and branches thrown into the corridors, leaf litter
    for _ in range(9):
        px, py = rng.uniform(-0.3, 0.3), rng.uniform(-2.5, 2.5)
        hgt = rng.uniform(0.07, 0.145)
        rad = rng.uniform(0.03, 0.055)
        tube(mb, [V3(px, py, 0.0), V3(px + rng.uniform(-0.02, 0.02), py, hgt * 0.6), V3(px + rng.uniform(-0.03, 0.03), py + rng.uniform(-0.03, 0.03), hgt)],
             [rad * 1.25, rad, rad * 0.55], "HedgeCut", bark, sides=5, up=(0, 1, 0))
    for _ in range(9):
        px, py = rng.uniform(-1.5, 1.5), rng.uniform(-2.5, 2.5)
        a = rng.uniform(0, 6.28)
        ln = rng.uniform(0.5, 1.1)
        rad = rng.uniform(0.014, 0.024)
        pts = []
        for t in (-0.5, -0.15, 0.2, 0.5):
            p = V3(px + math.cos(a) * ln * t + rng.uniform(-0.04, 0.04), py + math.sin(a) * ln * t + rng.uniform(-0.04, 0.04), rad + 0.004 + rng.uniform(0, 0.05) * (0.5 - abs(t)))
            p.x = min(max(p.x, -1.9), 1.9)
            p.y = min(max(p.y, -2.9), 2.9)
            pts.append(p)
        tube(mb, pts, [rad, rad * 0.9, rad * 0.7, rad * 0.45], "HedgeCut", bark, sides=4, up=(0, 0, 1))
    for k in range(12):
        a = rng.uniform(0, 6.28)
        px, py = rng.uniform(-0.9, 0.9), rng.uniform(-1.9, 1.9)
        cell = "branchA" if k % 2 else "branchB"
        c, sn = abs(math.cos(a)), abs(math.sin(a))
        px = min(max(px, -1.97 + c * 0.9 + sn * 0.2), 1.97 - c * 0.9 - sn * 0.2)
        py = min(max(py, -2.97 + sn * 0.9 + c * 0.2), 2.97 - sn * 0.9 - c * 0.2)
        flat_card(mb, (px, py, 0.02 + 0.003 * k), 1.8, 0.45, a, cell)
    for k in range(11):
        px, py = rng.uniform(-1.25, 1.25), rng.uniform(-2.25, 2.25)
        flat_card(mb, (px, py, 0.009 + 0.0012 * k), 1.45, 1.45, rng.choice((0.0, math.pi / 2, math.pi, -math.pi / 2)), "litterA")
    # thick snapped boughs with their leaves still on
    for _ in range(6):
        px, py = rng.uniform(-1.0, 1.0), rng.uniform(-2.0, 2.0)
        a = rng.uniform(0, 6.28)
        ln = rng.uniform(1.2, 1.8)
        dx, dy = math.cos(a), math.sin(a)
        px = min(max(px, -1.9 + abs(dx) * ln * 0.5 + 0.3), 1.9 - abs(dx) * ln * 0.5 - 0.3)
        py = min(max(py, -2.9 + abs(dy) * ln * 0.5 + 0.3), 2.9 - abs(dy) * ln * 0.5 - 0.3)
        pts = [V3(px + dx * ln * t + rng.uniform(-0.05, 0.05), py + dy * ln * t + rng.uniform(-0.05, 0.05), 0.045 + 0.03 * (0.5 - abs(t))) for t in (-0.5, -0.2, 0.15, 0.5)]
        tube(mb, pts, [0.04, 0.034, 0.026, 0.014], "HedgeCut", bark, sides=5, up=(0, 0, 1))
        for t in (0.1, 0.35, 0.6, 0.85, 1.0):
            p = pts[1].lerp(pts[3], t)
            w = rng.uniform(0.4, 0.55)
            tilt = (rng.uniform(-0.2, 0.2), rng.uniform(-0.2, 0.2))
            flat_card(mb, (p.x + rng.uniform(-0.2, 0.2), p.y + rng.uniform(-0.2, 0.2), 0.085), w, w, rng.uniform(0, 6.28), "tuft%d" % rng.randrange(8), tilt=tilt)
    # heaps of torn leaves, thickest along the old line
    for k in range(16):
        px, py = rng.gauss(0, 0.75), rng.uniform(-2.4, 2.4)
        px = min(max(px, -1.45), 1.45)
        if k < 5:
            flat_card(mb, (px, py, 0.03 + 0.002 * k), 0.95, 0.95, rng.uniform(0, 6.28), "big%d" % rng.randrange(4))
        for q in range(6):
            w = rng.uniform(0.36, 0.5)
            cx, cy = px + rng.gauss(0, 0.2), py + rng.gauss(0, 0.2)
            cx, cy = min(max(cx, -1.7), 1.7), min(max(cy, -2.7), 2.7)
            tilt = (rng.uniform(-0.18, 0.18), rng.uniform(-0.18, 0.18))
            flat_card(mb, (cx, cy, 0.04 + 0.011 * q), w, w, rng.uniform(0, 6.28), "tuft%d" % rng.randrange(8), tilt=tilt)
    # bits of the plinth
    for _ in range(7):
        px, py = rng.choice((-1, 1)) * rng.uniform(0.35, 1.2), rng.uniform(-2.3, 2.3)
        sx, sy, sz = rng.uniform(0.09, 0.2), rng.uniform(0.07, 0.14), rng.uniform(0.05, 0.13)
        a = rng.uniform(0, 3.14)
        tmp = MB()
        stone_block(tmp, -sx, sx, -sy, sy, 0.0, sz, chamfer=0.015, u0=rng.randrange(6) / 7.0 + 0.03)
        mb.merge(tmp, Matrix.Translation((px, py, 0.0)) @ Matrix.Rotation(a, 4, "Z"))
    for pts, _, _, _ in mb.faces:
        if max(q.z for q in pts) > 0.2:
            continue  # the stubs at the ends
        for ax, lim in ((0, 1.99), (1, 2.995)):
            over = max(q[ax] for q in pts) - lim
            under = -lim - min(q[ax] for q in pts)
            if over > 0 or under > 0:
                for q in pts:
                    q[ax] += (under if under > 0 else 0.0) - (over if over > 0 else 0.0)
        for q in pts:
            q.z = max(q.z, 0.0)
            if abs(q.y) < 2.7:
                q.z = min(q.z, 0.148)  # cars drive over everything between the stubs
    return mb


# ---------------------------------------------------------------- nodes

def node_top(mb, pts):
    mb.face([V3(x, y, H) for x, y in pts], [(0.5 + x / 7.0, 0.6 + y / 7.0) for x, y in pts], "Hedge", out=UP)


def chamfer(mb, rng, qx, qy):
    """The inner corner between two wall arms in quadrant (qx, qy): closes the gap between their faces."""
    path = chamfer_path((qx * HW, qy * 0.5), (qx, 0), (qx * 0.5, qy * HW), (0, qy), qy * 0.5 / 7, qx * 0.5 / 7)
    f = Face(path, lambda a, z: 0.0, amp=0.0)
    f.core(mb, 1, 1)
    f.plinth(mb)
    lo = (-0.65, -0.65)
    hi = (0.65, 0.65)
    f.cards(mb, rng, dens=40.0, lo=lo, hi=hi, shelf=0.2)


def build_node_straight():
    mb, rng = MB(), random.Random(505)
    for sx in (1, -1):
        f = Face(line_path((sx * HW, -0.5), (sx * HW, 0.5), (sx, 0), -0.5 / 7, 0.5 / 7), make_lump(rng), amp=0.03)
        f.core(mb, 2, 1)
        f.plinth(mb)
        f.skirt(mb)
        f.cards(mb, rng, lo=(None, -0.64), hi=(None, 0.64))
    node_top(mb, [(-HW, -0.5), (HW, -0.5), (HW, 0.5), (-HW, 0.5)])
    return mb


def build_node_corner():
    """Walls on -Y and +X: the outside of the turn is one soft quarter-round."""
    mb, rng = MB(), random.Random(606)
    r = 0.5 + HW
    f = Face(arc_path((0.5, -0.5), r, math.pi, math.pi / 2, -0.5 / 7, 0.5 / 7), make_lump(rng), amp=0.03)
    f.core(mb, 6, 6)
    f.plinth(mb, div=6)
    f.skirt(mb, div=6)
    f.cards(mb, rng, lo=(-0.6, -0.64), hi=(0.64, 0.6))
    chamfer(mb, rng, 1, -1)
    pts = [(0.5 + r * math.cos(math.pi - k * math.pi / 12), -0.5 + r * math.sin(math.pi - k * math.pi / 12)) for k in range(7)]
    inner = [(HW + (0.5 - HW) * k / 6.0, -0.5 + (0.5 - HW) * k / 6.0) for k in range(7)]
    for k in range(6):
        node_top(mb, [pts[k], pts[k + 1], inner[k + 1], inner[k]])
    return mb


def build_node_tee():
    """Walls on -Y, +Y and +X."""
    mb, rng = MB(), random.Random(707)
    f = Face(line_path((-HW, -0.5), (-HW, 0.5), (-1, 0), -0.5 / 7, 0.5 / 7), make_lump(rng), amp=0.03)
    f.core(mb, 2, 1)
    f.plinth(mb)
    f.skirt(mb)
    f.cards(mb, rng, lo=(None, -0.64), hi=(None, 0.64))
    chamfer(mb, rng, 1, -1)
    chamfer(mb, rng, 1, 1)
    node_top(mb, [(-HW, -0.5), (HW, -0.5), (0.5, -HW), (0.5, HW), (HW, 0.5), (-HW, 0.5)])
    return mb


def build_node_cross():
    mb, rng = MB(), random.Random(808)
    for qx in (-1, 1):
        for qy in (-1, 1):
            chamfer(mb, rng, qx, qy)
    node_top(mb, [(-HW, -0.5), (HW, -0.5), (0.5, -HW), (0.5, HW), (HW, 0.5), (-HW, 0.5), (-0.5, HW), (-0.5, -HW)])
    return mb


def build_node_end():
    """The wall arrives on -Y and stops against a limestone pier with a ball finial; the hedge closes in a round nose above it."""
    mb, rng = MB(), random.Random(909)
    x0, x1, y0, y1 = -0.6, 0.6, -0.3, 0.6
    top = pier(mb, x0, x1, y0, y1, 5.95)
    ball_finial(mb, 0.0, 0.2, top - 0.02, 0.27)
    # hedge between the wall's end and the pier's back
    for sx in (1, -1):
        f = Face(line_path((sx * HW, -0.5), (sx * HW, -0.24), (sx, 0), -0.5 / 7, -0.24 / 7), lambda a, z: 0.0, amp=0.0)
        f.core(mb, 1, 1, zmax=5.6)
        f.plinth(mb)
        f.cards(mb, rng, z1=5.5, lo=(-PUFF, -0.64), hi=(PUFF, -0.04), top=5.7, dens=30.0)
        g = Face(line_path((sx * HW, -0.5), (sx * HW, -0.3), (sx, 0), -0.5 / 7, -0.3 / 7), lambda a, z: 0.0)
        g.skirt(mb)
    # the rounded end above the pier
    nose_len = math.pi * HW

    def u_nose(s):
        return (-0.5 + min(s, 1.0 - s) * nose_len) / 7.0

    f = Face(arc_path((0.0, -0.5), HW, math.pi, 0.0, 0, 0, ufn=u_nose), make_lump(rng), amp=0.02)
    f.core(mb, 8, 8, zmin=5.4)
    f.cards(mb, rng, z0=5.75, lo=(-PUFF, -0.64), hi=(PUFF, 0.12), dens=17.0)
    node_top(mb, [(HW * math.cos(math.pi - k * math.pi / 8), -0.5 + HW * math.sin(math.pi - k * math.pi / 8)) for k in range(9)])
    # grass round the pier's foot
    gx, gy, gw, gh = TX.CUT["grass"]
    v0, v1 = (gy + 5.0) / S, (gy + gh - 5.0) / S
    loop = [(-0.6, -0.3), (-0.6, 0.6), (0.6, 0.6), (0.6, -0.3)]
    outer = [(-1.0, -0.3), (-1.0, 1.0), (1.0, 1.0), (1.0, -0.3)]
    uu = [0.0, 0.9 / 7, 2.1 / 7, 3.0 / 7]
    for k in range(3):
        (ax, ay), (bx, by), (cx, cy), (dx, dy) = loop[k], loop[k + 1], outer[k + 1], outer[k]
        mb.face([V3(ax, ay, 0.018), V3(bx, by, 0.018), V3(cx, cy, 0.003), V3(dx, dy, 0.003)], [(uu[k], v0), (uu[k + 1], v0), (uu[k + 1], v1), (uu[k], v1)], "HedgeCut", [UP] * 4, out=UP)
    # ivy creeping up one side of the pier
    for _ in range(30):
        z = abs(rng.gauss(0, 1.5)) + 0.35
        if z > 5.2:
            continue
        face = rng.choice(("x", "x", "y"))
        w = rng.uniform(0.42, 0.6)
        if face == "x":
            n = V3(-1, 0, 0)
            c = V3(-0.555, rng.uniform(-0.2, 0.5) , z)
            r = V3(0, 1, 0)
        else:
            n = V3(0, 1, 0)
            c = V3(rng.uniform(-0.5, -0.05), 0.555, z)
            r = V3(1, 0, 0)
        roll = rng.uniform(0, 6.28)
        r2, u2 = r * math.cos(roll) + UP * math.sin(roll), UP * math.cos(roll) - r * math.sin(roll)
        tiltv = n * rng.uniform(-0.12, 0.12)
        put_card(mb, c + n * 0.02, r2 + tiltv, u2 - tiltv, w, w, "ivy%d" % rng.randrange(4), n, rng, limit=None, lo=(-0.598, -0.4), hi=(0.598, 0.598), top=5.6, up_bias=0.3)
    return mb


# ---------------------------------------------------------------- floor, rim, exit

def build_floor(variant):
    mb, rng = MB(), random.Random(1100 + variant)
    for i in range(2):
        for j in range(2):
            x0, y0 = -7.0 + 7.0 * i, -7.0 + 7.0 * j
            mb.face([V3(x0, y0, 0), V3(x0 + 7, y0, 0), V3(x0 + 7, y0 + 7, 0), V3(x0, y0 + 7, 0)], [(0, 0), (1, 0), (1, 1), (0, 1)], "Gravel", [UP] * 4, out=UP)
    placed = []
    for _ in range(6 if variant == 0 else 5):
        gx, gy = rng.uniform(-5.6, 5.6), rng.uniform(-5.6, 5.6)
        for _k in range(rng.randrange(1, 4)):
            for _try in range(12):
                rad = rng.uniform(0.2, 0.4)
                px, py = gx + rng.gauss(0, 0.65), gy + rng.gauss(0, 0.65)
                if abs(px) > 6.3 or abs(py) > 6.3:
                    continue
                if all(math.hypot(px - qx, py - qy) > rad + qr + 0.07 for qx, qy, qr in placed):
                    placed.append((px, py, rad))
                    flat_stone(mb, rng, px, py, rad)
                    break
    if variant == 1:
        for k in range(10):
            px, py = rng.uniform(-5.7, 5.7), rng.uniform(-5.7, 5.7)
            w = rng.uniform(1.2, 1.7)
            flat_card(mb, (px, py, 0.0035 + 0.0006 * k), w, w, rng.uniform(0, 6.28), "litterB")
    return mb


def build_rim():
    """The apron wall: 7 m of weathered ashlar under a coping, ivy spilling over the inside (-X) face."""
    mb, rng = MB(), random.Random(1200)
    u = lambda y: (y + 3.5) / 7.0  # noqa: E731
    xw = 0.45
    for sx in (-1, 1):
        n = V3(sx, 0, 0)
        prof = [(0.5, 0.0, pl_v(0.0)), (0.5, 0.42, pl_v(0.25)), (xw, 0.5, pl_v(0.3))]
        for (xa, za, va), (xb, zb, vb) in zip(prof, prof[1:]):
            mb.face([V3(sx * xa, -3.5, za), V3(sx * xa, 3.5, za), V3(sx * xb, 3.5, zb), V3(sx * xb, -3.5, zb)], [(0, va), (1, va), (1, vb), (0, vb)], "Stone", out=n + UP * 0.3)
        mb.face([V3(sx * xw, -3.5, 0.5), V3(sx * xw, 3.5, 0.5), V3(sx * xw, 3.5, 4.55), V3(sx * xw, -3.5, 4.55)], [(0, as_v(0)), (1, as_v(0)), (1, as_v(4.05)), (0, as_v(4.05))], "Stone", out=n)
        cop = [(xw, 4.55, 0.02), (0.5, 4.62, 0.1), (0.5, 4.82, 0.3), (0.3, 5.0, 0.485)]
        for i, ((xa, za, ta), (xb, zb, tb)) in enumerate(zip(cop, cop[1:])):
            na = (n * (1.0 if i < 2 else 0.6) + UP * (-0.5 if i == 0 else 0.0 if i == 1 else 0.8)).normalized()
            mb.face([V3(sx * xa, -3.5, za), V3(sx * xa, 3.5, za), V3(sx * xb, 3.5, zb), V3(sx * xb, -3.5, zb)], [(0, dr_v(ta)), (1, dr_v(ta)), (1, dr_v(tb)), (0, dr_v(tb))], "Stone", out=na)
    mb.face([V3(-0.3, -3.5, 5.0), V3(0.3, -3.5, 5.0), V3(0.3, 3.5, 5.0), V3(-0.3, 3.5, 5.0)], [(0, pl_v(0.32)), (0, pl_v(0.5)), (1, pl_v(0.5)), (1, pl_v(0.32))], "Stone", out=UP)
    # a shallow pilaster on the inside face
    n = V3(-1, 0, 0)
    xpil = -0.497
    mb.face([V3(xpil, -0.45, 0.5), V3(xpil, 0.45, 0.5), V3(xpil, 0.45, 4.58), V3(xpil, -0.45, 4.58)], [(u(-0.45), as_v(0.5)), (u(0.45), as_v(0.5)), (u(0.45), as_v(4.58)), (u(-0.45), as_v(4.58))], "Stone", out=n)
    for sy in (-1, 1):
        mb.face([V3(-xw, sy * 0.45, 0.5), V3(xpil, sy * 0.45, 0.5), V3(xpil, sy * 0.45, 4.58), V3(-xw, sy * 0.45, 4.58)],
                [(0.2, as_v(0.5)), (0.207, as_v(0.5)), (0.207, as_v(4.58)), (0.2, as_v(4.58))], "Stone", out=V3(0, sy, 0))
    for cy, cnt in ((rng.uniform(-2.6, -1.4), 22), (rng.uniform(1.3, 2.7), 16)):
        for _ in range(cnt):
            z = 4.75 - abs(rng.gauss(0, 1.1))
            if z < 0.8:
                continue
            w = rng.uniform(0.55, 0.8)
            y = min(max(cy + rng.gauss(0, 0.5), -3.5 + w * 0.5), 3.5 - w * 0.5)
            roll = rng.uniform(0, 6.28)
            r = V3(0, 1, 0)
            r2, u2 = r * math.cos(roll) + UP * math.sin(roll), UP * math.cos(roll) - r * math.sin(roll)
            put_card(mb, V3(-0.478 - rng.uniform(0, 0.012), y, min(z, 4.9 - w * 0.5)), r2, u2, w, w, "ivy%d" % rng.randrange(4), n, rng, limit=None, top=5.0, up_bias=0.3)
    return mb


def build_rim_corner():
    mb = MB()
    h = 0.6
    us = rect_us(-h, h, -h, h, 0.1)
    ring_loft(mb, [rect_ring(-h, h, -h, h, 0.0), rect_ring(-h, h, -h, h, 0.42), rect_ring(-0.55, 0.55, -0.55, 0.55, 0.5)], us, [pl_v(0), pl_v(0.25), pl_v(0.3)], "Stone", soft=[False, True, False])
    ring_loft(mb, [rect_ring(-0.55, 0.55, -0.55, 0.55, 0.5), rect_ring(-0.55, 0.55, -0.55, 0.55, 4.6)], us, [as_v(0), as_v(4.1)], "Stone")
    rings = [rect_ring(-0.55, 0.55, -0.55, 0.55, 4.6), rect_ring(-h, h, -h, h, 4.72), rect_ring(-h, h, -h, h, 4.95), rect_ring(-0.5, 0.5, -0.5, 0.5, 5.04)]
    ring_loft(mb, rings, us, [dr_v(0.02), dr_v(0.14), dr_v(0.36), dr_v(0.48)], "Stone", soft=[False, True, True, False])
    apex = V3(0, 0, 5.4)
    ring = rings[-1]
    for k in range(4):
        mb.face([ring[k], ring[(k + 1) % 4], apex], [(us[k], as_v(0.05)), (us[k + 1], as_v(0.05)), ((us[k] + us[k + 1]) * 0.5, as_v(0.45))], "Stone", out=UP)
    return mb


def build_exit_floor():
    """Limestone kerb and a brass band round the green glow; the chevrons in the glow point +Y, out of the maze."""
    mb = MB()
    a, b, c, d = 3.15, 3.07, 2.62, 2.5
    zt = 0.054
    us = [0.0, 0.9, 1.8, 2.7, 3.6]
    ring_loft(mb, [rect_ring(-a, a, -a, a, 0.0), rect_ring(-b, b, -b, b, zt), rect_ring(-b + 0.006, b - 0.006, -b + 0.006, b - 0.006, 0.046)], us,
              [pl_v(0.02), pl_v(0.2), pl_v(0.22)], "Stone", facing={1: "in"})
    # dark bed under the joints
    for k in range(4):
        rot = Matrix.Rotation(k * math.pi / 2, 4, "Z")
        mb.face([rot @ V3(-b, -b, 0.046), rot @ V3(b, -b, 0.046), rot @ V3(c, -c, 0.046), rot @ V3(-c, -c, 0.046)], [(0.1, pl_v(0.01)), (0.9, pl_v(0.01)), (0.9, pl_v(0.04)), (0.1, pl_v(0.04))], "Stone", out=UP)
        tmp = MB()
        g = 0.008
        edges = [-b, -c] + [-c + (2 * c) * (i + 1) / 4 for i in range(3)] + [c]
        for i in range(len(edges) - 1):
            x0, x1 = edges[i] + g, edges[i + 1] - g
            stone_block(tmp, x0, x1, -b + g, -c - g, 0.046, zt + 0.002, chamfer=0.006, u0=(i * 1.37 + k * 0.61) % 5.0 / 7.0 + 0.02)
        mb.merge(tmp, rot)
        # brass band, and a brass boss on the corner stone
        r = trim_rect("brass")
        mb.face([rot @ V3(-c, -c, 0.058), rot @ V3(c, -c, 0.058), rot @ V3(d, -d, 0.058), rot @ V3(-d, -d, 0.058)], [(r[0], r[1]), (r[2], r[1]), (r[2], r[1] + 0.03), (r[0], r[1] + 0.03)], "Trim", [UP] * 4, out=UP)
        boss = [rot @ V3(-(b + c) / 2 + 0.13 * math.cos(q * math.pi / 4), -(b + c) / 2 + 0.13 * math.sin(q * math.pi / 4), 0.06) for q in range(8)]
        mb.face(boss, [(r[0] + 0.1 + 0.05 * math.cos(q * math.pi / 4), r[1] + 0.1 + 0.05 * math.sin(q * math.pi / 4)) for q in range(8)], "Trim", [UP] * 8, out=UP)
    mb.face([V3(-d, -d, 0.047), V3(d, -d, 0.047), V3(d, d, 0.047), V3(-d, d, 0.047)], [(0, 0), (1, 0), (1, 1), (0, 1)], "Glow", [UP] * 4, out=UP)
    return mb


def scroll_pts(c, r0, turns, a0, direction=1, steps=16, r1=0.012):
    pts = []
    for i in range(steps + 1):
        t = i / steps
        a = a0 + direction * turns * 2 * math.pi * t
        r = r0 + (r1 - r0) * t ** 0.85
        pts.append((c[0] + r * math.cos(a), c[1] + r * math.sin(a)))
    return pts


def build_exit_beacon():
    """A wrought-iron gate post against the boundary (back at y = 0), a green lantern on top."""
    mb = MB()
    iron = trim_rect("iron")
    yc = 0.2
    stone_block(mb, -0.5, 0.5, 0.0, 0.4, 0.0, 0.5, chamfer=0.04, band="plinth")
    xs = 0.3

    def bar(p0, p1, half=0.032):
        tube(mb, [p0, p1], half, "Trim", iron, sides=4, flat=True, up=(0, 1, 0) if abs((Vector(p1) - Vector(p0)).normalized().y) < 0.9 else (1, 0, 0))

    for sx in (-1, 1):
        bar(V3(sx * xs, yc, 0.46), V3(sx * xs, yc, 4.3), 0.036)
        tube(mb, [V3(sx * xs, yc, 4.3), V3(sx * xs, yc, 4.36), V3(sx * xs, yc, 4.52)], [(0.05, 0.05), (0.05, 0.05), (0.004, 0.004)], "Trim", iron, sides=4, flat=True, up=(0, 1, 0), caps=True)
    for z in (0.72, 2.5, 4.22):
        bar(V3(-xs, yc, z), V3(xs, yc, z), 0.026)

    def ribbon(pts2, wide=0.024, thick=0.011):
        tube(mb, [V3(x, yc, z) for x, z in pts2], (thick, wide), "Trim", iron, sides=4, flat=True, up=(0, 1, 0), caps=True,
             section=[(-1, -1), (1, -1), (1, 1), (-1, 1)])

    for za, zb in ((0.746, 2.474), (2.526, 4.194)):
        zm = (za + zb) * 0.5
        r = 0.115
        for sx in (-1, 1):
            # a C-scroll each side, back to back: a lyre
            lower = [(sx * x, z) for x, z in scroll_pts((0.15, za + r + 0.005), r, 1.15, math.pi, 1, steps=14)]
            upper = [(sx * x, z) for x, z in scroll_pts((0.15, zb - r - 0.005), r, 1.15, math.pi, -1, steps=14)]
            back = [(sx * (0.035 - 0.012 * math.sin(math.pi * t)), za + r + 0.005 + (zb - za - 2 * r - 0.01) * t) for t in (0.2, 0.4, 0.6, 0.8)]
            ribbon(list(reversed(lower)) + back + upper)
        for dz in (-0.3, 0.0, 0.3):
            bar(V3(-0.05, yc, zm + dz), V3(0.05, yc, zm + dz), 0.016)
    # overthrow: two swept bars that meet under the lantern
    for sx in (-1, 1):
        pts = []
        for i in range(9):
            t = i / 8.0
            a = t * math.pi / 2
            pts.append(V3(sx * xs * math.cos(a) ** 0.9, yc, 4.3 + 0.62 * math.sin(a)))
        tube(mb, pts, (0.02, 0.026), "Trim", iron, sides=4, flat=True, up=(0, 1, 0), section=[(-1, -1), (1, -1), (1, 1), (-1, 1)], caps=False)
        ribbon(scroll_pts((sx * 0.15, 4.44), 0.085, 1.0, math.pi * (1.0 if sx > 0 else 0.0), -sx, steps=9, r1=0.01), 0.02, 0.009)
    # lantern: tapered green glass in an iron cage, a little roof, a spike
    zb, zt = 4.98, 5.56
    wb, wt = 0.105, 0.15
    plate = [rect_ring(-wb - 0.03, wb + 0.03, yc - wb - 0.03, yc + wb + 0.03, 4.9), rect_ring(-wb - 0.03, wb + 0.03, yc - wb - 0.03, yc + wb + 0.03, zb)]
    uu = [iron[0] + 0.02 * k for k in range(5)]
    ring_loft(mb, [rect_ring(-0.05, 0.05, yc - 0.05, yc + 0.05, 4.86)] + plate, uu, [iron[1] + 0.01, iron[1] + 0.03, iron[1] + 0.05], "Trim", cap_top=UP, cap_uv=lambda p: (iron[0] + 0.05, iron[1] + 0.05))
    mb.face(rect_ring(-0.05, 0.05, yc - 0.05, yc + 0.05, 4.86), [(iron[0] + 0.05, iron[1] + 0.05)] * 4, "Trim", out=-UP)
    gl = [rect_ring(-wb, wb, yc - wb, yc + wb, zb), rect_ring(-wt, wt, yc - wt, yc + wt, zt)]
    ring_loft(mb, gl, [0.46, 0.5, 0.54, 0.5, 0.46], [0.47, 0.53], "Glow")
    for k in range(4):
        a, b = gl[0][k], gl[1][k]
        out = V3(a.x, a.y - yc, 0).normalized() * 0.006
        tube(mb, [a + out, b + out], 0.014, "Trim", iron, sides=4, flat=True, up=(0, 1, 0) if k % 2 else (1, 0, 0), caps=False)
    roof = [rect_ring(-wt - 0.04, wt + 0.04, yc - wt - 0.04, yc + wt + 0.04, zt), rect_ring(-wt - 0.04, wt + 0.04, yc - wt - 0.04, yc + wt + 0.04, zt + 0.03),
            rect_ring(-0.1, 0.1, yc - 0.1, yc + 0.1, zt + 0.16), rect_ring(-0.035, 0.035, yc - 0.035, yc + 0.035, zt + 0.26), rect_ring(-0.035, 0.035, yc - 0.035, yc + 0.035, zt + 0.3),
            rect_ring(-0.004, 0.004, yc - 0.004, yc + 0.004, 6.0)]
    ring_loft(mb, roof, uu, [iron[1] + 0.1 + 0.03 * k for k in range(6)], "Trim", soft=[False, False, True, False, False, False])
    mb.face(list(reversed(roof[0])), [(iron[0] + 0.1, iron[1] + 0.1)] * 4, "Trim", out=-UP)
    return mb


# ---------------------------------------------------------------- props

def build_fountain():
    """Two-tier limestone fountain, 3 m across: a moulded basin, a baluster and bowl, a bud spout."""
    mb = MB()
    seg = 32
    lathe(mb, band_prof([(1.5, 0.0), (1.5, 0.09), (1.44, 0.15), (1.4, 0.17)], pl_v, 0.0), seg, "Stone")
    lathe(mb, band_prof([(1.4, 0.17), (1.4, 0.5)], dr_v, 0.06), seg, "Stone")
    lathe(mb, band_prof([(1.4, 0.5, True), (1.44, 0.53), (1.5, 0.58), (1.5, 0.66), (1.46, 0.7, True), (1.3, 0.7, True), (1.26, 0.67), (1.24, 0.6), (1.24, 0.42)], dr_v, 0.02, fit=0.46), seg, "Stone", u0=0.5 / 7)
    # panels round the basin: eight shallow pilaster strips
    for k in range(8):
        a = (k + 0.5) * math.pi / 4
        half = 0.085
        pts_lo, pts_hi = [], []
        for da in (-half, half):
            pts_lo.append(V3(1.425 * math.cos(a + da), 1.425 * math.sin(a + da), 0.155))
            pts_hi.append(V3(1.425 * math.cos(a + da), 1.425 * math.sin(a + da), 0.522))
        n = V3(math.cos(a), math.sin(a), 0)
        mb.face([pts_lo[0], pts_lo[1], pts_hi[1], pts_hi[0]],
                [((k % 7 + 0.3) / 7, dr_v(0.06)), ((k % 7 + 0.55) / 7, dr_v(0.06)), ((k % 7 + 0.55) / 7, dr_v(0.39)), ((k % 7 + 0.3) / 7, dr_v(0.39))], "Stone", out=n)
        for i, da in enumerate((-half, half)):
            inner_lo = V3(1.398 * math.cos(a + da), 1.398 * math.sin(a + da), 0.155)
            inner_hi = V3(1.398 * math.cos(a + da), 1.398 * math.sin(a + da), 0.522)
            side = V3(-math.sin(a), math.cos(a), 0) * (-1 if i == 0 else 1)
            mb.face([inner_lo, pts_lo[i], pts_hi[i], inner_hi], [(0.6, dr_v(0.06)), (0.61, dr_v(0.06)), (0.61, dr_v(0.39)), (0.6, dr_v(0.39))], "Stone", out=side)
    wr = trim_rect("water", 10)

    def water(rad, z, segs):
        ring = [V3(rad * math.cos(2 * math.pi * k / segs), rad * math.sin(2 * math.pi * k / segs), z) for k in range(segs)]
        um, vm, ur, vr = (wr[0] + wr[2]) / 2, (wr[1] + wr[3]) / 2, (wr[2] - wr[0]) / 2, (wr[3] - wr[1]) / 2
        for k in range(segs):
            a, b = ring[k], ring[(k + 1) % segs]
            mb.face([V3(0, 0, z), a, b], [(um, vm), (um + ur * a.x / rad, vm + vr * a.y / rad), (um + ur * b.x / rad, vm + vr * b.y / rad)], "Trim", [UP] * 3, out=UP)

    water(1.245, 0.55, seg)
    seg2 = 20
    ped = [(0.36, 0.4), (0.36, 0.63), (0.31, 0.67), (0.22, 0.72), (0.165, 0.84), (0.2, 1.0), (0.25, 1.1), (0.22, 1.18), (0.15, 1.24), (0.19, 1.3)]
    lathe(mb, band_prof(ped, as_v, 0.05), seg2, "Stone", uspan=2.0 / 7)
    bowl = [(0.19, 1.3, True), (0.46, 1.36), (0.72, 1.45), (0.84, 1.54), (0.87, 1.6), (0.87, 1.64, True), (0.81, 1.66, True), (0.75, 1.62), (0.73, 1.56)]
    lathe(mb, band_prof(bowl, dr_v, 0.02, fit=0.46), seg2, "Stone", uspan=3.0 / 7)
    water(0.745, 1.6, seg2)
    spout = [(0.11, 1.56), (0.11, 1.74), (0.15, 1.78), (0.07, 1.86), (0.06, 1.93), (0.13, 2.01), (0.15, 2.08), (0.11, 2.15), (0.04, 2.19), (0.0, 2.2)]
    lathe(mb, band_prof(spout, dr_v, 0.02, fit=0.46), 10, "Stone", uspan=0.9 / 7, u0=2.1 / 7)
    return mb


def leaf_ball(mb, rng, centre, r_core, r_out, n_cards, seg=(12, 7)):
    cx, cy, cz = centre
    lump = make_lump(rng)
    nu, nv = seg

    def pt(i, j):
        a = 2 * math.pi * i / nu
        b = -math.pi / 2 + math.pi * j / nv
        rr = r_core * (1.0 + 0.04 * lump(a * r_core * 2, b * r_core * 2) * (math.cos(b) ** 0.5 if abs(b) < 1.5 else 0))
        n = V3(math.cos(a) * math.cos(b), math.sin(a) * math.cos(b), math.sin(b))
        return V3(cx, cy, cz) + n * rr, n, ((a * r_core) / 7.0 + 0.1, 0.4 + (b * r_core) / 7.0)

    for i in range(nu):
        for j in range(nv):
            q = [pt(i, j), pt(i + 1, j), pt(i + 1, j + 1), pt(i, j + 1)]
            pts, nrm, uvs = [], [], []
            for p, n, uv in q:
                if pts and (p - pts[-1]).length < 1e-6:
                    continue
                pts.append(p), nrm.append(n), uvs.append(uv)
            if len(pts) > 2 and (pts[0] - pts[-1]).length < 1e-6:
                pts.pop(), nrm.pop(), uvs.pop()
            if len(pts) >= 3:
                mb.face(pts, uvs, "Hedge", nrm)
    golden = math.pi * (3.0 - math.sqrt(5.0))
    for k in range(n_cards):
        zz = 1.0 - 2.0 * (k + 0.5) / n_cards
        rad = math.sqrt(max(1.0 - zz * zz, 0.0))
        a = golden * k + rng.uniform(-0.2, 0.2)
        n = V3(math.cos(a) * rad, math.sin(a) * rad, zz).normalized()
        t = n.cross(UP)
        t = t.normalized() if t.length > 1e-3 else V3(1, 0, 0)
        b = n.cross(t)
        if rng.random() < 0.5:
            tilt = math.radians(rng.uniform(20, 55))
            dirv = (t * math.cos(rng.uniform(0, 6.28)) + b * math.sin(rng.uniform(0, 6.28))).normalized()
            out = (n * math.cos(tilt) + dirv * math.sin(tilt)).normalized()
            r = out.cross(n)
            r = r.normalized() if r.length > 1e-3 else t
            w, h = rng.uniform(0.34, 0.46), rng.uniform(0.16, 0.2)
            c = V3(cx, cy, cz) + n * (r_core - 0.04) + out * (h * 0.5)
            pts = [c - r * (w / 2) - out * (h / 2), c + r * (w / 2) - out * (h / 2), c + r * (w / 2) + out * (h / 2), c - r * (w / 2) + out * (h / 2)]
            half = True
            u = out
        else:
            m = (n + t * rng.uniform(-0.45, 0.45) + b * rng.uniform(-0.45, 0.45)).normalized()
            r = m.cross(b if abs(m.dot(b)) < 0.9 else t).normalized()
            u = m.cross(r).normalized()
            w = rng.uniform(0.34, 0.46)
            h = w
            c = V3(cx, cy, cz) + n * (r_core + 0.02)
            pts = [c - r * (w / 2) - u * (h / 2), c + r * (w / 2) - u * (h / 2), c + r * (w / 2) + u * (h / 2), c - r * (w / 2) + u * (h / 2)]
            half = False
        far = max((p - V3(cx, cy, cz)).length for p in pts)
        if far > r_out:
            pts = [p - n * (far - r_out) * 1.02 for p in pts]
            far = max((p - V3(cx, cy, cz)).length for p in pts)
            if far > r_out:
                k2 = r_out / far
                pts = [V3(cx, cy, cz) + (p - V3(cx, cy, cz)) * k2 for p in pts]
        u0, v0, u1, v1 = cut_rect("tuft%d" % rng.randrange(8))
        if half:
            v0 = (v0 + v1) / 2
        nrm = [(n + (r * sx + u * sy) * 0.4).normalized() for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        mb.faces.append((pts, [(u0, v0), (u1, v0), (u1, v1), (u0, v1)], "HedgeCut", nrm))


def build_topiary():
    """Clipped box in two balls on a stem, in a panelled limestone planter."""
    mb, rng = MB(), random.Random(1400)
    us = rect_us(-0.5, 0.5, -0.5, 0.5, 0.15)
    ring_loft(mb, [rect_ring(-0.5, 0.5, -0.5, 0.5, 0.0), rect_ring(-0.5, 0.5, -0.5, 0.5, 0.09), rect_ring(-0.44, 0.44, -0.44, 0.44, 0.13)], us, [pl_v(0), pl_v(0.09), pl_v(0.15)], "Stone", soft=[False, True, False])
    body = [rect_ring(-0.44, 0.44, -0.44, 0.44, 0.13), rect_ring(-0.48, 0.48, -0.48, 0.48, 0.6)]
    ring_loft(mb, body, us, [dr_v(0.02), dr_v(0.45)], "Stone")
    rim = [rect_ring(-0.48, 0.48, -0.48, 0.48, 0.6), rect_ring(-0.53, 0.53, -0.53, 0.53, 0.64), rect_ring(-0.53, 0.53, -0.53, 0.53, 0.72), rect_ring(-0.5, 0.5, -0.5, 0.5, 0.74),
           rect_ring(-0.42, 0.42, -0.42, 0.42, 0.74), rect_ring(-0.42, 0.42, -0.42, 0.42, 0.69)]
    ring_loft(mb, rim, us, [dr_v(0.02), dr_v(0.08), dr_v(0.18), dr_v(0.22), dr_v(0.32), dr_v(0.38)], "Stone", soft=[False, True, True, False, False, False],
              facing={3: "up", 4: "in"})
    # raised panel on each side
    for k in range(4):
        rot = Matrix.Rotation(k * math.pi / 2, 4, "Z")
        za, zb = 0.21, 0.52
        xa = 0.30
        ya = lambda z: 0.44 + 0.04 * (z - 0.13) / 0.47 + 0.018  # noqa: E731
        pts = [V3(-xa, ya(za), za), V3(xa, ya(za), za), V3(xa, ya(zb), zb), V3(-xa, ya(zb), zb)]
        mb.face([rot @ p for p in pts], [((1.2 + k) / 7, dr_v(0.1)), ((1.75 + k) / 7, dr_v(0.1)), ((1.75 + k) / 7, dr_v(0.4)), ((1.2 + k) / 7, dr_v(0.4))], "Stone", out=rot @ V3(0, 1, 0))
        back = [V3(-xa - 0.02, ya(za - 0.02) - 0.018, za - 0.02), V3(xa + 0.02, ya(za - 0.02) - 0.018, za - 0.02), V3(xa + 0.02, ya(zb + 0.02) - 0.018, zb + 0.02), V3(-xa - 0.02, ya(zb + 0.02) - 0.018, zb + 0.02)]
        for q in range(4):
            a, b = pts[q], pts[(q + 1) % 4]
            c, d = back[(q + 1) % 4], back[q]
            mid = (a + b) * 0.5 - V3(0, ya(0.36), 0.365)
            mb.face([rot @ a, rot @ b, rot @ c, rot @ d], [(0.7, dr_v(0.05)), (0.75, dr_v(0.05)), (0.75, dr_v(0.07)), (0.7, dr_v(0.07))], "Stone", out=rot @ (mid.normalized() + V3(0, 0.7, 0)))
    soil = cut_rect("soil", 60)
    mb.face([V3(-0.42, -0.42, 0.69), V3(0.42, -0.42, 0.69), V3(0.42, 0.42, 0.69), V3(-0.42, 0.42, 0.69)],
            [(soil[0] + 0.1, soil[1] + 0.02), (soil[0] + 0.25, soil[1] + 0.02), (soil[0] + 0.25, soil[3] - 0.02), (soil[0] + 0.1, soil[3] - 0.02)], "HedgeCut", [UP] * 4, out=UP)
    bark = cut_rect("bark", 3)
    tube(mb, [V3(0, 0, 0.69), V3(0.012, 0.0, 0.85), V3(0.0, 0.01, 1.0)], [0.06, 0.05, 0.048], "HedgeCut", bark, sides=6, caps=False)
    tube(mb, [V3(0, 0.01, 2.2), V3(0.0, 0.0, 2.36)], [0.04, 0.036], "HedgeCut", bark, sides=6, caps=False)
    leaf_ball(mb, rng, (0.0, 0.0, 1.56), 0.78, 0.9, 250)
    leaf_ball(mb, rng, (0.0, 0.0, 2.72), 0.38, 0.48, 96, seg=(10, 6))
    mb.scale_to((1.8, 1.8, 3.2))
    return mb


def build_bench():
    """Cast-iron ends and oak slats; the backrest is at -Y."""
    mb = MB()
    iron = trim_rect("iron")
    wx, wy, ww, wh = TX.TRIM["wood"]
    sect = [(-1, -1), (1, -1), (1, 1), (-1, 1)]

    def frame(x, full):
        def sweep(pts, a=0.021, b=0.028):
            tube(mb, [V3(x, y, z) for y, z in pts], (a, b), "Trim", iron, sides=4, flat=True, up=(1, 0, 0), section=sect)

        back = [(-0.4, 0.0), (-0.385, 0.1), (-0.345, 0.25), (-0.3, 0.4)]
        if full:
            back += [(-0.295, 0.52), (-0.315, 0.7), (-0.36, 0.88), (-0.405, 1.02), (-0.425, 1.075)]
        sweep(back)
        front = [(0.425, 0.0), (0.41, 0.1), (0.38, 0.26), (0.36, 0.4)]
        if full:
            front += [(0.365, 0.52), (0.39, 0.6), (0.385, 0.66), (0.33, 0.695), (0.15, 0.7), (-0.1, 0.685), (-0.31, 0.66)]
        sweep(front)
        sweep([(0.36, 0.385), (0.1, 0.372), (-0.12, 0.372), (-0.3, 0.39)], 0.018)
        sweep([(0.4, 0.14), (0.0, 0.2), (-0.37, 0.14)], 0.013, 0.02)
        if full:
            sweep(scroll_pts((0.33, 0.585), 0.075, 0.9, math.pi * 0.5, 1, steps=9, r1=0.012), 0.012, 0.022)
            sweep(scroll_pts((-0.19, 0.56), 0.1, 1.0, math.pi * 0.5, -1, steps=10, r1=0.012), 0.012, 0.022)

    frame(-1.272, True)
    frame(1.272, True)
    frame(0.0, False)

    def slat(c, ay, az, hy, hz, row):
        v0, v1 = (wy + row * 128 + 10) / 1024.0, (wy + row * 128 + 118) / 1024.0
        obox(mb, c, (1, 0, 0), ay, az, 1.29, hy, hz, "Trim", ((wx + 8) / 1024.0, v0, (wx + ww - 8) / 1024.0, v1))

    seat_y = [0.33, 0.225, 0.12, 0.015, -0.09, -0.195]
    for i, y in enumerate(seat_y):
        t = i / (len(seat_y) - 1)
        z = 0.422 - 0.022 * math.sin(math.pi * t) + 0.012 * t
        tilt = 0.12 * math.cos(math.pi * t)
        slat((0.0, y, z), (0, 1, -tilt), (0, tilt, 1), 0.045, 0.014, i % 4)
    stile = [(-0.3, 0.52), (-0.318, 0.7), (-0.362, 0.88), (-0.407, 1.03)]
    for i, f in enumerate((0.12, 0.42, 0.72, 0.985)):
        k = min(int(f * 3), 2)
        t = f * 3 - k
        (ya, za), (yb, zb) = stile[k], stile[k + 1]
        y, z = ya + (yb - ya) * t, za + (zb - za) * t
        d = Vector((0, yb - ya, zb - za)).normalized()
        nrm = Vector((0, d.z, -d.y))
        hy = 0.058 if i == 3 else 0.046
        slat(Vector((0.0, y, z)) + nrm * 0.036 - d * (0.012 if i == 3 else 0), d, nrm, hy, 0.013, (i + 2) % 4)
    mb.scale_to((2.6, 0.9, 1.1))
    return mb


BUILDERS = {
    "WallA": build_wall_a, "WallB": build_wall_b, "WallC": build_wall_c, "WallBroken": build_wall_broken,
    "NodeEnd": build_node_end, "NodeStraight": build_node_straight, "NodeCorner": build_node_corner, "NodeTee": build_node_tee, "NodeCross": build_node_cross,
    "FloorA": lambda: build_floor(0), "FloorB": lambda: build_floor(1), "Rim": build_rim, "RimCorner": build_rim_corner,
    "ExitFloor": build_exit_floor, "ExitBeacon": build_exit_beacon, "Fountain": build_fountain, "Topiary": build_topiary, "Bench": build_bench,
}

MATERIALS = [
    {"slot": "MZ_GDN_Hedge", "tex": "Hedge", "ms": None, "metallic": 0.0, "smoothness": 0.12, "alphaClip": False, "emission": [0, 0, 0], "emissionIntensity": 0.0, "shader": "Lit"},
    {"slot": "MZ_GDN_HedgeCut", "tex": "HedgeCut", "ms": None, "metallic": 0.0, "smoothness": 0.12, "alphaClip": True, "emission": [0, 0, 0], "emissionIntensity": 0.0, "shader": "Lit"},
    {"slot": "MZ_GDN_Stone", "tex": "Stone", "ms": None, "metallic": 0.0, "smoothness": 0.2, "alphaClip": False, "emission": [0, 0, 0], "emissionIntensity": 0.0, "shader": "Lit"},
    {"slot": "MZ_GDN_Gravel", "tex": "Gravel", "ms": None, "metallic": 0.0, "smoothness": 0.14, "alphaClip": False, "emission": [0, 0, 0], "emissionIntensity": 0.0, "shader": "Lit"},
    {"slot": "MZ_GDN_Trim", "tex": "Trim", "ms": None, "metallic": 0.0, "smoothness": 0.5, "alphaClip": False, "emission": [0, 0, 0], "emissionIntensity": 0.0, "shader": "Lit"},
    {"slot": "MZ_GDN_Glow", "tex": "Glow", "ms": None, "metallic": 0.0, "smoothness": 0.55, "alphaClip": False, "emission": [0.3, 0.95, 0.4], "emissionIntensity": 2.4, "shader": "Lit"},
]
SHORT = {"Hedge": "MZ_GDN_Hedge", "HedgeCut": "MZ_GDN_HedgeCut", "Stone": "MZ_GDN_Stone", "Gravel": "MZ_GDN_Gravel", "Trim": "MZ_GDN_Trim", "Glow": "MZ_GDN_Glow"}
# clean paint (docs/ART_DIRECTION.md): colour maps only, no normal or metallic/smoothness maps
HAS_NORMAL = set()


def make_material(info):
    mat = bpy.data.materials.new(info["slot"])
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(os.path.join(TEX_DIR, "T_MZ_GDN_%s_BaseColor.png" % info["tex"]), check_existing=True)
    tex.location = (-500, 300)
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 1.0 - info["smoothness"]
    bsdf.inputs["Metallic"].default_value = info["metallic"]
    if info["tex"] in HAS_NORMAL:
        ntex = nt.nodes.new("ShaderNodeTexImage")
        ntex.image = bpy.data.images.load(os.path.join(TEX_DIR, "T_MZ_GDN_%s_Normal.png" % info["tex"]), check_existing=True)
        ntex.image.colorspace_settings.name = "Non-Color"
        ntex.location = (-800, -100)
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nm.location = (-400, -100)
        nt.links.new(ntex.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
    if info["ms"]:
        mtex = nt.nodes.new("ShaderNodeTexImage")
        mtex.image = bpy.data.images.load(os.path.join(TEX_DIR, info["ms"]), check_existing=True)
        mtex.image.colorspace_settings.name = "Non-Color"
        mtex.location = (-800, -400)
        sep = nt.nodes.new("ShaderNodeSeparateColor")
        nt.links.new(mtex.outputs["Color"], sep.inputs["Color"])
        nt.links.new(sep.outputs["Red"], bsdf.inputs["Metallic"])
        inv = nt.nodes.new("ShaderNodeMath")
        inv.operation = "SUBTRACT"
        inv.inputs[0].default_value = 1.0
        nt.links.new(mtex.outputs["Alpha"], inv.inputs[1])
        nt.links.new(inv.outputs[0], bsdf.inputs["Roughness"])
    if info["alphaClip"]:
        clip = nt.nodes.new("ShaderNodeMath")
        clip.operation = "GREATER_THAN"
        clip.inputs[1].default_value = 0.5
        nt.links.new(tex.outputs["Alpha"], clip.inputs[0])
        nt.links.new(clip.outputs[0], bsdf.inputs["Alpha"])
        mat.use_backface_culling = False
    else:
        mat.use_backface_culling = True
    if info["emissionIntensity"] > 0:
        mul = nt.nodes.new("ShaderNodeMixRGB")
        mul.blend_type = "MULTIPLY"
        mul.inputs[0].default_value = 1.0
        mul.inputs[2].default_value = (*info["emission"], 1.0)
        nt.links.new(tex.outputs["Color"], mul.inputs[1])
        nt.links.new(mul.outputs[0], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = info["emissionIntensity"]
    return mat


def make_object(name, mb, mats):
    index, verts, faces, uvs, nrm, mat_ids, used = {}, [], [], [], [], [], []
    for pts, fuv, mat, fn in mb.faces:
        ids = []
        for p in pts:
            key = (round(p.x, 5), round(p.y, 5), round(p.z, 5))
            i = index.get(key)
            if i is None:
                i = index[key] = len(verts)
                verts.append((p.x, p.y, p.z))
            ids.append(i)
        if len(set(ids)) < 3:
            continue
        keep = [k for k in range(len(ids)) if ids[k] != ids[k - 1]]
        if len(keep) < 3:
            continue
        if mat not in used:
            used.append(mat)
        faces.append([ids[k] for k in keep])
        uvs.extend(fuv[k] for k in keep)
        nrm.extend(tuple(fn[k]) for k in keep)
        mat_ids.append(used.index(mat))
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    for m in used:
        mesh.materials.append(mats[SHORT[m]])
    mesh.polygons.foreach_set("material_index", mat_ids)
    mesh.polygons.foreach_set("use_smooth", [True] * len(faces))
    layer = mesh.uv_layers.new(name="UVMap")
    layer.data.foreach_set("uv", [c for uv in uvs for c in uv])
    mesh.update()
    mesh.normals_split_custom_set(nrm)
    mesh.update()
    bad = mesh.validate(verbose=False)
    if bad:
        print("  validate changed", name)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    tris = sum(len(p.vertices) - 2 for p in mesh.polygons)
    return obj, tris, [SHORT[m] for m in used]


def export(obj, path):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                             bake_space_transform=True, use_mesh_modifiers=True, mesh_smooth_type="FACE", add_leaf_bones=False, bake_anim=False, path_mode="STRIP")


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    only = next((a[5:].split(",") for a in args if a.startswith("only=")), None)
    TX.build(TEX_DIR, force="tex" in args)
    os.makedirs(FBX_DIR, exist_ok=True)
    partial = only is not None and os.path.exists(BLEND)
    if partial:
        bpy.ops.wm.open_mainfile(filepath=BLEND)
    else:
        bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.unit_settings.system = "METRIC"
    sc.unit_settings.scale_length = 1.0
    mats = {}
    for info in MATERIALS:
        mats[info["slot"]] = bpy.data.materials.get(info["slot"]) or make_material(info)
    old = {}
    if partial and os.path.exists(REPORT):
        with open(REPORT, encoding="utf-8") as f:
            old = {p["key"]: p for p in json.load(f)["pieces"]}
    pieces, problems = [], []
    for name, builder in BUILDERS.items():
        key = "MZ_GDN_" + name
        if only and name not in only:
            if key in old:
                pieces.append(old[key])
            continue
        prev = bpy.data.objects.get(key)
        if prev:
            me = prev.data
            bpy.data.objects.remove(prev)
            bpy.data.meshes.remove(me)
        mb = builder()
        obj, tris, slots = make_object(key, mb, mats)
        lo = [min(v.co[i] for v in obj.data.vertices) for i in range(3)]
        hi = [max(v.co[i] for v in obj.data.vertices) for i in range(3)]
        if tris > BUDGET[name]:
            problems.append("%s: %d tris over the %d budget" % (name, tris, BUDGET[name]))
        if len(slots) > 3:
            problems.append("%s: %d slots" % (name, len(slots)))
        if name in EXACT:
            for i, want in enumerate(EXACT[name]):
                if want is not None and abs((hi[i] - lo[i]) - want) > 0.01:
                    problems.append("%s: axis %d is %.3f, wants %.3f" % (name, i, hi[i] - lo[i], want))
        vs = [v.co for v in obj.data.vertices]
        if name.startswith("Wall") and name != "WallBroken":
            if any(v.z > 0.02 and (abs(v.x) > 0.6005 or abs(v.y) > 3.1505) for v in vs):
                problems.append("%s: leaves past the puff or the join overlap" % name)
        if name.startswith("Node"):
            if any(v.z > 0.02 and (abs(v.x) > 0.6505 or abs(v.y) > 0.6505) for v in vs):
                problems.append("%s: leaves past the node's box" % name)
        if name == "WallBroken":
            if any(v.z > 0.1505 and abs(v.y) < 2.6995 for v in vs) or any(abs(v.x) > 2.0005 or abs(v.y) > 3.1505 for v in vs):
                problems.append("WallBroken: debris outside its envelope")
        rel = "%s/%s.fbx" % (FBX_REL, key)
        export(obj, os.path.join(ROOT, *rel.split("/")))
        pieces.append({"key": key, "file": rel, "boundsMin": [round(v, 4) for v in lo], "boundsMax": [round(v, 4) for v in hi], "tris": tris, "slots": slots})
        print("%-14s %5d tris  %s  min %s max %s" % (name, tris, ",".join(s[7:] for s in slots), [round(v, 3) for v in lo], [round(v, 3) for v in hi]), flush=True)
    report = {
        "theme": "Garden", "code": "GDN", "wallHeight": H,
        "pieces": pieces,
        "materials": [{"slot": m["slot"], "baseColor": "T_MZ_GDN_%s_BaseColor.png" % m["tex"],
                       "normal": ("T_MZ_GDN_%s_Normal.png" % m["tex"]) if m["tex"] in HAS_NORMAL else None, "ms": m["ms"], "metallic": m["metallic"],
                       "smoothness": m["smoothness"], "alphaClip": m["alphaClip"], "emission": m["emission"], "emissionIntensity": m["emissionIntensity"],
                       "shader": m["shader"]} for m in MATERIALS],
        "textureFolder": TEX_REL,
        "notes": {
            "tiling": "Hedge, Stone and Gravel tile every 7 m along a wall run (U = (localY + 3.5) / 7 on segments, local / 7 on nodes); the floor tiles twice across a 14 m tile.",
            "hedgeSheet": "Hedge V: the bottom 1.75 m of the sheet is the wall's foot (hollows, stems, contact shade), the 5.25 m above it repeats on itself; pieces are cut at z = 7 and 12.25.",
            "stoneSheet": "Stone V in metres up the sheet: 0-0.5 plinth course (moss, contact shade), 0.5-1 dressed stone, 1-7 ashlar in 0.5 m courses.",
            "cut": "HedgeCut is one atlas for leaf tufts, ivy, roses, grass skirt, litter, bark and bare soil: two-sided, alpha clip 0.5. Card normals point out of the hedge and up on purpose: do not flip them for back faces. Turn on 'Mip Maps Preserve Coverage' for its BaseColor.",
            "glow": "Glow BaseColor is already green; emission = BaseColor x emission colour x intensity. The lantern glass uses the sheet's bright centre.",
            "skirt": "Wall and node bounds include the grass skirt (flat, z <= 0.018, out to 1.0 m from the wall line). It slopes 0.018 -> 0.003 so two skirts in a corner mitre instead of z-fighting.",
            "props": "Fountain, Topiary and Bench fill their boxes; Bench backrest at -Y.",
        },
    }
    with open(REPORT, "w", encoding="utf-8") as f:
        json.dump(report, f, indent=1)
    for o in bpy.data.objects:
        o.select_set(False)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND, check_existing=False)
    blend1 = BLEND + "1"
    if os.path.exists(blend1):
        os.remove(blend1)
    print("pieces: %d   tris total: %d" % (len(pieces), sum(p["tris"] for p in pieces)))
    for p in problems:
        print("PROBLEM", p)
    print("DONE" if not problems else "DONE WITH PROBLEMS")


main()
