
import bpy, sys, json, os, collections
sys.path.insert(0, r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\ZFix\_build")
import zfix_v22 as Z
a = sys.argv[sys.argv.index("--") + 1:]
car, src_dir, out_fbx, rep = a[0], a[1], a[2], a[3]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=os.path.join(src_dir, car + ".fbx"))
b0 = {o.name: (len(o.data.polygons) if o.type == "MESH" else None) for o in bpy.data.objects}
res = Z.run(max_rounds=14)
bpy.context.view_layer.update()
b1 = {o.name: (len(o.data.polygons) if o.type == "MESH" else None) for o in bpy.data.objects}
for o in bpy.data.objects: o.select_set(True)
bpy.ops.export_scene.fbx(filepath=out_fbx, use_selection=True, apply_unit_scale=True, bake_space_transform=False, add_leaf_bones=False, mesh_smooth_type="FACE", path_mode="AUTO", embed_textures=False)
json.dump({"rounds": [{k: v for k, v in r.items() if k != "kinds"} for r in res["rounds"]], "polys_before": b0, "polys_after": b1, "kinds0": res["rounds"][0].get("kinds")}, open(rep, "w"))
print("CARFIX", car, [r.get("pairs") for r in res["rounds"]])
