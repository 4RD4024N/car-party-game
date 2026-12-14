# Corn field maze kit (CRN, "Misir Tarlasi"): the modular walls, nodes, floor, exit and the field's props of docs/MazeKitSpec.md.
#   blender -b --factory-startup -t 4 --python ArtSource/Maze/_build/MazeKit_Corn.py [-- tex] [only=WallA,NodeEnd]
# Writes the textures (MazeKit_Corn_tex.py), one FBX per piece, ArtSource/Maze/MazeKit_Corn.blend and MazeKit_Corn_report.json.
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
import MazeKit_Corn_tex as TX  # noqa: E402

ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
FBX_REL = "Assets/_Game/Art/Resources/MazeKit/Corn"
TEX_REL = "Assets/_Game/Art/Maze/Corn/Textures"
FBX_DIR = os.path.join(ROOT, *FBX_REL.split("/"))
TEX_DIR = os.path.join(ROOT, *TEX_REL.split("/"))
BLEND = os.path.join(ROOT, "ArtSource", "Maze", "MazeKit_Corn.blend")
REPORT = os.path.join(HERE, "MazeKit_Corn_report.json")

H = 14.0
CORE = 0.30   # the opaque core's face; stalks and blades fill the 0.3 m outside it
PUFF = 0.597  # nothing leafy past this (collider face 0.5 + 0.1 puff)
JOIN = 0.145  # how far stalks and blades may cross a join plane
TOPC = 13.55  # top of the core; tassels and the top blades reach H
ZD = 8.75     # above this nobody sees the wall in play
SK_OUT = 0.65  # the soil skirt's reach out of the core face
S = float(TX.S)
UP = Vector((0.0, 0.0, 1.0))

BUDGET = {"WallA": 6000, "WallB": 6000, "WallC": 6000, "WallBroken": 4000, "NodeEnd": 1500, "NodeStraight": 1500, "NodeCorner": 1500,
          "NodeTee": 1500, "NodeCross": 1500, "FloorA": 3000, "FloorB": 3000, "Rim": 1500, "RimCorner": 400, "ExitFloor": 1500,
          "ExitBeacon": 2500, "HayBale": 8000, "CobCrate": 8000, "CropCircleA": 8000, "CropCircleB": 8000, "Scarecrow": 8000,
          "ScarecrowBlue": 8000, "Crow": 8000, "CrowWing": 8000}
EXACT = {"HayBale": (2.2, 2.6, 2.2), "CobCrate": (2.4, 2.4, 1.64), "CropCircleA": (19.6, 19.6, 0.12), "CropCircleB": (19.6, 19.6, 0.12),
         "Scarecrow": (5.4, 2.0, 6.2), "ScarecrowBlue": (5.4, 2.0, 6.2), "Crow": (0.44, 1.7, 0.48), "CrowWing": (2.4, 0.73, 0.53),
         "ExitFloor": (6.3, 6.3, 0.06), "Rim": (1.0, 7.0, 5.0), "RimCorner": (1.2, 1.2, 5.4), "FloorA": (14.0, 14.0, None), "FloorB": (14.0, 14.0, None)}


def smooth(a, b, x):
    t = min(max((x - a) / (b - a), 0.0), 1.0)
    return t * t * (3.0 - 2.0 * t)


def V3(x, y, z=0.0):
    return Vector((x, y, z))


def lerp(a, b, t):
    return a + (b - a) * t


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

    def fit(self, size, pivot="bottom", tol=0.12):
        """Fit the bounds to an exact box (props): scale about the box centre; the pivot ends bottom centre or dead centre."""
        lo, hi = self.bounds()
        c = [(lo[i] + hi[i]) * 0.5 for i in range(3)]
        sc = [size[i] / (hi[i] - lo[i]) for i in range(3)]
        assert max(abs(v - 1.0) for v in sc) < tol, (sc, lo, hi)
        zoff = size[2] * 0.5 if pivot == "bottom" else 0.0
        m = Matrix.Translation((0.0, 0.0, zoff)) @ Matrix.Diagonal((sc[0], sc[1], sc[2], 1.0)) @ Matrix.Translation((-c[0], -c[1], -c[2]))
        other = MB()
        other.faces, self.faces = self.faces, []
        self.merge(other, m)


def rect_of(table, name, inset=2.5):
    x, y, w, h = table[name]
    return ((x + inset) / S, (y + inset) / S, (x + w - inset) / S, (y + h - inset) / S)


def cut_rect(name, inset=2.5):
    return rect_of(TX.CUT, name, inset)


def prop_rect(name, inset=2.5):
    return rect_of(TX.PROPS, name, inset)


def quad_uv(rect):
    u0, v0, u1, v1 = rect
    return [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]


def in_rect(rect, u, v):
    return (rect[0] + (rect[2] - rect[0]) * u, rect[1] + (rect[3] - rect[1]) * v)


def strip_uv(table, name, inset=3.0):
    """A full-width strip that tiles along U: returns (v0, v1)."""
    x, y, w, h = table[name]
    return (y + inset) / S, (y + h - inset) / S


def plank_v(row, inset=5.0):
    x, y, w, h = TX.PROPS["planks"]
    ph = h / TX.PLANK_ROWS
    return (y + row * ph + inset) / S, (y + (row + 1) * ph - inset) / S


# ---------------------------------------------------------------- generic surfaces

def grid(mb, P, uv, mat, wrap_j=False, wrap_i=False, out=None, flip=False, flat=False, tri=False):
    """A grid of points P[i][j] as quads with smooth normals. uv(i, j) -> (u, v); with wrap_j, j runs to len(P[0]) at the seam.
    out: a point the surface faces away from, or a callable p -> direction it should face."""
    ni, nj = len(P), len(P[0])
    N = [[None] * nj for _ in range(ni)]
    for i in range(ni):
        for j in range(nj):
            ia = (i - 1) % ni if wrap_i else max(i - 1, 0)
            ib = (i + 1) % ni if wrap_i else min(i + 1, ni - 1)
            ja = (j - 1) % nj if wrap_j else max(j - 1, 0)
            jb = (j + 1) % nj if wrap_j else min(j + 1, nj - 1)
            n = (P[ib][j] - P[ia][j]).cross(P[i][jb] - P[i][ja])
            ref = None
            if out is not None:
                ref = out(P[i][j]) if callable(out) else (P[i][j] - out)
            if n.length < 1e-9:
                n = ref.copy() if ref is not None and ref.length > 1e-9 else UP.copy()
            n.normalize()
            if ref is not None:
                if n.dot(ref) < 0.0:
                    n = -n
            elif flip:
                n = -n
            N[i][j] = n
    for i in range(ni if wrap_i else ni - 1):
        i2 = (i + 1) % ni
        for j in range(nj if wrap_j else nj - 1):
            j2 = (j + 1) % nj
            pts = [P[i][j], P[i2][j], P[i2][j2], P[i][j2]]
            uvs = [uv(i, j), uv(i + 1, j), uv(i + 1, j + 1), uv(i, j + 1)]
            nn = [N[i][j], N[i2][j], N[i2][j2], N[i][j2]]
            if tri:  # split on a fixed diagonal, so two skins over the same points never cross
                for a, b, c in ((0, 1, 2), (0, 2, 3)):
                    mb.face([pts[a], pts[b], pts[c]], [uvs[a], uvs[b], uvs[c]], mat, [nn[a], nn[b], nn[c]])
                continue
            mb.face(pts, uvs, mat, None if flat else nn, out=(N[i][j] + N[i2][j] + N[i2][j2] + N[i][j2]) if flat else None)
    return N


def frames(pts, side=None):
    """Tangent and two normals along a polyline (parallel transport from 'side')."""
    n = len(pts)
    tans = []
    for i in range(n):
        a, b = pts[max(i - 1, 0)], pts[min(i + 1, n - 1)]
        t = b - a
        tans.append(t.normalized() if t.length > 1e-9 else UP.copy())
    s = Vector(side) if side is not None else (V3(1, 0, 0) if abs(tans[0].x) < 0.9 else V3(0, 1, 0))
    out = []
    for t in tans:
        s = s - t * s.dot(t)
        if s.length < 1e-6:
            s = t.orthogonal()
        s.normalize()
        out.append((t, s.copy(), t.cross(s).normalized()))
    return out


def tube(mb, pts, radii, mat, v_range, sides=6, u0=0.0, u_per_m=1.0 / 7.0, side=None, cap0=None, cap1=None, arc=None, squash=1.0, u_fn=None):
    """A tube along a polyline. U runs along it (tiling strips), V round it across v_range. arc = (a0, a1) leaves it open (a half pipe).
    cap0 / cap1: an atlas rect for a flat end cap."""
    pts = [Vector(p) for p in pts]
    if not hasattr(radii, "__len__"):
        radii = [radii] * len(pts)
    fr = frames(pts, side)
    cum = [0.0]
    for i in range(1, len(pts)):
        cum.append(cum[-1] + (pts[i] - pts[i - 1]).length)
    a0, a1 = arc if arc else (0.0, 2.0 * math.pi)
    nj = sides + 1 if arc else sides
    P = []
    for (t, s, b), p, r in zip(fr, pts, radii):
        P.append([p + (s * math.cos(a0 + (a1 - a0) * j / sides) + b * math.sin(a0 + (a1 - a0) * j / sides) * squash) * r for j in range(nj)])
    v0, v1 = v_range

    def uv(i, j):
        return ((u_fn(cum[i]) if u_fn else u0 + cum[i] * u_per_m), v0 + (v1 - v0) * j / sides)

    centre = pts

    def outward(p):
        k = min(range(len(centre)), key=lambda q: (centre[q] - p).length_squared)
        return p - centre[k]

    grid(mb, P, uv, mat, wrap_j=not arc, out=outward)
    for cap, k, sgn in ((cap0, 0, -1.0), (cap1, len(pts) - 1, 1.0)):
        if cap is None:
            continue
        t, s, b = fr[k]
        ring = P[k]
        cu, cv = (cap[0] + cap[2]) * 0.5, (cap[1] + cap[3]) * 0.5
        ru, rv = (cap[2] - cap[0]) * 0.5, (cap[3] - cap[1]) * 0.5
        uvs = [(cu + ru * math.cos(a0 + (a1 - a0) * j / sides), cv + rv * math.sin(a0 + (a1 - a0) * j / sides)) for j in range(len(ring))]
        mb.face(ring, uvs, mat, out=t * sgn)


def lathe(mb, prof, segs, mat, uv, centre=(0.0, 0.0), flat=False, phase=0.0, wob=None):
    """Revolve (r, z) points about a vertical axis. uv(i, a) with a in 0..1 round the axis."""
    P = []
    for i, (r, z) in enumerate(prof):
        ring = []
        for j in range(segs):
            a = phase + 2.0 * math.pi * j / segs
            rr = r * (wob(i, j) if wob else 1.0)
            ring.append(V3(centre[0] + rr * math.cos(a), centre[1] + rr * math.sin(a), z))
        P.append(ring)

    N = [[None] * segs for _ in prof]
    for i in range(len(prof)):
        ra, za = prof[max(i - 1, 0)]
        rb, zb = prof[min(i + 1, len(prof) - 1)]
        dr, dz = rb - ra, zb - za
        ln = math.hypot(dr, dz) or 1.0
        nr, nz = dz / ln, -dr / ln
        for j in range(segs):
            a = phase + 2.0 * math.pi * j / segs
            N[i][j] = V3(nr * math.cos(a), nr * math.sin(a), nz)
    for i in range(len(prof) - 1):
        for j in range(segs):
            j2 = (j + 1) % segs
            pts = [P[i][j], P[i][j2], P[i + 1][j2], P[i + 1][j]]
            uvs = [uv(i, j / segs), uv(i, (j + 1) / segs), uv(i + 1, (j + 1) / segs), uv(i + 1, j / segs)]
            nn = [N[i][j], N[i][j2], N[i + 1][j2], N[i + 1][j]]
            mb.face(pts, uvs, mat, None if flat else nn, out=sum(nn, Vector((0, 0, 0))) if flat else None)
    return P


def beam(mb, p0, p1, w, h, row=0, up=UP, u0=0.0, caps=(True, True), mat="Props", skip=""):
    """A timber from p0 to p1, w wide and h deep ('up' sets which way h runs). Planks strip along its length, end grain on the caps.
    skip: faces to leave out, of 'l', 'r', 't', 'b'."""
    p0, p1 = Vector(p0), Vector(p1)
    t = (p1 - p0).normalized()
    upv = Vector(up) - t * Vector(up).dot(t)
    if upv.length < 1e-6:
        upv = t.orthogonal()
    upv.normalize()
    sd = t.cross(upv).normalized()
    v0, v1 = plank_v(row)
    L = (p1 - p0).length
    ua, ub = u0, u0 + L / 7.0
    c = [(-1, -1), (1, -1), (1, 1), (-1, 1)]
    ring0 = [p0 + sd * (w * 0.5 * a) + upv * (h * 0.5 * b) for a, b in c]
    ring1 = [q + (p1 - p0) for q in ring0]
    names = "brtl"
    outs = [-upv, sd, upv, -sd]
    for k in range(4):
        if names[k] in skip:
            continue
        k2 = (k + 1) % 4
        mb.face([ring0[k], ring1[k], ring1[k2], ring0[k2]], [(ua, v0), (ub, v0), (ub, v1), (ua, v1)], mat, out=outs[k])
    eg = prop_rect("endgrain", 8.0)
    if caps[0]:
        mb.face(ring0, quad_uv(eg), mat, out=-t)
    if caps[1]:
        mb.face(ring1, quad_uv(eg), mat, out=t)


def card(mb, c, r, u, w, h, rect, n, mat="Cut", up_bias=0.45, flip=False, spread=0.45):
    """A two-sided cut-out card centred on c; its shading normals lean toward n and up so both sides light alike."""
    r, u = Vector(r).normalized(), Vector(u).normalized()
    pts = [c - r * (w * 0.5) - u * (h * 0.5), c + r * (w * 0.5) - u * (h * 0.5), c + r * (w * 0.5) + u * (h * 0.5), c - r * (w * 0.5) + u * (h * 0.5)]
    u0, v0, u1, v1 = rect
    if flip:
        u0, u1 = u1, u0
    nc = (Vector(n) + UP * up_bias).normalized()
    nrm = [(nc + (r * sx + u * sy) * spread).normalized() for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    mb.faces.append((pts, [(u0, v0), (u1, v0), (u1, v1), (u0, v1)], mat, nrm))
    return pts


def decal(mb, x, y, w, h, ang, rect, z=0.012, mat="Cut", z1=None):
    """A card lying on the floor."""
    r = V3(math.cos(ang), math.sin(ang), 0.0)
    u = V3(-math.sin(ang), math.cos(ang), 0.0)
    c = V3(x, y, z)
    pts = [c - r * (w * 0.5) - u * (h * 0.5), c + r * (w * 0.5) - u * (h * 0.5), c + r * (w * 0.5) + u * (h * 0.5), c - r * (w * 0.5) + u * (h * 0.5)]
    mb.faces.append((pts, quad_uv(rect), mat, [UP] * 4))


# ---------------------------------------------------------------- corn parts

LEAF_GREEN = ("leaf0", "leaf1", "leaf2", "leaf3", "leaf0", "leaf1", "leaf4")
LEAF_MID = ("leaf0", "leaf4", "leaf4", "leaf5", "leaf3", "leaf1")
LEAF_LOW = ("leaf6", "leaf7", "leaf5", "leaf6", "leaf4", "leaf7")


def corn_v(z, band):
    return (z - (0.0, TX.CORN_REPEAT_M, 2.0 * TX.CORN_REPEAT_M)[band]) / 7.0


CORN_BANDS = ((0.0, 7.0, 0), (7.0, 7.0 + TX.CORN_REPEAT_M, 1), (7.0 + TX.CORN_REPEAT_M, H, 2))


def core_face(mb, p0, p1, n, u_of, z0=0.0, z1=TOPC):
    """One flat face of the opaque core between two plan points; the sheet's foot at the ground, its repeat above 7 m."""
    nn = V3(n[0], n[1], 0.0)
    for za, zb, band in CORN_BANDS:
        a, b = max(za, z0), min(zb, z1)
        if b <= a + 1e-6:
            continue
        pts = [V3(p0[0], p0[1], a), V3(p1[0], p1[1], a), V3(p1[0], p1[1], b), V3(p0[0], p0[1], b)]
        uvs = [(u_of(p0), corn_v(a, band)), (u_of(p1), corn_v(a, band)), (u_of(p1), corn_v(b, band)), (u_of(p0), corn_v(b, band))]
        mb.face(pts, uvs, "Corn", [nn] * 4)


def stalk(mb, rng, base, n, t, zt, r0=0.062, sides=3, arc=math.radians(215), lean=0.0, lean_out=0.0, wob=0.03, z0=0.0, dry_to=0.25, coarse=False,
          snap=None):
    """A corn stalk as an open half pipe facing n. Returns centre(z). snap: (z, direction) breaks it over there, the top hanging down."""
    zs = [z0]
    z = z0 + rng.uniform(0.45, 0.8)
    top_d = min(ZD, zt)
    step = 1.9 if coarse else 1.0
    while z < top_d - 0.35:
        zs.append(z)
        z += step * rng.uniform(0.85, 1.15)
    zs.append(top_d)
    if zt > ZD + 0.2:
        zs += [(ZD + zt) * 0.5, zt] if not coarse else [zt]
    offs = [V3(0, 0, 0)] + [t * rng.uniform(-wob, wob) + n * rng.uniform(-wob, wob) * 0.5 for _ in zs[1:]]

    def centre(zq):
        zq = min(max(zq, zs[0]), zs[-1])
        for k in range(len(zs) - 1):
            if zq <= zs[k + 1] + 1e-9:
                f = (zq - zs[k]) / max(zs[k + 1] - zs[k], 1e-6)
                o = offs[k].lerp(offs[k + 1], f)
                return V3(base.x, base.y, zq) + o + t * (lean * zq) + n * (lean_out * zq)
        return V3(base.x, base.y, zq)

    def radius(zq):
        return r0 * (1.0 - 0.5 * zq / H)

    uoff = rng.random()
    vg, vd = strip_uv(TX.CUT, "stalk", 6.0), strip_uv(TX.CUT, "stalkDry", 6.0)
    rings = []
    for zq in zs:
        c, r = centre(zq), radius(zq)
        rings.append([(c + (n * math.cos(a) + t * math.sin(a)) * r, n * math.cos(a) + t * math.sin(a))
                      for a in (-arc * 0.5 + arc * j / sides for j in range(sides + 1))])
    for k in range(len(zs) - 1):
        v0, v1 = vd if zs[k] < dry_to else vg
        for j in range(sides):
            (pa, na), (pb, nb) = rings[k][j], rings[k][j + 1]
            (pc, nc), (pd, nd) = rings[k + 1][j + 1], rings[k + 1][j]
            ua, ub = uoff + zs[k] / 7.0, uoff + zs[k + 1] / 7.0
            va, vb = v0 + (v1 - v0) * j / sides, v0 + (v1 - v0) * (j + 1) / sides
            mb.face([pa, pb, pc, pd], [(ua, va), (ua, vb), (ub, vb), (ub, va)], "Cut", [na, nb, nc, nd])
    if snap:
        zb, dirv = snap
        c = centre(zt)
        d = Vector(dirv).normalized()
        pts = [c, c + d * 0.25 + UP * 0.12, c + d * 0.42 - UP * 0.25, c + d * 0.5 - UP * zb]
        tube(mb, pts, [radius(zt), radius(zt) * 0.95, radius(zt) * 0.9, radius(zt) * 0.7], "Cut", vg, sides=4, u0=uoff)
    return centre


def leaf(mb, rng, root, d, n_out, length, width, th0, th1, roll, cell, segs=4, box=None, zmin=0.03, zmax=H, bias=0.55, min_scale=0.45,
         twist=0.0, sag=1.2, mat="Cut", rect=None):
    """An arching corn blade: a strip rooted at 'root' heading along d (horizontal), rising at th0 and ending at th1, its width
    lying toward n_out with the outer edge dipped by 'roll'. Scaled back to stay inside box = ((x0, y0), (x1, y1))."""
    d = V3(d.x, d.y, 0.0).normalized()
    rel = [V3(0, 0, 0)]
    tans = []
    p = V3(0, 0, 0)
    for i in range(segs):
        th = th0 + (th1 - th0) * ((i + 0.5) / segs) ** sag
        T = d * math.cos(th) + UP * math.sin(th)
        p = p + T * (length / segs)
        rel.append(p.copy())
        tans.append(T)
    f = 1.0
    hw = width * 0.5
    if box is not None:
        for q in rel[1:]:
            for ax in (0, 1):
                if q[ax] > 1e-6:
                    f = min(f, (box[1][ax] - 0.01 - root[ax]) / q[ax])
                elif q[ax] < -1e-6:
                    f = min(f, (box[0][ax] + 0.01 - root[ax]) / q[ax])
        if f < min_scale:
            return False
    f = max(min(f, 1.0), 0.0)
    so = d.cross(UP).normalized()
    if so.dot(n_out) < 0.0:
        so = -so
    rings = []
    prev_up = None
    for i in range(segs + 1):
        T = tans[min(i, segs - 1)] if i == 0 else (tans[i - 1] if i == segs else (tans[i - 1] + tans[i]).normalized())
        nu = so.cross(T)
        if nu.length < 1e-6:
            nu = UP.copy()
        nu.normalize()
        if (prev_up is None and nu.z < 0.0) or (prev_up is not None and nu.dot(prev_up) < 0.0):
            nu = -nu
        prev_up = nu
        rl = roll + twist * i / segs
        rs = so * math.cos(rl) - nu * math.sin(rl)
        nl = nu * math.cos(rl) + so * math.sin(rl)
        c = root + rel[i] * f
        rings.append((c - rs * hw, c + rs * hw, nl))
    # keep the whole strip inside the box and off the floor
    shift = V3(0, 0, 0)
    if box is not None:
        for ax in (0, 1):
            lo = min(min(a[ax], b[ax]) for a, b, _ in rings)
            hi = max(max(a[ax], b[ax]) for a, b, _ in rings)
            if lo < box[0][ax]:
                shift[ax] += box[0][ax] - lo
            if hi > box[1][ax]:
                shift[ax] -= hi - box[1][ax]
        if shift.length > 0.22:
            return False
    top = max(max(a.z, b.z) for a, b, _ in rings)
    if top > zmax:
        shift.z -= top - zmax
    u0, v0, u1, v1 = rect or cut_rect(cell, 4.0)
    if rng.random() < 0.5:
        v0, v1 = v1, v0
    soft = (Vector(n_out) * 0.5 + UP * 0.6) * bias
    for i in range(segs):
        (a0, b0, n0), (a1, b1, n1) = rings[i], rings[i + 1]
        ua, ub = lerp(u0, u1, i / segs), lerp(u0, u1, (i + 1) / segs)
        pts = [a0 + shift, b0 + shift, b1 + shift, a1 + shift]
        for q in pts:
            if q.z < zmin:
                q.z = zmin
        na, nb = (n0 + soft).normalized(), (n1 + soft).normalized()
        mb.faces.append((pts, [(ua, v0), (ua, v1), (ub, v1), (ub, v0)], mat, [na, na, nb, nb]))
    return True


def cob(mb, rng, base, axis, length=0.56, r=0.088, sides=6, cell="cob", mat="Cut", rect=None, husks=None, n_out=None):
    """An ear of corn from 'base' along 'axis'; husks: how many husk cards flare from its foot."""
    a = Vector(axis).normalized()
    b = a.orthogonal().normalized()
    c = a.cross(b)
    prof = ((0.0, 0.4), (0.1, 0.84), (0.38, 1.0), (0.72, 0.82), (0.93, 0.42), (1.0, 0.1))
    P = [[base + a * (length * t) + (b * math.cos(2 * math.pi * j / sides) + c * math.sin(2 * math.pi * j / sides)) * (r * k) for j in range(sides)] for t, k in prof]
    rc = rect or cut_rect(cell, 3.0)

    def uv(i, j):
        return in_rect(rc, j / sides, prof[i][0])

    mid = base + a * (length * 0.5)
    grid(mb, P, uv, mat, wrap_j=True, out=lambda p: p - (base + a * max(min((p - base).dot(a), length), 0.0)) + a * ((p - mid).dot(a) * 0.3))
    if husks:
        no = Vector(n_out) if n_out is not None else UP
        for k in range(husks):
            ang = 2 * math.pi * (k + rng.random() * 0.5) / husks
            side = (b * math.cos(ang) + c * math.sin(ang))
            u = (a * 0.75 + side * 0.65).normalized()
            rr = a.cross(side).normalized()
            card(mb, base + u * 0.17 + side * 0.03, rr, u, 0.3, 0.36, cut_rect("husk%d" % rng.randrange(2)), (side + no).normalized(), flip=rng.random() < 0.5)


def leaf_cell(rng, z):
    if z < 1.5:
        return rng.choice(LEAF_LOW)
    if z < 3.0:
        return rng.choice(LEAF_MID)
    return rng.choice(LEAF_GREEN)


def plant(mb, rng, base, n, t, box, front=True, zt=None, lean=0.0, dirs=None, leaf_len=(2.0, 3.1), step=(0.52, 0.74), cob_p=0.5, upper=True,
          tassel=True, z_first=None, r0=None, leaf_top=ZD - 0.15, snap=None, tassel_top=None, low_dry=1.0, zmax=H):
    """One corn plant: stalk, alternating blades up to the seen band, perhaps an ear or two, big cards above, a tassel on top."""
    zt = zt if zt is not None else rng.uniform(13.0, 13.45)
    r0 = r0 if r0 is not None else (0.052 if front else 0.042)
    if lean == 0.0 and zt > 6.0:
        lean = rng.uniform(-0.009, 0.009)
    centre = stalk(mb, rng, base, n, t, zt, r0=r0, sides=3 if front else 2, arc=math.radians(215 if front else 170), lean=lean, coarse=not front, snap=snap,
                   lean_out=rng.uniform(-0.004, 0.003) if front else 0.0, wob=0.04 if front else 0.03)
    dirs = dirs or (t, -t)
    side = rng.randrange(len(dirs))
    z = z_first if z_first is not None else rng.uniform(0.3, 0.75)
    nodes = []
    ztop = zt - 0.5 if (upper and zt > ZD + 1.0) else min(leaf_top, zt - 0.3)
    while z < ztop:
        root = centre(z)
        d = dirs[side % len(dirs)]
        yaw = math.radians(rng.uniform(-5, 7))
        d = (d * math.cos(yaw) + n * math.sin(yaw)).normalized()
        low = z < 1.5 * low_dry
        high = z > leaf_top
        L = rng.uniform(*leaf_len) * (0.7 if low else 1.0) * (1.0 if front else 0.85)
        if low:
            th0, th1 = math.radians(rng.uniform(15, 50)), math.radians(rng.uniform(-88, -60))
        else:
            th0, th1 = math.radians(rng.uniform(44, 70)), math.radians(rng.uniform(-80, -38))
        width = rng.uniform(0.34, 0.44) if front else rng.uniform(0.28, 0.34)
        # low blades lie flat like shelves (they are seen from above); higher ones turn their face to the corridor
        roll = math.radians(rng.uniform(4, 30) + 38.0 * smooth(2.5, 7.0, z) * rng.random())
        segs = 3 if (high or not front) else (6 if L > 2.6 else 5 if L > 1.9 else 4)
        ok = leaf(mb, rng, root, d, n, L, width, th0, th1, roll, leaf_cell(rng, z if not low else 0.0), segs=segs, box=box,
                  twist=math.radians(rng.uniform(-10, 22)), zmax=zmax, sag=0.85)
        if not ok:
            leaf(mb, rng, root, -d, n, L, width, th0, th1, roll, leaf_cell(rng, z if not low else 0.0), segs=segs, box=box, zmax=zmax, sag=0.85)
        if not high:
            nodes.append((z, d))
        z += rng.uniform(*step) * (2.0 if high else 1.0)
        side += 1 if rng.random() < 0.85 else 2
    if front and cob_p > 0.0:
        for zc, d in nodes:
            if 1.55 < zc < 6.0 and rng.random() < cob_p * 0.2:
                root = centre(zc)
                sd = d * (1 if rng.random() < 0.5 else -1)
                ax = (UP * 0.78 + sd * 0.5 + n * 0.12).normalized()
                foot = root + sd * 0.085 + n * 0.035 - UP * 0.08
                tip = foot + ax * 0.56
                tmp = MB()
                cob(tmp, rng, foot, ax, husks=2, n_out=n)
                lo, hi = tmp.bounds()
                sh = V3(max(box[0][0] - lo[0], 0.0) - max(hi[0] - box[1][0], 0.0), max(box[0][1] - lo[1], 0.0) - max(hi[1] - box[1][1], 0.0), 0.0)
                if sh.length < 0.2:
                    mb.merge(tmp, Matrix.Translation(sh))
    if upper and front and zt > ZD + 1.0:
        zc = ZD + rng.uniform(0.6, 2.2)
        while zc < zt - 0.9:
            c = centre(zc) + n * (0.0 if front else 0.02)
            tilt = math.radians(rng.uniform(3, 12))
            u = (UP * math.cos(tilt) + n * math.sin(tilt)).normalized()
            w = rng.uniform(1.5, 1.8)
            pts = card(mb, c, t, u, w, w, cut_rect("big%d" % rng.randrange(2)), n, flip=rng.random() < 0.5)
            fit_pts(pts, box, n)
            zc += rng.uniform(2.2, 2.9)
    if tassel:
        top = tassel_top if tassel_top is not None else min(zt + rng.uniform(0.4, 0.6), zmax)
        sz = 0.95
        c = centre(zt)
        c = V3(c.x, c.y, top - sz * 0.5)
        pts = card(mb, c, t, UP, sz, sz, cut_rect("tassel%d" % rng.randrange(2)), n, flip=rng.random() < 0.5)
        fit_pts(pts, box, n, zmax=zmax)
    return centre


def fit_pts(pts, box, n=None, zmax=H):
    """Shift a card's corners (in place) back inside the plan box and under zmax."""
    for ax in (0, 1):
        lo, hi = min(p[ax] for p in pts), max(p[ax] for p in pts)
        room = box[1][ax] - box[0][ax]
        if hi - lo > room:  # too big for the box: squeeze it about its middle
            c, k = (lo + hi) * 0.5, room / (hi - lo)
            for p in pts:
                p[ax] = c + (p[ax] - c) * k
            lo, hi = c - room * 0.5, c + room * 0.5
        s = 0.0
        if lo < box[0][ax]:
            s = box[0][ax] - lo
        if hi > box[1][ax]:
            s = box[1][ax] - hi
        for p in pts:
            p[ax] += s
    top = max(p.z for p in pts)
    if top > zmax:
        for p in pts:
            p.z -= top - zmax


def skirt_strip(mb, p0, p1, n, u0, u1, inner=0.0, outer=SK_OUT):
    v0, v1 = cut_rect("skirt", 5.0)[1], cut_rect("skirt", 5.0)[3]
    n3 = V3(n[0], n[1], 0.0)
    a, b = V3(p0[0], p0[1], 0.0), V3(p1[0], p1[1], 0.0)
    pts = [a + n3 * inner + UP * 0.018, b + n3 * inner + UP * 0.018, b + n3 * outer + UP * 0.003, a + n3 * outer + UP * 0.003]
    mb.faces.append((pts, [(u0, v0), (u1, v0), (u1, v1), (u0, v1)], "Cut", [UP] * 4))


def litter(mb, rng, x, y, size, kinds=("litter0", "litter1"), z=0.019):
    decal(mb, x, y, size, size * 448.0 / 512.0, rng.uniform(0, 6.28), cut_rect(rng.choice(kinds), 4.0), z=z)


# ---------------------------------------------------------------- wall segments

WALL_BOX = ((-PUFF, -3.0 - JOIN), (PUFF, 3.0 + JOIN))


def wall_core(mb):
    for sx in (1, -1):
        core_face(mb, (sx * CORE, -3.0), (sx * CORE, 3.0), (sx, 0), lambda p: (p[1] + 3.5) / 7.0)
    # plain cap
    pts = [V3(-CORE, -3.0, TOPC), V3(CORE, -3.0, TOPC), V3(CORE, 3.0, TOPC), V3(-CORE, 3.0, TOPC)]
    mb.face(pts, [((p.y + 3.5) / 7.0, 0.55 + p.x / 7.0) for p in pts], "Corn", [UP] * 4)


def wall_dressing(mb, rng, sx, gap=None):
    """What every wall face has besides its plants: plant-section cards over the core, the soil skirt and its litter, blades on the cap."""
    n, t = V3(sx, 0, 0), V3(0, 1, 0)
    for i in range(4):
        for j in range(5):
            y = -2.25 + 1.5 * i + rng.uniform(-0.3, 0.3)
            z = 1.35 + 1.62 * j + rng.uniform(-0.3, 0.3)
            if gap and abs(y - gap[0]) < gap[1] + 0.5 and z < gap[2] + 0.6:
                continue
            w = rng.uniform(1.5, 1.9)
            tilt = math.radians(rng.uniform(1, 5))
            c = V3(sx * (CORE + rng.uniform(0.02, 0.05) + 0.5 * w * math.sin(tilt)), y, z)
            pts = card(mb, c, t, UP * math.cos(tilt) + n * math.sin(tilt), w, w, cut_rect("big%d" % rng.choice((0, 1, 0, 1, 2))), n, flip=rng.random() < 0.5)
            fit_pts(pts, WALL_BOX)
    skirt_strip(mb, (sx * CORE, -3.0), (sx * CORE, 3.0), (sx, 0), 0.5 / 7.0, 6.5 / 7.0)
    for k in range(4):
        litter(mb, rng, sx * rng.uniform(0.6, 0.68), -2.3 + 1.5 * k + rng.uniform(-0.45, 0.45), rng.uniform(0.36, 0.42))


def wall_top(mb, rng):
    for k in range(5):
        y = -2.4 + 1.2 * k + rng.uniform(-0.2, 0.2)
        c = V3(rng.uniform(-0.08, 0.08), y, TOPC + rng.uniform(0.06, 0.25))
        ang = rng.uniform(-0.25, 0.25)
        r = V3(math.sin(ang), math.cos(ang), 0.0)
        u = V3(math.cos(ang), -math.sin(ang), rng.uniform(-0.12, 0.12)).normalized()
        pts = card(mb, c, r, u, 1.5, 1.1, cut_rect("big%d" % rng.randrange(3)), UP, flip=rng.random() < 0.5)
        fit_pts(pts, WALL_BOX)


def build_wall(variant):
    rng = random.Random({"A": 1101, "B": 2202, "C": 3303}[variant])
    mb = MB()
    wall_core(mb)
    for sx in (1, -1):
        n, t = V3(sx, 0, 0), V3(0, 1, 0)
        gap = None
        lean = {}
        if variant == "B":
            front = [v * sx + rng.uniform(-0.05, 0.05) for v in (-2.66, -2.26, -1.05, -0.68, 0.72, 1.86, 2.24)]
            back = [v * sx + rng.uniform(-0.08, 0.08) for v in (-1.65, 0.05, 1.3, 2.7)]
            lean = {2: 0.05 * sx, 4: -0.028 * sx}
        else:
            front = [-2.5 + 1.0 * i + rng.uniform(-0.16, 0.16) for i in range(6)]
            back = [-2.0 + 1.0 * i + rng.uniform(-0.18, 0.18) for i in range(5)]
            if variant == "C":
                gap = (-0.85 if sx > 0 else 1.2, 0.86, 4.4)  # centre, half width, height of the hollow
                front = [y for y in front if abs(y - gap[0]) > gap[1]]
                back = [y for y in back if abs(y - gap[0]) > gap[1] - 0.25]
        for k, y in enumerate(front):
            dirs = None
            if gap and abs(y - gap[0]) < gap[1] + 0.5:
                # the plants beside the hollow keep their low blades out of it
                away = t if y > gap[0] else -t
                dirs = (away, away, away, -away)
            plant(mb, rng, V3(sx * rng.uniform(0.44, 0.47), y), n, t, WALL_BOX, front=True, lean=lean.get(k, 0.0), dirs=dirs,
                  cob_p=0.6 if variant != "B" else 0.9, tassel_top=H if k == 0 else None)
        for y in back:
            plant(mb, rng, V3(sx * rng.uniform(0.33, 0.355), y), n, t, WALL_BOX, front=False, cob_p=0.0, step=(0.8, 1.1))
        if gap:
            gy, gw, gh = gap
            # the hollow: a snapped stalk, dark undergrowth cards in depth, dry blades hanging into it
            plant(mb, rng, V3(sx * 0.42, gy + 0.2), n, t, WALL_BOX, front=True, zt=2.3, cob_p=0.0, upper=False, tassel=False, snap=(1.5, t * -1.0 + n * 0.15),
                  leaf_top=2.0, step=(0.5, 0.7), leaf_len=(0.8, 1.1))
            plant(mb, rng, V3(sx * 0.36, gy - 0.45), n, t, WALL_BOX, front=False, zt=3.4, cob_p=0.0, upper=False, tassel=False, leaf_top=3.2, step=(0.6, 0.8))
            for k in range(7):
                w = rng.uniform(1.25, 1.6)
                y = gy + rng.uniform(-gw * 0.75, gw * 0.75)
                z = (0.02 + w * 0.5) if k < 4 else rng.uniform(1.8, gh - 0.4)
                x = CORE + 0.03 + (0.16 * (k % 4) / 3.0 if k < 4 else 0.02)
                yaw = math.radians(rng.uniform(-9, 9))
                pts = card(mb, V3(sx * x, y, z), t * math.cos(yaw) + n * math.sin(yaw), UP, w, w, cut_rect("big3"), n, flip=rng.random() < 0.5, up_bias=0.2)
                fit_pts(pts, WALL_BOX)
            for k in range(5):
                root = V3(sx * rng.uniform(0.36, 0.46), gy + rng.uniform(-gw, gw), gh + rng.uniform(-0.3, 0.9))
                leaf(mb, rng, root, t * rng.choice((-1, 1)), n, rng.uniform(1.0, 1.5), 0.28, math.radians(rng.uniform(-10, 25)), math.radians(rng.uniform(-88, -70)),
                     math.radians(rng.uniform(5, 30)), rng.choice(LEAF_LOW + ("leaf4",)), box=WALL_BOX)
        wall_dressing(mb, rng, sx, gap)
    wall_top(mb, rng)
    return mb


# ---------------------------------------------------------------- node pieces

SIDES = {"+X": V3(1, 0, 0), "+Y": V3(0, 1, 0), "-X": V3(-1, 0, 0), "-Y": V3(0, -1, 0)}
ORDER = ("+X", "+Y", "-X", "-Y")  # counter-clockwise


def node_outline(arms, chamfer=0.14):
    """Plan outline of a node's core, counter-clockwise: [(point, open)] where 'open' marks the edge that starts there as a join plane."""
    pts = []
    for k, name in enumerate(ORDER):
        n = SIDES[name]
        t = V3(-n.y, n.x, 0.0)
        prev_arm, next_arm = ORDER[k - 1] in arms, ORDER[(k + 1) % 4] in arms
        if name in arms:
            if prev_arm:
                pts.append((n * CORE - t * CORE, False))
            pts.append((n * 0.5 - t * CORE, True))
            pts.append((n * 0.5 + t * CORE, False))
        else:
            a = -0.5 if prev_arm else -(CORE - chamfer)
            b = 0.5 if next_arm else (CORE - chamfer)
            pts.append((n * CORE + t * a, False))
            pts.append((n * CORE + t * b, False))
    out = []
    for p, o in pts:
        if out and (out[-1][0] - p).length < 1e-6:
            out[-1] = (p, o)
            continue
        out.append((p, o))
    if (out[0][0] - out[-1][0]).length < 1e-6:
        out.pop()
    return out


def build_node(arms, seed, ragged=False):
    rng = random.Random(seed)
    mb = MB()
    outline = node_outline(arms)
    m = len(outline)
    box = ((-(0.5 + JOIN) if "-X" in arms else -PUFF, -(0.5 + JOIN) if "-Y" in arms else -PUFF),
           ((0.5 + JOIN) if "+X" in arms else PUFF, (0.5 + JOIN) if "+Y" in arms else PUFF))
    edges = []
    for k in range(m):
        (p0, op), (p1, _) = outline[k], outline[(k + 1) % m]
        e = p1 - p0
        L = e.length
        t = e / L
        n = V3(t.y, -t.x, 0.0)
        edges.append((p0, p1, t, n, L, op))
    # core faces and cap
    for p0, p1, t, n, L, op in edges:
        if op:
            continue
        along_y = abs(t.y) >= abs(t.x)
        core_face(mb, (p0.x, p0.y), (p1.x, p1.y), (n.x, n.y), (lambda p: p[1] / 7.0) if along_y else (lambda p: p[0] / 7.0))
    cap = [V3(p.x, p.y, TOPC) for p, _ in outline]
    cuv = [(0.5 + p.y / 7.0, 0.55 + p.x / 7.0) for p in cap]
    ctr = V3(0, 0, TOPC)
    for k in range(m):
        mb.face([ctr, cap[k], cap[(k + 1) % m]], [(0.5, 0.55), cuv[k], cuv[(k + 1) % m]], "Corn", [UP] * 3)
    # plants
    first = [True]

    def put(base, n, t, dirs=None, front=True, leaf_len=(0.9, 1.3)):
        zt = (13.4 if first[0] else rng.uniform(10.2, 13.4)) if ragged else None
        plant(mb, rng, base, n, t, box, front=front, zt=zt, dirs=dirs, leaf_len=leaf_len, step=((0.58, 0.8) if ragged else (0.5, 0.72)) if front else (0.9, 1.2), cob_p=0.45,
              tassel_top=H if first[0] else None)
        first[0] = False

    for k, (p0, p1, t, n, L, op) in enumerate(edges):
        if op:
            continue
        prev, nxt = edges[k - 1], edges[(k + 1) % m]
        concave_next = (not nxt[5]) and t.cross(nxt[2]).z < -0.5
        if L >= 0.5:
            cnt = 2 if L >= 0.62 else 1
            for q in range(cnt):
                f = (q + 0.5) / cnt + rng.uniform(-0.08, 0.08)
                put(p0.lerp(p1, f) + n * rng.uniform(0.13, 0.16), n, t)
            if L >= 0.9:
                put(p0.lerp(p1, 0.5 + rng.uniform(-0.1, 0.1)) + n * 0.04, n, t, front=False)
        elif L >= 0.19 and not (prev[5] or nxt[5]):
            put(p0.lerp(p1, 0.5) + n * 0.13, n, t)  # a chamfered outer corner
        elif L >= 0.25:
            put(p0.lerp(p1, 0.5) + n * 0.14, n, t)
        if concave_next:
            # an inner corner between two arms: one plant set into it, its blades running out along both arms
            n2 = nxt[3]
            diag = (n + n2).normalized()
            put(p1 + diag * 0.17, diag, V3(-diag.y, diag.x, 0.0), dirs=(n2, n), leaf_len=(0.7, 1.0))
    # the soil skirt round every finished face
    for k, (p0, p1, t, n, L, op) in enumerate(edges):
        if op:
            continue
        along_y = abs(t.y) >= abs(t.x)
        u_of = (lambda p: p.y / 7.0) if along_y else (lambda p: p.x / 7.0)
        skirt_strip(mb, (p0.x, p0.y), (p1.x, p1.y), (n.x, n.y), u_of(p0), u_of(p1))
        nxt = edges[(k + 1) % m]
        if not nxt[5] and t.cross(nxt[2]).z > 0.3:  # convex corner: a wedge between the two strips
            v0, v1 = cut_rect("skirt", 5.0)[1], cut_rect("skirt", 5.0)[3]
            a = V3(p1.x, p1.y, 0.018)
            b, c = p1 + n * SK_OUT + UP * 0.003, p1 + nxt[3] * SK_OUT + UP * 0.003
            uu = u_of(p1)
            mb.faces.append(([a, b, c], [(uu, v0), (uu, v1), (uu + 0.04, v1)], "Cut", [UP] * 3))
    # blades on the cap
    for k in range(2):
        ang = rng.uniform(0, 3.14)
        c = V3(rng.uniform(-0.05, 0.05), rng.uniform(-0.05, 0.05), TOPC + 0.08 + 0.1 * k)
        pts = card(mb, c, V3(math.cos(ang), math.sin(ang), 0), V3(-math.sin(ang), math.cos(ang), 0.05), 1.1, 1.1, cut_rect("big%d" % rng.randrange(3)), UP)
        fit_pts(pts, box)
    return mb


# ---------------------------------------------------------------- broken wall

def build_wall_broken():
    rng = random.Random(4404)
    mb = MB()
    # churned soil along the wall line, both ways from the middle
    for sx in (1, -1):
        skirt_strip(mb, (0.0, -3.0), (0.0, 3.0), (sx, 0), 0.5 / 7.0 + 0.31 * (sx < 0), 6.5 / 7.0 + 0.31 * (sx < 0), inner=0.0, outer=0.98)
    vg, vd = strip_uv(TX.CUT, "stalk", 6.0), strip_uv(TX.CUT, "stalkDry", 6.0)
    eg = cut_rect("stalkDry", 10.0)
    eg = (eg[0], eg[1], eg[0] + (eg[3] - eg[1]), eg[3])
    # stubble: the snapped feet of both rows
    for sx in (1, -1):
        for row, x in enumerate((0.34, 0.455)):
            for k in range(8):
                y = -2.62 + 0.75 * k + rng.uniform(-0.12, 0.12) + 0.37 * row
                if abs(y) > 2.6:
                    continue
                hgt = rng.uniform(0.05, 0.14)
                lean = V3(rng.uniform(-0.03, 0.03), rng.uniform(-0.03, 0.03), 0)
                tube(mb, [V3(sx * x, y, 0.0), V3(sx * x, y, hgt) + lean], [0.062, 0.058], "Cut", vd, sides=5, u0=rng.random(), cap1=eg)
    # felled stalks, pushed over both ways across the gap, with their blades pressed flat
    flat_box = ((-1.98, -2.98), (1.98, 2.98))
    for k in range(13):
        y0 = -2.45 + 4.9 * (k + rng.uniform(0.1, 0.9)) / 13
        sx = 1 if k % 2 == 0 else -1
        ang = math.radians(rng.uniform(-38, 38))
        d = V3(sx * math.cos(ang), math.sin(ang), 0.0)
        L = rng.uniform(1.4, 2.25)
        x0 = sx * rng.uniform(-0.3, 0.35)
        p0 = V3(x0, y0, 0.07)
        p3 = p0 + d * L
        if abs(p3.y) > 2.9 or abs(p3.x) > 1.9:
            L *= 0.7
            p3 = p0 + d * L
        if abs(p3.y) > 2.9 or abs(p3.x) > 1.9:
            continue
        bend = V3(-d.y, d.x, 0.0) * rng.uniform(-0.12, 0.12)
        pts = [p0, p0 + d * (L * 0.33) + bend + UP * rng.uniform(0.0, 0.02), p0 + d * (L * 0.66) + bend * 0.6, V3(p3.x, p3.y, 0.05)]
        r = rng.uniform(0.05, 0.06)
        dry = rng.random() < 0.4
        tube(mb, pts, [r, r * 0.92, r * 0.84, r * 0.7], "Cut", vd if dry else vg, sides=5, u0=rng.random(), cap0=eg, arc=(math.radians(-20), math.radians(200)), side=V3(-d.y, d.x, 0))
        for q in range(3):
            f = rng.uniform(0.2, 0.95)
            root = p0 + d * (L * f) + UP * 0.02
            sd = 1 if q % 2 == 0 else -1
            yaw = math.radians(rng.uniform(25, 70)) * sd
            dl = V3(d.x * math.cos(yaw) - d.y * math.sin(yaw), d.x * math.sin(yaw) + d.y * math.cos(yaw), 0.0)
            leaf(mb, rng, V3(root.x, root.y, rng.uniform(0.05, 0.1)), dl, UP, rng.uniform(0.8, 1.3), rng.uniform(0.24, 0.3), math.radians(rng.uniform(2, 9)),
                 math.radians(rng.uniform(-9, -2)), math.radians(rng.uniform(-8, 8)), rng.choice(LEAF_GREEN + LEAF_LOW), segs=3, box=flat_box, zmin=0.022,
                 zmax=0.145, bias=0.2, min_scale=0.5)
    # ears knocked loose
    for k in range(7):
        x, y = rng.uniform(-1.35, 1.35), rng.uniform(-2.3, 2.3)
        ang = rng.uniform(0, 6.28)
        cob(mb, rng, V3(x, y, 0.07), V3(math.cos(ang), math.sin(ang), 0.0), length=0.5, r=0.068, sides=6, cell="cob" if k % 3 else "kernel", husks=0)
        decal(mb, x - math.cos(ang) * 0.1, y - math.sin(ang) * 0.1, 0.5, 0.44, ang + 1.57, cut_rect("litter3", 4.0), z=0.024)
    # trampled litter
    for k in range(16):
        x, y = rng.uniform(-1.45, 1.45), rng.uniform(-2.45, 2.45)
        sz = rng.uniform(0.75, 1.0)
        decal(mb, x, y, sz, sz * 448.0 / 512.0, rng.uniform(0, 6.28), cut_rect(rng.choice(("litter0", "litter1", "litter2", "litter2", "litter0")), 4.0), z=0.02 + 0.0012 * k)
    # torn stubs right against the two nodes: what the smash left standing
    for sy in (1, -1):
        box = ((-PUFF, 2.705 if sy > 0 else -(3.0 + JOIN)), (PUFF, (3.0 + JOIN) if sy > 0 else -2.705))
        n_in = V3(0, -sy, 0)
        for sx in (1, -1):
            n, t = V3(sx, 0, 0), V3(0, sy, 0)
            ztop = rng.uniform(1.9, 3.5)
            plant(mb, rng, V3(sx * rng.uniform(0.42, 0.46), sy * 2.88), n, t, box, front=True, zt=ztop, cob_p=0.0, upper=False, tassel=False,
                  leaf_top=ztop - 0.2, step=(0.3, 0.45), leaf_len=(0.7, 0.95), dirs=(-n, -n, -n, n), snap=(rng.uniform(0.5, 0.9), V3(-sx * 0.3, sy * 0.1, 0)))
            plant(mb, rng, V3(sx * 0.33, sy * 2.82), n, t, box, front=False, zt=rng.uniform(1.6, 3.2), cob_p=0.0, upper=False, tassel=False,
                  leaf_top=3.0, step=(0.4, 0.6), leaf_len=(0.6, 0.8), dirs=(-n,))
            for k in range(2):
                w = 0.42
                pts = card(mb, V3(sx * 0.4, sy * 2.92, 0.83 + 0.9 * k), t, UP, w, 1.6, cut_rect("big3"), (n - t * 0.5).normalized())
                fit_pts(pts, box)
    for f in mb.faces:
        for q in f[0]:
            q.z = max(q.z, 0.0)
            if abs(q.y) < 2.7:
                q.z = min(q.z, 0.148)
    return mb


# ---------------------------------------------------------------- floor

def build_floor(variant):
    rng = random.Random(5505 + variant)
    mb = MB()
    for i in range(2):
        for j in range(2):
            x0, y0 = -7.0 + 7.0 * i, -7.0 + 7.0 * j
            pts = [V3(x0, y0, 0), V3(x0 + 7, y0, 0), V3(x0 + 7, y0 + 7, 0), V3(x0, y0 + 7, 0)]
            mb.face(pts, [((p.x + 7.0) / 7.0, (p.y + 7.0) / 7.0) for p in pts], "Dirt", [UP] * 4)
    # straw and leaf scatter, different in every cell so the 7 m dirt repeat does not show
    kinds = ("litter1", "litter1", "litter0", "litter1") if variant == 0 else ("litter1", "litter0", "litter0", "litter2", "litter3", "litter1")
    count = 18 if variant == 0 else 34
    for k in range(count):
        x, y = rng.uniform(-6.2, 6.2), rng.uniform(-6.2, 6.2)
        sz = rng.uniform(0.9, 1.5)
        decal(mb, x, y, sz, sz * 448.0 / 512.0, rng.uniform(0, 6.28), cut_rect(rng.choice(kinds), 4.0), z=0.004 + 0.0006 * (k % 8))
    if variant == 1:
        # a few stray blades and an ear
        for k in range(7):
            x, y = rng.uniform(-6.0, 6.0), rng.uniform(-6.0, 6.0)
            ang = rng.uniform(0, 6.28)
            leaf(mb, rng, V3(x, y, 0.012), V3(math.cos(ang), math.sin(ang), 0), UP, rng.uniform(0.9, 1.3), 0.28, math.radians(3), math.radians(-3), 0.0,
                 rng.choice(LEAF_LOW), segs=2, zmin=0.008, zmax=0.028, bias=0.2)
    return mb


# ---------------------------------------------------------------- rim

def build_rim():
    rng = random.Random(6606)
    mb = MB()
    top = 4.72
    xf = -0.2
    # core: the maze-side face, a plain back, a cap
    core_face(mb, (xf, 3.5), (xf, -3.5), (-1, 0), lambda p: (p[1] + 3.5) / 7.0, z1=top)
    core_face(mb, (0.5, -3.5), (0.5, 3.5), (1, 0), lambda p: (p[1] + 3.5) / 7.0, z1=top)
    pts = [V3(xf, -3.5, top), V3(0.5, -3.5, top), V3(0.5, 3.5, top), V3(xf, 3.5, top)]
    mb.face(pts, [((p.y + 3.5) / 7.0, 0.55 + p.x / 7.0) for p in pts], "Corn", [UP] * 4)
    box = ((-0.5, -3.5), (0.5, 3.5))
    n, t = V3(-1, 0, 0), V3(0, 1, 0)
    for k in range(9):
        y = -3.1 + 0.775 * k + rng.uniform(-0.08, 0.08)
        plant(mb, rng, V3(-0.335, y), n, t, ((-0.46, -3.5), (0.5, 3.5)), front=True, zt=rng.uniform(4.3, 4.5), cob_p=0.5, upper=False, tassel=True,
              leaf_top=4.2, step=(0.6, 0.85), leaf_len=(0.9, 1.3), tassel_top=5.0 if k == 0 else rng.uniform(4.78, 4.98), r0=0.05, zmax=5.0)
    for k in range(5):
        w = 1.5
        pts = card(mb, V3(xf - 0.03, -2.8 + 1.4 * k, rng.uniform(2.2, 3.6)), t, UP, w, w, cut_rect("big%d" % rng.randrange(3)), n, flip=rng.random() < 0.5)
        fit_pts(pts, box, zmax=5.0)
    # a weathered post-and-rail fence along the maze side
    for y in (-1.75, 1.75):
        beam(mb, V3(-0.43, y, 0.0), V3(-0.43, y, 2.3), 0.14, 0.2, row=3, up=V3(0, 1, 0), caps=(False, True))
    for k, z in enumerate((0.62, 1.25, 1.88)):
        beam(mb, V3(-0.47, -3.5, z), V3(-0.47, 3.5, z), 0.06, 0.2, row=k, up=UP, caps=(False, False), u0=0.13 * k)
    return mb


def build_rim_corner():
    """A shock of dry corn stalks tied with rope: it hides where two rim lines cross."""
    mb = MB()
    rng = random.Random(7707)
    v0, v1 = strip_uv(TX.PROPS, "hay", 6.0)
    prof = [(0.6, 0.0), (0.56, 0.9), (0.42, 2.6), (0.3, 3.75), (0.33, 4.05), (0.5, 5.0), (0.44, 5.4)]

    def uv(i, a):
        return (prof[i][1] / 3.5, v0 + (v1 - v0) * a)

    lathe(mb, prof, 12, "Props", uv, wob=lambda i, j: 1.0 if i in (0, len(prof) - 1) or j % 3 == 0 else (0.93 + 0.07 * ((i * 7 + j * 3) % 5) / 4.0))
    # the top is a ragged crown, closed by a dark dished cap
    top = [V3(0.44 * math.cos(2 * math.pi * j / 12), 0.44 * math.sin(2 * math.pi * j / 12), 5.4) for j in range(12)]
    c = V3(0, 0, 5.05)
    for j in range(12):
        mb.face([c, top[j], top[(j + 1) % 12]], [(0.5 / 7, v0), (0.2, v0 + (v1 - v0) * j / 12), (0.2, v0 + (v1 - v0) * (j + 1) / 12)], "Props", out=UP)
    rv = strip_uv(TX.PROPS, "rope", 6.0)
    ring = [V3(0.335 * math.cos(2 * math.pi * j / 12), 0.335 * math.sin(2 * math.pi * j / 12), 3.86) for j in range(13)]
    tube(mb, ring, 0.04, "Props", rv, sides=4, u_per_m=1.0 / 1.2)
    return mb


# ---------------------------------------------------------------- exit

def rope_loop(mb, pts, r=0.03, closed=False, sides=4, squash=1.0, side=None):
    rv = strip_uv(TX.PROPS, "rope", 6.0)
    if closed:
        pts = list(pts) + [pts[0]]
    tube(mb, pts, r, "Props", rv, sides=sides, u_per_m=1.0 / 0.9, squash=squash, side=side)


def build_exit_floor():
    mb = MB()
    # the glowing pad
    g = 2.86
    pts = [V3(-g, -g, 0.02), V3(g, -g, 0.02), V3(g, g, 0.02), V3(-g, g, 0.02)]
    mb.face(pts, [(0, 0), (1, 0), (1, 1), (0, 1)], "Glow", [UP] * 4)
    # timber frame, lap-jointed: the two along X run full length
    a, w = 3.15, 0.3
    beam(mb, V3(-a, -(a - w * 0.5), 0.03), V3(a, -(a - w * 0.5), 0.03), w, 0.06, row=0, skip="b")
    beam(mb, V3(-a, (a - w * 0.5), 0.03), V3(a, (a - w * 0.5), 0.03), w, 0.06, row=2, skip="b", u0=0.3)
    beam(mb, V3(-(a - w * 0.5), -(a - w), 0.0275), V3(-(a - w * 0.5), (a - w), 0.0275), w, 0.055, row=1, skip="b", caps=(False, False), u0=0.5)
    beam(mb, V3((a - w * 0.5), -(a - w), 0.0275), V3((a - w * 0.5), (a - w), 0.0275), w, 0.055, row=3, skip="b", caps=(False, False), u0=0.7)
    # a rope laid along the inside of the frame, coiled at the corners
    b = a - w - 0.05
    loop = []
    for k, (sx, sy) in enumerate(((-1, -1), (1, -1), (1, 1), (-1, 1))):
        cx, cy = sx * (b - 0.12), sy * (b - 0.12)
        a0 = {(-1, -1): math.pi, (1, -1): -math.pi / 2, (1, 1): 0.0, (-1, 1): math.pi / 2}[(sx, sy)]
        for q in range(4):
            ang = a0 + (math.pi * 0.5) * q / 3.0
            loop.append(V3(cx + 0.12 * math.cos(ang), cy + 0.12 * math.sin(ang), 0.036))
    rope_loop(mb, loop, r=0.024, closed=True, sides=4, squash=0.9, side=UP)
    for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        coil = [V3(sx * (a - w * 0.5) + 0.1 * math.cos(2 * math.pi * q / 8), sy * (a - w * 0.5) + 0.1 * math.sin(2 * math.pi * q / 8), 0.06 - 0.02) for q in range(8)]
        rope_loop(mb, coil, r=0.02, closed=True, sides=4, side=UP)
    mb.fit((6.3, 6.3, 0.06), tol=0.05)
    return mb


def lantern(mb, c, size=0.2, hgt=0.3):
    """A hanging lantern: iron cap and base, four corner bars, green glass. c is the top of its ring."""
    iron = prop_rect("iron", 10.0)
    glow = (0.44, 0.44, 0.56, 0.56)
    s = size * 0.5
    z1 = c.z - 0.1
    z0 = z1 - hgt

    def box(lo, hi, rect, mat):
        x0, y0, za = lo
        x1, y1, zb = hi
        for pts, out in (([V3(x0, y0, za), V3(x1, y0, za), V3(x1, y0, zb), V3(x0, y0, zb)], V3(0, -1, 0)), ([V3(x1, y0, za), V3(x1, y1, za), V3(x1, y1, zb), V3(x1, y0, zb)], V3(1, 0, 0)),
                         ([V3(x1, y1, za), V3(x0, y1, za), V3(x0, y1, zb), V3(x1, y1, zb)], V3(0, 1, 0)), ([V3(x0, y1, za), V3(x0, y0, za), V3(x0, y0, zb), V3(x0, y1, zb)], V3(-1, 0, 0)),
                         ([V3(x0, y0, zb), V3(x1, y0, zb), V3(x1, y1, zb), V3(x0, y1, zb)], UP), ([V3(x0, y0, za), V3(x1, y0, za), V3(x1, y1, za), V3(x0, y1, za)], -UP)):
            mb.face(pts, quad_uv(rect), mat, out=out)

    box((c.x - s * 0.84, c.y - s * 0.84, z0), (c.x + s * 0.84, c.y + s * 0.84, z1), glow, "Glow")
    box((c.x - s * 1.1, c.y - s * 1.1, z0 - 0.035), (c.x + s * 1.1, c.y + s * 1.1, z0), iron, "Props")
    for sx in (-1, 1):
        for sy in (-1, 1):
            box((c.x + sx * s - 0.014, c.y + sy * s - 0.014, z0), (c.x + sx * s + 0.014, c.y + sy * s + 0.014, z1), iron, "Props")
    # pyramid cap and ring
    apex = V3(c.x, c.y, z1 + 0.09)
    base = [V3(c.x - s * 1.2, c.y - s * 1.2, z1), V3(c.x + s * 1.2, c.y - s * 1.2, z1), V3(c.x + s * 1.2, c.y + s * 1.2, z1), V3(c.x - s * 1.2, c.y + s * 1.2, z1)]
    for k in range(4):
        a, b = base[k], base[(k + 1) % 4]
        mb.face([a, b, apex], [(iron[0], iron[1]), (iron[2], iron[1]), ((iron[0] + iron[2]) * 0.5, iron[3])], "Props", out=((a + b) * 0.5 - V3(c.x, c.y, z1)) + UP * 0.1)
    mb.face(base, quad_uv(iron), "Props", out=-UP)
    tube(mb, [apex - UP * 0.01, V3(c.x, c.y, c.z + 0.02)], 0.012, "Props", (iron[1], iron[3]), sides=4, u0=iron[0], u_per_m=0.2)


def build_exit_beacon():
    """A farm-gate post against the wall with a crossarm and two hanging green lanterns. Back at y = 0."""
    mb = MB()
    yc = 0.2
    beam(mb, V3(0, yc, 0.0), V3(0, yc, 5.35), 0.3, 0.3, row=3, up=V3(0, 1, 0), caps=(False, False))
    # pointed top
    apex = V3(0, yc, 5.6)
    ring = [V3(-0.15, yc - 0.15, 5.35), V3(0.15, yc - 0.15, 5.35), V3(0.15, yc + 0.15, 5.35), V3(-0.15, yc + 0.15, 5.35)]
    eg = prop_rect("endgrain", 8.0)
    for k in range(4):
        a, b = ring[k], ring[(k + 1) % 4]
        mb.face([a, b, apex], [(eg[0], eg[1]), (eg[2], eg[1]), ((eg[0] + eg[2]) * 0.5, eg[3])], "Props", out=((a + b) * 0.5 - V3(0, yc, 5.35)) + UP * 0.2)
    beam(mb, V3(-0.5, yc, 4.72), V3(0.5, yc, 4.72), 0.16, 0.18, row=1, up=UP)
    for sx in (-1, 1):
        beam(mb, V3(sx * 0.15, yc, 3.95), V3(sx * 0.44, yc, 4.63), 0.1, 0.1, row=0, up=V3(0, 1, 0), caps=(False, False))
        rv = strip_uv(TX.PROPS, "rope", 6.0)
        tube(mb, [V3(sx * 0.36, yc, 4.64), V3(sx * 0.36, yc, 4.36)], 0.014, "Props", rv, sides=4, u_per_m=1.0 / 0.9)
        lantern(mb, V3(sx * 0.36, yc, 4.36), size=0.2, hgt=0.34)
    # rope lashing where the arm crosses the post, an iron band lower down
    for z in (4.6, 4.84):
        rope_loop(mb, [V3(-0.17, yc - 0.17, z), V3(0.17, yc - 0.17, z + 0.02), V3(0.17, yc + 0.17, z), V3(-0.17, yc + 0.17, z + 0.02)], r=0.022, closed=True, side=UP)
    iron = prop_rect("iron", 10.0)
    for z in (1.1, 3.2):
        e = 0.158
        for (xa, ya, xb, yb, out) in ((-e, yc - e, e, yc - e, V3(0, -1, 0)), (e, yc - e, e, yc + e, V3(1, 0, 0)), (e, yc + e, -e, yc + e, V3(0, 1, 0)), (-e, yc + e, -e, yc - e, V3(-1, 0, 0))):
            mb.face([V3(xa, ya, z), V3(xb, yb, z), V3(xb, yb, z + 0.09), V3(xa, ya, z + 0.09)], quad_uv(iron), "Props", out=out)
    # hinge pintles of the old gate
    for z in (1.9, 3.6):
        beam(mb, V3(0.15, yc, z), V3(0.3, yc, z), 0.05, 0.05, row=3, up=UP, mat="Props")
    rng = random.Random(6606)
    rv = strip_uv(TX.PROPS, "rope", 6.0)
    for k, (x, y, zt, L) in enumerate(((-0.24, yc + 0.07, 3.86, 0.5), (-0.34, yc, 3.74, 0.46), (-0.26, yc - 0.07, 3.6, 0.5))):
        tube(mb, [V3(-0.22 - 0.03 * k, yc, 4.12 + 0.07 * k), V3(x, y, zt + 0.02)], 0.011, "Props", rv, sides=4, u_per_m=1.0 / 0.9)
        cob(mb, rng, V3(x, y, zt), V3(rng.uniform(-0.08, 0.08), rng.uniform(-0.05, 0.05), -1.0), length=L, r=0.078, husks=3, n_out=V3(-0.5, 0.6, 0.3))
    for k, (x, y, r) in enumerate(((-0.2, 0.372, V3(1, 0, 0)), (0.22, 0.388, V3(1, 0, 0)), (-0.172, 0.2, V3(0, 1, 0)), (0.172, 0.2, V3(0, 1, 0)))):
        w = 0.5 if k < 2 else 0.37
        card(mb, V3(x, y, 0.23), r, UP, w, 0.46, cut_rect("tuft%d" % (k % 2)), V3(0, 1, 0) if k < 2 else V3(x, 0, 0), flip=k % 2 == 1, up_bias=0.3)
    for f in mb.faces:  # the husks and straw stay inside the beacon's slot
        for q in f[0]:
            q.x = min(max(q.x, -0.497), 0.497)
            q.y = min(max(q.y, 0.006), 0.394)
    return mb


# ---------------------------------------------------------------- hay bale and crate

def build_hay_bale():
    rng = random.Random(8808)
    mb = MB()
    R, half, seg = 1.085, 1.3, 28
    vh = strip_uv(TX.PROPS, "hay", 6.0)
    ys = [-half + 0.02, -half + 0.1, -0.87, -0.45, 0.0, 0.45, 0.87, half - 0.1, half - 0.02]
    rs = [R - 0.07, R - 0.01, R, R, R, R, R, R - 0.01, R - 0.07]
    wob = [[1.0 + 0.012 * math.sin(j * 1.7 + i * 2.3) + 0.008 * math.sin(j * 0.9 - i) for j in range(seg)] for i in range(len(ys))]
    P = [[V3(rs[i] * wob[i][j] * math.cos(2 * math.pi * j / seg), ys[i], 1.1 + rs[i] * wob[i][j] * math.sin(2 * math.pi * j / seg)) for j in range(seg)] for i in range(len(ys))]

    def uv(i, j):
        v = abs(ys[i]) / half
        return (j / seg, vh[0] + (vh[1] - vh[0]) * v)

    grid(mb, P, uv, "Props", wrap_j=True, out=lambda p: V3(p.x, 0, p.z - 1.1))
    # ends: a slightly dished spiral
    er = prop_rect("baleEnd", 6.0)
    for sy in (-1, 1):
        rim = P[0] if sy < 0 else P[-1]
        mid = [V3(p.x * 0.55, sy * (half - 0.0), 1.1 + (p.z - 1.1) * 0.55) for p in rim]
        ctr = V3(0, sy * (half - 0.035), 1.1)
        for j in range(seg):
            j2 = (j + 1) % seg

            def euv(p):
                return in_rect(er, 0.5 + 0.49 * sy * p.x / R, 0.5 + 0.49 * (p.z - 1.1) / R)

            mb.face([rim[j], rim[j2], mid[j2], mid[j]], [euv(rim[j]), euv(rim[j2]), euv(mid[j2]), euv(mid[j])], "Props", out=V3(0, sy, 0))
            mb.face([mid[j], mid[j2], ctr], [euv(mid[j]), euv(mid[j2]), euv(ctr)], "Props", out=V3(0, sy, 0))
    # twine
    rv = strip_uv(TX.PROPS, "rope", 6.0)
    for y in (-0.82, -0.02, 0.8):
        ring = [V3((R + 0.004) * math.cos(2 * math.pi * j / seg), y + 0.015 * math.sin(j * 0.7), 1.1 + (R + 0.004) * math.sin(2 * math.pi * j / seg)) for j in range(seg + 1)]
        tube(mb, ring, 0.014, "Props", rv, sides=3, u_per_m=1.0 / 0.9)
    # loose straw at the foot on both sides, where the round bale leaves the box free
    for sx in (-1, 1):
        for k in range(6):
            y = -1.05 + 0.42 * k + rng.uniform(-0.1, 0.1)
            x = sx * rng.uniform(0.62, 0.86)
            w = rng.uniform(0.4, 0.5)
            card(mb, V3(x, y, w * 0.5 - 0.01), V3(0.25 * sx, 1, 0), V3(sx * 0.35, 0, 1), w, w, cut_rect("tuft%d" % rng.randrange(2)), V3(sx, 0, 0.3), flip=rng.random() < 0.5)
        for k in range(3):
            litter(mb, rng, sx * rng.uniform(0.66, 0.72), -0.9 + 0.9 * k, 0.42, kinds=("litter1",), z=0.012)
    for p in (q for f in mb.faces for q in f[0]):
        if p.z < 0.0:
            p.z = 0.0
    mb.fit((2.2, 2.6, 2.2), tol=0.04)
    return mb


def build_cob_crate():
    rng = random.Random(9909)
    mb = MB()
    a, zt = 1.2, 1.2
    th = 0.05
    # corner posts
    for sx in (-1, 1):
        for sy in (-1, 1):
            beam(mb, V3(sx * (a - 0.08), sy * (a - 0.08), 0.0), V3(sx * (a - 0.08), sy * (a - 0.08), zt + 0.04), 0.16, 0.16, row=3, up=V3(0, 1, 0), caps=(False, True))
    # slats with gaps, a dark liner of cobs behind them
    kr = prop_rect("kernel", 6.0)
    for k, (n, t) in enumerate(((V3(1, 0, 0), V3(0, 1, 0)), (V3(0, 1, 0), V3(-1, 0, 0)), (V3(-1, 0, 0), V3(0, -1, 0)), (V3(0, -1, 0), V3(1, 0, 0)))):
        for q in range(4):
            z = 0.2 + 0.29 * q
            c0 = n * (a - th * 0.5 - 0.02) - t * (a - 0.04) + UP * z
            c1 = n * (a - th * 0.5 - 0.02) + t * (a - 0.04) + UP * z
            beam(mb, c0, c1, 0.235, th, row=(q + k) % 4, up=n, caps=(False, False), u0=0.11 * q + 0.23 * k)
        inner = a - th - 0.05
        pts = [n * inner - t * inner + UP * 0.05, n * inner + t * inner + UP * 0.05, n * inner + t * inner + UP * 1.03, n * inner - t * inner + UP * 1.03]
        mb.face(pts, [in_rect(kr, 0, 0), in_rect(kr, 1, 0), in_rect(kr, 1, 0.55), in_rect(kr, 0, 0.55)], "Props", out=n)
        # top rail
        beam(mb, n * (a - 0.06) - t * (a - 0.0) + UP * (zt - 0.02), n * (a - 0.06) + t * (a - 0.0) + UP * (zt - 0.02), 0.12, 0.07, row=k, up=UP, caps=(k % 2 == 0, k % 2 == 0))
    # the heap: a mound of cobs texture with modelled ears on it
    m = 7
    inner = a - 0.1

    def mound(x, y):
        fx, fy = x / inner, y / inner
        return 1.08 + 0.3 * (1.0 - fx * fx) * (1.0 - fy * fy) + 0.03 * math.sin(x * 5.1 + 1.0) * math.sin(y * 4.3)

    P = [[V3(-inner + 2 * inner * i / m, -inner + 2 * inner * j / m, mound(-inner + 2 * inner * i / m, -inner + 2 * inner * j / m)) for j in range(m + 1)] for i in range(m + 1)]
    grid(mb, P, lambda i, j: in_rect(kr, i / m, j / m), "Props", out=lambda p: UP)
    count = 0
    while count < 40:
        x, y = rng.uniform(-inner + 0.25, inner - 0.25), rng.uniform(-inner + 0.25, inner - 0.25)
        ang = rng.uniform(0, 6.28)
        L = rng.uniform(0.5, 0.6)
        d = V3(math.cos(ang), math.sin(ang), 0)
        p0, p1 = V3(x, y, 0) - d * (L * 0.5), V3(x, y, 0) + d * (L * 0.5)
        if max(abs(p1.x), abs(p1.y), abs(p0.x), abs(p0.y)) > inner - 0.08:
            continue
        z0, z1 = mound(p0.x, p0.y) + 0.07, mound(p1.x, p1.y) + 0.07
        lift = 0.07 if count % 5 == 0 else 0.0
        base = V3(p0.x, p0.y, z0 + lift)
        ax = V3(p1.x, p1.y, z1 + lift + (rng.uniform(0.0, 0.08) if lift else 0.0)) - base
        bare = count % 3 != 0
        cob(mb, rng, base, ax, length=L, r=rng.uniform(0.082, 0.095), sides=6, cell="kernel" if bare else "cob", husks=0 if bare else 2, n_out=UP)
        count += 1
    for k in range(8):
        ang = 2 * math.pi * k / 8 + rng.uniform(-0.2, 0.2)
        rr = rng.uniform(0.3, 0.85)
        x, y = rr * math.cos(ang), rr * math.sin(ang)
        card(mb, V3(x, y, mound(x, y) + 0.12), V3(-math.sin(ang), math.cos(ang), 0), V3(math.cos(ang) * 0.6, math.sin(ang) * 0.6, 0.8), 0.34, 0.36, cut_rect("husk%d" % (k % 2)),
             V3(math.cos(ang), math.sin(ang), 0.6))
    mb.fit((2.4, 2.4, 1.64), tol=0.1)
    return mb


# ---------------------------------------------------------------- crop circles

def ribbon(mb, path, width, hgt=0.085, closed=False, u_scale=None, taper=None, edge_z=0.012, vflip=False):
    """A band of flattened corn along a plan path: crowned across (edge - crest - edge), the 'flat' strip running along it."""
    v0, v1 = strip_uv(TX.PROPS, "flat", 4.0)
    if vflip:
        v0, v1 = v1, v0
    n = len(path)
    cum = [0.0]
    for i in range(1, n):
        cum.append(cum[-1] + (path[i] - path[i - 1]).length)
    total = cum[-1] + ((path[0] - path[-1]).length if closed else 0.0)
    periods = max(1, round(total / 7.0))
    us = (periods / total) if u_scale is None else u_scale
    rows = []
    cnt = n + 1 if closed else n
    for k in range(cnt):
        i = k % n
        a = path[(i - 1) % n] if (closed or i > 0) else path[i]
        b = path[(i + 1) % n] if (closed or i < n - 1) else path[i]
        t = (b - a)
        t = V3(t.x, t.y, 0).normalized()
        sd = V3(-t.y, t.x, 0.0)
        s = cum[i] if k < n else total
        w = width * (taper(s / total) if taper else 1.0)
        hh = hgt * (min(1.0, w / (width * 0.6)) if taper else 1.0)
        c = path[i]
        rows.append(([c - sd * (w * 0.5) + UP * edge_z, c - sd * (w * 0.2) + UP * hh, c + sd * (w * 0.2) + UP * hh, c + sd * (w * 0.5) + UP * edge_z], s * us))
    vs = [v0, lerp(v0, v1, 0.3), lerp(v0, v1, 0.7), v1]
    for k in range(len(rows) - 1):
        (pa, ua), (pb, ub) = rows[k], rows[k + 1]
        for j in range(3):
            mb.face([pa[j], pb[j], pb[j + 1], pa[j + 1]], [(ua, vs[j]), (ub, vs[j]), (ub, vs[j + 1]), (ua, vs[j + 1])], "Props",
                    [UP if j == 1 else (UP * 0.9 + V3(pa[0].x - pa[3].x, pa[0].y - pa[3].y, 0).normalized() * (0.45 if j == 0 else -0.45)).normalized()] * 4)
    return total


def swirl_disc(mb, c, R, hgt=0.1, rings=3, seg=20, turn=1.0):
    """A flattened round: the 'flat' strip wound round the middle, crowned."""
    v0, v1 = strip_uv(TX.PROPS, "flat", 4.0)
    vm = (v0 + v1) * 0.5
    periods = max(1, round(2 * math.pi * R * 0.6 / 7.0 * 2) / 2)
    rr = [R * (k / rings) for k in range(rings + 1)]
    for k in range(rings):
        r0, r1 = rr[k], rr[k + 1]
        z0 = 0.012 + (hgt - 0.012) * (1.0 - (r0 / R) ** 2)
        z1 = 0.012 + (hgt - 0.012) * (1.0 - (r1 / R) ** 2)
        for j in range(seg):
            a0, a1 = 2 * math.pi * j / seg, 2 * math.pi * (j + 1) / seg
            sw0, sw1 = turn * (1.0 - r0 / R) * 0.9, turn * (1.0 - r1 / R) * 0.9
            pts = [c + V3(r0 * math.cos(a0 + sw0), r0 * math.sin(a0 + sw0), z0), c + V3(r1 * math.cos(a0 + sw1), r1 * math.sin(a0 + sw1), z1),
                   c + V3(r1 * math.cos(a1 + sw1), r1 * math.sin(a1 + sw1), z1), c + V3(r0 * math.cos(a1 + sw0), r0 * math.sin(a1 + sw0), z0)]
            ua, ub = periods * j / seg, periods * (j + 1) / seg
            va, vb = lerp(vm, v1, r0 / R), lerp(vm, v1, r1 / R)
            nr = [(UP + V3(p.x - c.x, p.y - c.y, 0) * (0.35 / R)).normalized() for p in pts]
            if r0 < 1e-6:
                mb.face([pts[0], pts[1], pts[2]], [((ua + ub) * 0.5, va), (ua, vb), (ub, vb)], "Props", [UP, nr[1], nr[2]])
            else:
                mb.face(pts, [(ua, va), (ua, vb), (ub, vb), (ub, va)], "Props", nr)


def circle_path(c, r, seg, a0=0.0, a1=2 * math.pi):
    full = abs(a1 - a0) >= 2 * math.pi - 1e-6
    cnt = seg if full else seg + 1
    return [c + V3(r * math.cos(a0 + (a1 - a0) * k / seg), r * math.sin(a0 + (a1 - a0) * k / seg), 0) for k in range(cnt)]


def fringe(mb, rng, path, width, every=1.6, closed=True):
    """Trampled litter and a few standing tufts along a band's edges, to break its outline."""
    n = len(path)
    acc = 0.0
    for i in range(n if closed else n - 1):
        a, b = path[i], path[(i + 1) % n]
        acc += (b - a).length
        if acc < every:
            continue
        acc = 0.0
        t = (b - a).normalized()
        sd = V3(-t.y, t.x, 0)
        side = rng.choice((-1, 1))
        p = a + sd * (side * width * 0.5)
        sz = rng.uniform(0.8, 1.1)
        decal(mb, p.x, p.y, sz, sz * 448.0 / 512.0, math.atan2(t.y, t.x) + rng.uniform(-0.4, 0.4), cut_rect(rng.choice(("litter2", "litter0", "litter2", "litter1")), 4.0),
              z=rng.uniform(0.016, 0.03))


def clamp_disc(mb, R=9.8, zmax=0.12):
    for f in mb.faces:
        for p in f[0]:
            r = math.hypot(p.x, p.y)
            if r > R:
                p.x *= R / r
                p.y *= R / r
            p.z = min(max(p.z, 0.0), zmax)


def build_crop_circle(variant):
    rng = random.Random(1212 + variant)
    mb = MB()
    o = V3(0, 0, 0)
    if variant == 0:
        # rings: a swirled heart, two rings, four satellites on the gap between them and a thin outer ring
        swirl_disc(mb, o, 2.3, hgt=0.12, rings=3, seg=22, turn=1.4)
        for r, w, seg in ((4.35, 1.35, 40), (7.6, 1.5, 64)):
            p = circle_path(o, r, seg)
            ribbon(mb, p, w, hgt=0.085, closed=True)
            fringe(mb, rng, p, w, every=2.2)
        for k in range(4):
            a = math.pi / 4 + k * math.pi / 2
            c = V3(5.95 * math.cos(a), 5.95 * math.sin(a), 0)
            swirl_disc(mb, c, 0.82, hgt=0.09, rings=2, seg=12, turn=-1.2)
        p = circle_path(o, 9.47, 80)
        ribbon(mb, p, 0.66, hgt=0.06, closed=True)
        # four spokes from the heart to the inner ring
        for k in range(4):
            a = k * math.pi / 2
            ribbon(mb, [V3(r * math.cos(a), r * math.sin(a), 0) for r in (2.2, 2.9, 3.75)], 0.55, hgt=0.06)
    else:
        # a three-armed spiral: arms swelling outward, each ending in a round, with beads strung along the outside
        swirl_disc(mb, o, 1.7, hgt=0.12, rings=3, seg=20, turn=-1.6)
        for k in range(3):
            a0 = k * 2 * math.pi / 3
            path = []
            for q in range(33):
                f = q / 32.0
                ang = a0 + f * math.radians(250)
                r = 1.5 + 5.6 * f ** 0.9
                path.append(V3(r * math.cos(ang), r * math.sin(ang), 0))
            ribbon(mb, path, 1.5, hgt=0.085, taper=lambda s: 0.42 + 0.58 * math.sin(min(s * 1.25, 1.0) * math.pi / 2))
            fringe(mb, rng, path, 1.3, every=2.4, closed=False)
            end = path[-1]
            swirl_disc(mb, end * (8.3 / end.length), 1.45, hgt=0.1, rings=3, seg=18, turn=1.3)
            for q in range(3):
                ang = a0 + math.radians(250 + 40 + 24 * q)
                rr = 8.75 + 0.2 * q
                swirl_disc(mb, V3(rr * math.cos(ang), rr * math.sin(ang), 0), 0.62 - 0.12 * q, hgt=0.07, rings=2, seg=10, turn=1.0)
        # the outer ring is broken into dashes
        for k in range(8):
            seg_path = circle_path(o, 9.55, 8, a0=(k - 0.5) * math.pi / 4 + 0.08, a1=(k + 0.5) * math.pi / 4 - 0.08)
            ribbon(mb, seg_path, 0.5, hgt=0.05)
    # standing stubble tufts scattered between the bands
    for k in range(26):
        ang, r = rng.uniform(0, 6.28), rng.uniform(1.0, 9.2)
        w = rng.uniform(0.3, 0.42)
        a2 = rng.uniform(0, 3.14)
        c = V3(r * math.cos(ang), r * math.sin(ang), 0.045)
        card(mb, c, V3(math.cos(a2), math.sin(a2), 0), V3(0, 0, 1), w * 1.6, 0.11, (cut_rect("tuft0")[0], cut_rect("tuft0")[1], cut_rect("tuft0")[2], lerp(cut_rect("tuft0")[1], cut_rect("tuft0")[3], 0.42)), UP)
    clamp_disc(mb)
    mb.fit((19.6, 19.6, 0.12), tol=0.2)
    return mb


# ---------------------------------------------------------------- scarecrow

def cloth_tube(mb, pts, radii, cell, sides=8, squash=1.0, side=None, tile=(1.0, 1.0), sag=None):
    rc = prop_rect(cell, 3.0)
    pts = [Vector(p) for p in pts]
    fr = frames(pts, side)
    P = []
    for (t, s, b), p, r in zip(fr, pts, radii):
        rx, ry = (r if not hasattr(r, "__len__") else r[0]), (r * squash if not hasattr(r, "__len__") else r[1])
        P.append([p + s * (rx * math.cos(2 * math.pi * j / sides)) + b * (ry * math.sin(2 * math.pi * j / sides)) for j in range(sides)])
    n = len(pts)

    def tri(x):
        x = x % 2.0
        return x if x <= 1.0 else 2.0 - x

    def uv(i, j):
        return in_rect(rc, tri(tile[0] * j / sides * 2.0), tri(tile[1] * i / (n - 1)))

    def outward(p):
        k = min(range(n), key=lambda q: (pts[q] - p).length_squared)
        return p - pts[k]

    grid(mb, P, uv, "Props", wrap_j=True, out=outward)
    return P


def straw_burst(mb, rng, c, axis, n_out, count=3, size=0.6):
    axis = Vector(axis).normalized()
    for k in range(count):
        ang = math.pi * k / count + rng.uniform(-0.2, 0.2)
        b = axis.orthogonal().normalized()
        r = (b * math.cos(ang) + axis.cross(b) * math.sin(ang)).normalized()
        card(mb, c + axis * (size * 0.5 - 0.06), r, axis, size * 0.9, size, cut_rect("tuft%d" % (k % 2)), n_out, flip=rng.random() < 0.5, up_bias=0.3)


def build_scarecrow(blue):
    rng = random.Random(1313)
    mb = MB()
    shirt = "denim" if blue else "check"
    sleeve = "checkBlue" if blue else "check"
    legs = "denim" if blue else "burlap"
    band = "checkBlue" if blue else "check"
    pv = strip_uv(TX.PROPS, "post", 6.0)
    eg = prop_rect("endgrain", 8.0)
    # the stake and the crossbar
    tube(mb, [V3(0, 0, 0), V3(0, 0, 2.6), V3(0, 0, 5.3)], [0.15, 0.135, 0.12], "Props", pv, sides=8, side=V3(1, 0, 0))
    zc = 4.38
    tube(mb, [V3(-2.7, 0, zc - 0.05), V3(-1.4, 0, zc), V3(0, 0, zc + 0.02), V3(1.4, 0, zc), V3(2.7, 0, zc - 0.05)], [0.07, 0.078, 0.085, 0.078, 0.07], "Props", pv, sides=6,
         side=V3(0, 1, 0), cap0=eg, cap1=eg)
    # stuffed torso: a sack hanging from the bar
    tor = [(2.72, 0.5, 0.33), (2.9, 0.66, 0.42), (3.4, 0.74, 0.46), (3.95, 0.76, 0.44), (4.35, 0.72, 0.4), (4.6, 0.5, 0.32), (4.72, 0.24, 0.2), (4.75, 0.08, 0.08)]
    cloth_tube(mb, [V3(0, 0.02, z) for z, _, _ in tor], [(rx, ry) for _, rx, ry in tor], shirt, sides=12, side=V3(1, 0, 0), tile=(2.0, 2.0))
    # sleeves along the bar, sagging under it, straw bursting from the cuffs
    for sx in (-1, 1):
        pts = [V3(sx * 0.28, 0, zc + 0.02), V3(sx * 0.55, 0, zc + 0.02), V3(sx * 1.0, 0, zc - 0.06), V3(sx * 1.5, 0, zc - 0.1), V3(sx * 2.0, 0, zc - 0.08), V3(sx * 2.28, 0, zc - 0.04),
               V3(sx * 2.3, 0, zc - 0.04)]
        cloth_tube(mb, pts, [(0.16, 0.14), (0.34, 0.3), (0.3, 0.27), (0.27, 0.24), (0.25, 0.22), (0.21, 0.19), (0.075, 0.075)], sleeve, sides=8, side=V3(0, 0, 1), tile=(1.0, 2.0))
        straw_burst(mb, rng, V3(sx * 2.24, 0, zc - 0.04), V3(sx, 0, -0.08), V3(sx * 0.3, 0.4, 0.6), count=3, size=0.5)
    # trouser legs, ragged ends with straw
    for sx in (-1, 1):
        pts = [V3(sx * 0.2, 0.02, 3.0), V3(sx * 0.3, 0.02, 2.6), V3(sx * 0.33, 0.04, 2.1), V3(sx * 0.34, 0.03, 1.72), V3(sx * 0.34, 0.03, 1.7)]
        cloth_tube(mb, pts, [(0.3, 0.3), (0.29, 0.28), (0.27, 0.26), (0.25, 0.24), (0.04, 0.04)], legs, sides=8, side=V3(1, 0, 0), tile=(1.0, 2.0))
        straw_burst(mb, rng, V3(sx * 0.34, 0.03, 1.76), V3(0, 0, -1), V3(sx * 0.4, 0.5, 0.2), count=3, size=0.46)
    # hips
    cloth_tube(mb, [V3(0, 0.02, 2.62), V3(0, 0.02, 2.82), V3(0, 0.02, 3.02)], [(0.5, 0.31), (0.56, 0.38), (0.5, 0.33)], legs, sides=12, side=V3(1, 0, 0), tile=(2.0, 1.0))
    # rope belt and neck tie
    rope_loop(mb, [V3(0.55 * math.cos(2 * math.pi * j / 12), 0.02 + 0.37 * math.sin(2 * math.pi * j / 12), 2.98 + 0.02 * math.sin(j * 2.1)) for j in range(12)], r=0.04, closed=True, side=UP)
    rope_loop(mb, [V3(0.26 * math.cos(2 * math.pi * j / 10), 0.02 + 0.22 * math.sin(2 * math.pi * j / 10), 4.69) for j in range(10)], r=0.035, closed=True, side=UP)
    straw_burst(mb, rng, V3(0, 0.02, 4.62), V3(0, 0.25, 1), V3(0, 1, 0.3), count=3, size=0.42)
    # head: a burlap sack with a stitched face toward +Y
    fr = prop_rect("face", 3.0)
    hz, hr = 5.3, 0.47
    prof = [(0.14, hz - 0.66), (0.2, hz - 0.5), (0.36, hz - 0.36), (0.455, hz - 0.14), (hr, hz + 0.06), (0.43, hz + 0.26), (0.3, hz + 0.4), (0.1, hz + 0.47)]

    segs = 14
    for i in range(len(prof) - 1):
        for j in range(segs):
            # explicit seam at the back of the head (a = 0.75)
            a0, a1 = (j / segs + 0.75) % 1.0, (j / segs + 0.75) % 1.0 + 1.0 / segs
            ring = []
            for (r, z), (ua, ub) in ((prof[i], (j / segs, (j + 1) / segs)), (prof[i + 1], (j / segs, (j + 1) / segs))):
                ring.append([(V3(r * math.cos(2 * math.pi * a), r * math.sin(2 * math.pi * a), z), V3(math.cos(2 * math.pi * a), math.sin(2 * math.pi * a), 0)) for a in (a0, a1)])
            vz0, vz1 = max((prof[i][1] - (hz - 0.5)) / 0.97, 0.0), max((prof[i + 1][1] - (hz - 0.5)) / 0.97, 0.0)
            u_a, u_b = j / segs, (j + 1) / segs
            dz = prof[i + 1][1] - prof[i][1]
            dr = prof[i + 1][0] - prof[i][0]
            tilt = -dr / math.hypot(dr, dz)
            pts = [ring[0][0][0], ring[0][1][0], ring[1][1][0], ring[1][0][0]]
            nr = [(ring[0][0][1] + UP * tilt).normalized(), (ring[0][1][1] + UP * tilt).normalized(), (ring[1][1][1] + UP * tilt).normalized(), (ring[1][0][1] + UP * tilt).normalized()]
            mb.face(pts, [in_rect(fr, u_a, vz0), in_rect(fr, u_b, vz0), in_rect(fr, u_b, vz1), in_rect(fr, u_a, vz1)], "Props", nr)
    # straw hair under the hat
    for k in range(7):
        ang = math.radians(200 + 23 * k + rng.uniform(-6, 6)) if k < 7 else 0
        d = V3(math.cos(ang), math.sin(ang), 0)
        card(mb, V3(0, 0, hz + 0.18) + d * 0.5 - UP * 0.18, V3(-d.y, d.x, 0), (d * 0.5 - UP).normalized(), 0.5, 0.5, cut_rect("tuft%d" % (k % 2)), d, up_bias=0.3)
    # straw hat: a wavy brim and a dented crown; the brim also seen from below
    hr_ = prop_rect("hat", 3.0)
    hz0 = hz + 0.3
    seg = 18
    brim_r, crown_r = 1.0, 0.5

    def wave(a):
        return 0.07 * math.sin(a * 2 + 0.6) + 0.035 * math.sin(a * 5 + 1.0)

    rings = []
    for r, z, k in ((brim_r, 0.0, 1.0), (0.78, -0.03, 0.8), (crown_r + 0.03, 0.02, 0.2), (crown_r, 0.1, 0.0), (crown_r - 0.04, 0.42, 0.0), (crown_r - 0.14, 0.56, 0.0), (0.0, 0.6, 0.0)):
        rings.append([V3(r * math.cos(2 * math.pi * j / seg), r * math.sin(2 * math.pi * j / seg), hz0 + z + k * wave(2 * math.pi * j / seg)) for j in range(seg)])
    vrow = [0.0, 0.2, 0.42, 0.5, 0.75, 0.9, 1.0]
    urow = [0.0, 0.2, 0.42, 0.3]

    def hat_uv2(i, j):
        u = j / seg * 2.0
        u = u if u <= 1.0 else 2.0 - u
        return in_rect(hr_, u, vrow[i])

    grid(mb, rings, hat_uv2, "Props", wrap_j=True, out=lambda p: UP + V3(p.x, p.y, 0) * (1.2 if p.z > hz0 + 0.08 else 0.1), tri=True)
    under = [[q.copy() for q in rings[0]], [q - UP * 0.014 for q in rings[1]], [q - UP * 0.012 for q in rings[2]],
             [V3(q.x * 0.6, q.y * 0.6, q.z - 0.012) for q in rings[2]]]
    grid(mb, under, lambda i, j: (hat_uv2(0, j)[0], in_rect(hr_, 0.0, urow[i])[1]), "Props", wrap_j=True, out=lambda p: -UP, tri=True)
    # hat band
    br = prop_rect(band, 3.0)
    P = [[V3((crown_r + e) * math.cos(2 * math.pi * j / seg), (crown_r + e) * math.sin(2 * math.pi * j / seg), hz0 + z) for j in range(seg)] for z, e in ((0.1, 0.012), (0.24, -0.019))]
    grid(mb, P, lambda i, j: in_rect(br, (j / seg * 4.0) % 2.0 if (j / seg * 4.0) % 2.0 <= 1.0 else 2.0 - (j / seg * 4.0) % 2.0, 0.1 + 0.25 * i), "Props", wrap_j=True, out=lambda p: V3(p.x, p.y, 0))
    # patches sewn on
    pr = prop_rect("patch", 2.0)
    pb = prop_rect("checkBlue" if not blue else "patch", 2.0)
    for (cx, cz, w, h, rot, rect, yy, rx, ry) in ((0.3, 3.55, 0.36, 0.4, 0.2, pr, 1, 0.75, 0.46), (-0.34, 4.05, 0.3, 0.3, -0.3, pb if blue else pr, 1, 0.76, 0.44), (-0.1, 3.3, 0.28, 0.34, 0.1, pr, -1, 0.74, 0.46)):
        # on the torso's front (or back): follow its ellipse
        pts = []
        for du, dv in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
            x = cx + (du * w * 0.5) * math.cos(rot) - (dv * h * 0.5) * math.sin(rot)
            z = cz + (du * w * 0.5) * math.sin(rot) + (dv * h * 0.5) * math.cos(rot)
            y = 0.02 + yy * (ry * math.sqrt(max(1.0 - (x / rx) ** 2, 0.0)) + 0.012)
            pts.append(V3(x, y, z))
        mb.face(pts, quad_uv(rect), "Props", out=V3(0, yy, 0))
    for sx, cz in ((1, 2.3), (-1, 2.05)):
        pts = []
        for du, dv in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
            x = sx * 0.33 + du * 0.13
            z = cz + dv * 0.15
            pts.append(V3(x, 0.04 + math.sqrt(max(0.27 ** 2 - (x - sx * 0.33) ** 2, 0.0)) + 0.012, z))
        mb.face(pts, quad_uv(pr), "Props", out=V3(0, 1, 0))
    mb.fit((5.4, 2.0, 6.2), tol=0.06)
    return mb


# ---------------------------------------------------------------- crow

def build_crow():
    """The body, flying toward +Y; the pivot is the middle of its box."""
    mb = MB()
    fr = prop_rect("feather", 3.0)
    bk = prop_rect("beak", 6.0)
    # y, half width, half height, z of the section's centre
    sec = [(-0.42, 0.05, 0.035, 0.03), (-0.32, 0.105, 0.085, 0.01), (-0.15, 0.165, 0.15, -0.02), (0.05, 0.19, 0.175, -0.03), (0.22, 0.165, 0.15, -0.01),
           (0.36, 0.105, 0.105, 0.045), (0.46, 0.1, 0.1, 0.085), (0.54, 0.105, 0.105, 0.1), (0.615, 0.075, 0.08, 0.095), (0.645, 0.045, 0.05, 0.085)]
    seg = 10
    P = [[V3(w * math.cos(2 * math.pi * j / seg), y, zc + h * math.sin(2 * math.pi * j / seg) * (1.0 if math.sin(2 * math.pi * j / seg) > 0 else 0.8)) for j in range(seg)] for y, w, h, zc in sec]

    def uv(i, j):
        u = j / seg * 2.0
        u = u if u <= 1.0 else 2.0 - u
        return in_rect(fr, u, 0.08 + 0.84 * (sec[i][0] + 0.42) / 1.07)

    grid(mb, P, uv, "Props", wrap_j=True, out=lambda p: V3(p.x, 0, p.z - 0.02) + V3(0, (p.y - 0.1) * 0.25, 0))
    # tail: a flat fan of feathers, top and underside
    for sgn in (1, -1):
        root_y, tip_y = -0.3, -0.85
        cols = 5
        puff = [(0.008 if sgn > 0 else -0.004) * math.sin(math.pi * k / (cols - 1)) for k in range(cols)]
        row0 = [V3(0.09 * (k / (cols - 1) * 2 - 1), root_y, 0.03 + puff[k]) for k in range(cols)]
        row1 = [V3(0.2 * (k / (cols - 1) * 2 - 1), tip_y + 0.09 * abs(k / (cols - 1) * 2 - 1) ** 1.5, 0.0 - 0.015 * abs(k / (cols - 1) * 2 - 1)) for k in range(cols)]
        rowm = [row0[k].lerp(row1[k], 0.6) + UP * (puff[k] * 0.4) for k in range(cols)]
        grid(mb, [row0, rowm, row1], lambda i, j: in_rect(fr, j / (cols - 1), 0.9 - (0.0, 0.48, 0.8)[i]), "Props", out=lambda p: UP * sgn)
    # beak
    tip = V3(0, 0.85, 0.055)
    ring = P[-1]
    for j in range(seg):
        a, b = ring[j], ring[(j + 1) % seg]
        mb.face([a, b, tip], [in_rect(bk, j / seg, 0.1), in_rect(bk, (j + 1) / seg, 0.1), in_rect(bk, (j + 0.5) / seg, 0.9)], "Props",
                [V3(a.x, 0.02, a.z - 0.085), V3(b.x, 0.02, b.z - 0.085), V3((a.x + b.x) * 0.5, 0.05, (a.z + b.z) * 0.5 - 0.085)])
    # tail end cap of the body
    c0 = V3(0, -0.44, 0.03)
    for j in range(seg):
        a, b = P[0][j], P[0][(j + 1) % seg]
        mb.face([a, b, c0], [uv(0, j), uv(0, j + 1), uv(0, j)], "Props", out=V3(0, -1, 0))
    # eyes: small glossy beads
    for sx in (-1, 1):
        c = V3(sx * 0.088, 0.565, 0.125)
        pts = [c + V3(0, -0.02, -0.02), c + V3(0, 0.02, -0.02), c + V3(0, 0.02, 0.02), c + V3(0, -0.02, 0.02)]
        mb.face(pts, quad_uv((bk[0], bk[1], bk[2], lerp(bk[1], bk[3], 0.15))), "Props", out=V3(sx, 0, 0.2))
    # legs tucked back under the belly
    for sx in (-1, 1):
        tube(mb, [V3(sx * 0.07, -0.02, -0.18), V3(sx * 0.075, -0.2, -0.215), V3(sx * 0.08, -0.36, -0.225)], [0.02, 0.016, 0.012], "Props", (bk[1], lerp(bk[1], bk[3], 0.5)), sides=4,
             u0=bk[0], u_per_m=(bk[2] - bk[0]) / 0.4)
    mb.fit((0.44, 1.7, 0.48), pivot="centre", tol=0.25)
    return mb


def build_crow_wing():
    """Both wings as one mesh, a shallow V; the code squashes Z to flap them."""
    mb = MB()
    fr = prop_rect("feather", 3.0)
    span = 1.2
    # stations along one wing: x, leading y, trailing y
    st = [(0.0, 0.2, -0.26), (0.12, 0.25, -0.3), (0.3, 0.3, -0.33), (0.5, 0.345, -0.345), (0.68, 0.33, -0.34), (0.82, 0.26, -0.31)]

    def zof(x):
        return 0.03 + 0.42 * (abs(x) / span) ** 1.25

    for sx in (-1, 1):
        for sgn in (1, -1):
            rows = []
            for k, (x, yl, yt) in enumerate(st):
                scallop = 0.02 * (1 if k % 2 else -1)
                thick = 0.022 * (1.0 - 0.6 * x / span)
                row = []
                for q, f in enumerate((0.0, 0.3, 0.7, 1.0)):
                    y = lerp(yl, yt + scallop, f)
                    camber = math.sin(f * math.pi) * thick * (1.0 if sgn > 0 else -0.25)
                    row.append(V3(sx * x, y, zof(x) + camber - 0.03 * f))
                rows.append(row)
            grid(mb, rows, lambda i, j: in_rect(fr, st[i][0] / 0.82, 1.0 - (0.0, 0.3, 0.7, 1.0)[j] * 0.9), "Props",
                 out=lambda p, sgn=sgn: UP * sgn)
        # primaries: five fingers fanning from the hand
        hx, hy = 0.8, 0.02
        for k in range(5):
            ang = math.radians(8 + 21 * k)  # from pointing out along the span, sweeping back
            L = (0.4, 0.4, 0.38, 0.35, 0.33)[k]
            d = V3(math.cos(ang), -math.sin(ang), 0)
            root = V3(hx - 0.02 * k, 0.2 - 0.12 * k, 0)
            tipp = root + d * L
            if tipp.x > span:
                tipp = root + d * (L * (span - root.x) / (tipp.x - root.x))
            if k == 0:
                tipp = V3(span, tipp.y, 0)
            w = 0.07
            sd = V3(d.y, -d.x, 0)
            pts = [root + sd * w, root - sd * w, tipp - sd * (w * 0.55), tipp + sd * (w * 0.55)]
            pts = [V3(sx * p.x, p.y, zof(p.x) + (0.02 if q >= 2 else 0.0)) for q, p in enumerate(pts)]
            ua, ub, um = 0.1 + 0.16 * k, 0.2 + 0.16 * k, 0.15 + 0.16 * k
            # a thin wedge, built from triangles so both skins split the same way: a ridge on top, a flat skin below
            b0, b1 = (pts[0] + pts[1]) * 0.5, (pts[2] + pts[3]) * 0.5
            m0, m1 = b0 + UP * 0.008, b1 + UP * 0.005
            uv = {0: in_rect(fr, ua, 0.95), 1: in_rect(fr, ub, 0.95), 2: in_rect(fr, ub, 0.4), 3: in_rect(fr, ua, 0.4), "r": in_rect(fr, um, 0.95), "t": in_rect(fr, um, 0.4)}
            for (ka, kb, kc) in ((0, "r", "t"), (0, "t", 3), ("r", 1, 2), ("r", 2, "t")):
                for mid, out in (((m0, m1), UP), ((b0, b1), -UP)):
                    at = {0: pts[0], 1: pts[1], 2: pts[2], 3: pts[3], "r": mid[0], "t": mid[1]}
                    mb.face([at[ka], at[kb], at[kc]], [uv[ka], uv[kb], uv[kc]], "Props", out=out)
            dm = V3(sx * d.x, d.y, 0)
            mb.face([pts[0], pts[1], m0], [uv[0], uv[1], uv["r"]], "Props", out=-dm)
            mb.face([pts[3], pts[2], m1], [uv[3], uv[2], uv["t"]], "Props", out=dm)
    lo, hi = mb.bounds()
    for f in mb.faces:
        for p in f[0]:
            p.z -= lo[2]
    lo, hi = mb.bounds()
    c = [(lo[i] + hi[i]) * 0.5 for i in range(2)]
    sc = (2.4 / (hi[0] - lo[0]), 0.73 / (hi[1] - lo[1]), 0.53 / hi[2])
    assert max(abs(v - 1) for v in sc) < 0.3, sc
    other = MB()
    other.faces, mb.faces = mb.faces, []
    mb.merge(other, Matrix.Diagonal((sc[0], sc[1], sc[2], 1.0)) @ Matrix.Translation((-c[0], -c[1], 0.0)))
    return mb


BUILDERS = {
    "WallA": lambda: build_wall("A"), "WallB": lambda: build_wall("B"), "WallC": lambda: build_wall("C"), "WallBroken": build_wall_broken,
    "NodeEnd": lambda: build_node({"-Y"}, 11, ragged=True), "NodeStraight": lambda: build_node({"-Y", "+Y"}, 12),
    "NodeCorner": lambda: build_node({"-Y", "+X"}, 13), "NodeTee": lambda: build_node({"-Y", "+Y", "+X"}, 14),
    "NodeCross": lambda: build_node({"-Y", "+Y", "+X", "-X"}, 15),
    "FloorA": lambda: build_floor(0), "FloorB": lambda: build_floor(1), "Rim": build_rim, "RimCorner": build_rim_corner,
    "ExitFloor": build_exit_floor, "ExitBeacon": build_exit_beacon, "HayBale": build_hay_bale, "CobCrate": build_cob_crate,
    "CropCircleA": lambda: build_crop_circle(0), "CropCircleB": lambda: build_crop_circle(1),
    "Scarecrow": lambda: build_scarecrow(False), "ScarecrowBlue": lambda: build_scarecrow(True), "Crow": build_crow, "CrowWing": build_crow_wing,
}

MATERIALS = [
    {"slot": "MZ_CRN_Corn", "tex": "Corn", "ms": None, "metallic": 0.0, "smoothness": 0.1, "alphaClip": False, "emission": [0, 0, 0], "emissionIntensity": 0.0, "shader": "Lit"},
    {"slot": "MZ_CRN_Corn_Cut", "tex": "Corn_Cut", "ms": None, "metallic": 0.0, "smoothness": 0.16, "alphaClip": True, "emission": [0, 0, 0], "emissionIntensity": 0.0, "shader": "Lit"},
    {"slot": "MZ_CRN_Dirt", "tex": "Dirt", "ms": None, "metallic": 0.0, "smoothness": 0.08, "alphaClip": False, "emission": [0, 0, 0], "emissionIntensity": 0.0, "shader": "Lit"},
    {"slot": "MZ_CRN_Props", "tex": "Props", "ms": None, "metallic": 0.0, "smoothness": 0.5, "alphaClip": False, "emission": [0, 0, 0], "emissionIntensity": 0.0, "shader": "Lit"},
    {"slot": "MZ_CRN_Exit_Glow", "tex": "Exit_Glow", "ms": None, "metallic": 0.0, "smoothness": 0.4, "alphaClip": False, "emission": [0.3, 0.95, 0.4], "emissionIntensity": 2.6, "shader": "Lit"},
]
SHORT = {"Corn": "MZ_CRN_Corn", "Cut": "MZ_CRN_Corn_Cut", "Dirt": "MZ_CRN_Dirt", "Props": "MZ_CRN_Props", "Glow": "MZ_CRN_Exit_Glow"}
# clean paint (docs/ART_DIRECTION.md): colour maps only, no normal or metallic/smoothness maps
HAS_NORMAL = set()


def make_material(info):
    mat = bpy.data.materials.new(info["slot"])
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(os.path.join(TEX_DIR, "T_MZ_CRN_%s_BaseColor.png" % info["tex"]), check_existing=True)
    tex.location = (-500, 300)
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 1.0 - info["smoothness"]
    bsdf.inputs["Metallic"].default_value = info["metallic"]
    if info["tex"] in HAS_NORMAL:
        ntex = nt.nodes.new("ShaderNodeTexImage")
        ntex.image = bpy.data.images.load(os.path.join(TEX_DIR, "T_MZ_CRN_%s_Normal.png" % info["tex"]), check_existing=True)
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
    count = len(mesh.loops)
    bad = mesh.validate(verbose=False)
    if bad or len(mesh.loops) != count:
        print("  validate changed", name, flush=True)
        mesh.update()
    else:
        mesh.normals_split_custom_set(nrm)
        mesh.update()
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


def check(name, vs):
    """Envelope rules of the spec, on the piece's vertices."""
    out = []
    if "debug" in sys.argv:
        hi = [v for v in vs if v.z > 0.0205] or vs
        print("   above the skirt: x %.3f..%.3f  y %.3f..%.3f   all: x %.3f..%.3f y %.3f..%.3f z %.3f..%.3f" % (
            min(v.x for v in hi), max(v.x for v in hi), min(v.y for v in hi), max(v.y for v in hi),
            min(v.x for v in vs), max(v.x for v in vs), min(v.y for v in vs), max(v.y for v in vs), min(v.z for v in vs), max(v.z for v in vs)))
    if name in ("WallA", "WallB", "WallC"):
        if any(v.z > 0.0205 and (abs(v.x) > 0.6005 or abs(v.y) > 3.1505) for v in vs):
            out.append("%s: foliage past the puff or the join overlap" % name)
        if any(abs(v.x) > 1.0005 or abs(v.y) > 3.1505 or v.z > H + 0.0005 or v.z < -0.0005 for v in vs):
            out.append("%s: outside its box" % name)
    if name.startswith("Node"):
        arms = {"NodeEnd": "-Y", "NodeStraight": "-Y+Y", "NodeCorner": "-Y+X", "NodeTee": "-Y+Y+X", "NodeCross": "-Y+Y+X-X"}[name]
        lim = {s: (0.6505 if s in arms else 0.6005) for s in ("+X", "-X", "+Y", "-Y")}
        if any(v.z > 0.0205 and (v.x > lim["+X"] or -v.x > lim["-X"] or v.y > lim["+Y"] or -v.y > lim["-Y"]) for v in vs):
            out.append("%s: foliage past the node's box" % name)
        if any(v.z > H + 0.0005 or max(abs(v.x), abs(v.y)) > 1.0005 for v in vs):
            out.append("%s: outside its box" % name)
    if name == "WallBroken":
        if any(v.z > 0.1505 and abs(v.y) < 2.6995 for v in vs):
            out.append("WallBroken: rubble higher than 0.15 m away from the ends")
        if any(abs(v.x) > 2.0005 or abs(v.y) > 3.1505 for v in vs) or any(v.z > 0.1505 and abs(v.x) > 0.6005 for v in vs):
            out.append("WallBroken: debris outside its envelope")
    if name in ("FloorA", "FloorB"):
        if any(v.z < -0.0505 or v.z > 0.0305 for v in vs):
            out.append("%s: relief outside -0.05..0.03" % name)
    if name == "ExitBeacon":
        if any(abs(v.x) > 0.5005 or v.y < -0.0005 or v.y > 0.4005 or v.z > 6.0005 for v in vs):
            out.append("ExitBeacon: outside 1.0 x 0.4 x 6.0")
    if name in ("Scarecrow", "ScarecrowBlue"):
        if any(v.z < 2.2 and (abs(v.x) > 0.7 or abs(v.y) > 0.7) for v in vs):
            out.append("%s: something lower than 2.2 m away from the post" % name)
    return out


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
        key = "MZ_CRN_" + name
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
        vs = [v.co for v in obj.data.vertices]
        lo = [min(v[i] for v in vs) for i in range(3)]
        hi = [max(v[i] for v in vs) for i in range(3)]
        if tris > BUDGET[name]:
            problems.append("%s: %d tris over the %d budget" % (name, tris, BUDGET[name]))
        if len(slots) > 3:
            problems.append("%s: %d slots" % (name, len(slots)))
        if name in EXACT:
            for i, want in enumerate(EXACT[name]):
                if want is not None and abs((hi[i] - lo[i]) - want) > 0.01:
                    problems.append("%s: axis %d is %.3f, wants %.3f" % (name, i, hi[i] - lo[i], want))
        problems += check(name, vs)
        rel = "%s/%s.fbx" % (FBX_REL, key)
        export(obj, os.path.join(ROOT, *rel.split("/")))
        pieces.append({"key": key, "file": rel, "boundsMin": [round(v, 4) for v in lo], "boundsMax": [round(v, 4) for v in hi], "tris": tris, "slots": slots})
        print("%-14s %5d tris  %s  min %s max %s" % (name, tris, ",".join(s[7:] for s in slots), [round(v, 3) for v in lo], [round(v, 3) for v in hi]), flush=True)
    report = {
        "theme": "Corn", "code": "CRN", "wallHeight": H,
        "pieces": pieces,
        "materials": [{"slot": m["slot"], "baseColor": "T_MZ_CRN_%s_BaseColor.png" % m["tex"],
                       "normal": ("T_MZ_CRN_%s_Normal.png" % m["tex"]) if m["tex"] in HAS_NORMAL else None, "ms": m["ms"], "metallic": m["metallic"],
                       "smoothness": m["smoothness"], "alphaClip": m["alphaClip"], "emission": m["emission"], "emissionIntensity": m["emissionIntensity"],
                       "shader": m["shader"]} for m in MATERIALS],
        "textureFolder": TEX_REL,
        "notes": NOTES,
    }
    for o in bpy.data.objects:
        o.select_set(False)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND, check_existing=False)
    blend1 = BLEND + "1"
    if os.path.exists(blend1):
        os.remove(blend1)
    print("pieces: %d   tris total: %d" % (len(pieces), sum(p["tris"] for p in pieces)))
    for p in problems:
        print("PROBLEM", p)
    if problems:
        print("DONE WITH PROBLEMS (report not written)")
        return
    if len(pieces) < len(BUILDERS):
        print("DONE (partial: report not written)")
        return
    with open(REPORT, "w", encoding="utf-8") as f:
        json.dump(report, f, indent=1)
    print("DONE")


NOTES = {
    "tiling": "Corn (the walls' opaque core) and Dirt tile every 7 m: U = (localY + 3.5) / 7 on segments, local / 7 on nodes; the floor tiles twice across a 14 m tile.",
    "cornSheet": "Corn V: the bottom 1.75 m of the sheet is the wall's foot (dry blades, contact shade), the 5.25 m above it repeats on itself; pieces are cut at z = 7 and 12.25.",
    "cut": "Corn_Cut is one atlas for blades, stalks, ears, tassels, plant-section cards, the soil skirt and litter: two-sided, alpha clip 0.5. Blade and card normals lean out of the wall and up on purpose: do not flip them for back faces. Turn on 'Mip Maps Preserve Coverage' for its BaseColor.",
    "core": "Every wall and node has an opaque core at x = +-0.30 from the floor to 13.55 m; stalks and blades fill the 0.3 m outside it and stop at +-0.597.",
    "skirt": "Wall and node bounds include the soil skirt and its litter (flat, z <= 0.02, out to 0.95-1.0 m from the wall line). It slopes 0.018 -> 0.003 so two skirts in a corner mitre instead of z-fighting.",
    "props": "Props is a trim sheet (planks, timber, hay, flattened corn, rope tile along U) plus cells; its MS map carries smoothness (crow feathers 0.62, iron metallic).",
    "glow": "Exit_Glow BaseColor is already green with three chevrons pointing +V (= +Y, out of the maze); emission = BaseColor x emission colour x intensity. The lantern glass uses the sheet's middle.",
    "pivots": "Crow: centre of its box. CrowWing: wing root, bottom centre (z 0..0.53, tips up). Floors: centre of the top surface. Everything else bottom centre; ExitBeacon bottom centre of its back face (y 0..0.4).",
    "scarecrow": "Faces +Y; the stake stands on the origin. Only the stake, the legs and their straw (inside +-0.7 m of the stake) are lower than 2.2 m.",
    "hayBale": "Lies on its side, axis along Y, as the code places it.",
    "wallBroken": "Flat rubble (z <= 0.15) inside |x| < 2, |y| < 2.7; the only standing parts are torn stubs up to 3.1 m within 0.3 m of each end, inside the wall's own plan.",
    "exitBeacon": "5.6 m tall, x +-0.5, y 0..0.4: a gate post with a crossarm, two green lanterns (Exit_Glow), three ears hung from the brace and straw at its foot (Corn_Cut).",
    "culling": "Props, Corn, Dirt and Exit_Glow are single-sided and closed where they can be seen; wall, node and rim ends are open because the neighbouring piece closes them.",
}

main()
