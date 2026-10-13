
import bpy, json, sys
out = sys.argv[sys.argv.index("--")+1]
d = {}
for o in bpy.data.objects:
    if o.type != "MESH": 
        d[o.name] = None; continue
    me = o.data
    a = sum(p.area for p in me.polygons)
    zs = [v.co.z for v in me.vertices]
    d[o.name] = [len(me.polygons), round(a,3), round(min(zs),4) if zs else 0, round(max(zs),4) if zs else 0]
json.dump(d, open(out,"w"))
