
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
hills = {o.name: {"world_scale_x": round(o.matrix_world.to_scale().x, 4), "parent": o.parent.name if o.parent else None,
                  "parent_world_scale": [round(c, 4) for c in o.parent.matrix_world.to_scale()] if o.parent else None}
         for o in bpy.data.objects if o.name.startswith("MK_HILL")}
roots = {o.name: [round(c, 4) for c in o.matrix_world.to_scale()] for o in bpy.data.objects if o.name.startswith("ARENA_")}
spawns = {}
for o in bpy.data.objects:
    if o.name.startswith("MK_SPAWN_") and o.parent:
        spawns.setdefault(o.parent.name, []).append(o.name)
out = {"n": len(objs), "hills": hills, "roots": roots, "spawn_counts": {k: len(v) for k, v in spawns.items()}}
if len(argv) > 1:
    json.dump(out, open(argv[1], "w"), indent=1)
print("READBACK " + json.dumps(out))
