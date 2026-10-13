
import bpy, sys, os, json
import numpy as np
sys.path.insert(0, r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\ZFix2\_build")
import zfix2 as F
import edgecount
a = sys.argv[sys.argv.index("--") + 1:]
car, src, out_fbx, rep = a[0], a[1], a[2], a[3]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=os.path.join(src, car + ".fbx"))
def snap():
    d = {}
    for o in bpy.data.objects:
        d[o.name] = {"type": o.type, "parent": o.parent.name if o.parent else None, "loc": [round(x, 4) for x in o.location], "rot": [round(x, 4) for x in o.rotation_euler], "scale": [round(x, 4) for x in o.scale], "polys": len(o.data.polygons) if o.type == "MESH" else None}
    return d
def bbox():
    vs = np.vstack([np.array([ (o.matrix_world @ v.co)[:] for v in o.data.vertices]) for o in bpy.data.objects if o.type == "MESH"])
    return [[round(float(vs[:, i].min()), 4), round(float(vs[:, i].max()), 4)] for i in range(3)]
s0 = snap(); bb0 = bbox()
e0 = edgecount.count_all()[0]
F.MAXCUM = 0.02
F.FIXED_SUBSTR = ("wheel",)
F.MOVABLE = {"OTHER"}
F.TARGET = 0.0306
d0 = F.detect()
n0 = len(d0["pairs"]) if d0 else 0
log = F.run(6)
d1 = F.detect()
rem = {}
if d1:
    for gap, up, lo, nrm, area in d1["pairs"]:
        k = d1["names"][up[0]] + " | " + d1["names"][lo[0]]
        r = rem.setdefault(k, [0, 9, 0]); r[0] += 1; r[1] = min(r[1], round(gap, 4)); r[2] = max(r[2], round(gap, 4))
s1 = snap(); bb1 = bbox()
e1 = edgecount.count_all()[0]
for o in bpy.data.objects: o.select_set(True)
bpy.ops.export_scene.fbx(filepath=out_fbx, use_selection=True, apply_unit_scale=True, bake_space_transform=False, add_leaf_bones=False, mesh_smooth_type="FACE", path_mode="AUTO", embed_textures=False)
changed = {k: [s0[k]["polys"], s1[k]["polys"]] for k in s0 if k in s1 and s0[k]["polys"] != s1[k]["polys"]}
struct_same = all({x: y for x, y in s0[k].items() if x != "polys"} == {x: y for x, y in s1.get(k, {}).items() if x != "polys"} for k in s0) and set(s0) == set(s1)
json.dump({"car": car, "pairs_before": n0, "pairs_after": len(d1["pairs"]) if d1 else 0, "remaining": rem, "log": log, "open_before": {k: v["open"] for k, v in e0.items()}, "open_after": {k: v["open"] for k, v in e1.items()},
           "polys_changed": changed, "structure_same": struct_same, "bbox0": bb0, "bbox1": bb1}, open(rep, "w"))
print("CARFIX2", car, n0, len(d1["pairs"]) if d1 else 0)
