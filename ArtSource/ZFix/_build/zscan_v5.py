
# Z-fighting scanner.
# Finds pairs of FACES that face the same way (normal dot >= 0.98), are closer than THR along the normal
# and whose projections overlap. Triangles that only touch (share an edge) are ignored.
# usage: blender --background <file.blend> --python zscan.py -- <out.json> [thr_m]
import bpy, sys, json, math, os
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

SKIP = ("COL_", "MK_")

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

def collect(include_hidden=True, only=None, skip=SKIP):
    verts, tris, oid, pid, names = [], [], [], [], []
    off = 0
    deps = bpy.context.evaluated_depsgraph_get()
    for o in bpy.data.objects:
        if o.type != "MESH" or o.name.startswith(skip):
            continue
        if only is not None and not only(o):
            continue
        ev = o.evaluated_get(deps)
        me = ev.to_mesh()
        me.calc_loop_triangles()
        nv = len(me.vertices)
        if nv == 0 or len(me.loop_triangles) == 0:
            ev.to_mesh_clear()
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
        oid.append(np.full(nt, len(names), dtype=np.int64))
        pid.append(tp)
        names.append(o.name)
        off += nv
        ev.to_mesh_clear()
    if not verts:
        return None
    return np.vstack(verts), np.vstack(tris), np.concatenate(oid), np.concatenate(pid), names

def scan(thr=0.03, only=None, skip=SKIP, dot_min=0.98):
    data = collect(only=only, skip=skip)
    if data is None:
        return {"pairs": 0, "tris": 0, "groups": []}
    V, T, OID, PID, names = data
    P0, P1, P2 = V[T[:, 0]], V[T[:, 1]], V[T[:, 2]]
    N = np.cross(P1 - P0, P2 - P0)
    ar = np.linalg.norm(N, axis=1)
    ok = ar > 1e-10
    N[ok] /= ar[ok][:, None]
    D = np.einsum("ij,ij->i", N, P0)
    key = np.round(V * 1e4).astype(np.int64)
    _, vid = np.unique(key, axis=0, return_inverse=True)
    vid = vid.reshape(-1)
    TV = vid[T]
    tree = BVHTree.FromPolygons([tuple(v) for v in V.tolist()], [tuple(t) for t in T.tolist()])
    g = (P0 + P1 + P2) / 3.0
    S = [g]
    for P in (P0, P1, P2):
        S.append(P * 0.7 + g * 0.3)
    for A, B in ((P0, P1), (P1, P2), (P2, P0)):
        S.append((A + B) * 0.5 * 0.7 + g * 0.3)
    ci, cj, cp = [], [], []
    ntri = len(T)
    Sl = [s.tolist() for s in S]
    for i in range(ntri):
        if not ok[i]:
            continue
        for s in Sl:
            for (_loc, _nor, j, _d) in tree.find_nearest_range(tuple(s[i]), thr):
                if j != i:
                    ci.append(i); cj.append(j); cp.append(s[i])
    print("STAGE cand", len(ci))
    if not ci:
        return {"pairs": 0, "tris": int(ntri), "objects": len(names), "groups": [], "thr": thr}
    I = np.array(ci, dtype=np.int64); J = np.array(cj, dtype=np.int64); Pp = np.array(cp)
    m = ok[J] & (np.einsum("ij,ij->i", N[I], N[J]) >= dot_min)
    I, J, Pp = I[m], J[m], Pp[m]
    print("STAGE facing", len(I))
    sd = np.einsum("ij,ij->i", N[J], Pp) - D[J]          # signed distance of the sample point to plane J
    m = np.abs(sd) < thr
    I, J, Pp, sd = I[m], J[m], Pp[m], sd[m]
    print("STAGE dist", len(I))
    # projection of the sample point onto plane J must fall inside triangle J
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
    I, J, Pp, sd = I[m], J[m], Pp[m], sd[m]
    print("STAGE overlap", len(I))
    # exact projected overlap area per polygon pair; polygon pairs that only touch (< MIN_OVERLAP) are ignored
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
    keyp = {}
    for i, j, d, w in zip(I.tolist(), J.tolist(), np.abs(sd).tolist(), Pp.tolist()):
        a_, b_ = (int(OID[i]), int(PID[i])), (int(OID[j]), int(PID[j]))
        if a_ == b_:
            continue
        if poly_area.get((a_, b_) if a_ <= b_ else (b_, a_), 0.0) < MIN_OVERLAP:
            continue
        k = (a_, b_) if a_ <= b_ else (b_, a_)
        if k not in keyp:
            keyp[k] = [d, w]
        else:
            keyp[k][0] = min(keyp[k][0], d)
    groups = {}
    for (a_, b_), (d, w) in keyp.items():
        gk = (names[a_[0]], names[b_[0]])
        gg = groups.setdefault(gk, {"objA": gk[0], "objB": gk[1], "polygon_pairs": 0, "min_dist": 1e9, "max_dist": 0.0, "examples": [], "bbox": [[1e9] * 3, [-1e9] * 3]})
        gg["polygon_pairs"] += 1
        gg["min_dist"] = min(gg["min_dist"], d)
        gg["max_dist"] = max(gg["max_dist"], d)
        for q_ in range(3):
            gg["bbox"][0][q_] = min(gg["bbox"][0][q_], w[q_]); gg["bbox"][1][q_] = max(gg["bbox"][1][q_], w[q_])
        if len(gg["examples"]) < 4:
            gg["examples"].append({"polyA": a_[1], "polyB": b_[1], "dist": round(d, 5), "at": [round(x, 2) for x in w]})
    gl = sorted(groups.values(), key=lambda x: -x["polygon_pairs"])
    for gg in gl:
        gg["min_dist"] = round(gg["min_dist"], 5); gg["max_dist"] = round(gg["max_dist"], 5)
        gg["bbox"] = [[round(x, 2) for x in gg["bbox"][0]], [round(x, 2) for x in gg["bbox"][1]]]
    return {"pairs": len(keyp), "tris": int(ntri), "objects": len(names), "groups": gl, "thr": thr}

if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    out = argv[0] if argv else None
    thr = float(argv[1]) if len(argv) > 1 else 0.03
    res = scan(thr)
    res["file"] = bpy.data.filepath
    if out:
        with open(out, "w", encoding="utf-8") as f:
            json.dump(res, f)
    print("ZSCAN " + json.dumps({"file": os.path.basename(bpy.data.filepath), "pairs": res["pairs"], "tris": res["tris"], "groups": len(res["groups"]),
                                 "top": [(g["objA"], g["objB"], g["polygon_pairs"], g["min_dist"], g["max_dist"]) for g in res["groups"][:25]]}))
