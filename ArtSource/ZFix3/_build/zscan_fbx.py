# Coplanar-overlap (z-fighting) scanner for exported FBX files.
# usage: blender -b --factory-startup --python zscan_fbx.py -- <jobs.json> <outdir>
#   jobs.json : list of absolute FBX paths
# For each FBX writes <outdir>/<sanitised path>.json
# Method: world-space triangles -> bucket by (canonical normal, plane offset) -> 2D bbox sweep
#         -> exact projected overlap area (Sutherland-Hodgman). Pairs sharing only an edge have ~0 area.
import bpy, sys, json, math, os, time
import numpy as np

PLANE_TOL = 0.002      # m: max distance of B's vertices to A's plane
DOT_MIN = 0.995        # |n_a . n_b| (about 5.7 degrees)
MIN_AREA = 2e-5        # m^2 overlap area (0.2 cm^2)
MIN_WIDTH = 0.0005     # 2A/P of the overlap polygon: thinner strips are treated as touching

def clip(subject, clipp):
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

def ccw(T):
    if (T[1][0] - T[0][0]) * (T[2][1] - T[0][1]) - (T[1][1] - T[0][1]) * (T[2][0] - T[0][0]) < 0:
        return [T[0], T[2], T[1]]
    return T

def overlap2d(A, B):
    poly = clip(ccw(A), ccw(B))
    n = len(poly)
    if n < 3:
        return 0.0
    ar = 0.5 * abs(sum(poly[i][0] * poly[(i + 1) % n][1] - poly[(i + 1) % n][0] * poly[i][1] for i in range(n)))
    per = sum(math.hypot(poly[(i + 1) % n][0] - poly[i][0], poly[(i + 1) % n][1] - poly[i][1]) for i in range(n))
    if per < 1e-12 or 2.0 * ar / per < MIN_WIDTH:
        return 0.0
    return ar

def collect():
    V, T, OID, PID, MAT, UV, names, mats_by_obj = [], [], [], [], [], [], [], []
    off = 0
    deps = bpy.context.evaluated_depsgraph_get()
    for o in bpy.data.objects:
        if o.type != "MESH":
            continue
        ev = o.evaluated_get(deps)
        me = ev.to_mesh()
        me.calc_loop_triangles()
        nv, nt = len(me.vertices), len(me.loop_triangles)
        if nv == 0 or nt == 0:
            ev.to_mesh_clear(); continue
        co = np.empty(nv * 3); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
        mw = np.array(o.matrix_world, dtype=np.float64)
        w = co @ mw[:3, :3].T + mw[:3, 3]
        tv = np.empty(nt * 3, dtype=np.int64); me.loop_triangles.foreach_get("vertices", tv)
        tp = np.empty(nt, dtype=np.int64); me.loop_triangles.foreach_get("polygon_index", tp)
        tm = np.empty(nt, dtype=np.int64); me.loop_triangles.foreach_get("material_index", tm)
        if me.uv_layers.active is not None:
            nl = len(me.loops)
            uv = np.empty(nl * 2); me.uv_layers.active.data.foreach_get("uv", uv); uv = uv.reshape(-1, 2)
            tl = np.empty(nt * 3, dtype=np.int64); me.loop_triangles.foreach_get("loops", tl)
            UV.append(uv[tl.reshape(-1, 3)].mean(1))
        else:
            UV.append(np.full((nt, 2), -1.0))
        V.append(w); T.append(tv.reshape(-1, 3) + off)
        OID.append(np.full(nt, len(names), dtype=np.int64)); PID.append(tp); MAT.append(tm)
        names.append(o.name)
        mats_by_obj.append([(s.material.name if s.material else "") for s in o.material_slots])
        off += nv
        ev.to_mesh_clear()
    if not V:
        return None
    return np.vstack(V), np.vstack(T), np.concatenate(OID), np.concatenate(PID), np.concatenate(MAT), np.vstack(UV), names, mats_by_obj

def scan():
    data = collect()
    if data is None:
        return {"tris": 0, "objects": 0, "same": [], "opp": []}
    V, T, OID, PID, MAT, UVM, names, mats = data
    P0, P1, P2 = V[T[:, 0]], V[T[:, 1]], V[T[:, 2]]
    N = np.cross(P1 - P0, P2 - P0)
    A2 = np.linalg.norm(N, axis=1)
    ok = A2 > 1e-9
    N[ok] /= A2[ok][:, None]
    tri_area = A2 * 0.5
    # canonical normal: dominant component positive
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
    # projection axes per triangle: drop the dominant axis
    keep = {0: (1, 2), 1: (0, 2), 2: (0, 1)}
    found = {}
    ncand = 0
    for (a, b, c, d), L in buckets.items():
        nb = buckets.get((a, b, c, d + 1), [])
        groups = [(L, L, True)]
        if nb:
            groups.append((L, nb, False))
        for GA, GB, same in groups:
            ia = np.array(GA); ib = np.array(GB)
            if len(ia) * len(ib) <= 1 and same:
                continue
            dax = int(dom[ia[0]])
            k0, k1 = keep[dax]
            def bbox(ii):
                xs = np.stack([P0[ii, k0], P1[ii, k0], P2[ii, k0]], 1); ys = np.stack([P0[ii, k1], P1[ii, k1], P2[ii, k1]], 1)
                return xs.min(1), xs.max(1), ys.min(1), ys.max(1)
            ax0, ax1, ay0, ay1 = bbox(ia); bx0, bx1, by0, by1 = bbox(ib)
            order = np.argsort(bx0); sbx0 = bx0[order]
            pairs = []
            for p in range(len(ia)):
                hi = np.searchsorted(sbx0, ax1[p], side="right")
                cand = order[:hi]
                if len(cand) == 0:
                    continue
                m = (bx1[cand] > ax0[p]) & (by0[cand] < ay1[p]) & (by1[cand] > ay0[p])
                cand = cand[m]
                if same:
                    cand = cand[ib[cand] > ia[p]]
                for q in cand.tolist():
                    pairs.append((int(ia[p]), int(ib[q])))
            for i, j in pairs:
                if OID[i] == OID[j] and PID[i] == PID[j]:
                    continue
                if abs(float(N[i] @ N[j])) < DOT_MIN:
                    continue
                # B vertices within tolerance of A's plane
                if max(abs(float(N[i] @ (P - P0[i]))) for P in (P0[j], P1[j], P2[j])) > PLANE_TOL:
                    continue
                if len(set(TV[i].tolist()) & set(TV[j].tolist())) >= 2:
                    continue
                ncand += 1
                ta = [(P0[i][k0], P0[i][k1]), (P1[i][k0], P1[i][k1]), (P2[i][k0], P2[i][k1])]
                tb = [(P0[j][k0], P0[j][k1]), (P1[j][k0], P1[j][k1]), (P2[j][k0], P2[j][k1])]
                ar = overlap2d(ta, tb) / max(abs(C[i][dax]), 1e-6)
                if ar < MIN_AREA:
                    continue
                facing = "same" if float(N[i] @ N[j]) > 0 else "opp"
                pa, pb = (int(OID[i]), int(PID[i])), (int(OID[j]), int(PID[j]))
                if pa > pb:
                    pa, pb = pb, pa
                k = (pa, pb, facing)
                rec = found.get(k)
                ctr = ((P0[i] + P1[i] + P2[i]) / 3.0)
                ident = ar >= 0.95 * min(tri_area[i], tri_area[j])
                samecol = bool(MAT[i] == MAT[j] and (np.floor(UVM[i] * 16) == np.floor(UVM[j] * 16)).all())  # 16x16 palette cells
                if rec is None:
                    found[k] = [ar, ctr, int(MAT[i]), int(MAT[j]), ident, int(OID[i]), int(OID[j]), abs(float(C[i] @ P0[j]) - float(C[i] @ P0[i])), samecol, [round(float(x), 3) for x in N[i]]]
                else:
                    rec[0] += ar; rec[4] = rec[4] or ident; rec[8] = rec[8] and samecol
    # aggregate by object pair + facing
    agg = {}
    for (pa, pb, facing), (ar, ctr, ma, mb, ident, oi, oj, dist, samecol, nrm) in found.items():
        na, nb_ = names[pa[0]], names[pb[0]]
        k = (na, nb_, facing)
        g = agg.get(k)
        mna = mats[oi][ma] if ma < len(mats[oi]) else ""
        mnb = mats[oj][mb] if mb < len(mats[oj]) else ""
        if g is None:
            g = agg[k] = {"objA": na, "objB": nb_, "same_object": na == nb_, "facing": facing, "polygon_pairs": 0, "area_m2": 0.0,
                          "identical_pairs": 0, "samecolor_pairs": 0, "samecolor_area_m2": 0.0, "down_area_m2": 0.0, "max_plane_gap_m": 0.0, "materials": set(), "bbox": [[1e9] * 3, [-1e9] * 3], "examples": []}
        g["polygon_pairs"] += 1; g["area_m2"] += ar
        g["identical_pairs"] += 1 if ident else 0
        if samecol:
            g["samecolor_pairs"] += 1; g["samecolor_area_m2"] += ar
        if nrm[2] < -0.7:
            g["down_area_m2"] += ar
        g["max_plane_gap_m"] = max(g["max_plane_gap_m"], dist)
        g["materials"].add(mna if mna == mnb else mna + "|" + mnb)
        for q in range(3):
            g["bbox"][0][q] = min(g["bbox"][0][q], float(ctr[q])); g["bbox"][1][q] = max(g["bbox"][1][q], float(ctr[q]))
        if len(g["examples"]) < 3:
            g["examples"].append({"polyA": pa[1], "polyB": pb[1], "area_m2": round(ar, 5), "normal": nrm, "same_color": samecol, "at": [round(float(x), 3) for x in ctr]})
    same, opp = [], []
    for g in sorted(agg.values(), key=lambda x: -x["area_m2"]):
        g["materials"] = sorted(g["materials"]); g["area_m2"] = round(g["area_m2"], 5); g["samecolor_area_m2"] = round(g["samecolor_area_m2"], 5); g["down_area_m2"] = round(g["down_area_m2"], 5); g["max_plane_gap_m"] = round(g["max_plane_gap_m"], 5)
        g["bbox"] = [[round(x, 3) for x in g["bbox"][0]], [round(x, 3) for x in g["bbox"][1]]]
        (same if g["facing"] == "same" else opp).append(g)
    return {"tris": int(len(T)), "objects": len(names), "candidates": ncand,
            "same_pairs": sum(g["polygon_pairs"] for g in same), "same_area_m2": round(sum(g["area_m2"] for g in same), 5),
            "opp_pairs": sum(g["polygon_pairs"] for g in opp), "opp_area_m2": round(sum(g["area_m2"] for g in opp), 5),
            "same": same, "opp": opp}

def main():
    argv = sys.argv[sys.argv.index("--") + 1:]
    jobs = json.load(open(argv[0], encoding="utf-8")); outdir = argv[1]
    for f in jobs:
        key = f.replace("\\", "/").split("Assets/_Game/Art/")[-1]
        op = os.path.join(outdir, key.replace("/", "__") + ".json")
        if os.path.exists(op):
            continue
        t0 = time.time()
        bpy.ops.wm.read_factory_settings(use_empty=True)
        try:
            bpy.ops.import_scene.fbx(filepath=f)
            res = scan()
        except Exception as e:
            res = {"error": repr(e)}
        res["fbx"] = key; res["secs"] = round(time.time() - t0, 2)
        with open(op, "w", encoding="utf-8") as fh:
            json.dump(res, fh)
        print("ZSCAN", key, res.get("same_pairs"), res.get("opp_pairs"), res.get("tris"), res["secs"], flush=True)

main()
