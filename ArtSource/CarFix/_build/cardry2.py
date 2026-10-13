
import bpy, sys, json, os, collections
sys.path.insert(0, r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\ZFix\_build")
import zfix_v12 as Z
a = sys.argv[sys.argv.index("--") + 1:]
car, CK = a[0], a[1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=os.path.join(CK, "Models", car + ".fbx"))
W = Z.World()
pairs = Z.find_pairs(W)
rows = []
for (A, B), st in pairs.items():
    if W.name(A[0]) != "body": continue
    me = W.objs[A[0]].data
    def d(k):
        p = me.polygons[k[1]]
        return {"i": k[1], "n": [round(x, 2) for x in W.poly_normal(*k)], "c": [round(x, 3) for x in W.poly_world(*k)[0]], "area": round(p.area, 4), "nv": len(p.vertices)}
    rows.append((d(A), d(B), round(st["dmin"], 4), st["a_up"], st["b_up"], st["tie"]))
rows.sort(key=lambda r: (r[2], r[0]["i"]))
print("DBG" + json.dumps(rows))
