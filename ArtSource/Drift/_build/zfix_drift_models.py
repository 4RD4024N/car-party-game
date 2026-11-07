# zfix_drift_models.py - removes coplanar overlapping faces (z-fighting) from the Drift port props.
#
# The Drift/Models FBX have no build script (they were modelled in Blender and exported once; the Unity
# side, DriftPortBuilder.cs / DriftMapBuilder.cs, only places their prefabs). So this script works on the
# FBX itself, losslessly:
#   1. import the FBX in Blender and find the overlapping same-facing coplanar faces with the exact
#      method of ArtSource/ZFix3/_build/zscan_fbx.py (its code is loaded and reused, not copied);
#   2. for every overlapping pair move ONE of the two flat face regions (the connected coplanar patch the
#      face belongs to) along its normal until the planes are 3 mm apart (> the 2 mm scan tolerance):
#        - the smaller patch is pushed out (a detail stays visible on top of what it sits on),
#        - downward faces (undersides on the ground) are pulled in instead,
#        - a move is refused if it would leave the model's original bounding box (dims stay exact) or
#          push a face through its own part; then the next option is tried (bigger patch in, ...);
#      repeat scan+fix until nothing is left;
#   3. write the new vertex positions straight into the original FBX bytes (fbxraw.py): only the
#      Geometry "Vertices" arrays change, so names, materials, UVs, normals, hierarchy and the Unity
#      import (meta, fileIDs, prefabs) stay exactly as they were.
#
# usage: blender -b --factory-startup --python zfix_drift_models.py -- [outdir]
#   env DRIFT_ZFIX_KEYS = comma separated model keys (default: all the ones the audit flagged)
#   outdir default = Assets/_Game/Art/Drift/Models (in place); always reads from Assets/_Game/Art/Drift/Models
#   env DRIFT_ZFIX_SRC = optional other folder to read the source FBX from
import bpy, sys, os, json
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, HERE)
import fbxraw

MODELS = os.path.join(ROOT, "Assets", "_Game", "Art", "Drift", "Models")
DEFAULT_KEYS = ["PortCrane", "ServiceTent", "Container", "TireRack", "Pallet", "TireBarrier", "EventDisplay",
                "FestivalArch", "Grandstand", "Floodlight", "Guardrail", "SponsorBarrier", "ChevronBoard",
                "SpareWheel", "TrackCurb", "MooringRope"]
GAP = 0.003          # planes end up this far apart (scanner tolerance is 0.002)
BOX_TOL = 1e-6

# ---- the scanner, loaded from ZFix3 so the criteria are exactly the audit's ----
_src = open(os.path.join(ROOT, "ArtSource", "ZFix3", "_build", "zscan_fbx.py"), encoding="utf-8").read()
_src = _src[:_src.rindex("main()")]
_hook = "    agg = {}\n"
assert _hook in _src
_src = _src.replace(_hook, "    _OUT['found'] = found; _OUT['names'] = names\n" + _hook, 1)
Z = {"_OUT": {}, "__name__": "zscan_fbx"}
exec(compile(_src, "zscan_fbx.py", "exec"), Z)


def scan_pairs():
    Z["_OUT"].clear()
    res = Z["scan"]()
    found = Z["_OUT"].get("found", {})
    names = Z["_OUT"].get("names", [])
    pairs = [((names[pa[0]], pa[1]), (names[pb[0]], pb[1]), v[0]) for (pa, pb, facing), v in found.items() if facing == "same"]
    return res, pairs


class Part:
    def __init__(self, o):
        self.o = o
        me = o.data
        nv = len(me.vertices)
        co = np.empty(nv * 3)
        me.vertices.foreach_get("co", co)
        self.local = co.reshape(-1, 3)
        self.M = np.array(o.matrix_world, dtype=np.float64)
        self.Minv = np.linalg.inv(self.M)
        self.polys = [list(p.vertices) for p in me.polygons]
        self.v2p = [[] for _ in range(nv)]
        for i, vs in enumerate(self.polys):
            for v in vs:
                self.v2p[v].append(i)

    def world(self):
        return self.local @ self.M[:3, :3].T + self.M[:3, 3]

    def poly_geo(self, W, i):
        P = W[self.polys[i]]
        n = np.zeros(3)
        for k in range(len(P)):  # Newell normal
            a, b = P[k], P[(k + 1) % len(P)]
            n += np.array([(a[1] - b[1]) * (a[2] + b[2]), (a[2] - b[2]) * (a[0] + b[0]), (a[0] - b[0]) * (a[1] + b[1])])
        ln = np.linalg.norm(n)
        return n / max(ln, 1e-12), P.mean(0), ln * 0.5

    def region(self, W, i):
        """the connected flat patch (same plane, same facing) polygon i belongs to"""
        n0, c0, _ = self.poly_geo(W, i)
        seen = {i}
        todo = [i]
        area = 0.0
        while todo:
            p = todo.pop()
            area += self.poly_geo(W, p)[2]
            for v in self.polys[p]:
                for q in self.v2p[v]:
                    if q in seen:
                        continue
                    n, c, _ = self.poly_geo(W, q)
                    if n @ n0 > 0.9999 and abs(n0 @ (c - c0)) < 1e-5:
                        seen.add(q)
                        todo.append(q)
        verts = sorted({v for p in seen for v in self.polys[p]})
        return seen, verts, n0, c0, area

    def move(self, verts, vec_world):
        self.local[verts] += self.Minv[:3, :3] @ vec_world
        me = self.o.data
        me.vertices.foreach_set("co", self.local.reshape(-1))
        me.update()


def other_name(P, A, B, na, nb):
    return nb if P is A else na


def fix_model(key, srcdir, outdir, log):
    src = os.path.join(srcdir, key + ".fbx")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=src)
    objs = [o for o in bpy.data.objects if o.type == "MESH"]
    for o in objs:
        assert o.data.users == 1, "shared mesh " + o.data.name
    parts = {o.name: Part(o) for o in objs}
    allW = np.vstack([p.world() for p in parts.values()])
    lo, hi = allW.min(0), allW.max(0)
    orig_local = {n: p.local.copy() for n, p in parts.items()}
    res0, pairs = scan_pairs()
    rec = {"model": key, "before_pairs": res0["same_pairs"], "before_area_m2": res0["same_area_m2"], "moves": [], "unfixed": []}
    it = 0
    for it in range(30):
        if not pairs:
            break
        pairs.sort(key=lambda x: -x[2])
        busy = {}
        Ws = {n: p.world() for n, p in parts.items()}
        for (na, pa), (nb, pb), ar in pairs:
            if pa in busy.get(na, ()) or pb in busy.get(nb, ()):
                continue
            A, B = parts[na], parts[nb]
            ra = A.region(Ws[na], pa)
            rb = B.region(Ws[nb], pb)
            if na == nb and (pb in ra[0] or pa in rb[0]):
                rec["unfixed"].append([na, pa, nb, pb, "same patch"])
                continue
            down = ra[2][2] < -0.7
            if ra[4] <= rb[4]:
                small, big = (A, na, ra, rb), (B, nb, rb, ra)
            else:
                small, big = (B, nb, rb, ra), (A, na, ra, rb)
            order = [(small, -1), (big, -1), (small, 1), (big, 1)] if down else [(small, 1), (big, -1), (small, -1), (big, 1)]
            done = False
            for (P, pn, r, other), d in order:
                seen, verts, n, c, _ = r
                W = Ws[pn]
                mine = W[verts] @ n
                theirs = Ws[other_name(P, A, B, na, nb)][other[1]] @ n
                # every vertex of the moved patch must end up GAP in front of (out) / behind (in) every vertex of the other
                delta = (GAP - (mine.min() - theirs.max())) if d > 0 else (GAP + (mine.max() - theirs.min()))
                if delta <= 0:
                    done = True
                    break
                newp = W[verts] + n * d * delta
                if (newp < lo - BOX_TOL).any() or (newp > hi + BOX_TOL).any():
                    continue                       # would change the model's dims
                if d < 0 and (n @ c) - (W @ n).min() < delta + 0.002:
                    continue                       # no room behind the face inside its own part
                P.move(verts, n * d * delta)
                Ws[pn] = P.world()
                # everything touching a moved vertex waits for the next scan
                busy.setdefault(pn, set()).update(q for v in verts for q in P.v2p[v])
                rec["moves"].append({"it": it, "obj": pn, "polys": len(seen), "dir": "out" if d > 0 else "in",
                                     "mm": round(delta * 1000, 2), "n": [round(float(x), 3) for x in n]})
                done = True
                break
            if not done:
                rec["unfixed"].append([na, pa, nb, pb, "no valid move"])
        _, pairs = scan_pairs()
    res1, pairs = scan_pairs()
    rec["after_pairs"] = res1["same_pairs"]
    rec["after_area_m2"] = res1["same_area_m2"]
    rec["iterations"] = it
    allW2 = np.vstack([p.world() for p in parts.values()])
    rec["bbox_before"] = [lo.round(5).tolist(), hi.round(5).tolist()]
    rec["bbox_after"] = [allW2.min(0).round(5).tolist(), allW2.max(0).round(5).tolist()]
    rec["max_vertex_move_mm"] = round(max(float(np.abs(p.local - orig_local[n]).max()) for n, p in parts.items()) * 1000, 3)
    # ---- patch the FBX: only the moved vertices of the moved geometries change ----
    version, root = fbxraw.read(src)
    geos = fbxraw.geometries(root)
    changed = 0
    for n, p in parts.items():
        g = geos[p.o.data.name]
        fv = fbxraw.get_array(g).reshape(-1, 3)
        ol = orig_local[n]
        assert fv.shape == ol.shape, (n, fv.shape, ol.shape)
        m = np.abs(ol) > 1e-3
        k = float(np.median(fv[m] / ol[m])) if m.any() else 1.0
        assert np.allclose(fv, ol * k, atol=1e-4 * max(1.0, abs(k))), "vertex order/scale mismatch " + n
        if not np.array_equal(p.local, ol):
            fbxraw.set_f64_array(g, (fv + (p.local - ol) * k).reshape(-1))
            changed += 1
    rec["fbx_unit_factor"] = k
    rec["geometries_changed"] = changed
    os.makedirs(outdir, exist_ok=True)
    if changed:
        fbxraw.write(os.path.join(outdir, key + ".fbx"), version, root)
    print("ZFIXDRIFT", key, rec["before_pairs"], "->", rec["after_pairs"], "moves", len(rec["moves"]),
          "maxmm", rec["max_vertex_move_mm"], "geos", changed, "unfixed", len(rec["unfixed"]), flush=True)
    log.append(rec)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    outdir = argv[0] if argv else MODELS
    srcdir = os.environ.get("DRIFT_ZFIX_SRC", MODELS)
    keys = [k.strip() for k in os.environ.get("DRIFT_ZFIX_KEYS", ",".join(DEFAULT_KEYS)).split(",") if k.strip()]
    log = []
    for k in keys:
        fix_model(k, srcdir, outdir, log)
    with open(os.path.join(HERE, "zfix_drift_report.json"), "w", encoding="utf-8") as fh:
        json.dump(log, fh, indent=1)


main()
