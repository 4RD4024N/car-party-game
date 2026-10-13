
import bpy, sys, json, os
a = sys.argv[sys.argv.index("--") + 1:]
car, CK, tmp = a[0], a[1], a[2]
def snap(objs):
    d = {}
    for o in objs:
        e = {"type": o.type, "parent": o.parent.name if o.parent else None, "loc": [round(x, 4) for x in o.location], "rot": [round(x, 4) for x in o.rotation_euler], "scale": [round(x, 4) for x in o.scale]}
        if o.type == "MESH":
            me = o.data
            e.update({"v": len(me.vertices), "p": len(me.polygons), "mats": [m.name if m else None for m in me.materials], "uv": [u.name for u in me.uv_layers], "attrs": sorted(x.name for x in me.attributes if not x.name.startswith(".")),
                      "smooth": sum(1 for p in me.polygons if p.use_smooth)})
        d[o.name] = e
    return d
def imp(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    return list(bpy.data.objects)
objs = imp(os.path.join(CK, "Models", car + ".fbx"))
s0 = snap(objs)
sel = [o for o in objs]
for o in bpy.data.objects: o.select_set(True)
bpy.ops.export_scene.fbx(filepath=tmp, use_selection=True, apply_unit_scale=True, bake_space_transform=False, add_leaf_bones=False, mesh_smooth_type="OFF", path_mode="AUTO", embed_textures=False)
objs2 = imp(tmp)
s1 = snap(objs2)
diff = {k: [s0.get(k), s1.get(k)] for k in set(s0) | set(s1) if s0.get(k) != s1.get(k)}
print("DBG", json.dumps({"n0": len(s0), "n1": len(s1), "diff": diff, "orig": s0.get("body")}))
