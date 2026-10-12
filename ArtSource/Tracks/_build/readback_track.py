
import sys, bpy, json
argv = sys.argv[sys.argv.index("--") + 1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=argv[0])
n = {}; tris = 0; pre = {}
zs = []
for o in bpy.data.objects:
    p = o.name.split("_")[0] + "_"
    pre[p] = pre.get(p, 0) + 1
    if o.type == "MESH":
        tris += sum(len(q.vertices) - 2 for q in o.data.polygons)
        if o.name.startswith("ROAD_"): zs += [v.co.z for v in o.data.vertices][:50]
print("RB " + json.dumps({"n": len(bpy.data.objects), "prefix_counts": pre, "tris": tris}))
