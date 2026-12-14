# what the football themes dress the shared pitch with: smooth terrain and rocks, textured sheets (UM, their material is
# given by object name in PrototypeBuilder.FootballMaps), seat tiers with a crowd, trusses, lamp heads, boards, palms.
import math, random
import bpy, bmesh
from mathutils import Vector, noise as N
import arena_lib as L
from arena_lib import MB, mk
import football_shell as S
import crowd_lib as CL

TAU = math.tau
PITCH_UV = (-(S.HX + 9.0), S.HX + 9.0, -(S.HY + 4.0), S.HY + 4.0)   # what football_textures.py paints the pitch maps over


class UM:
    """Mesh with its own UVs (and vertex colours when a face brings them), vertices shared."""

    def __init__(self):
        self.bm = bmesh.new()
        self.uvl = self.bm.loops.layers.uv.new("UVMap")
        self.cl = None
        self.vc = {}

    def vert(self, p):
        k = (round(p[0], 4), round(p[1], 4), round(p[2], 4))
        v = self.vc.get(k)
        if v is None:
            v = self.vc[k] = self.bm.verts.new(p)
        return v

    def face(self, pts, uvs, facing=None, cols=None):
        P = [Vector(p) for p in pts]
        uvs = list(uvs)
        if facing is not None and (P[1] - P[0]).cross(P[2] - P[0]).dot(Vector(facing)) < 0:
            P.reverse()
            uvs.reverse()
            cols = cols[::-1] if cols else None
        vs = [self.vert(p) for p in P]
        if len(set(vs)) < 3:
            return None
        try:
            f = self.bm.faces.new(vs)
        except ValueError:
            return None
        if cols and self.cl is None:
            self.cl = self.bm.loops.layers.color.new("Col")
        for i, l in enumerate(f.loops):
            l[self.uvl].uv = uvs[i]
            if cols:
                l[self.cl] = cols[i]
        return f

    def quad(self, p0, p1, h0, h1, u0, u1, v0=0.0, v1=1.0, facing=None):
        """Upright sheet from p0 to p1 (x, y), between heights h0 and h1."""
        return self.face([(p0[0], p0[1], h0), (p1[0], p1[1], h0), (p1[0], p1[1], h1), (p0[0], p0[1], h1)],
                         [(u0, v0), (u1, v0), (u1, v1), (u0, v1)], facing)

    def build(self, name, smooth=False, parent=None, loc=(0, 0, 0)):
        self.bm.normal_update()
        me = bpy.data.meshes.new(name)
        self.bm.to_mesh(me)
        self.bm.free()
        me.materials.append(L.get_material())
        if smooth:
            for p in me.polygons:
                p.use_smooth = True
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        ob.location = loc
        if parent is not None:
            ob.parent = parent
        return ob


def shade(ob, angle=180.0):
    """Smooth normals; edges sharper than angle (degrees) stay hard."""
    me = ob.data
    if angle < 180.0:
        bm = bmesh.new()
        bm.from_mesh(me)
        lim = math.radians(angle)
        for e in bm.edges:
            if len(e.link_faces) == 2 and e.calc_face_angle(0.0) > lim:
                e.smooth = False
        bm.to_mesh(me)
        bm.free()
    for p in me.polygons:
        p.use_smooth = True
    return ob


def planar_uv(ob, box=PITCH_UV):
    """UVs straight down over box (x0, x1, y0, y1): the pitch maps."""
    x0, x1, y0, y1 = box
    me = ob.data
    uv = me.uv_layers.active.data
    ox, oy = ob.location.x, ob.location.y
    for lp in me.loops:
        co = me.vertices[lp.vertex_index].co
        uv[lp.index].uv = ((co.x + ox - x0) / (x1 - x0), (co.y + oy - y0) / (y1 - y0))


def skin_pitch():
    for ob in bpy.data.objects:
        if ob.name in ("ROAD_pitch", "ROAD_goal_red", "ROAD_goal_blue"):
            planar_uv(ob)


# paths: closed ones run anticlockwise, normals point outward

def rrect(hx, hy, r, n=10):
    out = []
    for cx, cy, a0 in ((hx - r, hy - r, 0), (-(hx - r), hy - r, 90), (-(hx - r), -(hy - r), 180), (hx - r, -(hy - r), 270)):
        for k in range(n + 1):
            a = math.radians(a0 + 90.0 * k / n)
            out.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return out


def resample(path, step, closed=True):
    pts = list(path) + ([path[0]] if closed else [])
    out = []
    for a, b in zip(pts, pts[1:]):
        d = math.hypot(b[0] - a[0], b[1] - a[1])
        k = max(1, int(round(d / step)))
        for i in range(k):
            out.append((a[0] + (b[0] - a[0]) * i / k, a[1] + (b[1] - a[1]) * i / k))
    if not closed:
        out.append(pts[-1])
    return out


def frame(path, closed=True):
    """Outward unit normals of an anticlockwise path (right of travel)."""
    n = len(path)
    out = []
    for i in range(n):
        a = path[(i - 1) % n] if (closed or i > 0) else path[i]
        b = path[(i + 1) % n] if (closed or i < n - 1) else path[i]
        dx, dy = b[0] - a[0], b[1] - a[1]
        l = math.hypot(dx, dy) or 1.0
        out.append((dy / l, -dx / l))
    return out


def lengths(path, closed=True):
    out = [0.0]
    pts = list(path) + ([path[0]] if closed else [])
    for a, b in zip(pts, pts[1:]):
        out.append(out[-1] + math.hypot(b[0] - a[0], b[1] - a[1]))
    return out


def sweep(mb, path, prof, cols, closed=True, nrm=None, i0=0, i1=None):
    """Profile of (out, up) points drawn along path; faces look left of the profile's travel. cols: hex or fn(i, k)."""
    nrm = nrm or frame(path, closed)
    n = len(path)
    last = n if closed else n - 1
    for i in range(i0, last if i1 is None else i1):
        j = (i + 1) % n
        for k in range(len(prof) - 1):
            (va, za), (vb, zb) = prof[k], prof[k + 1]
            c = cols(i, k) if callable(cols) else (cols[k % len(cols)] if isinstance(cols, (list, tuple)) else cols)
            if c is None:
                continue
            q = [(path[i][0] + nrm[i][0] * va, path[i][1] + nrm[i][1] * va, za), (path[j][0] + nrm[j][0] * va, path[j][1] + nrm[j][1] * va, za),
                 (path[j][0] + nrm[j][0] * vb, path[j][1] + nrm[j][1] * vb, zb), (path[i][0] + nrm[i][0] * vb, path[i][1] + nrm[i][1] * vb, zb)]
            dv, dz = vb - va, zb - za
            mb.face(q, c, hint=(-nrm[i][0] * dz, -nrm[i][1] * dz, dv))


def tiers(mb, path, rows, v0, z0, seat_col, closed=True, nrm=None, tread=0.5, seat=0.42, up=0.42, back=0.2,
          concrete="8b8f93", nosing="f5cc1a", spacing=0.58):
    """Seat rows along path. seat_col(i, row): a hex, or None for an aisle (steps). Returns ((v, z) at the top, seats);
    a seat: (x, y, z, yaw, i, row)."""
    nrm = nrm or frame(path, closed)
    n = len(path)
    seats = []
    prof, kinds = [(v0, z0)], []
    for r in range(rows):
        v, z = v0 + r * (tread + seat), z0 + r * (up + back)
        prof += [(v + tread, z), (v + tread, z + up), (v + tread + seat, z + up), (v + tread + seat, z + up + back)]
        kinds += [(r, 0), (r, 1), (r, 2), (r, 3)]

    def col(i, k):
        r, part = kinds[k]
        c = seat_col(i, r)
        if part == 0:
            return concrete
        if c is None:
            return nosing if part == 1 else concrete
        return c
    sweep(mb, path, prof, col, closed, nrm)
    for i in range(n if closed else n - 1):
        j = (i + 1) % n
        a, b = path[i], path[j]
        d = math.hypot(b[0] - a[0], b[1] - a[1])
        k = max(1, int(d / spacing))
        for r in range(rows):
            if seat_col(i, r) is None:
                continue
            v, z = v0 + r * (tread + seat) + tread + seat * 0.45, z0 + r * (up + back) + up
            for q in range(k):
                t = (q + 0.5) / k
                nx, ny = nrm[i][0] + (nrm[j][0] - nrm[i][0]) * t, nrm[i][1] + (nrm[j][1] - nrm[i][1]) * t
                x, y = a[0] + (b[0] - a[0]) * t + nx * v, a[1] + (b[1] - a[1]) * t + ny * v
                seats.append((x, y, z, math.degrees(math.atan2(nx, -ny)), i, r))
    return prof[-1], seats


def crowd(seats, rnd, look_fn, fill=0.6, groups=8, lod=2, name="DECO_crowd", poses=None, sit=True, glow=None, glow_cols=None):
    """People on a share of the seats, in a few objects (each bobs on its own in game). Returns how many."""
    mbs = [MB() for _ in range(groups)]
    count = 0
    for s in seats:
        if rnd.random() > fill:
            continue
        x, y, z, yaw, i, r = s
        g = int((math.atan2(y, x) / TAU + 0.5) * groups * 3 + r * 0.5) % groups
        pose = rnd.choice(poses) if poses else None
        CL.spectator(mbs[g], x, y, z, yaw, rnd, pose=pose, lod=lod, look=look_fn(rnd, s), sit=sit and pose in (None, "stand", "clap"),
                     glow=glow, glow_col=(rnd.choice(glow_cols) if glow_cols else None))
        count += 1
    for g, mb in enumerate(mbs):
        mb.build("%s_%02d" % (name, g + 1))
    return count


def truss(mb, p0, p1, w, col, n=None, chord=0.12):
    """Lattice girder: four chords and a zigzag on each side."""
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    dn = d.normalized()
    ref = Vector((0, 0, 1)) if abs(dn.z) < 0.9 else Vector((1, 0, 0))
    a = dn.cross(ref).normalized() * (w / 2)
    b = dn.cross(a).normalized() * (w / 2)
    cs = [a + b, -a + b, -a - b, a - b]
    for c in cs:
        S.beam(mb, p0 + c, p1 + c, chord, col)
    n = n or max(2, int(d.length / w))
    for k in range(n):
        q0, q1 = p0 + d * (k / n), p0 + d * ((k + 1) / n)
        for j in range(4):
            c0, c1 = cs[j], cs[(j + 1) % 4]
            S.beam(mb, q0 + (c0 if k % 2 == 0 else c1), q1 + (c1 if k % 2 == 0 else c0), chord * 0.6, col)


def lamp_head(mb, glow, c, aim, nx=6, ny=4, size=0.85, frame_col="2b2d33", lamp_col="f2f2ed"):
    """Bank of floodlights at c facing aim: lamps in glow, housings and frame in mb."""
    c, f = Vector(c), (Vector(aim) - Vector(c)).normalized()
    r = f.cross(Vector((0, 0, 1))).normalized()
    u = r.cross(f)
    w, h = nx * size, ny * size

    def at(i, j, d=0.0):
        return c + r * (i * size - w / 2) + u * (j * size - h / 2) + f * d
    mb.face([at(0, 0, -0.25), at(nx, 0, -0.25), at(nx, ny, -0.25), at(0, ny, -0.25)], frame_col, hint=tuple(-f))
    for i in range(nx + 1):
        S.beam(mb, at(i, 0, -0.12), at(i, ny, -0.12), 0.1, frame_col)
    for j in range(ny + 1):
        S.beam(mb, at(0, j, -0.12), at(nx, j, -0.12), 0.1, frame_col)
    m = 0.12
    for i in range(nx):
        for j in range(ny):
            glow.face([at(i + m, j + m), at(i + 1 - m, j + m), at(i + 1 - m, j + 1 - m), at(i + m, j + 1 - m)], lamp_col, hint=tuple(f))
            for (a0, b0, a1, b1) in ((m, m, 1 - m, m), (1 - m, m, 1 - m, 1 - m), (1 - m, 1 - m, m, 1 - m), (m, 1 - m, m, m)):
                mb.face([at(i + a0, j + b0), at(i + a1, j + b1), at(i + a1, j + b1, -0.25), at(i + a0, j + b0, -0.25)], frame_col,
                        away=tuple(at(i + 0.5, j + 0.5, -0.1)))


def beam_cone(um, top, ground, r):
    """Two crossed sheets from a lamp down to the pitch (drawn additive: a soft shaft of light)."""
    top, ground = Vector(top), Vector(ground)
    d = (ground - top).normalized()
    a = d.cross(Vector((0, 0, 1))).normalized()
    b = d.cross(a).normalized()
    for s in (a, b):
        um.face([top - s * r * 0.12, top + s * r * 0.12, ground + s * r, ground - s * r], [(0, 1), (1, 1), (1, 0), (0, 0)])


def boards(um, mb, top, post_col, tile=1.0, vtile=None, step=3.5, rail=0.1, post=0.14):
    """Panels on top of the wall (from the wall's height to top), posts and a top rail; panel UVs in metres / tile."""
    for P in (S.A, S.B):
        Q = L.offset_path(P, -0.5)
        ln = lengths(Q, closed=False)
        nxt = 0.0
        for i in range(len(Q) - 1):
            a, b = Q[i], Q[i + 1]
            um.quad(a, b, S.WALL, top, ln[i] / tile, ln[i + 1] / tile, 0.0, (top - S.WALL) / (vtile or tile))
            S.beam(mb, (a[0], a[1], top), (b[0], b[1], top), rail, post_col)
            if ln[i] >= nxt or i == 0:
                mb.box(a[0] - post / 2, a[0] + post / 2, a[1] - post / 2, a[1] + post / 2, S.WALL, top + 0.1, post_col, bevel=0)
                nxt = ln[i] + step
        a = Q[-1]
        mb.box(a[0] - post / 2, a[0] + post / 2, a[1] - post / 2, a[1] + post / 2, S.WALL, top + 0.1, post_col, bevel=0)


def ad_ring(um, z0=None, h=1.0, length=8.0, out=1.02, start=0):
    """LED boards on the wall's outer edge facing the pitch, one atlas slot (2 x 16) each."""
    z0 = S.WALL if z0 is None else z0
    k = start
    for P in (S.A, S.B):
        Q = resample(L.offset_path(P, -out), 1.0, closed=False)
        ln = lengths(Q, closed=False)
        total = ln[-1]
        nb = max(1, int(total / length))
        for i in range(len(Q) - 1):
            b0 = min(nb - 1, int((ln[i] + 1e-4) / total * nb))
            f = lambda s: min(1.0, max(0.0, s / total * nb - b0))
            a, b = Q[i], Q[i + 1]
            mid = ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2)
            ad_quad(um, a, b, z0, z0 + h, k + b0, f(ln[i]), f(ln[i + 1] - 1e-4), (-mid[0], -mid[1] * 2.2, 0))
        k += nb


def ad_quad(um, p0, p1, z0, z1, slot, f0, f1, facing):
    """Part f0..f1 of an atlas slot on an upright sheet, reading left to right for whoever it faces."""
    v1 = 1.0 - (slot % 32 // 2) / 16.0
    u0 = (slot % 2) * 0.5
    if (p1[0] - p0[0]) * facing[1] - (p1[1] - p0[1]) * facing[0] > 0:
        f0, f1 = 1.0 - f0, 1.0 - f1
    um.quad(p0, p1, z0, z1, u0 + 0.5 * f0, u0 + 0.5 * f1, v1 - 1 / 16.0, v1, facing)


def ad_board(um, p0, p1, z0, z1, slot, facing):
    ad_quad(um, p0, p1, z0, z1, slot, 0.0, 1.0, facing)


def pool(um, x, y, z, r):
    """Pool of lamp light on the ground (drawn additive)."""
    um.face([(x - r, y - r, z), (x + r, y - r, z), (x + r, y + r, z), (x - r, y + r, z)], [(0, 0), (1, 0), (1, 1), (0, 1)], (0, 0, 1))


def parked_car(mb, x, y, z, yaw, col, glass="1c1c1e"):
    obox(mb, (x, y, z + 0.25), yaw, 4.2, 1.8, 0.7, col)
    obox(mb, (x - 0.2 * math.cos(yaw), y - 0.2 * math.sin(yaw), z + 0.95), yaw, 2.3, 1.6, 0.55, glass, top=col)


_ICO = {}


def ico(sub):
    if sub not in _ICO:
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=1.0)
        bm.verts.index_update()
        _ICO[sub] = ([v.co.copy() for v in bm.verts], [[v.index for v in f.verts] for f in bm.faces])
        bm.free()
    return _ICO[sub]


def boulder(mb, c, r, cols, seed=0.0, squash=(1.0, 1.0, 0.7), rough=0.35, sub=2, top=None, freq=1.3, top_at=0.55):
    """Lumpy rock (or a tree's crown): a noisy sphere; faces looking up take top. Smooth it with shade()."""
    vs, fs = ico(sub)
    off = Vector((seed * 7.13 + 3.1, seed * 3.71 - 1.7, seed * 1.93 + 9.2))
    pts = []
    for v in vs:
        d = 1.0 + rough * N.noise(v * freq + off) + rough * 0.45 * N.noise(v * freq * 2.7 - off)
        pts.append(Vector((c[0] + v.x * r * squash[0] * d, c[1] + v.y * r * squash[1] * d, c[2] + v.z * r * squash[2] * d)))
    for k, f in enumerate(fs):
        P = [pts[i] for i in f]
        nz = (P[1] - P[0]).cross(P[2] - P[0]).normalized().z
        col = top if (top and abs(nz) > top_at and sum(p.z for p in P) / 3 > c[2]) else cols[(k * 7 + int(seed * 13)) % len(cols)]
        mb.face([tuple(p) for p in P], col, away=c)


def ring_points(inner, R, squash=1.0):
    """A circle of radius R with one point per inner point, at the same bearing."""
    out = []
    for (x, y) in inner:
        a = math.atan2(y, x)
        out.append((R * math.cos(a), R * math.sin(a) * squash))
    return out


def grid_rings(inner, outer, nr, power=1.0):
    rings = []
    for k in range(nr + 1):
        t = (k / nr) ** power
        rings.append([(a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, t) for a, b in zip(inner, outer)])
    return rings


def terrain_um(name, inner, outer, nr, hfn, tile, power=1.0, colf=None, fill=False, smooth=True):
    """Ground from the inner ring out to the outer one, height hfn(x, y, t); UVs in metres / tile; colf(x, y, z, t): vertex colour."""
    um = UM()
    rings = grid_rings(inner, outer, nr, power)
    P = [[(x, y, hfn(x, y, t)) for (x, y, t) in ring] for ring in rings]
    uv = lambda p: (p[0] / tile, p[1] / tile)
    cf = (lambda p, t: colf(p[0], p[1], p[2], t)) if colf else None
    n = len(inner)
    for k in range(nr):
        for i in range(n):
            j = (i + 1) % n
            q = [P[k][i], P[k][j], P[k + 1][j], P[k + 1][i]]
            ts = [rings[k][i][2], rings[k][j][2], rings[k + 1][j][2], rings[k + 1][i][2]]
            um.face(q, [uv(p) for p in q], (0, 0, 1), [cf(p, t) for p, t in zip(q, ts)] if cf else None)
    if fill:
        um.face(P[0], [uv(p) for p in P[0]], (0, 0, 1), [cf(p, 0.0) for p in P[0]] if cf else None)
    return um.build(name, smooth=smooth)


def terrain_mb(name, inner, outer, nr, hfn, cfn, power=1.0, fill=None, angle=180.0):
    """As terrain_um in palette colours: cfn(x, y, z, slope) per face (slope: 0 flat, 1 a wall)."""
    mb = MB()
    rings = grid_rings(inner, outer, nr, power)
    P = [[Vector((x, y, hfn(x, y, t))) for (x, y, t) in ring] for ring in rings]
    n = len(inner)
    for k in range(nr):
        for i in range(n):
            j = (i + 1) % n
            q = [P[k][i], P[k][j], P[k + 1][j], P[k + 1][i]]
            nz = abs((q[2] - q[0]).cross(q[3] - q[1]).normalized().z)
            c = (q[0] + q[1] + q[2] + q[3]) / 4
            mb.face([tuple(p) for p in q], cfn(c.x, c.y, c.z, 1.0 - nz), hint=(0, 0, 1))
    if fill:
        mb.face([tuple(p) for p in P[0]], fill, hint=(0, 0, 1))
    return shade(mb.build(name), angle)


def fbm(x, y, scale, octaves=4, seed=0.0):
    """Noise around 0 (about -1..1), features scale metres wide."""
    v, a, f, tot = 0.0, 1.0, 1.0 / scale, 0.0
    for o in range(octaves):
        v += a * N.noise(Vector((x * f + seed * 3.3, y * f - seed * 1.7, seed + o * 5.1)))
        tot += a
        a *= 0.5
        f *= 2.03
    return v / tot * 1.8


def ridge(x, y, scale, octaves=4, seed=0.0):
    """Ridged noise 0..1: mountain crests."""
    v, a, f, tot = 0.0, 1.0, 1.0 / scale, 0.0
    for o in range(octaves):
        v += a * (1.0 - abs(N.noise(Vector((x * f + seed * 2.1, y * f + seed * 4.3, seed * 0.7 + o * 3.3))) * 2.0)) ** 2
        tot += a
        a *= 0.5
        f *= 2.1
    return max(0.0, v / tot)


def palm(name, x, y, z, h, rnd, trunk=("6b5f48", "7a5a3c"), lean=None):
    """Trunk (palette, smooth) with frond cards as its child; origin at the foot so it can sway."""
    mb = MB()
    a = rnd.uniform(0, TAU) if lean is None else lean
    bend = rnd.uniform(0.8, 2.2)
    rings, n, k = [], 7, 7
    for i in range(k + 1):
        t = i / k
        cx, cy = math.cos(a) * bend * t * t, math.sin(a) * bend * t * t
        r = 0.34 * (1 - 0.5 * t) + (0.1 if i == 0 else 0.0)
        rings.append([(cx + r * math.cos(TAU * j / n), cy + r * math.sin(TAU * j / n), h * t) for j in range(n)])
    mb.loft(rings, trunk)
    tx, ty = math.cos(a) * bend, math.sin(a) * bend
    for j in range(3):
        b = TAU * j / 3 + a
        S.cylz(mb, tx + 0.3 * math.cos(b), ty + 0.3 * math.sin(b), h - 0.5, h - 0.15, 0.2, 0.16, 5, "5e3419", top="5e3419")
    ob = shade(mb.build(name, loc=(x, y, z)), 70.0)
    um = UM()
    nf = rnd.randint(11, 14)
    for f in range(nf):
        b = TAU * f / nf + rnd.uniform(-0.2, 0.2)
        ln = rnd.uniform(3.4, 4.6) * (h / 9.0) ** 0.3
        rise = rnd.uniform(0.2, 1.0) if f % 2 else rnd.uniform(-0.3, 0.3)
        segs = 5
        prev = None
        for s in range(segs + 1):
            t = s / segs
            d = ln * t
            zz = h + rise * math.sin(t * math.pi * 0.9) * 1.2 - 2.2 * t * t * (1.2 - rise * 0.5)
            wd = 0.75 * math.sin(math.pi * min(1.0, t * 0.9 + 0.1)) + 0.12
            c = Vector((tx + math.cos(b) * d, ty + math.sin(b) * d, zz))
            side = Vector((-math.sin(b), math.cos(b), -0.25)) * wd
            cur = (c - side, c + side + Vector((0, 0, 0.5 * wd)), t)
            if prev:
                um.face([prev[0], cur[0], cur[1], prev[1]], [(prev[2], 0.0), (cur[2], 0.0), (cur[2], 1.0), (prev[2], 1.0)])
            prev = cur
    um.build(name.replace("DECO_palm", "DECO_fronds"), smooth=True, parent=ob)
    return ob


def pine_cards(um, x, y, z, h, rnd):
    """Two crossed cards of the pine texture."""
    w = h * 0.45
    a = rnd.uniform(0, math.pi)
    for b in (a, a + math.pi / 2):
        dx, dy = math.cos(b) * w / 2, math.sin(b) * w / 2
        um.quad((x - dx, y - dy), (x + dx, y + dy), z, z + h, 0.0, 1.0)


def tree(mb, x, y, z, h, rnd, leaves=("3b5a35", "4e7343", "4f7a44"), trunk="5e4a36"):
    """Pine in the race tracks' style: trunk and three stacked five-sided cones (sharp faces, no round crown)."""
    S.cylz(mb, x, y, z, z + h * 0.3, 0.24, 0.18, 5, trunk)
    u = [rnd.random() for _ in range(9)]  # the old round tree drew nine, so the rest of the map stays where it was
    r = h * 0.27 * (0.9 + 0.2 * u[1])
    turn = TAU * u[0]
    for k in range(3):
        z0, z1 = z + h * (0.18 + 0.22 * k), z + h * (0.62 + 0.19 * k)
        rk = r * (1.0 - 0.24 * k)
        col = leaves[k % len(leaves)]
        ring = [(x + rk * math.cos(turn + TAU * i / 5 + k * 0.6), y + rk * math.sin(turn + TAU * i / 5 + k * 0.6)) for i in range(5)]
        for i in range(5):
            j = (i + 1) % 5
            mb.face([(ring[i][0], ring[i][1], z0), (ring[j][0], ring[j][1], z0), (x, y, z1)], col, away=(x, y, (z0 + z1) / 2))
        mb.face([(p[0], p[1], z0) for p in reversed(ring)], col, hint=(0, 0, -1))


def tower(um, mb, x, y, w, d, h, rnd, roof="2c2e33", z0=0.0, tile=48.0, glow=None, cap=True):
    """Building: facade sheets (u around it, v up, 48 m a tile) with a parapet and roof clutter in palette colours."""
    u0 = rnd.randint(0, 15) / 16.0
    v0 = rnd.randint(0, 15) / 16.0
    cs = [(x - w / 2, y - d / 2), (x + w / 2, y - d / 2), (x + w / 2, y + d / 2), (x - w / 2, y + d / 2)]
    run = 0.0
    hh = round(h / 3.0) * 3.0
    for i in range(4):
        a, b = cs[i], cs[(i + 1) % 4]
        ln = round(math.hypot(b[0] - a[0], b[1] - a[1]) / 3.0) * 3.0
        um.quad(a, b, z0, z0 + hh, u0 + run / tile, u0 + (run + ln) / tile, v0, v0 + hh / tile,
                facing=((a[0] + b[0]) / 2 - x, (a[1] + b[1]) / 2 - y, 0))
        run += ln
    zt = z0 + hh
    if not cap:
        return zt
    mb.box(x - w / 2 - 0.3, x + w / 2 + 0.3, y - d / 2 - 0.3, y + d / 2 + 0.3, zt, zt + 0.8, roof, bevel=0)
    for k in range(rnd.randint(1, 3)):
        bw, bd, bh = rnd.uniform(2, w * 0.4), rnd.uniform(2, d * 0.4), rnd.uniform(1.5, 4.0)
        bxx, byy = x + rnd.uniform(-0.25, 0.25) * w, y + rnd.uniform(-0.25, 0.25) * d
        mb.box(bxx - bw / 2, bxx + bw / 2, byy - bd / 2, byy + bd / 2, zt + 0.8, zt + 0.8 + bh, rnd.choice(("3a3c41", "4a4f57", "5a5f66")), bevel=0)
    if rnd.random() < 0.4:
        ax, ay = x + rnd.uniform(-0.3, 0.3) * w, y + rnd.uniform(-0.3, 0.3) * d
        ah = rnd.uniform(6, 14)
        S.beam(mb, (ax, ay, zt), (ax, ay, zt + ah), 0.25, "2b2d33")
        if glow is not None:
            glow.box(ax - 0.3, ax + 0.3, ay - 0.3, ay + 0.3, zt + ah, zt + ah + 0.6, "e61a1a", bevel=0)
    return zt


def bleacher(mb, x0, x1, y, rows, seat_col, z0=0.25, frame_col="5a5f66", **kw):
    """Straight stand along x at |y|, facing the pitch, on a scaffold. Returns its seats."""
    sy = 1.0 if y > 0 else -1.0
    path = resample([(x1, y), (x0, y)] if sy > 0 else [(x0, y), (x1, y)], 1.6, closed=False)
    nrm = [(0.0, sy)] * len(path)
    (v, z), seats = tiers(mb, path, rows, 0.0, z0, seat_col, closed=False, nrm=nrm, **kw)
    yb = y + sy * v
    for x in (x0, x1):   # ends, back rail, legs
        mb.face([(x, y, S.G), (x, yb, S.G), (x, yb, z), (x, y, z0)], frame_col, hint=(x - (x0 + x1) / 2, 0, 0))
    mb.face([(x0, yb, S.G), (x1, yb, S.G), (x1, yb, z), (x0, yb, z)], frame_col, hint=(0, sy, 0))
    S.beam(mb, (x0, yb, z + 1.0), (x1, yb, z + 1.0), 0.07, frame_col)
    n = max(2, int(abs(x1 - x0) / 3.0))
    for k in range(n + 1):
        x = x0 + (x1 - x0) * k / n
        S.beam(mb, (x, yb, z), (x, yb, z + 1.0), 0.07, frame_col)
    return seats


def skyline(um, r, z0, h, n=48, repeat=3.0, a0=0.0, a1=TAU):
    """Far city as a strip of the skyline texture around the map."""
    for i in range(n):
        ta, tb = a0 + (a1 - a0) * i / n, a0 + (a1 - a0) * (i + 1) / n
        um.quad((r * math.cos(ta), r * math.sin(ta)), (r * math.cos(tb), r * math.sin(tb)), z0, z0 + h, repeat * i / n, repeat * (i + 1) / n,
                facing=(-math.cos(ta), -math.sin(ta), 0))


def flag(name, x, y, z, h, cols, rnd, w=2.4, hh=1.5, pole_mb=None, pole="c9cdd2"):
    """Cloth on its own object (origin on the pole) so it can swing; the pole goes into pole_mb."""
    if pole_mb is not None:
        S.cylz(pole_mb, x, y, z, z + h, 0.05, 0.04, 5, pole)
    mb = MB()
    segs = 5
    a = rnd.uniform(0, TAU)
    for s in range(segs):
        t0, t1 = s / segs, (s + 1) / segs
        o0, o1 = 0.18 * math.sin(t0 * 5 + a) * t0, 0.18 * math.sin(t1 * 5 + a) * t1
        for k, c in enumerate(cols):
            za, zb = -hh * k / len(cols), -hh * (k + 1) / len(cols)
            q = [(w * t0, o0, za), (w * t1, o1, za), (w * t1, o1, zb), (w * t0, o0, zb)]
            mb.face(q, c, hint=(0, 1, 0))
            mb.face([(p[0], p[1] - 0.02, p[2]) for p in q], c, hint=(0, -1, 0))
    ob = mb.build(name, loc=(x, y, z + h))
    ob.rotation_euler = (0, 0, rnd.uniform(0, TAU))
    return ob


def water(name, inner, outer, nr, z, shore, power=1.6, fill=True, waves=1.0):
    """Sea sheet for the water shader: vertex red = nearness to the shore (shore(x, y): metres to land), blue = wave size."""
    def colf(x, y, zz, t):
        d = shore(x, y)
        return (max(0.0, 1.0 - d / 9.0), 0.0, min(1.0, 0.25 + d / 40.0) * waves * (1.0 - S.smooth((d - 60.0) / 90.0)), 1.0)   # the far sea lies flat: its mesh is too coarse to wave
    return terrain_um(name, inner, outer, nr, lambda x, y, t: z, 1.0, power, colf, fill, smooth=True)


def rr_ring(hx, hy, r, n, a0=0.0):
    """Rounded rectangle as n points at even bearings from the middle (rings that pair up for terrain)."""
    out = []
    for i in range(n):
        a = a0 + TAU * i / n
        c, s = math.cos(a), math.sin(a)
        lo, hi = 0.0, hx + hy
        for _ in range(40):
            t = (lo + hi) / 2
            qx, qy = abs(c * t) - (hx - r), abs(s * t) - (hy - r)
            d = math.hypot(max(qx, 0.0), max(qy, 0.0)) + min(max(qx, qy), 0.0) - r
            lo, hi = (t, hi) if d < 0 else (lo, t)
        out.append((c * lo, s * lo))
    return out


def circle(R, n, a0=0.0, squash=1.0):
    return [(R * math.cos(a0 + TAU * i / n), R * squash * math.sin(a0 + TAU * i / n)) for i in range(n)]


def obox(mb, c, yaw, w, d, h, col, top=None):
    """Upright box turned by yaw (radians) about its base centre c, no bottom."""
    ca, sa = math.cos(yaw), math.sin(yaw)
    P = lambda lx, ly, lz: (c[0] + lx * ca - ly * sa, c[1] + lx * sa + ly * ca, c[2] + lz)
    q = [(-w / 2, -d / 2), (w / 2, -d / 2), (w / 2, d / 2), (-w / 2, d / 2)]
    mid = (c[0], c[1], c[2] + h / 2)
    for i in range(4):
        a, b = q[i], q[(i + 1) % 4]
        mb.face([P(a[0], a[1], 0), P(b[0], b[1], 0), P(b[0], b[1], h), P(a[0], a[1], h)], col, away=mid)
    mb.face([P(x, y, h) for x, y in q], top or col, hint=(0, 0, 1))


def sitter(mb, x, y, z, yaw, shirt, skin, hair, rnd, up=False):
    """Far-away spectator in two boxes (about 20 triangles); yaw as crowd_lib (degrees, 0 = +Y)."""
    a = math.radians(yaw)
    s = rnd.uniform(0.9, 1.1)
    obox(mb, (x, y, z + 0.02), a, 0.46 * s, 0.26, 0.56 * s, shirt)
    obox(mb, (x, y, z + 0.6 * s), a, 0.21, 0.21, 0.23, skin, top=hair)
    if up:
        ca, sa = math.cos(a), math.sin(a)
        for sx in (-1, 1):
            S.beam(mb, (x + sx * 0.25 * ca, y + sx * 0.25 * sa, z + 0.5 * s), (x + sx * 0.33 * ca, y + sx * 0.33 * sa, z + 1.02 * s), 0.09, shirt)


def far_crowd(seats, rnd, look_fn, fill=0.7, groups=6, name="DECO_crowd_far"):
    """look_fn(rnd, seat) -> (shirt, skin, hair)."""
    mbs = [MB() for _ in range(groups)]
    count = 0
    for s in seats:
        if rnd.random() > fill:
            continue
        g = int((math.atan2(s[1], s[0]) / TAU + 0.5) * groups * 2 + s[5] * 0.34) % groups
        shirt, skin, hair = look_fn(rnd, s)
        sitter(mbs[g], s[0], s[1], s[2], s[3], shirt, skin, hair, rnd, up=rnd.random() < 0.22)
        count += 1
    for g, mb in enumerate(mbs):
        mb.build("%s_%02d" % (name, g + 1))
    return count
