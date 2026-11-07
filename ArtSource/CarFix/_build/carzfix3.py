# Car Kit z-fight fix, pass 3 (after carchain.py / carfix.py).
#
# The Kenney Car Kit meshes are built from separate closed parts (tyre / hub / bolt cylinders, crossing
# bars) whose end caps lie exactly in one plane. Same-facing coplanar faces of one object z-fight.
# Fix: for every overlapping same-facing pair the LARGER face (the one the smaller part sits on) is
# recessed into its own part along -normal by EPS * depth, where depth counts how many overlapping
# smaller faces are stacked above it (bolt 0 -> hub 1 -> tyre 2). The whole flat region of that face
# (coplanar, edge-connected faces) moves with it, so the part only gets EPS shorter: no holes, no new
# faces, UVs/normals/names/hierarchy untouched, and the outermost (smallest) face stays where it was,
# so the object bounding boxes stay exactly the same (checked; the script fails if any bbox changes).
#
# Detection uses the same thresholds as ArtSource/ZFix3/_build/zscan_fbx.py (2 mm plane tolerance),
# so EPS must be > 2 mm.
#
# usage: blender -b --factory-startup --python carzfix3.py
#   env CARS     comma list of car keys (default: race-future,race,suv,truck,van)
#   env SRC_DIR  input FBX dir  (default ArtSource/CarFix/pre_zfix3  = snapshot of the shipped models)
#   env OUT_DIR  output FBX dir (default Assets/_Game/Art/CarKit/Models)
import bpy, bmesh, sys, os, json, math
import numpy as np
from mathutils import Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", ".."))
CARS = [c.strip() for c in os.environ.get("CARS", "race-future,race,suv,truck,van").split(",") if c.strip()]
SRC = os.environ.get("SRC_DIR", os.path.join(ROOT, "ArtSource", "CarFix", "pre_zfix3"))
OUT = os.environ.get("OUT_DIR", os.path.join(ROOT, "Assets", "_Game", "Art", "CarKit", "Models"))
REP = os.path.join(ROOT, "ArtSource", "CarFix", "reports")

EPS = 0.003          # m per stacking level (scanner plane tolerance is 2 mm)
PLANE_TOL = 0.002
DOT_MIN = 0.995
MIN_AREA = 2e-5
MIN_WIDTH = 0.0005


def _clip(subject, clipp):
    out = subject
    for i in range(len(clipp)):
        a, b = clipp[i], clipp[(i + 1) % len(clipp)]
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


def _overlap2d(A, B):
    poly = _clip(_ccw(A), _ccw(B))
    n = len(poly)
    if n < 3:
        return 0.0
    ar = 0.5 * abs(sum(poly[i][0] * poly[(i + 1) % n][1] - poly[(i + 1) % n][0] * poly[i][1] for i in range(n)))
    per = sum(math.hypot(poly[(i + 1) % n][0] - poly[i][0], poly[(i + 1) % n][1] - poly[i][1]) for i in range(n))
    if per < 1e-12 or 2.0 * ar / per < MIN_WIDTH:
        return 0.0
    return ar


def overlapping_pairs(me):
    """same-facing coplanar overlapping polygon pairs inside one mesh (local space; car objects are unscaled)."""
    me.calc_loop_triangles()
    V = np.array([v.co[:] for v in me.vertices], dtype=np.float64)
    T = np.array([t.vertices[:] for t in me.loop_triangles], dtype=np.int64)
    TP = np.array([t.polygon_index for t in me.loop_triangles], dtype=np.int64)
    if len(T) == 0:
        return {}
    P0, P1, P2 = V[T[:, 0]], V[T[:, 1]], V[T[:, 2]]
    N = np.cross(P1 - P0, P2 - P0)
    L = np.linalg.norm(N, axis=1)
    ok = L > 1e-9
    N[ok] /= L[ok][:, None]
    dom = np.argmax(np.abs(N), axis=1)
    keep = {0: (1, 2), 1: (0, 2), 2: (0, 1)}
    vkey = np.round(V * 1e4).astype(np.int64)
    _, vid = np.unique(vkey, axis=0, return_inverse=True)
    TV = vid.reshape(-1)[T]
    idx = np.nonzero(ok)[0]
    pairs = {}
    for ii, i in enumerate(idx):
        J = idx[ii + 1:]
        m = (TP[J] != TP[i]) & (N[J] @ N[i] >= DOT_MIN)          # same facing only
        dist = np.abs(np.stack([(P0[J] - P0[i]) @ N[i], (P1[J] - P0[i]) @ N[i], (P2[J] - P0[i]) @ N[i]], 1)).max(1)
        m &= dist <= PLANE_TOL
        for j in J[m].tolist():
            if len(set(TV[i].tolist()) & set(TV[j].tolist())) >= 2:
                continue
            k0, k1 = keep[int(dom[i])]
            ta = [(P0[i][k0], P0[i][k1]), (P1[i][k0], P1[i][k1]), (P2[i][k0], P2[i][k1])]
            tb = [(P0[j][k0], P0[j][k1]), (P1[j][k0], P1[j][k1]), (P2[j][k0], P2[j][k1])]
            ar = _overlap2d(ta, tb) / max(abs(N[i][dom[i]]), 1e-6)
            if ar < MIN_AREA:
                continue
            a, b = int(TP[i]), int(TP[j])
            key = (min(a, b), max(a, b))
            pairs[key] = pairs.get(key, 0.0) + ar
    return pairs


def flat_region(bm, f):
    n = f.normal.copy(); d = n.dot(f.verts[0].co)
    reg, stack = {f}, [f]
    while stack:
        g = stack.pop()
        for e in g.edges:
            for h in e.link_faces:
                if h in reg or h.normal.dot(n) < 0.9999:
                    continue
                if max(abs(n.dot(v.co) - d) for v in h.verts) > 1e-5:
                    continue
                reg.add(h); stack.append(h)
    return reg


def fix_object(o):
    me = o.data
    log = []
    for rnd in range(4):
        pairs = overlapping_pairs(me)
        if not pairs:
            break
        area = {p.index: p.area for p in me.polygons}
        above = {}                                   # larger face -> smaller faces lying on it
        for (a, b) in pairs:
            big, small = (a, b) if (area[a], a) > (area[b], b) else (b, a)
            above.setdefault(big, set()).add(small)
        depth = {}
        def dep(f, seen=()):
            if f in depth:
                return depth[f]
            if f in seen:
                return 0
            d = 0 if f not in above else 1 + max(dep(g, seen + (f,)) for g in above[f])
            depth[f] = d
            return d
        bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table(); bm.normal_update()
        moves = {}                                   # vert -> offset vector (largest wins)
        for f in above:
            d = dep(f)
            face = bm.faces[f]
            off = -face.normal * (EPS * d)
            for g in flat_region(bm, face):
                for v in g.verts:
                    if v not in moves or moves[v].length < off.length:
                        moves[v] = off
            log.append({"round": rnd, "face": f, "depth": d, "area": round(area[f], 5), "under": sorted(above[f])})
        for v, off in moves.items():
            v.co += off
        bm.to_mesh(me); bm.free(); me.update()
    left = overlapping_pairs(me)
    return log, len(left)


def bbox(o):
    vs = np.array([v.co[:] for v in o.data.vertices])
    return vs.min(0), vs.max(0)


def main():
    os.makedirs(REP, exist_ok=True)
    for car in CARS:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=os.path.join(SRC, car + ".fbx"))
        rep = {"car": car, "objects": {}}
        for o in bpy.data.objects:
            if o.type != "MESH":
                continue
            assert all(abs(s - 1.0) < 1e-6 for s in o.scale), (car, o.name, "scaled object")
            b0 = bbox(o); nv, np_ = len(o.data.vertices), len(o.data.polygons)
            log, left = fix_object(o)
            b1 = bbox(o)
            dmax = float(max(np.abs(b0[0] - b1[0]).max(), np.abs(b0[1] - b1[1]).max()))
            assert dmax < 1e-6, (car, o.name, "bbox changed", dmax)
            assert (nv, np_) == (len(o.data.vertices), len(o.data.polygons))
            rep["objects"][o.name] = {"recessed_faces": len(log), "left": left, "bbox_delta": dmax, "moves": log}
            print("CARZFIX3", car, o.name, "recessed", len(log), "left", left, flush=True)
        for o in bpy.data.objects:
            o.select_set(True)
        bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, car + ".fbx"), use_selection=True, apply_unit_scale=True, bake_space_transform=False,
                                 add_leaf_bones=False, mesh_smooth_type="FACE", path_mode="AUTO", embed_textures=False)
        json.dump(rep, open(os.path.join(REP, car + "_zfix3.json"), "w"), indent=1)


main()
