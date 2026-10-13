
# Z-fighting fixer (post-process for the arena / track / lobby / city .blend files).
#
# Rule set (what the project owner asked for):
#   * two faces that face the same way, are closer than 3 cm and overlap in projection are a z-fight pair
#   * (1) the lower, hidden part of a face is deleted                      -> "hidden"
#   * (2) flat floating markings over ROAD_/SOLID_ are cut into that mesh  -> "imprint"
#   * (3) otherwise (thick DECO parts over ROAD_/SOLID_) the upper part is lifted so that the gap is >= 3 cm -> "raise"
#   ROAD_/SOLID_/WATER_ faces are never moved; they are only subdivided or (when something collidable is on top) trimmed.
#
# usage: blender --background file.blend --python zfix.py -- <report.json> [--save] [--dry]
import bpy, bmesh, sys, os, json, time, math
import numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
from mathutils.geometry import delaunay_2d_cdt, tessellate_polygon

SKIP = ("COL_", "MK_")
PROTECT = ("ROAD_", "SOLID_", "WATER_")
PRIO = {"ROAD": 5, "SOLID": 4, "WATER": 3, "BRK": 2, "BLD": 2, "DECO": 1}

MIN_OVERLAP = 1e-4      # m^2 : projected overlap area below which two polygons are only "touching" (1 cm^2)

def _clip(subject, clip):
    out = subject
    m = len(clip)
    for i in range(m):
        a, b = clip[i], clip[(i + 1) % m]
        ex, ey = b[0] - a[0], b[1] - a[1]
        inp, out = out, []
        if not inp:
            break
        for k in range(len(inp)):
            p, q = inp[k], inp[(k + 1) % len(inp)]
            sp = ex * (p[1] - a[1]) - ey * (p[0] - a[0])
            sq = ex * (q[1] - a[1]) - ey * (q[0] - a[0])
            if sp >= 0:
                out.append(p)
            if (sp >= 0) != (sq >= 0):
                t = sp / (sp - sq)
                out.append((p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t))
    return out

def tri_overlap_area(Ta, Tb, n):
    """area of the overlap of two 3D triangles projected onto the plane with normal n"""
    n = n / (np.linalg.norm(n) + 1e-30)
    t = np.array([1.0, 0, 0]) if abs(n[0]) < 0.9 else np.array([0, 1.0, 0])
    u = np.cross(n, t); u /= np.linalg.norm(u); v = np.cross(n, u)
    A = [(float(p @ u), float(p @ v)) for p in Ta]
    B = [(float(p @ u), float(p @ v)) for p in Tb]
    if (B[1][0] - B[0][0]) * (B[2][1] - B[0][1]) - (B[1][1] - B[0][1]) * (B[2][0] - B[0][0]) < 0:
        B = [B[0], B[2], B[1]]
    if (A[1][0] - A[0][0]) * (A[2][1] - A[0][1]) - (A[1][1] - A[0][1]) * (A[2][0] - A[0][0]) < 0:
        A = [A[0], A[2], A[1]]
    poly = _clip(A, B)
    if len(poly) < 3:
        return 0.0
    ar = 0.5 * abs(sum(poly[i][0] * poly[(i + 1) % len(poly)][1] - poly[(i + 1) % len(poly)][0] * poly[i][1] for i in range(len(poly))))
    per = sum(math.hypot(poly[(i + 1) % len(poly)][0] - poly[i][0], poly[(i + 1) % len(poly)][1] - poly[i][1]) for i in range(len(poly)))
    # a strip narrower than ~8 mm (2A/P < 4 mm) only touches: it is the projection shift of two edge-adjacent tilted faces
    if per < 1e-12 or 2.0 * ar / per < 0.004:
        return 0.0
    return ar

THR = 0.0299            # 3 cm minus 0.1 mm (float noise of the stored coordinates)
RAISE_TO = 0.0306       # target gap after lifting
EPS_H = 1e-6

def prefix(name):
    return name.split("_")[0]

def protected(name):
    return name.startswith(PROTECT)

class World:
    def __init__(self):
        self.objs = []
        verts, tris, oid, pid = [], [], [], []
        off = 0
        for o in bpy.data.objects:
            if o.type != "MESH" or o.name.startswith(SKIP):
                continue
            me = o.data
            me.calc_loop_triangles()
            nv = len(me.vertices)
            if nv == 0 or len(me.loop_triangles) == 0:
                continue
            co = np.empty(nv * 3, dtype=np.float64)
            me.vertices.foreach_get("co", co)
            co = co.reshape(-1, 3)
            mw = np.array(o.matrix_world, dtype=np.float64)
            w = co @ mw[:3, :3].T + mw[:3, 3]
            nt = len(me.loop_triangles)
            tv = np.empty(nt * 3, dtype=np.int64)
            me.loop_triangles.foreach_get("vertices", tv)
            tp = np.empty(nt, dtype=np.int64)
            me.loop_triangles.foreach_get("polygon_index", tp)
            verts.append(w)
            tris.append(tv.reshape(-1, 3) + off)
            oid.append(np.full(nt, len(self.objs), dtype=np.int64))
            pid.append(tp)
            self.objs.append(o)
            off += nv
        self.V = np.vstack(verts) if verts else np.zeros((0, 3))
        self.T = np.vstack(tris) if tris else np.zeros((0, 3), dtype=np.int64)
        self.OID = np.concatenate(oid) if oid else np.zeros(0, dtype=np.int64)
        self.PID = np.concatenate(pid) if pid else np.zeros(0, dtype=np.int64)
        self._pc = {}
        self._adj = {}

    def name(self, oi):
        return self.objs[oi].name

    def poly_tris(self, oi, pi):
        """Blender's own triangulation of the polygon (vertex-id triples): the surface the renderer actually draws"""
        m = self._pc.get(oi)
        if m is None:
            me = self.objs[oi].data
            me.calc_loop_triangles()
            m = {}
            for lt in me.loop_triangles:
                m.setdefault(lt.polygon_index, []).append(tuple(lt.vertices))
            self._pc[oi] = m
        return m.get(pi, [])

    def poly_world(self, oi, pi):
        o = self.objs[oi]
        me = o.data
        mw = o.matrix_world
        return [mw @ me.vertices[v].co for v in me.polygons[pi].vertices]

    def poly_normal(self, oi, pi):
        P = self.poly_world(oi, pi)
        n = Vector((0, 0, 0))
        m = len(P)
        for i in range(m):
            a, b = P[i], P[(i + 1) % m]
            n.x += (a.y - b.y) * (a.z + b.z)
            n.y += (a.z - b.z) * (a.x + b.x)
            n.z += (a.x - b.x) * (a.y + b.y)
        return n.normalized() if n.length > 1e-12 else n

    def adjacency(self, oi):
        """vertex -> polygons map of an object"""
        a = self._adj.get(oi)
        if a is None:
            a = {}
            for p in self.objs[oi].data.polygons:
                for v in p.vertices:
                    a.setdefault(v, []).append(p.index)
            self._adj[oi] = a
        return a

    def is_flat(self, oi, pi):
        """True when every polygon touching this one (same object) is (nearly) coplanar-facing, i.e. it is a floating decal, not a box side"""
        me = self.objs[oi].data
        n0 = self.poly_normal(oi, pi)
        adj = self.adjacency(oi)
        seen = set()
        for v in me.polygons[pi].vertices:
            for q in adj[v]:
                if q == pi or q in seen:
                    continue
                seen.add(q)
                if self.poly_normal(oi, q).dot(n0) < 0.9:
                    return False
        return True

def find_pairs(W, thr=THR, dot_min=0.98):
    """returns dict key=((oa,pa),(ob,pb)) -> stats"""
    V, T, OID, PID = W.V, W.T, W.OID, W.PID
    if len(T) == 0:
        return {}
    P0, P1, P2 = V[T[:, 0]], V[T[:, 1]], V[T[:, 2]]
    N = np.cross(P1 - P0, P2 - P0)
    ar = np.linalg.norm(N, axis=1)
    ok = ar > 1e-10
    N[ok] /= ar[ok][:, None]
    D = np.einsum("ij,ij->i", N, P0)
    tree = BVHTree.FromPolygons([tuple(v) for v in V.tolist()], [tuple(t) for t in T.tolist()])
    g = (P0 + P1 + P2) / 3.0
    S = [g]
    for P in (P0, P1, P2):
        S.append(P * 0.7 + g * 0.3)
    for A, B in ((P0, P1), (P1, P2), (P2, P0)):
        S.append((A + B) * 0.5 * 0.7 + g * 0.3)
    Sl = [s.tolist() for s in S]
    ci, cj, cp = [], [], []
    rng = tree.find_nearest_range
    for i in range(len(T)):
        if not ok[i]:
            continue
        for s in Sl:
            for (_l, _n, j, _d) in rng(tuple(s[i]), thr):
                if j != i:
                    ci.append(i); cj.append(j); cp.append(s[i])
    if not ci:
        return {}
    I = np.array(ci, dtype=np.int64); J = np.array(cj, dtype=np.int64); Pp = np.array(cp)
    m = ok[J] & (np.einsum("ij,ij->i", N[I], N[J]) >= dot_min)
    I, J, Pp = I[m], J[m], Pp[m]
    sd = np.einsum("ij,ij->i", N[J], Pp) - D[J]
    m = np.abs(sd) < thr
    I, J, Pp, sd = I[m], J[m], Pp[m], sd[m]
    q = Pp - sd[:, None] * N[J]
    a, b, c = P0[J], P1[J], P2[J]
    v0, v1, v2 = b - a, c - a, q - a
    d00 = np.einsum("ij,ij->i", v0, v0); d01 = np.einsum("ij,ij->i", v0, v1); d11 = np.einsum("ij,ij->i", v1, v1)
    d20 = np.einsum("ij,ij->i", v2, v0); d21 = np.einsum("ij,ij->i", v2, v1)
    den = d00 * d11 - d01 * d01
    den[np.abs(den) < 1e-18] = 1e-18
    vv = (d11 * d20 - d01 * d21) / den
    ww = (d00 * d21 - d01 * d20) / den
    uu = 1 - vv - ww
    e = 1e-3
    m = (vv > e) & (ww > e) & (uu > e)
    I, J, sd, Pp = I[m], J[m], sd[m], Pp[m]
    tri_area = {}
    for i, j in set((min(a, b), max(a, b)) for a, b in zip(I.tolist(), J.tolist())):
        tri_area[(i, j)] = tri_overlap_area((P0[i], P1[i], P2[i]), (P0[j], P1[j], P2[j]), N[i] + N[j])
    poly_area = {}
    for (i, j), ar_ in tri_area.items():
        a_, b_ = (int(OID[i]), int(PID[i])), (int(OID[j]), int(PID[j]))
        if a_ == b_:
            continue
        k = (a_, b_) if a_ <= b_ else (b_, a_)
        poly_area[k] = poly_area.get(k, 0.0) + ar_
    pairs = {}
    for i, j, s_, p in zip(I.tolist(), J.tolist(), sd.tolist(), Pp.tolist()):
        A = (int(OID[i]), int(PID[i])); B = (int(OID[j]), int(PID[j]))
        if A == B:
            continue
        if poly_area.get((A, B) if A <= B else (B, A), 0.0) < MIN_OVERLAP:
            continue
        # s_ > 0: sample on A is above plane of B
        if A <= B:
            key, sign = (A, B), 1.0
        else:
            key, sign = (B, A), -1.0
        st = pairs.get(key)
        if st is None:
            st = pairs[key] = {"a_up": 0, "b_up": 0, "tie": 0, "a_up_min": 1e9, "b_up_min": 1e9, "dmin": 1e9, "at": p}
        h = s_ * sign                  # > 0: first polygon of the key is above
        st["dmin"] = min(st["dmin"], abs(s_))
        if h > EPS_H:
            st["a_up"] += 1; st["a_up_min"] = min(st["a_up_min"], h)
        elif h < -EPS_H:
            st["b_up"] += 1; st["b_up_min"] = min(st["b_up_min"], -h)
        else:
            st["tie"] += 1
    return pairs

def rank(W, key):
    oi, pi = key
    n = W.name(oi)
    return (PRIO.get(prefix(n), 0), n, pi)

_objarea = {}
def objarea(W, oi):
    a = _objarea.get(oi)
    if a is None:
        a = _objarea[oi] = sum(p.area for p in W.objs[oi].data.polygons)
    return a

def tilted(W, A, B):
    """True when the planes of the two polygons differ by more than 3 cm somewhere inside the pair"""
    PA, PB = W.poly_world(*A), W.poly_world(*B)
    nA, nB = W.poly_normal(*A), W.poly_normal(*B)
    dA, dB = nA.dot(PA[0]), nB.dot(PB[0])
    sa = [nB.dot(p) - dB for p in PA]
    sb = [nA.dot(p) - dA for p in PB]
    return max(max(sa) - min(sa), max(sb) - min(sb)) > THR

_comp = {}
def comp_area(W, K):
    """area of the connected same-facing polygon patch around a polygon"""
    c = _comp.get(K)
    if c is not None:
        return c
    oi, pi = K
    me = W.objs[oi].data
    adj = W.adjacency(oi)
    n0 = W.poly_normal(oi, pi)
    comp, stack = {pi}, [pi]
    while stack and len(comp) < 400:
        cur = stack.pop()
        for v in me.polygons[cur].vertices:
            for q in adj[v]:
                if q not in comp and W.poly_normal(oi, q).dot(n0) >= 0.98:
                    comp.add(q); stack.append(q)
    a = sum(me.polygons[q].area for q in comp) if len(comp) < 400 else 1e9
    for q in comp:
        _comp[(oi, q)] = a
    return a

def plan(W, pairs):
    """returns plans: sub[X] = [upper polys that hide X], imp[X] = [flat markings imprinted into X], raise_[U] = needed lift"""
    sub, imp, raise_, info = {}, {}, {}, []
    band = {}
    _comp.clear(); _objarea.clear()
    flat_cache = {}
    def flat(k):
        if k not in flat_cache:
            flat_cache[k] = W.is_flat(*k)
        return flat_cache[k]
    for (A, B), st in pairs.items():
        if st["a_up"] > st["b_up"]:
            U, L = A, B; dU = st["a_up_min"]
        elif st["b_up"] > st["a_up"]:
            U, L = B, A; dU = st["b_up_min"]
        else:
            U, L = (A, B) if rank(W, A) > rank(W, B) else (B, A)
            dU = 0.0
        nU, nL = W.name(U[0]), W.name(L[0])
        if nU.startswith("ROAD_") and nL.startswith("ROAD_") and U[0] != L[0]:
            # two different driven surfaces overlap: the object with the bigger total area (flat ground) gives way inside
            # the +-3 cm band, the narrower track keeps every face
            if objarea(W, U[0]) > objarea(W, L[0]):
                lo, hi = U, L
            else:
                lo, hi = L, U
            band.setdefault(lo, []).append(hi)
            info.append((W.name(hi[0]), W.name(lo[0]), "band"))
            continue
        if nL.startswith("ROAD_") and protected(nU) and not nU.startswith("ROAD_"):
            # a SOLID / WATER lip over a driven surface: the lip gives way inside the +-3 cm band, the road keeps every face
            sub.setdefault(U, []).append(L)
            info.append((nU, nL, "band_over_road"))
            continue
        if not protected(nL) and not protected(nU) and U[0] != L[0] + 10 ** 9 and flat(U):
            # a flat painted sheet floating over another unprotected surface: paint it into the surface (no hole behind the sheet)
            imp.setdefault(L, []).append(U); sub.setdefault(U, []).append(L); kind = "imprint"
        elif not protected(nL):
            sub.setdefault(L, []).append(U); kind = "hidden"
        elif protected(nU):
            sub.setdefault(L, []).append(U); kind = "hidden"
        elif flat(U):
            imp.setdefault(L, []).append(U); sub.setdefault(U, []).append(L); kind = "imprint"
        elif objarea(W, U[0]) > 3000.0:
            # a huge terrain-like mesh lies on a driven surface: never lift it (that buries the road), cut it open instead
            sub.setdefault(U, []).append(L); kind = "terrain_cut"
        else:
            need = RAISE_TO - (dU if dU < 1e8 else 0.0)
            raise_[U] = max(raise_.get(U, 0.0), need); kind = "raise"
        info.append((nU, nL, kind))
    # Simultaneous edits would cut a lower face with the OLD footprint of an upper face that is itself being cut in this
    # round (a sheet above it), leaving a slit through both. Defer such pairs: the upper face is edited first, the lower
    # one is cut against what is left of it in the next round.
    K = set(sub) | set(imp) | set(band)
    for Lk in list(sub):
        keep = [u for u in sub[Lk] if not (u in K and Lk not in sub.get(u, []) and Lk not in imp.get(u, []) and Lk not in band.get(u, []))]
        if keep:
            sub[Lk] = keep
        else:
            del sub[Lk]
    return sub, imp, raise_, info, band

# ---------------------------------------------------------------- raise
def apply_raise(W, raise_):
    """lift connected same-facing polygons (per object) by the needed gap; vertices are shared with the sides, which stretch"""
    done = {}
    moved = 0
    by_obj = {}
    for (oi, pi), d in raise_.items():
        by_obj.setdefault(oi, {})[pi] = d
    for oi, req in by_obj.items():
        o = W.objs[oi]
        me = o.data
        adj = W.adjacency(oi)
        seen = set()
        mwi3 = o.matrix_world.to_3x3().inverted()
        for pi, d in req.items():
            if pi in seen:
                continue
            n0 = W.poly_normal(oi, pi)
            comp, stack = {pi}, [pi]
            while stack:
                cur = stack.pop()
                for v in me.polygons[cur].vertices:
                    for q in adj[v]:
                        if q not in comp and W.poly_normal(oi, q).dot(n0) >= 0.98:
                            comp.add(q); stack.append(q)
            seen |= comp
            dd = max([d] + [req[q] for q in comp if q in req])
            verts = set()
            for q in comp:
                verts.update(me.polygons[q].vertices)
            off = mwi3 @ (n0 * dd)
            for v in verts:
                me.vertices[v].co = me.vertices[v].co + off
            moved += len(comp)
        me.update()
    return moved

# ---------------------------------------------------------------- CDT edits
def poly_color(o, pi):
    me = o.data
    p = me.polygons[pi]
    uvl = me.uv_layers.active
    u = v = 0.0
    n = 0
    if uvl is not None:
        for li in p.loop_indices:
            uv = uvl.data[li].uv
            u += uv[0]; v += uv[1]; n += 1
    uvm = (u / n, v / n) if n else (0.5, 0.5)
    cc = None
    a = me.attributes.get("cellcode")
    if a is not None and a.domain == "FACE":
        cc = a.data[pi].value
    return uvm, cc, p.material_index

def area2(pts):
    return 0.5 * sum(pts[i][0] * pts[(i + 1) % len(pts)][1] - pts[(i + 1) % len(pts)][0] * pts[i][1] for i in range(len(pts)))

def bary(p, a, b, c):
    v0 = (b[0] - a[0], b[1] - a[1]); v1 = (c[0] - a[0], c[1] - a[1]); v2 = (p[0] - a[0], p[1] - a[1])
    den = v0[0] * v1[1] - v1[0] * v0[1]
    if abs(den) < 1e-20:
        return None
    v = (v2[0] * v1[1] - v1[0] * v2[1]) / den
    w = (v0[0] * v2[1] - v2[0] * v0[1]) / den
    return (1 - v - w, v, w)

def clip_halfplane(poly, a, b, c):
    """keep the part of the 2D polygon where a*x + b*y + c >= 0"""
    out = []
    n = len(poly)
    for k in range(n):
        p, q = poly[k], poly[(k + 1) % n]
        fp = a * p[0] + b * p[1] + c
        fq = a * q[0] + b * q[1] + c
        if fp >= 0:
            out.append(p)
        if (fp >= 0) != (fq >= 0):
            t = fp / (fp - fq)
            out.append((p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t))
    return out

def process_polygon(W, X, subs, imps, stat, bands=()):
    """returns list of new faces [(world_pts, (uv, cellcode, mat))] or None when nothing changes"""
    oi, pi = X
    o = W.objs[oi]
    Pw = W.poly_world(oi, pi)
    n = W.poly_normal(oi, pi)
    if n.length < 0.5:
        return None
    org = sum(Pw, Vector()) / len(Pw)
    u = (Pw[1] - Pw[0])
    u = (u - n * u.dot(n))
    if u.length < 1e-9:
        u = Vector((1, 0, 0)) if abs(n.x) < 0.9 else Vector((0, 1, 0))
        u = u - n * u.dot(n)
    u.normalize()
    v = n.cross(u)
    def to2(p):
        d = p - org
        return (d.dot(u), d.dot(v))
    X2 = [to2(p) for p in Pw]
    vids = list(o.data.polygons[pi].vertices)
    if area2(X2) < 0:
        X2.reverse(); Pw = Pw[::-1]; vids = vids[::-1]
    Qs = []
    for role, lst in (("sub", subs), ("imp", imps)):
        for q in lst:
            Qw = W.poly_world(*q)
            Q2 = [to2(p) for p in Qw]
            a = area2(Q2)
            if abs(a) < 1e-9:
                continue
            if a < 0:
                Q2.reverse()
            if role == "sub":
                nq_ = W.poly_normal(*q)
                dq_ = nq_.dot(W.poly_world(*q)[0])
                s0_ = nq_.dot(org) - dq_
                sa_, sb_ = nq_.dot(u), nq_.dot(v)
                T_ = THR + (0.016 if protected(o.name) else 0.003)     # wider for warped driven-surface quads
                Qc = clip_halfplane(Q2, -sa_, -sb_, T_ - s0_)
                if len(Qc) >= 3:
                    Qc = clip_halfplane(Qc, sa_, sb_, T_ + s0_)
                if len(Qc) < 3 or abs(area2(Qc)) < 1e-9:
                    continue
                Q2 = Qc
            Qs.append((role, q, Q2))
    for q in bands:
        Qw = W.poly_world(*q)
        nq = W.poly_normal(*q)
        dq = nq.dot(Qw[0])
        s0 = nq.dot(org) - dq
        sa, sb = nq.dot(u), nq.dot(v)
        Q2 = [to2(p) for p in Qw]
        if area2(Q2) < 0:
            Q2.reverse()
        T = THR + (0.016 if protected(o.name) else 0.003)        # margin for warped (non-planar) quads
        Q2 = clip_halfplane(Q2, -sa, -sb, T - s0)         # s <= T
        if len(Q2) >= 3:
            Q2 = clip_halfplane(Q2, sa, sb, T + s0)       # s >= -T
        if len(Q2) >= 3 and abs(area2(Q2)) > 1e-9:
            Qs.append(("sub", q, Q2))
    if not Qs:
        return None
    verts, faces = [], []
    loc = {v: i for i, v in enumerate(vids)}
    tri3 = [(loc[a], loc[b], loc[c]) for (a, b, c) in W.poly_tris(oi, pi) if a in loc and b in loc and c in loc]
    if not tri3:
        tri3 = [tuple(t) for t in tessellate_polygon([[Vector((p[0], p[1], 0.0)) for p in X2]])]
    nX = len(X2)
    diag = set()
    for t in tri3:
        for k in range(3):
            a, b = t[k], t[(k + 1) % 3]
            if (b - a) % nX not in (1, nX - 1):
                diag.add((min(a, b), max(a, b)))
    faces.append(list(range(len(X2)))); verts.extend(Vector(p) for p in X2)
    for role, q, Q2 in Qs:
        faces.append(list(range(len(verts), len(verts) + len(Q2)))); verts.extend(Vector(p) for p in Q2)
    def run(otype):
        return delaunay_2d_cdt(verts, sorted(diag), faces, otype, 1e-6)
    vc, ed, fc, ov, oe, of = run(1)      # triangles only: no slits / duplicate vertices / overlapping n-gons
    base_col = poly_color(o, pi)
    cols = {}
    out = []
    changed = False
    for f, orig in zip(fc, of):
        if 0 not in orig:
            continue
        ids = [i for i in orig if i != 0]
        subhit = [i for i in ids if Qs[i - 1][0] == "sub"]
        imphit = [i for i in ids if Qs[i - 1][0] == "imp"]
        if subhit:
            changed = True
            continue
        if imphit:
            changed = True
            qk = max((Qs[i - 1][1] for i in imphit), key=lambda k: rank(W, k))
            col = cols.get(qk)
            if col is None:
                col = cols[qk] = poly_color(W.objs[qk[0]], qk[1])
        else:
            col = base_col
        pts3 = []
        for vi in f:
            p = vc[vi]
            best, bw = None, -1e9
            for t in tri3:
                a, b, c = X2[t[0]], X2[t[1]], X2[t[2]]
                w = bary((p.x, p.y), a, b, c)
                if w is None:
                    continue
                mn = min(w)
                if mn > bw:
                    bw, best = mn, (t, w)
            if best is None:
                pts3.append(org + u * p.x + v * p.y)
            else:
                t, w = best
                P3 = [Pw[t[0]], Pw[t[1]], Pw[t[2]]]
                pts3.append(P3[0] * w[0] + P3[1] * w[1] + P3[2] * w[2])
        out.append((pts3, col))
    if not changed:
        return None
    return out

def fix_tjunctions(bm, tol=2e-5):
    """boundary vertices that lie on the interior of another boundary edge split that edge (no cracks / sparkles)"""
    from mathutils.kdtree import KDTree
    total = 0
    for _ in range(3):
        bm.verts.ensure_lookup_table(); bm.edges.ensure_lookup_table()
        bedges = [e for e in bm.edges if len(e.link_faces) == 1]
        if not bedges:
            break
        bverts = {v for e in bedges for v in e.verts}
        bl = list(bverts)
        kd = KDTree(len(bl))
        for i, v in enumerate(bl):
            kd.insert(v.co, i)
        kd.balance()
        splits = []
        for e in bedges:
            a, b = e.verts[0].co, e.verts[1].co
            L = (b - a).length
            if L < 4 * tol:
                continue
            mid = (a + b) * 0.5
            d = (b - a) / L
            hits = []
            for (co, i, dist) in kd.find_range(mid, L * 0.5 + tol):
                v = bl[i]
                if v is e.verts[0] or v is e.verts[1]:
                    continue
                t = (v.co - a).dot(d)
                if t <= tol or t >= L - tol:
                    continue
                if (v.co - (a + d * t)).length < tol:
                    hits.append((t, v))
            if hits:
                splits.append((e, sorted(hits, key=lambda h: h[0])))
        if not splits:
            break
        for e, hits in splits:
            cur = e
            for t, v in hits:
                if not cur.is_valid:
                    break
                a = cur.verts[0].co; b = cur.verts[1].co
                L = (b - a).length
                if L < 1e-9:
                    break
                tt = (v.co - a).dot((b - a) / L)
                if tt <= 1e-6 or tt >= L - 1e-6:
                    continue
                ne, nv = bmesh.utils.edge_split(cur, cur.verts[0], tt / L)
                nv.co = v.co.copy()
                total += 1
                # continue splitting the remaining part (the edge that does not contain the first vertex)
                cur = ne if (ne.verts[0] is nv or ne.verts[1] is nv) and len(ne.link_faces) == 1 else cur
        bmesh.ops.remove_doubles(bm, verts=list(bm.verts), dist=1e-5)
    return total

def apply_cdt(W, sub, imp, report, band):
    keys = set(sub.keys()) | set(imp.keys()) | set(band.keys())
    per_obj = {}
    stat = {}
    for X in keys:
        res = process_polygon(W, X, sub.get(X, []), imp.get(X, []), stat, band.get(X, []))
        if res is None and X in band and not sub.get(X) and not imp.get(X) and W.objs[X[0]].data.polygons[X[1]].area < 0.6:
            res = []          # a leftover fragment on the edge of a cut band that still touches the other surface: drop it
            stat["band_fragments_dropped"] = stat.get("band_fragments_dropped", 0) + 1
        if res is None:
            continue
        per_obj.setdefault(X[0], []).append((X[1], res))
    ndel = nadd = 0
    emptied = []
    for oi, items in per_obj.items():
        o = W.objs[oi]
        me = o.data
        bm = bmesh.new()
        bm.from_mesh(me)
        bm.faces.ensure_lookup_table()
        uvl = bm.loops.layers.uv.active
        cl = bm.faces.layers.int.get("cellcode")
        mwi = o.matrix_world.inverted()
        old = list(bm.faces)
        bm.verts.ensure_lookup_table()
        kill = []
        total = len(old)
        # warped (non-planar) n-gons: adding a vertex to such a polygon changes Blender's triangulation and with it the
        # drawn surface. Freeze the current triangulation first (same triangles the renderer draws today).
        done_pi = {pi for pi, _ in items}
        for p in me.polygons:
            if len(p.vertices) > 3 and p.index not in done_pi:
                pts_ = [me.vertices[v].co for v in p.vertices]
                nn = p.normal
                dd = nn.dot(pts_[0])
                if max(abs(nn.dot(q) - dd) for q in pts_) > 0.002:
                    of = old[p.index]
                    for (a, b, c) in W.poly_tris(oi, p.index):
                        try:
                            nf = bm.faces.new((bm.verts[a], bm.verts[b], bm.verts[c]))
                        except ValueError:
                            continue
                        nf.material_index = of.material_index
                        if uvl is not None:
                            for l in nf.loops:
                                for lo in of.loops:
                                    if lo.vert is l.vert:
                                        l[uvl].uv = lo[uvl].uv
                                        break
                        if cl is not None:
                            nf[cl] = of[cl]
                    kill.append(of)
                    stat["frozen_ngons"] = stat.get("frozen_ngons", 0) + 1
        for pi, faces in items:
            kill.append(old[pi])
            ndel += 1
        if len(kill) >= total and not all(len(r) for _, r in items):
            pass
        new_faces = []
        for pi, faces in items:
            for pts3, (uvm, cc, mat) in faces:
                vs = []
                for p in pts3:
                    vv = bm.verts.new(mwi @ p)
                    if not vs or (vv.co - vs[-1].co).length > 1e-7:
                        vs.append(vv)
                if len(vs) > 1 and (vs[0].co - vs[-1].co).length <= 1e-7:
                    vs.pop()
                if len(vs) < 3:
                    continue
                try:
                    f = bm.faces.new(vs)
                except ValueError:
                    continue
                f.material_index = mat
                if uvl is not None:
                    for l in f.loops:
                        l[uvl].uv = uvm
                if cl is not None and cc is not None:
                    f[cl] = cc
                new_faces.append(f)
                nadd += 1
        bmesh.ops.delete(bm, geom=kill, context="FACES")
        # drop zero-area slivers created by the splitting (collinear triangles; area < 1 cm x 1 cm)
        sl = [f for f in new_faces if f.is_valid and f.calc_area() < 1e-4]
        if sl:
            bmesh.ops.delete(bm, geom=sl, context="FACES")
            stat["slivers"] = stat.get("slivers", 0) + len(sl)
        bm.verts.index_update()
        bmesh.ops.remove_doubles(bm, verts=list(bm.verts), dist=1e-5)
        loose = [v for v in bm.verts if not v.link_faces]
        if loose:
            bmesh.ops.delete(bm, geom=loose, context="VERTS")
        stat["t_splits"] = stat.get("t_splits", 0) + fix_tjunctions(bm)
        nf = len(bm.faces)
        bm.to_mesh(me)
        bm.free()
        me.update()
        if nf == 0:
            emptied.append(o.name)
    report["cdt_polys_replaced"] = ndel
    report["cdt_faces_added"] = nadd
    report["emptied_objects"] = emptied
    report.update({"cdt_" + k: v for k, v in stat.items()})
    return emptied

def fix_round(report_rounds, dry=False):
    t0 = time.time()
    W = World()
    pairs = find_pairs(W)
    rep = {"pairs": len(pairs)}
    if not pairs:
        report_rounds.append(rep)
        return False
    sub, imp, raise_, info, band = plan(W, pairs)
    kinds = {}
    for nU, nL, k in info:
        kinds.setdefault(k, {}).setdefault("%s -> %s" % (nU, nL), 0)
        kinds[k]["%s -> %s" % (nU, nL)] += 1
    rep["kinds"] = {k: {"total": sum(v.values()), "top": sorted(v.items(), key=lambda kv: -kv[1])[:12]} for k, v in kinds.items()}
    rep["sub_polys"] = len(sub); rep["imp_polys"] = len(imp); rep["raise_polys"] = len(raise_)
    if dry:
        report_rounds.append(rep)
        return False
    if raise_:
        rep["raised_polys"] = apply_raise(W, raise_)
        bpy.context.view_layer.update()
        report_rounds.append(rep)
        return True
    emptied = apply_cdt(W, sub, imp, rep, band)
    bpy.context.view_layer.update()
    rep["sec"] = round(time.time() - t0, 1)
    report_rounds.append(rep)
    return True

def remove_empty_deco():
    removed, kept = [], []
    for o in list(bpy.data.objects):
        if o.type == "MESH" and len(o.data.polygons) == 0:
            if o.name.startswith("DECO_"):
                me = o.data
                bpy.data.objects.remove(o, do_unlink=True)
                bpy.data.meshes.remove(me)
                removed.append(o.name if False else "")
            else:
                kept.append(o.name)
    return removed, kept

def run(max_rounds=14, dry=False):
    rounds = []
    names_before = [o.name for o in bpy.data.objects if o.type == "MESH"]
    for r in range(max_rounds):
        changed = fix_round(rounds, dry=dry)
        if not changed:
            break
    after = [o.name for o in bpy.data.objects if o.type == "MESH"]
    empty_deco = [o.name for o in bpy.data.objects if o.type == "MESH" and len(o.data.polygons) == 0 and o.name.startswith("DECO_")]
    empty_other = [o.name for o in bpy.data.objects if o.type == "MESH" and len(o.data.polygons) == 0 and not o.name.startswith("DECO_")]
    if not dry:
        for n in empty_deco:
            o = bpy.data.objects[n]
            me = o.data
            bpy.data.objects.remove(o, do_unlink=True)
            bpy.data.meshes.remove(me)
    return {"rounds": rounds, "removed_empty_deco": empty_deco, "empty_non_deco_kept": empty_other}

if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    out = argv[0] if argv else None
    dry = "--dry" in argv
    t = time.time()
    res = run(dry=dry)
    res["file"] = bpy.data.filepath
    res["sec"] = round(time.time() - t, 1)
    if "--save" in argv and not dry:
        bpy.ops.wm.save_mainfile()
        res["saved"] = True
    if out:
        with open(out, "w", encoding="utf-8") as f:
            json.dump(res, f, indent=1)
    print("ZFIX " + json.dumps({"file": os.path.basename(bpy.data.filepath), "rounds": [{k: v for k, v in r.items() if k != "kinds"} for r in res["rounds"]],
                                "removed_empty_deco": res["removed_empty_deco"], "empty_non_deco_kept": res["empty_non_deco_kept"], "sec": res["sec"]}))
