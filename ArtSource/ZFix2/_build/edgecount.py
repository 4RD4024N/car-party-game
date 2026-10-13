
# open-edge counter: welded (1e-4 m grid) boundary edges = edges used by exactly one face. per object and per prefix group.
import bpy, sys, json, numpy as np, os
PREFIXES = ("ROAD_", "SOLID_", "DECO_", "COL_", "MK_", "WATER_")
def group_of(name):
    for p in PREFIXES:
        if name.startswith(p):
            return p
    return "other"
def count_obj(o, grid=1e-4):
    me = o.data
    nv = len(me.vertices)
    if nv == 0 or len(me.polygons) == 0:
        return {"open": 0, "nonmanifold": 0, "faces": 0}
    co = np.empty(nv * 3); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
    mw = np.array(o.matrix_world, dtype=np.float64)
    w = co @ mw[:3, :3].T + mw[:3, 3]
    key = np.round(w / grid).astype(np.int64)
    _, vid = np.unique(key, axis=0, return_inverse=True)
    vid = vid.reshape(-1)
    edges = {}
    for p in me.polygons:
        vs = [int(vid[i]) for i in p.vertices]
        n = len(vs)
        for i in range(n):
            a, b = vs[i], vs[(i + 1) % n]
            if a == b:
                continue
            k = (a, b) if a < b else (b, a)
            edges[k] = edges.get(k, 0) + 1
    op = sum(1 for c in edges.values() if c == 1)
    nm = sum(1 for c in edges.values() if c > 2)
    return {"open": op, "nonmanifold": nm, "faces": len(me.polygons)}
def count_all():
    per, grp = {}, {}
    for o in bpy.data.objects:
        if o.type != "MESH":
            continue
        r = count_obj(o)
        per[o.name] = r
        g = grp.setdefault(group_of(o.name), {"open": 0, "nonmanifold": 0, "faces": 0, "objects": 0})
        for k in ("open", "nonmanifold", "faces"):
            g[k] += r[k]
        g["objects"] += 1
    return per, grp
if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:]
    per, grp = count_all()
    json.dump({"file": bpy.data.filepath, "groups": grp, "objects": per}, open(argv[0], "w", encoding="utf-8"))
    print("EDGECOUNT", json.dumps(grp))
