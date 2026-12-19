"""
Period head lamps for cars built with carskin.py: carheadlamps.py (real opening, seated lens, closed housing, LampRig
shells) with the lens types lamps had before clear plastic covers. Runs inside Blender with carparts / carskin /
carheadlamps.

  Unit(side, outline, flutes=..., dome=..., base=..., lens=..., lens_tag=...)      a carheadlamps.Unit whose lens is
                                pressed glass: fluted (ridges in the mesh, not a texture), domed like a sealed beam,
                                or a solid coloured lens (the amber turn lamp, a white parking lamp)
    .bezel(width, height)       a bright trim ring standing on the skin round the opening
    .reflector / .projector / .guide / .pad / .regions        as in carheadlamps.Unit
  build(units, rig)             the objects and LampRig shells of a car that has several units a side
                                (four round lamps, a head lamp and a turn lamp beside it)
  attach(objects, body)

Fluting: the lens mesh follows lines half a pitch apart, alternately a ridge (at the lens's level) and a valley ('amp'
deeper); valleys are hard edges, ridges smooth. 'v' flutes stand upright (wave along u), 'h' ribs lie level. They start
'margin' inside the opening's edge so the rim stays on the skin's vertices.

A solid lens (lens="LensAmber", lens_tag="TurnFront") is part of body_lamps, not a pane of glass, and has no housing
behind it; its own outer faces light up, so its LampRig shell lies a few mm outside it (ARABA_MODELI_TEKNIK.md section 6).

Levels are measured along the skin's normal, negative inward, as in carskin.Region. 'base' is the level of the panel
the lamp sits in (a grille band sunk 4 mm: base=-0.004); seat, crown and the bezel are measured from it.
"""
import math
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import delaunay_2d_cdt
import carparts as cp
import carskin as sk
import carheadlamps as hl
from carparts import Geo

# pressed glass is thicker and greyer than a modern cover so the ribs show by shading alone (glass is matt in game)
# defined before carheadlamps adds its own
PALETTE = {
    "GlassLamp": ((0.74, 0.80, 0.84), 0.0, 0.05, 0.26),
}


def materials():
    for name, v in PALETTE.items():
        if name not in cp.M:
            cp.mat(name, v[0], v[1], v[2], v[3])
    hl.materials()


def _smooth(t):
    t = np.clip(t, 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def _cdt(pts, edges, P):
    """Constrained triangulation of the points inside the outline P. Returns (V (m, 2), triangles (counter-clockwise),
    index: input point -> vertex)."""
    v2, _e2, f2, ov, _oe, _of = delaunay_2d_cdt([Vector(p) for p in pts], edges, [], 0, 1e-6)
    V = np.array([(p.x, p.y) for p in v2], float)
    inv = {}
    for o, ivs in enumerate(ov):
        for iv in ivs:
            inv[iv] = o
    T = []
    for f in f2:
        for k in range(1, len(f) - 1):
            T.append((f[0], f[k], f[k + 1]))
    T = np.array(T, int).reshape(-1, 3)
    C = (V[T[:, 0]] + V[T[:, 1]] + V[T[:, 2]]) / 3.0
    T = T[sk.pip(C, P)]
    a, b, c = V[T[:, 0]], V[T[:, 1]], V[T[:, 2]]
    cross = (b[:, 0] - a[:, 0]) * (c[:, 1] - a[:, 1]) - (b[:, 1] - a[:, 1]) * (c[:, 0] - a[:, 0])
    T, cross = T[np.abs(cross) > 1e-10], cross[np.abs(cross) > 1e-10]
    T[cross < 0] = T[cross < 0][:, ::-1]
    return V, [tuple(int(i) for i in t) for t in T], inv


def _inset(P, m):
    """The outline P drawn in by m (None when nothing is left of it)."""
    Q = sk.offset_poly(P, -m)
    Q = Q[sk.pip(Q, P) & (sk.dist_poly(Q, P) > 0.8 * m)]
    out = []
    for q in Q:
        if not out or np.linalg.norm(q - out[-1]) > 0.0015:
            out.append(q)
    if len(out) > 1 and np.linalg.norm(out[0] - out[-1]) <= 0.0015:
        out.pop()
    return np.array(out, float) if len(out) >= 3 and sk.area2(np.array(out, float)) > 1e-5 else None


def _flute_mesh(P, margin, flutes, step):
    """The lens's mesh: the rim P, a loop 'margin' inside it, and inside that the flute lines (half a pitch apart)
    as mesh edges with a point every 'step'. Returns (V, T, ring, wave): ring[i] the vertex on P[i]; wave(V) -> 0 on
    a ridge .. 1 in a valley, and the valley's number (-1: none) for each vertex."""
    n = len(P)
    pts = [(float(p[0]), float(p[1])) for p in P]
    edges = [(i, (i + 1) % n) for i in range(n)]
    Q = _inset(P, margin)
    ax, half, mid = 0, 0.0, 0.0
    if Q is not None:
        m = len(Q)
        cuts = [[] for _ in range(m)]
        ks = []
        if flutes:
            ax = 0 if flutes.get("dir", "v") == "v" else 1
            half = 0.5 * flutes["pitch"]
            lo, hi = Q[:, ax].min(), Q[:, ax].max()
            mid = 0.5 * (lo + hi) + flutes.get("phase", 0.0) * half
            ks = [k for k in range(int(math.floor((lo - mid) / half)) - 1, int(math.ceil((hi - mid) / half)) + 2)
                  if lo + 0.0025 < mid + k * half < hi - 0.0025]
        for k in ks:
            c = mid + k * half
            for i in range(m):
                a, b = Q[i], Q[(i + 1) % m]
                if (a[ax] <= c) != (b[ax] <= c):
                    t = (c - a[ax]) / (b[ax] - a[ax])
                    cuts[i].append((t, k, a[1 - ax] + t * (b[1 - ax] - a[1 - ax])))
        items = []  # inner loop with the flute ends: (point, flute or None, where along it)
        for i in range(m):
            items.append(((float(Q[i][0]), float(Q[i][1])), None, 0.0))
            for t, k, o in sorted(cuts[i]):
                p = [0.0, 0.0]
                p[ax], p[1 - ax] = mid + k * half, o
                items.append((tuple(p), k, o))
        keep = []
        for j, (p, k, o) in enumerate(items):  # a corner almost on a flute end would leave a sliver
            if k is None and any(q[1] is not None and math.hypot(q[0][0] - p[0], q[0][1] - p[1]) < 0.0012
                                 for q in (items[j - 1], items[(j + 1) % len(items)])):
                continue
            keep.append((p, k, o))
        loop, ends = [], {}
        for p, k, o in keep:
            if k is not None:
                ends.setdefault(k, []).append((o, len(pts)))
            loop.append(len(pts))
            pts.append(p)
        edges += [(loop[i], loop[(i + 1) % len(loop)]) for i in range(len(loop))]
        for k, es in ends.items():
            es.sort()
            for (o0, i0), (o1, i1) in zip(es[0::2], es[1::2]):
                nseg = max(1, int(math.ceil((o1 - o0) / step)))
                prev = i0
                for j in range(1, nseg):
                    p = [0.0, 0.0]
                    p[ax], p[1 - ax] = mid + k * half, o0 + (o1 - o0) * j / nseg
                    edges.append((prev, len(pts)))
                    prev = len(pts)
                    pts.append(tuple(p))
                edges.append((prev, i1))
    V, T, inv = _cdt(pts, edges, P)

    def wave(V):
        if not half:
            return np.zeros(len(V)), np.full(len(V), -1, int)
        x = (V[:, ax] - mid) / half
        k = np.round(x).astype(int)
        valley = np.where((np.abs(x - k) < 1e-5) & (k % 2 != 0), k, -1)
        return 1.0 - np.abs(np.mod(x, 2.0) - 1.0), valley
    return V, T, [inv[i] for i in range(n)], wave


class Unit(hl.Unit):
    """A lamp unit with a lens of pressed glass (the car's left one; see carheadlamps.Unit for outline, depth, gap,
    frame, wall, floor, gasket). flutes: dict(dir="v" | "h", pitch, amp[, phase]) or None. margin: the plain border
    of the lens, where it rises from its seat to its crown. dome: how far the lens's middle swells beyond that (a
    sealed beam's face). base: the level of the panel round the opening. lens: the lens's material - None (the
    class's LENS, "GlassLamp") is a clear pane (an object of its own, with the light sources seen through it); any other is a solid lens. lens_tag:
    the LampRig name a solid lens lights up with. edge: how fine the lens follows a curved skin along its flutes."""

    def __init__(self, side, outline, flutes=None, margin=0.010, dome=0.0, base=0.0, seat=0.003, crown=0.0015, lens=None,
                 lens_tag=None, edge=0.03, **kw):
        materials()
        self.flutes, self.margin, self.dome, self.base = flutes, margin, dome, base
        self.lens_mat, self.lens_tag, self.edge = lens or self.LENS, lens_tag, edge
        self.clear = self.lens_mat == self.LENS
        self._solid_done = False
        kw.setdefault("gap", 0.005)
        super().__init__(side, outline, seat=seat - base, crown=crown + base, **kw)

    # replaces carheadlamps.Unit._lens
    def _lens(self):
        s, P = self.side, self.P
        V, T, ring, wave = _flute_mesh(P, self.margin, self.flutes, self.edge)
        d = sk.dist_poly(V, P)
        d[ring] = 0.0
        lv = -self.seat + (self.crown + self.seat) * _smooth(d / (0.95 * self.margin))
        if self.dome:
            lv += self.dome * (1.0 - (1.0 - np.clip(d / max(d.max(), 1e-6), 0.0, 1.0)) ** 2)
        w, valley = wave(V)
        valley[d < 0.5 * self.margin] = -1
        if self.flutes:
            lv -= self.flutes["amp"] * w * np.clip(d / (0.9 * self.margin), 0.0, 1.0)
        lv[ring] = -self.seat
        co = [s.P(float(u), float(z), float(l)) for (u, z), l in zip(V, lv)]
        a, b, c = T[0]
        m = (V[a] + V[b] + V[c]) / 3.0
        if (co[b] - co[a]).cross(co[c] - co[a]).dot(s.nrm(float(m[0]), float(m[1]))) < 0:
            T = [(i, k, j) for i, j, k in T]
        self.lens = (V, T, ring, lv, co)
        self.valley = valley
        self.bvh = BVHTree.FromPolygons([tuple(p) for p in co], T)
        mn = Vector((min(p.x for p in co), min(p.y for p in co), min(p.z for p in co)))
        mx = Vector((max(p.x for p in co), max(p.y for p in co), max(p.z for p in co)))
        self.size = mx - mn
        self.span = max((co[i] - co[j]).length for i in ring[::3] for j in ring[::3])
        self.centre = 0.5 * (mn + mx)

    def _bucket(self):
        if self.clear:
            return super()._bucket()
        self.housing = set()

    def _crease(self, bm, verts):
        """The valleys between the flutes as hard edges (verts: the lens's vertices in the order of its mesh)."""
        V, T, ring, lv, co = self.lens
        for tri in T:
            for i, j in ((tri[0], tri[1]), (tri[1], tri[2]), (tri[2], tri[0])):
                if self.valley[i] >= 0 and self.valley[i] == self.valley[j]:
                    e = bm.edges.get((verts[i], verts[j]))
                    if e:
                        e.smooth = False

    def _lens_object(self, name, mirror):
        """The clear pane as an object: a closed shell 'thick' deep with UVs, its outer face fluted."""
        V, T, ring, lv, co = self.lens
        s = self.side
        g = Geo()
        mi = g.mi(self.lens_mat)
        uvl = g.bm.loops.layers.uv.new("UVMap")
        u0, z0 = self.P.min(0)
        sx = -1.0 if mirror else 1.0

        def vert(p):
            return g.bm.verts.new((sx * p.x, p.y, p.z))
        outer = [vert(p) for p in co]
        uv = {outer[k]: (float(u - u0), float(z - z0)) for k, (u, z) in enumerate(V)}
        n = len(ring)
        Vi, Ti, inv = _cdt([(float(p[0]), float(p[1])) for p in self.P], [(i, (i + 1) % n) for i in range(n)], self.P)
        ri = [inv[i] for i in range(n)]
        inner = [vert(s.P(float(u), float(z), -(self.seat + self.thick))) for u, z in Vi]
        for k, (u, z) in enumerate(Vi):
            uv[inner[k]] = (float(u - u0), float(z - z0))
        faces = [(outer[a], outer[b], outer[c]) for a, b, c in T]
        a, b, c = Ti[0]
        n_in = (inner[b].co - inner[a].co).cross(inner[c].co - inner[a].co)
        n_out = (outer[T[0][1]].co - outer[T[0][0]].co).cross(outer[T[0][2]].co - outer[T[0][0]].co)
        flip = n_in.dot(n_out) > 0
        faces += [(inner[a], inner[c], inner[b]) if flip else (inner[a], inner[b], inner[c]) for a, b, c in Ti]
        for i in range(n):
            j = (i + 1) % n
            faces.append((outer[ring[j]], outer[ring[i]], inner[ri[i]], inner[ri[j]]))
        for vs in faces:
            vs = list(reversed(vs)) if mirror else list(vs)
            try:
                f = g.bm.faces.new(vs)
            except ValueError:
                continue
            f.material_index = mi
            f.smooth = True
            for lp in f.loops:
                lp[uvl].uv = uv[lp.vert]
        g.shade(50)
        self._crease(g.bm, outer)
        return g.to_object(name, None)

    def _solid_lens(self):
        """A solid lens: its outer face joins the housing's mesh and is what lights up."""
        if self._solid_done or self.clear:
            return
        self._solid_done = True
        V, T, ring, lv, co = self.lens
        g = self.g
        vs = [g.bm.verts.new(p) for p in co]
        fs = [g._face((vs[a], vs[b], vs[c]), self.lens_mat, True) for a, b, c in T]
        fs = [f for f in fs if f]
        g.shade(50, fs)
        self._crease(g.bm, vs)
        if self.lens_tag:
            self._tag(self.lens_tag, fs)

    def bezel(self, width=0.012, height=0.006, mat="LampSilver", foot=0.0008):
        """A trim ring standing on the skin round the opening: 'width' wide from the lens's rim outward (over the
        gasket), 'height' proud of the panel, a rounded bead whose inner side comes down to the glass."""
        g, s, P, b = self.g, self.side, self.P, self.base
        prof = [(foot, -self.seat - 0.0012), (foot + 0.10 * width, b + 0.62 * height), (foot + 0.30 * width, b + 0.94 * height),
                (foot + 0.52 * width, b + height), (foot + 0.76 * width, b + 0.78 * height), (foot + 0.94 * width, b + 0.32 * height),
                (foot + width, b - 0.0015)]
        loops = [[g.bm.verts.new(s.P(float(u), float(z), lv)) for u, z in sk.offset_poly(P, o)] for o, lv in prof]
        n = len(P)
        fs = []
        for j in range(len(prof) - 1):
            A, B = loops[j], loops[j + 1]
            for i in range(n):
                k = (i + 1) % n
                f = g._face((A[i], A[k], B[k], B[i]), mat, True)
                if f:
                    fs.append(f)
        g.bm.normal_update()
        top = [f for f in fs if loops[3][0] in f.verts]
        m = self.P[0]
        if top and top[0].normal.dot(s.nrm(float(m[0]), float(m[1]))) < 0:
            for f in fs:
                f.normal_flip()
        g.shade(55, fs)
        return fs


def build(units, rig, lift=0.004, extra=None):
    """The objects of a car's lamp units (each designed for the car's left; the right ones are their mirror images):
    body_lamps (housings, sources, bezels, solid lenses), a pane a side for every clear lens (body_glass_lamp_L / _R,
    then _L2 / _R2 ...), and the LampRig shells: one per tag and side over all the units. The units may be of this
    module or plain carheadlamps.Unit (or their tail lamp kin, cartaillamps.py); the first one names the objects.
    extra: {"Brake": {"L": faces, "R": faces}} - faces of other meshes (a lamp drawn on the skin) that light up with
    the same LampRig shell."""
    both = Geo()
    lit, clear = {}, []
    kind, (obj, pane) = units[0].KIND, units[0].OBJ
    groups = {}         # a unit's panel name -> its Geos (one, or (left, right) for a "{s}" name); None: 'both'

    def target(un, mirror):
        key = getattr(un, "panel", None)
        if not key:
            return both
        if key not in groups:
            groups[key] = (Geo(), Geo()) if "{s}" in key else (Geo(),)
        gs = groups[key]
        return gs[1 if mirror and len(gs) == 2 else 0]
    for un in units:
        if hasattr(un, "_solid_lens"):
            un._solid_lens()
        near, front = un.check()
        g = un.g
        g.bm.normal_update()
        t0 = sum(t.tris() for t in {target(un, False), target(un, True)})
        maps = []
        for mirror in (False, True):
            vmap, fmap = {}, {}
            both_ = both
            both = target(un, mirror)
            for v in g.bm.verts:
                vmap[v] = both.bm.verts.new((-v.co.x, v.co.y, v.co.z) if mirror else v.co)
            for f in g.bm.faces:
                vs = [vmap[v] for v in f.verts]
                if mirror:
                    vs.reverse()
                try:
                    nf = both.bm.faces.new(vs)
                except ValueError:
                    continue
                nf.material_index = both.mi(g.slots[f.material_index])
                nf.smooth = f.smooth
                fmap[f] = nf
            for e in g.bm.edges:
                if not e.smooth:
                    ne = both.bm.edges.get((vmap[e.verts[0]], vmap[e.verts[1]]))
                    if ne:
                        ne.smooth = False
            maps.append(fmap)
            both = both_
        for tag, faces in un.tags.items():
            for s_, fmap in zip("LR", maps):
                lit.setdefault((tag, s_), []).extend(fmap[f] for f in faces if f in fmap and f.is_valid)
        if getattr(un, "clear", True):
            clear.append(un)
        T = un.lens[1]
        print("%s %s unit: %.0f mm across, %.0f mm high (box %.0f x %.0f x %.0f mm), u %.3f..%.3f z %.3f..%.3f; %s lens %d tris, "
              "%s %d tris (both); %s" % (
                  kind, un.name, 1000 * un.span, 1000 * un.size.z, 1000 * un.size.x, 1000 * un.size.y, 1000 * un.size.z,
                  un.P[:, 0].min(), un.P[:, 0].max(), un.P[:, 1].min(), un.P[:, 1].max(), getattr(un, "lens_mat", un.LENS), len(T),
                  "housing and the rest" if getattr(un, "clear", True) else "in body_lamps",
                  sum(t.tris() for t in {target(un, False), target(un, True)}) - t0,
                  "sources clear the lens by %.1f mm, %d vertices before it" % (1000 * near, front) if near < 1e8 else "a solid lens, nothing behind it"))
        if front:
            print("WARN lamp %s: %d vertices of its light sources stand before the lens" % (un.name, front))
    both.bm.normal_update()
    for gs in groups.values():
        for t in gs:
            t.bm.normal_update()
    for tag, sides in (extra or {}).items():
        for s_, fs in sides.items():
            lit.setdefault((tag, s_), []).extend(f for f in fs if f.is_valid)
    for (tag, s_), fs in lit.items():
        cp.lamp_shell("%s_%s" % (tag, s_), fs, rig, None, lift)
    objs = [both.to_object(obj, None)] if len(both.bm.faces) or not groups else []
    if not objs:
        both.bm.free()
    for key, gs in groups.items():
        if len(gs) == 2:
            objs += [gs[0].to_object(key.format(s="L"), None), gs[1].to_object(key.format(s="R"), None)]
        else:
            objs.append(gs[0].to_object(key, None))
    count = {}
    for un in clear:
        key = getattr(un, "panel", None)
        k = count[key] = count.get(key, 0) + 1
        sfx = "" if k == 1 else str(k)
        if not key:
            names = (pane + "_L" + sfx, pane + "_R" + sfx)
        elif "{s}" in key:
            names = (key.format(s="L") + "_glass" + sfx, key.format(s="R") + "_glass" + sfx)
        else:
            names = (key + "_glass_L" + sfx, key + "_glass_R" + sfx)
        objs += [un._lens_object(names[0], False), un._lens_object(names[1], True)]
    for un in units:
        un.g.bm.free()
        un.objects = objs
    return objs


def attach(objs, body):
    for o in objs:
        o.parent = body
    return objs
