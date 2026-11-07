"""
Z-fighting fix shared by the gen_<car>.py scripts (call it after every mesh is built, before the report + save):

    import os, sys; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    import realcar_zfix; realcar_zfix.resolve(root)

Finds the same-facing coplanar faces that overlap (the method of ArtSource/ZFix3/_build/zscan_fbx.py: planes closer
than PLANE_TOL, normals within ~6 degrees, projected overlap > 0.2 cm^2 and > 0.5 mm wide, edge neighbours ignored)
and pulls one face of every pair GAP (2.5 mm) away from the other, along its normal:
  - the face already in front (decal, lens, badge, window on its trim, hole on its rim...) is raised further out;
  - for faces in the same plane, the smaller one is raised (it is the decal / the end of a strip inside a housing);
    equal ones: the face built later;
  - "body" (the painted shell) and the LampRig shells never move: a detail lying under the paint is sunk deeper,
    one in the paint plane (or crossing it: a flat strip over a curved panel) is raised clear of it;
  - a face is never raised past the car's original bounding box (the dims stay exact): the face under it sinks.
A face moves with every face that is flat-connected to it (a split panel moves as one piece); its vertices carry the
side faces of its box along, so boxes grow by a few mm on the overlapping side only. Repeats until nothing overlaps,
so stacks (glass on trim on paint) end up GAP apart layer by layer, the increasing epsilon of up() in
ArtSource/Party/_build/build_king_spleef_arenas.py.
"""
import math
import bpy
import numpy as np
from mathutils import Vector

PLANE_TOL = 0.0024     # a bit wider than the scanner's 2 mm so nothing ends up just inside its tolerance
DOT_MIN = 0.995
MIN_AREA = 2e-5
MIN_WIDTH = 0.0005
GAP = 0.0025           # final distance between two overlapping layers (the scanner flags <= 2 mm)
PROTECT = ("body",)


def _clip(subject, clipp):
    out = subject
    m = len(clipp)
    for i in range(m):
        a, b = clipp[i], clipp[(i + 1) % m]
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


def _ccw(T):
    if (T[1][0] - T[0][0]) * (T[2][1] - T[0][1]) - (T[1][1] - T[0][1]) * (T[2][0] - T[0][0]) < 0:
        return [T[0], T[2], T[1]]
    return T


def _overlap2d(A, B, want_poly=False):
    poly = _clip(_ccw(A), _ccw(B))
    n = len(poly)
    if n < 3:
        return (0.0, poly) if want_poly else 0.0
    ar = 0.5 * abs(sum(poly[i][0] * poly[(i + 1) % n][1] - poly[(i + 1) % n][0] * poly[i][1] for i in range(n)))
    per = sum(math.hypot(poly[(i + 1) % n][0] - poly[i][0], poly[(i + 1) % n][1] - poly[i][1]) for i in range(n))
    if per < 1e-12 or 2.0 * ar / per < MIN_WIDTH:
        ar = 0.0
    return (ar, poly) if want_poly else ar


def _collect(objs):
    V, T, OID, PID = [], [], [], []
    off = 0
    for k, o in enumerate(objs):
        me = o.data
        me.calc_loop_triangles()
        nv, nt = len(me.vertices), len(me.loop_triangles)
        if nv == 0 or nt == 0:
            continue
        co = np.empty(nv * 3); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
        mw = np.array(o.matrix_world, dtype=np.float64)
        V.append(co @ mw[:3, :3].T + mw[:3, 3])
        tv = np.empty(nt * 3, dtype=np.int64); me.loop_triangles.foreach_get("vertices", tv)
        tp = np.empty(nt, dtype=np.int64); me.loop_triangles.foreach_get("polygon_index", tp)
        T.append(tv.reshape(-1, 3) + off); OID.append(np.full(nt, k, dtype=np.int64)); PID.append(tp)
        off += nv
    return np.vstack(V), np.vstack(T), np.concatenate(OID), np.concatenate(PID)


def find_pairs(objs):
    """[(tri i, tri j, overlap area)] for same-facing coplanar overlaps, plus the arrays they index."""
    V, T, OID, PID = _collect(objs)
    P0, P1, P2 = V[T[:, 0]], V[T[:, 1]], V[T[:, 2]]
    N = np.cross(P1 - P0, P2 - P0)
    A2 = np.linalg.norm(N, axis=1)
    ok = A2 > 1e-9
    N[ok] /= A2[ok][:, None]
    dom = np.argmax(np.abs(N), axis=1)
    sgn = np.sign(N[np.arange(len(N)), dom]); sgn[sgn == 0] = 1
    C = N * sgn[:, None]
    D = np.einsum("ij,ij->i", C, P0)
    qn = np.round(C * 20).astype(np.int64)
    db = np.floor(D / PLANE_TOL).astype(np.int64)
    vkey = np.round(V * 1e4).astype(np.int64)
    _, vid = np.unique(vkey, axis=0, return_inverse=True)
    TV = vid.reshape(-1)[T]
    buckets = {}
    idx = np.nonzero(ok)[0]
    for i, a, b, c, d in zip(idx.tolist(), qn[idx, 0].tolist(), qn[idx, 1].tolist(), qn[idx, 2].tolist(), db[idx].tolist()):
        buckets.setdefault((a, b, c, d), []).append(i)
    keep = {0: (1, 2), 1: (0, 2), 2: (0, 1)}
    out = []
    seen = set()
    for (a, b, c, d), L in buckets.items():
        groups = [(L, L, True)]
        for dd in (1, -1):        # neighbour buckets on both sides (the scanner looks one way, which covers both)
            nb = buckets.get((a, b, c, d + dd), [])
            if nb:
                groups.append((L, nb, False))
        for GA, GB, same in groups:
            ia = np.array(GA); ib = np.array(GB)
            if len(ia) * len(ib) <= 1 and same:
                continue
            k0, k1 = keep[int(dom[ia[0]])]
            def bbox(ii):
                xs = np.stack([P0[ii, k0], P1[ii, k0], P2[ii, k0]], 1); ys = np.stack([P0[ii, k1], P1[ii, k1], P2[ii, k1]], 1)
                return xs.min(1), xs.max(1), ys.min(1), ys.max(1)
            ax0, ax1, ay0, ay1 = bbox(ia); bx0, bx1, by0, by1 = bbox(ib)
            order = np.argsort(bx0); sbx0 = bx0[order]
            for p in range(len(ia)):
                hi = np.searchsorted(sbx0, ax1[p], side="right")
                cand = order[:hi]
                if len(cand) == 0:
                    continue
                cand = cand[(bx1[cand] > ax0[p]) & (by0[cand] < ay1[p]) & (by1[cand] > ay0[p])]
                if same:
                    cand = cand[ib[cand] > ia[p]]
                i = int(ia[p])
                for q in cand.tolist():
                    j = int(ib[q])
                    key = (min(i, j), max(i, j))
                    if key in seen:
                        continue
                    if OID[i] == OID[j] and PID[i] == PID[j]:
                        continue
                    if float(N[i] @ N[j]) < DOT_MIN:      # same-facing only (back to back is not z-fighting)
                        continue
                    if max(abs(float(N[i] @ (P - P0[i]))) for P in (P0[j], P1[j], P2[j])) > PLANE_TOL:
                        continue
                    if len(set(TV[i].tolist()) & set(TV[j].tolist())) >= 2:
                        continue
                    ta = [(P0[i][k0], P0[i][k1]), (P1[i][k0], P1[i][k1]), (P2[i][k0], P2[i][k1])]
                    tb = [(P0[j][k0], P0[j][k1]), (P1[j][k0], P1[j][k1]), (P2[j][k0], P2[j][k1])]
                    ar, op = _overlap2d(ta, tb, True)
                    ar /= max(abs(C[i][dom[i]]), 1e-6)
                    if ar < MIN_AREA:
                        continue
                    seen.add(key)
                    # j's height over i (along i's normal) at each corner of the overlap: exact even when one of
                    # them is a long strip lying across a curved surface
                    w = int(dom[i])
                    def at(t, u, v):
                        return P0[t][w] - (N[t][k0] * (u - P0[t][k0]) + N[t][k1] * (v - P0[t][k1])) / N[t][w]
                    hs = [N[i][w] * (at(j, u, v) - at(i, u, v)) for u, v in op]
                    out.append((i, j, ar, hs))
    return out, (V, T, OID, PID, N, P0)


def resolve(root, gap=GAP, protect=PROTECT, max_iter=12, log=print):
    bpy.context.view_layer.update()
    rig = [o for o in root.children_recursive if o.name == "LampRig"]
    lamps = set(rig[0].children_recursive) if rig else set()
    objs = [o for o in root.children_recursive if o.type == 'MESH' and len(o.data.polygons)]
    fixed_obj = {k for k, o in enumerate(objs) if o in lamps or o.name in protect}
    box = _bbox([o for o in objs if o not in lamps])
    def breaks_box(k, n, d):
        o = objs[k[0]]
        if o in lamps:
            return False
        mw = o.matrix_world
        for vi in o.data.polygons[k[1]].vertices:
            w = mw @ o.data.vertices[vi].co + n * (d + 1e-4)
            if any(w[a] < box[0][a] - 1e-5 or w[a] > box[1][a] + 1e-5 for a in range(3)):
                return True
        return False
    total = 0
    for it in range(max_iter):
        pairs, (V, T, OID, PID, N, P0) = find_pairs(objs)
        if not pairs:
            log("ZFIX %s: clean after %d pass(es), %d face moves" % (root.name, it, total))
            return total
        area = lambda k: objs[k[0]].data.polygons[k[1]].area
        # every pair becomes "upper must sit >= gap in front of lower" (+ its current height), or "sink a detail
        # that lies under the paint / a lamp shell"
        cons, sink, dirs = {}, {}, {}
        shows = set()       # details that stand in front of the paint somewhere: they never sink, they come out
        for i, j, ar, hs in pairs:
            ki, kj = (int(OID[i]), int(PID[i])), (int(OID[j]), int(PID[j]))
            if (ki[0] in fixed_obj) != (kj[0] in fixed_obj):
                h = sum(hs) / len(hs)
                if ki[0] in fixed_obj and h >= -1e-4:
                    shows.add(kj)
                elif kj[0] in fixed_obj and h <= 1e-4:
                    shows.add(ki)
        for i, j, ar, hs in pairs:
            ki, kj = (int(OID[i]), int(PID[i])), (int(OID[j]), int(PID[j]))
            n = Vector(N[i].tolist())
            h = sum(hs) / len(hs)                         # j's height over i where they overlap
            fi = ki[0] in fixed_obj and ki[0] != kj[0]
            fj = kj[0] in fixed_obj and ki[0] != kj[0]
            if fi and fj:
                continue
            if fi or fj:                                  # the paint / a lamp shell stays put
                mover, hm = (kj, h) if fi else (ki, -h)
                if hm < -1e-4 and mover not in shows:     # the detail is under it: sink it deeper (along -normal)
                    deep = gap + (max(hs) if fi else max(-x for x in hs))
                    sink[mover] = (max(sink.get(mover, (0.0, None))[0], deep), -n)
                    continue
                jup = fi
            elif abs(h) > 1e-4:                           # the face in front goes further out
                jup = h > 0
            else:                                         # same plane: the smaller face (decal) comes out
                ai, aj = area(ki), area(kj)
                jup = aj < ai if abs(ai - aj) > 1e-7 else kj > ki
            lo, hi, rel = (ki, kj, min(hs)) if jup else (kj, ki, min(-x for x in hs))
            need = gap - rel
            if need <= 0:
                continue
            if not (lo[0] in fixed_obj and lo[0] != hi[0]) and breaks_box(hi, n, need):
                # raising it would grow the car (it is the outermost face): sink the face under it instead
                sink[lo] = (max(sink.get(lo, (0.0, None))[0], need), -n)
                continue
            if cons.get((lo, hi), -1.0) < need:
                cons[(lo, hi)] = need
            dirs.setdefault(hi, n)                        # both face the same way: out = along the normal
        # longest path: lift[hi] >= lift[lo] + need (stacks come out one gap per layer)
        lift = {}
        for _ in range(64):
            changed = False
            for (lo, hi), need in cons.items():
                if lo[0] in fixed_obj and lo[0] != hi[0]:
                    base = 0.0
                else:
                    base = lift.get(lo, 0.0)
                if base + need > lift.get(hi, 0.0) + 1e-7:
                    lift[hi] = base + need
                    changed = True
            if not changed:
                break
        else:
            log("ZFIX %s: layer order has a cycle" % root.name)
        moves_w = {}
        partner = {}
        for (lo, hi), need in cons.items():
            partner.setdefault(hi, set()).add(lo)
        for k, v in lift.items():
            if v > 0:
                moves_w[k] = (dirs[k], v + 1e-4, partner.get(k, set()))
        for k, (v, d) in sink.items():
            if k not in moves_w:
                moves_w[k] = (d, v + 1e-4, set())
        if not moves_w:
            log("ZFIX %s: %d pair(s) left that nothing may move" % (root.name, len(pairs)))
            return total
        byobj = {}
        for (k, p), w in moves_w.items():
            byobj.setdefault(k, {})[p] = w
        for k, wp in byobj.items():
            o = objs[k]
            me = o.data
            ef = {}
            for poly in me.polygons:
                for ek in poly.edge_keys:
                    ef.setdefault(ek, []).append(poly.index)
            done = {}
            for p, (dirv, dist, lows) in wp.items():
                reg = _region_ef(me, p, ef)
                pin = set()
                for lk in lows:
                    if lk[0] != k:
                        continue
                    if lk[1] in reg:                      # folded over its own neighbour: move that face alone
                        reg = {p}
                    pin |= set(me.polygons[lk[1]].vertices)   # never drag the lower face's corners along
                rk = min(reg)
                if rk in done and done[rk][1] >= dist:
                    continue
                done[rk] = (dirv, dist, reg, pin)
            inv = o.matrix_world.inverted().to_3x3()
            moves = {}
            for rk, (dirv, dist, reg, pin) in done.items():
                dl = inv @ (dirv * dist)
                q = tuple(round(c, 3) for c in dirv)
                for p in reg:
                    for vi in me.polygons[p].vertices:
                        if vi in pin:
                            continue
                        m = moves.setdefault(vi, {})
                        if q not in m or m[q].length < dl.length:
                            m[q] = dl
            for vi, m in moves.items():
                s = Vector((0, 0, 0))
                for dl in m.values():
                    s += dl
                me.vertices[vi].co += s
            me.update()
            total += len(done)
        log("ZFIX %s pass %d: %d overlapping pairs, moved %d polygon(s)" % (root.name, it + 1, len(pairs), len(moves_w)))
    pairs, _ = find_pairs(objs)
    log("ZFIX %s: %d pair(s) left after %d passes" % (root.name, len(pairs), max_iter))
    return total


def _bbox(objs):
    mn, mx = [1e9] * 3, [-1e9] * 3
    for o in objs:
        for v in o.data.vertices:
            w = o.matrix_world @ v.co
            for a in range(3):
                mn[a] = min(mn[a], w[a]); mx[a] = max(mx[a], w[a])
    return mn, mx


def _region_ef(me, pi, ef):
    """Polygons flat-connected to polygon pi (same plane, shared edges)."""
    polys = me.polygons
    n0 = polys[pi].normal.copy()
    d0 = n0.dot(polys[pi].center)
    todo, got = [pi], {pi}
    while todo:
        p = todo.pop()
        for ek in polys[p].edge_keys:
            for q in ef.get(ek, ()):
                if q in got:
                    continue
                pq = polys[q]
                if pq.normal.dot(n0) > 0.9999 and abs(n0.dot(pq.center) - d0) < 1e-5:
                    got.add(q); todo.append(q)
    return got
