
import bpy, sys, json
sys.path.insert(0, r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\ZFix2\_build")
import edgecount
a = sys.argv[sys.argv.index("--") + 1:]
per = {o.name: edgecount.count_obj(o) for o in bpy.data.objects if o.type == "MESH"}
json.dump(per, open(a[0], "w"))
print("OE", json.dumps({k: v for k, v in per.items() if k in ("DECO_Icon_Emp", "DECO_Mount_Emp", "DECO_Icon_Mystery")}))
