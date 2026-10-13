
import bpy, sys, json, numpy as np
a=sys.argv[sys.argv.index("--")+1:]
bk,out=a
cur={o.name:np.array([ (o.matrix_world@v.co)[:] for v in o.data.vertices]).reshape(-1,3) for o in bpy.data.objects if o.type=="MESH" and o.name.startswith(("ROAD_","MK_"))}
bpy.ops.wm.open_mainfile(filepath=bk)
res={"road_vertices_not_in_backup":0,"mk_changed":0,"roadmk_objects":len(cur),"missing":0}
for o in bpy.data.objects:
    if o.type!="MESH" or not o.name.startswith(("ROAD_","MK_")): continue
    if o.name not in cur: res["missing"]+=1; continue
    b=np.array([(o.matrix_world@v.co)[:] for v in o.data.vertices]).reshape(-1,3)
    c=cur[o.name]
    kb=set(map(tuple,np.round(b*1e5).astype(np.int64).tolist()))
    kc=list(map(tuple,np.round(c*1e5).astype(np.int64).tolist()))
    bad=sum(1 for k in kc if k not in kb)
    if o.name.startswith("MK_"):
        if len(b)!=len(c) or bad: res["mk_changed"]+=1
    else: res["road_vertices_not_in_backup"]+=bad
print("RMK",json.dumps(res))
