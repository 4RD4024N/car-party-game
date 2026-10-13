
# zfix2.py - z-fighting fix WITHOUT re-triangulation.
# allowed edits: (1) move a whole welded island by a vector, (2) delete a fully hidden polygon if boundary-edge count does not grow.
# usage: blender --background <backup.blend> --python zfix2.py -- <out.blend> <report.json> [mode=world|car] [rounds]
import bpy, bmesh, sys, os, json, math, time
import numpy as np
from mathutils.bvhtree import BVHTree
sys.path.insert(0, r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\ZFix\_build")
import zscan_v5 as Z

THR = 0.0299
TARGET = 0.0306
CAP = 0.12
COVER = 0.98

MAXCUM = None
FIXED_SUBSTR = ()
def grp(name):
    if any(x in name.lower() for x in FIXED_SUBSTR):
        return "FIXED"
    for p in ("ROAD_", "SOLID_", "DECO_", "COL_", "MK_", "WATER_"):
        if name.startswith(p):
            return p[:-1]
    return "OTHER"

MOVABLE = {"DECO", "SOLID", "OTHER"}

def setup(objs):
    """static welded ids + island ids per object (vertex indices stay stable: vertices are never removed during the rounds)"""
    S = {}
    for o in objs:
        me = o.data
        nv = len(me.vertices)
        co = np.empty(nv * 3); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
        key = np.round(co * 1e4).astype(np.int64)
        _, wid = np.unique(key, axis=0, return_inverse=True)
        wid = wid.reshape(-1)
        parent = list(range(int(wid.max()) + 1 if nv else 0))
        def f(a):
            while parent[a] != a:
                parent[a] = parent[parent[a]]; a = parent[a]
            return a
        for p in me.polygons:
            vs = [int(wid[v]) for v in p.vertices]
            r0 = f(vs[0])
            for v in vs[1:]:
                r1 = f(v)
                if r1 != r0:
                    parent[r1] = r0
        isl = np.array([f(int(w)) for w in wid], dtype=np.int64)
        S[o.name] = {"wid": wid, "isl": isl}
    return S

def polys_info(o, S):
    me = o.data
    wid = S[o.name]["wid"]
    pv = [[int(wid[v]) for v in p.vertices] for p in me.polygons]
    return pv

def edge_counts(pv):
    ec = {}
    for vs in pv:
        n = len(vs)
        seen = set()
        for i in range(n):
            a, b = vs[i], vs[(i + 1) % n]
            if a == b: continue
            k = (a, b) if a < b else (b, a)
            if k in seen: continue
            seen.add(k)
            ec[k] = ec.get(k, 0) + 1
    return ec

def open_count(ec):
    return sum(1 for c in ec.values() if c == 1)

def detect(thr=THR, dot_min=0.98):
    data = Z.collect()
    if data is None:
        return None
    V, T, OID, PID, names = data
    P0, P1, P2 = V[T[:, 0]], V[T[:, 1]], V[T[:, 2]]
    N = np.cross(P1 - P0, P2 - P0)
    ar = np.linalg.norm(N, axis=1)
    ok = ar > 1e-10
    N[ok] /= ar[ok][:, None]
    D = np.einsum("ij,ij->i", N, P0)
    tree = BVHTree.FromPolygons([tuple(v) for v in V.tolist()], [tuple(t) for t in T.tolist()])
    g = (P0 + P1 + P2) / 3.0
    S_ = [g]
    for P in (P0, P1, P2):
        S_.append(P * 0.7 + g * 0.3)
    for A, B in ((P0, P1), (P1, P2), (P2, P0)):
        S_.append((A + B) * 0.5 * 0.7 + g * 0.3)
    Sl = [s.tolist() for s in S_]
    ci, cj, cp = [], [], []
    for i in range(len(T)):
        if not ok[i]: continue
        for s in Sl:
            for (_l, _n, j, _d) in tree.find_nearest_range(tuple(s[i]), thr):
                if j != i:
                    ci.append(i); cj.append(j); cp.append(s[i])
    if not ci:
        return {"pairs": [], "names": names, "areas": None}
    I = np.array(ci); J = np.array(cj); Pp = np.array(cp)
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
    vv = (d11 * d20 - d01 * d21) / den; ww = (d00 * d21 - d01 * d20) / den; uu = 1 - vv - ww
    e = 1e-3
    m = (vv > e) & (ww > e) & (uu > e)
    I, J, Pp, sd = I[m], J[m], Pp[m], sd[m]
    tri_area = {}
    for i, j in set((min(x, y), max(x, y)) for x, y in zip(I.tolist(), J.tolist())):
        tri_area[(i, j)] = Z.tri_overlap_area((P0[i], P1[i], P2[i]), (P0[j], P1[j], P2[j]), N[i] + N[j])
    parea = {}
    for (i, j), ar_ in tri_area.items():
        a_, b_ = (int(OID[i]), int(PID[i])), (int(OID[j]), int(PID[j]))
        if a_ == b_: continue
        k = (a_, b_) if a_ <= b_ else (b_, a_)
        parea[k] = parea.get(k, 0.0) + ar_
    best = {}   # key -> [gap, upper(oid,pid), lower(oid,pid), normal]
    for i, j, s_ in zip(I.tolist(), J.tolist(), sd.tolist()):
        a_, b_ = (int(OID[i]), int(PID[i])), (int(OID[j]), int(PID[j]))
        if a_ == b_: continue
        k = (a_, b_) if a_ <= b_ else (b_, a_)
        if parea.get(k, 0.0) < Z.MIN_OVERLAP: continue
        up, lo = ((a_, b_) if s_ >= 0 else (b_, a_)) if abs(s_) > 1e-4 else (max(a_, b_), min(a_, b_))
        gap = abs(s_)
        if k not in best or gap < best[k][0]:
            best[k] = [gap, up, lo, N[J[0]].tolist() if False else N[j].tolist()]
    pairs = [(v[0], v[1], v[2], v[3], parea[k]) for k, v in best.items()]
    return {"pairs": pairs, "names": names}

def run(rounds=4):
    objs = [o for o in bpy.data.objects if o.type == "MESH" and not o.name.startswith(("COL_", "MK_"))]
    for o in objs:
        if o.data.users > 1:
            o.data = o.data.copy()
        if o.modifiers:
            print("WARN modifiers on", o.name)
    S = setup(objs)
    byname = {o.name: o for o in objs}
    log = []
    cum = {}
    for rd in range(rounds):
        t0 = time.time()
        det = detect()
        if det is None or not det["pairs"]:
            log.append({"round": rd, "pairs": 0}); break
        names = det["names"]
        pairs = det["pairs"]
        pv = {}; ec = {}; parea = {}
        for n in names:
            o = byname[n]
            pv[n] = polys_info(o, S)
            ec[n] = edge_counts(pv[n])
            parea[n] = [p.area for p in o.data.polygons]
        cover = {}
        for gap, up, lo, nrm, area in pairs:
            cover.setdefault(lo, []).append((up, area, gap))
            if gap < 1e-4:
                cover.setdefault(up, []).append((lo, area, gap))
        dele = {n: set() for n in names}
        # deletions
        cand = []
        for lo, lst in cover.items():
            n = names[lo[0]]
            tot = sum(a for _, a, _ in lst)
            if tot >= COVER * parea[n][lo[1]] and parea[n][lo[1]] > 1e-9:
                cand.append((lo, lst))
        for lo, lst in cand:
            ln = names[lo[0]]; lg = grp(ln)
            ups = [u for (u, a, g) in lst]
            if lg != "DECO" and any(grp(names[u[0]]) == "DECO" for u in ups):
                continue
            if any(u[1] in dele[names[u[0]]] for u in ups):
                continue
            vs = pv[ln][lo[1]]
            if lo[1] in dele[ln]: continue
            # delta
            e = ec[ln]; delta = 0; seen = set(); keys = []
            for i in range(len(vs)):
                a, b = vs[i], vs[(i + 1) % len(vs)]
                if a == b: continue
                k = (a, b) if a < b else (b, a)
                if k in seen: continue
                seen.add(k); keys.append(k)
                c = e.get(k, 0)
                if c == 1: delta -= 1
                elif c == 2: delta += 1
            if delta <= 0:
                for k in keys:
                    e[k] -= 1
                dele[ln].add(lo[1])
        # moves
        shift = {}
        def addshift(n, p, vec):
            key = (n, int(S[n]["isl"][o_vert(n, p)]))
            cur = shift.get(key, np.zeros(3))
            for ax in range(3):
                if abs(vec[ax]) > abs(cur[ax]): cur[ax] = vec[ax]
            shift[key] = cur
        vcache = {}
        def o_vert(n, p):
            return byname[n].data.polygons[p].vertices[0]
        remaining = 0
        for gap, up, lo, nrm, area in pairs:
            un, ln = names[up[0]], names[lo[0]]
            if up[1] in dele[un] or lo[1] in dele[ln]:
                continue
            ug, lg = grp(un), grp(ln)
            if un == ln and ug == "FIXED": ug = lg = "OTHER"
            ui = int(S[un]["isl"][o_vert(un, up[1])]); li = int(S[ln]["isl"][o_vert(ln, lo[1])])
            if un == ln and ui == li:
                remaining += 1; continue
            nv = np.array(nrm)
            d = np.array([0, 0, 1.0 if nv[2] > 0 else -1.0]) if abs(nv[2]) > 0.7 else nv
            amt = TARGET - gap
            if amt <= 0: continue
            if ug in MOVABLE and (lg not in MOVABLE or ug == "DECO" or lg == ug):
                addshift(un, up[1], d * amt)
            elif lg in MOVABLE:
                addshift(ln, lo[1], -d * amt)
            else:
                remaining += 1
        # apply moves
        tot_moved = 0
        for (n, isl), vec in shift.items():
            o = byname[n]; me = o.data
            co = np.empty(len(me.vertices) * 3); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
            if MAXCUM is not None:
                c0 = cum.get((n, isl), np.zeros(3))
                c1 = np.clip(c0 + vec, -MAXCUM, MAXCUM)
                vec = c1 - c0; cum[(n, isl)] = c1
                if np.abs(vec).max() < 1e-6: continue
            msk = S[n]["isl"] == isl
            mw = np.array(o.matrix_world)[:3, :3]
            loc = np.linalg.solve(mw, vec)
            co[msk] += loc
            me.vertices.foreach_set("co", co.ravel()); me.update()
            tot_moved += 1
        nd = 0
        for n, ds in dele.items():
            if not ds: continue
            bm = bmesh.new(); bm.from_mesh(byname[n].data); bm.faces.ensure_lookup_table()
            bmesh.ops.delete(bm, geom=[bm.faces[i] for i in sorted(ds)], context="FACES_ONLY")
            bm.to_mesh(byname[n].data); bm.free(); byname[n].data.update()
            nd += len(ds)
        log.append({"round": rd, "pairs": len(pairs), "deleted": nd, "islands_moved": tot_moved, "same_or_fixed_remaining": remaining, "sec": round(time.time() - t0)})
        print("ZFIX2 round", json.dumps(log[-1]), flush=True)
        if nd == 0 and tot_moved == 0:
            break
    # cleanup loose geometry
    for o in objs:
        bm = bmesh.new(); bm.from_mesh(o.data)
        bmesh.ops.delete(bm, geom=[e for e in bm.edges if not e.link_faces], context="EDGES")
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_edges], context="VERTS")
        bm.to_mesh(o.data); bm.free(); o.data.update()
    return log

if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:]
    outb, rep = argv[0], argv[1]
    rounds = int(argv[2]) if len(argv) > 2 else 4
    log = run(rounds)
    final = detect()
    rem = None
    if final:
        rem = {"pairs": len(final["pairs"]), "by_group": {}, "detail": {}}
        nm = final["names"]
        _objs = [o for o in bpy.data.objects if o.type == "MESH" and not o.name.startswith(("COL_", "MK_"))]
        _S = setup(_objs); _bn = {o.name: o for o in _objs}
        for gap, up, lo, nrm, area in final["pairs"]:
            k = grp(nm[up[0]]) + "/" + grp(nm[lo[0]])
            rem["by_group"][k] = rem["by_group"].get(k, 0) + 1
            un, ln = nm[up[0]], nm[lo[0]]
            ui = int(_S[un]["isl"][_bn[un].data.polygons[up[1]].vertices[0]]); li = int(_S[ln]["isl"][_bn[ln].data.polygons[lo[1]].vertices[0]])
            dk = un + " | " + ln + (" | same_island" if (un == ln and ui == li) else " | diff_island")
            d = rem["detail"].setdefault(dk, [0, 9, 0]); d[0] += 1; d[1] = min(d[1], round(gap, 4)); d[2] = max(d[2], round(gap, 4))
    else:
        rem = {"pairs": 0}
    sys.path.insert(0, os.path.dirname(__file__) if "__file__" in globals() else r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\ZFix2\_build")
    import edgecount
    ed = edgecount.count_all()
    bpy.ops.wm.save_as_mainfile(filepath=outb)
    json.dump({"log": log, "remaining": rem, "edges": ed}, open(rep, "w"))
    print("ZFIX2 DONE", json.dumps(rem))
