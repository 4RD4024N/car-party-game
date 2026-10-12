
import sys, bpy, json
argv = sys.argv[sys.argv.index("--") + 1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
try:
    bpy.ops.import_scene.fbx(filepath=argv[0])
except Exception as e:
    print("IMPORT_ERR", e)
    bpy.ops.wm.fbx_import(filepath=argv[0])
objs = {}
for o in bpy.data.objects:
    objs[o.name] = {"type": o.type, "parent": o.parent.name if o.parent else None, "loc": [round(c, 3) for c in o.matrix_world.translation], "tris": sum(len(p.vertices) - 2 for p in o.data.polygons) if o.type == "MESH" else 0}
print("READBACK " + json.dumps({"n": len(objs), "objs": objs}))
