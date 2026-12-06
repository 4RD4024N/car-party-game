# Shared modelling helpers of the capture-the-flag fields Mars Üssü and Korsan Koyu (CtfMarsMap.py, CtfPirateMap.py):
# the mesh builders of the paint arenas (PaintIceLake.py), a terrain triangulator over named regions, the FBX export.
# Blender (x, y, z) is Unity (-x, z, -y): red's half (Unity -X) is Blender +x.
import sys, os, math, random, bisect

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Arenas", "_build"))
import bpy, bmesh
from mathutils import Vector, Matrix
from mathutils.geometry import delaunay_2d_cdt
import arena_lib as L
from arena_lib import MB, mk

# existing palette cells only: the shared city palette is full and stays untouched
_orig_cell_of = L.cell_of
def _strict_cell_of(hexstr):
    c = _orig_cell_of(hexstr)
    if L._P["new"]:
        raise RuntimeError("colour %s is not a palette cell" % hexstr)
    return c
L.cell_of = _strict_cell_of

UP, DOWN = (0, 0, 1), (0, 0, -1)
PI = math.pi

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
    """A low-poly sphere about c."""
    prof = [(max(r * math.sin(PI * k / m), r * 0.02), c[2] - r * squash * math.cos(PI * k / m)) for k in range(m + 1)]
    lathe(mb, prof, n, cols, cx=c[0], cy=c[1], cap0=cols[0], cap1=cols[(m - 1) % len(cols)])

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

# obstacles standing on the play floor: each is a collider prism and a footprint for the mask, the same outline
FOOT = []
COLB = None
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


# ---------------------------------------------------------------- outlines, distances

def poly_dist(x, y, poly, closed=True):
    """Distance from a point to a polyline (its nearest edge)."""
    n = len(poly)
    return min(seg_dist(x, y, poly[i], poly[(i + 1) % n]) for i in range(n if closed else n - 1))

def poly_sd(x, y, poly):
    """Signed distance to a closed outline: under zero inside."""
    d = poly_dist(x, y, poly)
    return -d if in_poly(x, y, poly) else d

def resample(P, step, closed=False):
    """Points every `step` or so along a polyline, its ends kept."""
    pts = list(P) + ([P[0]] if closed else [])
    lens = [math.hypot(pts[i + 1][0] - pts[i][0], pts[i + 1][1] - pts[i][1]) for i in range(len(pts) - 1)]
    total = sum(lens)
    n = max(1, int(round(total / step)))
    out, k, acc = [], 0, 0.0
    for j in range(n + (0 if closed else 1)):
        s = total * j / n
        while k < len(lens) - 1 and acc + lens[k] < s:
            acc += lens[k]
            k += 1
        t = 0.0 if lens[k] < 1e-9 else min(1.0, (s - acc) / lens[k])
        out.append((pts[k][0] + (pts[k + 1][0] - pts[k][0]) * t, pts[k][1] + (pts[k + 1][1] - pts[k][1]) * t))
    return out

def normals_closed(P):
    """Outward unit normals of a counter-clockwise closed outline, one per point."""
    n = len(P)
    out = []
    for i in range(n):
        (ax, ay), (bx, by) = P[i - 1], P[(i + 1) % n]
        l = math.hypot(bx - ax, by - ay) or 1.0
        out.append(((by - ay) / l, -(bx - ax) / l))
    return out

class Bins:
    """Polylines kept in a coarse grid, for 'how near is the nearest line' over thousands of points."""
    def __init__(self, cell=6.0):
        self.cell, self.g = cell, {}
    def add(self, P, closed=False, tag=None):
        n = len(P)
        for i in range(n if closed else n - 1):
            a, b = P[i], P[(i + 1) % n]
            for gx in range(int(math.floor(min(a[0], b[0]) / self.cell)) - 1, int(math.floor(max(a[0], b[0]) / self.cell)) + 2):
                for gy in range(int(math.floor(min(a[1], b[1]) / self.cell)) - 1, int(math.floor(max(a[1], b[1]) / self.cell)) + 2):
                    self.g.setdefault((gx, gy), []).append((a, b, tag))
    def dist(self, x, y, tag=None):
        """Nearest line within a cell's width (the cell's width when there is none)."""
        best = self.cell
        for a, b, t in self.g.get((int(math.floor(x / self.cell)), int(math.floor(y / self.cell))), ()):
            if tag is None or t == tag:
                best = min(best, seg_dist(x, y, a, b))
        return best

def cdt(points, edges, faces):
    """Constrained Delaunay over points [(x, y)], constraint edges and region outlines (index lists).
    Returns the vertices [(x, y)], each one's input index (None for a crossing), the triangles, and each triangle's set of regions."""
    out_v, _, out_f, orig_v, _, orig_f = delaunay_2d_cdt([Vector(p[:2]) for p in points], edges, faces, 1, 1e-4)
    return [(v.x, v.y) for v in out_v], [o[0] if o else None for o in orig_v], [tuple(f) for f in out_f], [set(o) for o in orig_f]

# ---------------------------------------------------------------- rocks

def rock(mb, x, y, z, s, rnd, cols, dark, n=6, tall=1.0):
    """A boulder: four rings, squashed and jittered; sits half a size into the ground."""
    a0 = rnd.uniform(0, 2 * PI)
    sq = rnd.uniform(0.75, 1.3)
    def ring(r, zz, jit):
        return [(x + r * sq * (1 + rnd.uniform(-jit, jit)) * math.cos(a0 + 2 * PI * i / n), y + r / sq * (1 + rnd.uniform(-jit, jit)) * math.sin(a0 + 2 * PI * i / n),
                 zz + rnd.uniform(-jit, jit) * s * 0.4) for i in range(n)]
    rings = [ring(s * 0.95, z - 0.5 * s, 0.1), ring(s * 1.08, z + 0.25 * s * tall, 0.2), ring(s * 0.74, z + 0.72 * s * tall, 0.2), ring(s * 0.3, z + 0.95 * s * tall, 0.1)]
    c1, c2, c3 = rnd.choice(cols), rnd.choice(dark), rnd.choice(cols)
    loft(mb, rings, [c2, c1, c3], cap1=c3)

def strata_rock(mb, cx, cy, z0, r, h, rnd, bands, cap, n=10, levels=None, lean=(0.0, 0.0), taper=0.55, rough=0.2, squash=1.0, rot=0.0, ledges=0.55):
    """A butte, pillar or stack: an irregular outline shrinking upward in ledged layers, one colour to a layer. Returns its foot outline."""
    levels = levels or max(3, int(h / 1.6))
    f = blob_fn(rnd, rough=rough)
    ca, sa = math.cos(rot), math.sin(rot)
    def ring(rr, z):
        t = (z - z0) / h
        out = []
        for i in range(n):
            a = 2 * PI * i / n
            px, py = rr * f(a) * math.cos(a) * squash, rr * f(a) * math.sin(a) / squash
            out.append((cx + lean[0] * t + ca * px - sa * py, cy + lean[1] * t + sa * px + ca * py, z))
        return out
    rings, cols = [ring(r, z0)], []
    rr = r
    for k in range(levels):
        zb = z0 + h * (k + 1) / levels
        shrink = r * (1.0 - taper) / levels * rnd.uniform(0.5, 1.5)
        rr = max(rr - shrink * 0.45, r * 0.1)
        rings.append(ring(rr, zb))
        cols.append(bands[(k + rnd.randrange(2)) % len(bands)])
        if k < levels - 1 and rnd.random() < ledges:
            rr = max(rr - shrink * rnd.uniform(0.7, 1.7), r * 0.1)
            rings.append(ring(rr, zb))
            cols.append(cap)
    for k in range(len(rings) - 1):
        r0, r1 = rings[k], rings[k + 1]
        flat = abs(r0[0][2] - r1[0][2]) < 1e-6
        c = (cx, cy, (r0[0][2] + r1[0][2]) / 2)
        for i in range(n):
            j = (i + 1) % n
            if flat:
                mb.face([r0[i], r0[j], r1[j], r1[i]], cols[k], hint=UP)
            else:
                mb.face([r0[i], r0[j], r1[j], r1[i]], cols[k], away=c)
    mb.face(rings[-1], cap, hint=UP)
    return [(p[0], p[1]) for p in rings[0]]

# ---------------------------------------------------------------- export

def export_fbx(path):
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in bpy.data.objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'EMPTY', 'MESH'}, apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                             use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='AUTO')

def spawn_marker(name, x, y, z, toward, parent):
    """A start: the empty's -Y (Unity's forward) points along `toward`."""
    return mk(name, (x, y, z), rotz_deg=L.face_dir_deg(toward[0], toward[1]), parent=parent)

class Pts:
    """Input points of a triangulation, one to a place: (x, y, z); the first height given for a place is kept."""
    def __init__(self):
        self.p, self.k = [], {}
    def add(self, x, y, z):
        key = (round(x, 4), round(y, 4))
        i = self.k.get(key)
        if i is None:
            i = len(self.p)
            self.p.append((x, y, z))
            self.k[key] = i
        return i
    def line(self, pts, closed=False):
        """Adds a polyline; returns its indices and its constraint edges."""
        idx = [self.add(*p) for p in pts]
        n = len(idx)
        return idx, [(idx[i], idx[(i + 1) % n]) for i in range(n if closed else n - 1) if idx[i] != idx[(i + 1) % n]]

def patch(q, u0, u1, v0, v1, out, lift=0.03):
    """A smaller quad on the quad q (bottom left, bottom right, top right, top left), lifted off it toward `out`."""
    q = [Vector(p) for p in q]
    def at(u, v):
        return (q[0] * (1 - u) + q[1] * u) * (1 - v) + (q[3] * (1 - u) + q[2] * u) * v
    n = (q[1] - q[0]).cross(q[3] - q[0])
    n = n.normalized() if n.length > 1e-9 else Vector(out).normalized()
    if n.dot(Vector(out)) < 0:
        n = -n
    return [at(u0, v0) + n * lift, at(u1, v0) + n * lift, at(u1, v1) + n * lift, at(u0, v1) + n * lift], tuple(n)

def lattice(mb, M, h, w0, w1, sections, col, t=0.14, brace=True):
    """A four-legged lattice mast standing on M: legs from a square of half-width w0 to w1 at the top, a ring and a diagonal on each side per section."""
    m = X(mb, M)
    def corner(k, i):
        w = w0 + (w1 - w0) * k / sections
        sx, sy = ((1, 1), (-1, 1), (-1, -1), (1, -1))[i % 4]
        return (sx * w, sy * w, h * k / sections)
    for i in range(4):
        beam(m, corner(0, i), corner(sections, i), t, col)
    for k in range(1, sections + 1):
        for i in range(4):
            beam(m, corner(k, i), corner(k, i + 1), t * 0.7, col, caps=(False, False))
            if brace:
                a, b = (corner(k - 1, i), corner(k, i + 1)) if k % 2 else (corner(k - 1, i + 1), corner(k, i))
                beam(m, a, b, t * 0.55, col, caps=(False, False))

def hframe(M, x=0.0, y=0.0, z=0.0, axis="Y"):
    """A frame whose own Z lies along M's X (axis 'Y') or along M's -Y (axis 'X'): for cylinders and lathes lying down."""
    return M @ Matrix.Translation((x, y, z)) @ Matrix.Rotation(PI / 2, 4, axis)
