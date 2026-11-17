"""blender -b --python compare_fbx.py -- <old.fbx> <new.fbx> : what the game measures on a car model, old against new
(run it on a car before and after it is rebuilt: the hull, the wheel anchors and the lamps should stay where they were).
Body = every mesh that is not under a wheel node (LampRig shells included, as FitModel does); the outline numbers follow
CarVisuals.Outline (percentiles over the vertices as Unity splits them: one per position + normal, lamps left out)."""
import bpy, sys, math
import numpy as np
from mathutils import Vector
old, new = sys.argv[sys.argv.index("--") + 1:][:2]
WH = ("wheel-front-left", "wheel-front-right", "wheel-back-left", "wheel-back-right")

def load(p):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=p)
    for o in bpy.context.scene.objects:
        if o.parent and o.parent.parent:
            e = o.rotation_euler
            onwheel = o.parent.name.startswith('wheel-')
            if (onwheel or o.location.length < 1e-4) and abs(abs(e.x) - math.pi / 2) < 0.02 and abs(e.y) < 0.02 and abs(e.z) < 0.02:
                o.location = (0, 0, 0)
                o.rotation_euler = (0, 0, 0)
    bpy.context.view_layer.update()
    res = {"wheels": {}, "lamps": {}}
    pts, body_all = [], []
    tris = verts = 0
    for o in bpy.context.scene.objects:
        if o.type != 'MESH' or not len(o.data.polygons):
            continue
        me = o.data
        mw = o.matrix_world
        co = np.array([tuple(mw @ v.co) for v in me.vertices])
        chain = []
        q = o
        while q:
            chain.append(q.name); q = q.parent
        in_wheel = any(n in WH for n in chain)
        in_rig = any(n.startswith("LampRig") for n in chain)
        t = sum(len(p.vertices) - 2 for p in me.polygons)
        if o.name in WH:
            c = (co.min(0) + co.max(0)) / 2
            res["wheels"][o.name] = (np.round(c, 3).tolist(), round(float((co[:, 2].max() - co[:, 2].min()) / 2), 4))
        if in_wheel:
            continue
        body_all.append(co)
        if in_rig:
            if o.name != "LampRig":
                c = (co.min(0) + co.max(0)) / 2
                res["lamps"][o.name] = np.round(c, 3).tolist()
            continue
        tris += t
        # Unity's vertices: split by normal (and material)
        me.calc_loop_triangles() if hasattr(me, "calc_loop_triangles") else None
        nrm = np.empty(len(me.loops) * 3, dtype=np.float32)
        me.corner_normals.foreach_get("vector", nrm)
        nrm = nrm.reshape(-1, 3)
        lv = np.empty(len(me.loops), dtype=np.int32)
        me.loops.foreach_get("vertex_index", lv)
        mats = np.repeat([p.material_index for p in me.polygons], [p.loop_total for p in me.polygons])
        key = np.concatenate([lv[:, None].astype(np.int64), np.round(nrm * 50).astype(np.int64), mats[:, None].astype(np.int64)], axis=1)
        uniq = np.unique(key, axis=0)
        verts += len(uniq)
        pts.append(co[uniq[:, 0]])
    allb = np.vstack(body_all)
    P = np.vstack(pts)
    res["bbox"] = (np.round(allb.min(0), 3).tolist(), np.round(allb.max(0), 3).tolist())
    res["tris"], res["unity_verts"] = tris, verts
    mid = (P.min(0) + P.max(0)) / 2
    def reach(v, share):
        v = np.sort(v)
        return float(v[int(round(share * (len(v) - 1)))])
    # Blender: x = across, y = along (front -y), z = up
    res["outline"] = dict(half_width=round(reach(np.abs(P[:, 0] - mid[0]), 0.985), 3), front=round(reach(-P[:, 1], 0.998), 3),
                          back=round(reach(P[:, 1], 0.998), 3), top=round(reach(P[:, 2], 0.995), 3))
    return res

a, b = load(old), load(new)
print("COMPARE", old.split("\\")[-1].split("/")[-1])
print("  body bbox   old %s .. %s" % tuple(a["bbox"]))
print("              new %s .. %s" % tuple(b["bbox"]))
d = [round(b["bbox"][k][i] - a["bbox"][k][i], 3) for k in (0, 1) for i in range(3)]
print("              diff min %s max %s" % (d[:3], d[3:]))
print("  hull (FitModel) width x length: old %.3f x %.3f  new %.3f x %.3f" % (
    a["bbox"][1][0] - a["bbox"][0][0] - 0.2, a["bbox"][1][1] - a["bbox"][0][1] - 0.2, b["bbox"][1][0] - b["bbox"][0][0] - 0.2, b["bbox"][1][1] - b["bbox"][0][1] - 0.2))
print("  outline     old %s" % a["outline"])
print("              new %s" % b["outline"])
print("  body tris   old %d new %d ; Unity body verts old ~%d new ~%d" % (a["tris"], b["tris"], a["unity_verts"], b["unity_verts"]))
for w in WH:
    print("  %-18s old %s new %s" % (w, a["wheels"].get(w), b["wheels"].get(w)))
for l in sorted(set(a["lamps"]) | set(b["lamps"])):
    print("  lamp %-13s old %s new %s" % (l, a["lamps"].get(l), b["lamps"].get(l)))
