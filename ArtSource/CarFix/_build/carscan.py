
import bpy, sys, json, os
sys.path.insert(0, r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\ZFix\_build")
sys.path.insert(0, r"")
import zscan_v5 as Z
a = sys.argv[sys.argv.index("--") + 1:]
car, models_dir, lamps_dir, out = a[0], a[1], a[2], a[3]
bpy.ops.wm.read_factory_settings(use_empty=True)
def imp(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    return [o for o in bpy.data.objects if o not in before]
m = imp(os.path.join(models_dir, car + ".fbx"))
lp = os.path.join(lamps_dir, car + "-lamps.fbx")
l = imp(lp) if os.path.exists(lp) else []
def desc(objs):
    d = []
    for o in objs:
        d.append({"name": o.name, "type": o.type, "parent": o.parent.name if o.parent else None, "loc": [round(x, 4) for x in o.location], "scale": [round(x, 4) for x in o.scale],
                  "rot": [round(x, 4) for x in o.rotation_euler], "verts": len(o.data.vertices) if o.type == "MESH" else 0, "polys": len(o.data.polygons) if o.type == "MESH" else 0})
    return d
res = Z.scan(0.0299)
res["model_objs"] = desc(m); res["lamp_objs"] = desc(l)
# bounding box of the model
import mathutils
vs = [o.matrix_world @ v.co for o in m if o.type == "MESH" for v in o.data.vertices]
res["bbox"] = [[round(min(v[i] for v in vs), 4), round(max(v[i] for v in vs), 4)] for i in range(3)]
json.dump(res, open(out, "w"))
print("CARSCAN", car, res["pairs"], len(m), len(l))
