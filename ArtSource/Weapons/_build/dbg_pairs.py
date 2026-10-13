
import bpy, json
z=json.load(open(r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Weapons\_build\zscan_mounts.json",encoding="utf-8"))
out=[]
for g in z["groups"]:
    if g["objA"] not in ("DECO_Mount_Gun","DECO_Mount_Homing"): continue
    o=bpy.data.objects[g["objA"]]
    for e in g["examples"][:3]:
        for k in ("polyA","polyB"):
            p=o.data.polygons[e[k]]
            out.append((g["objA"],k,e[k],[round(x,3) for x in p.center],[round(x,3) for x in p.normal],len(p.vertices),round(p.area,4)))
json.dump(out,open(r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Weapons\_build\dbg_out.json","w"))
