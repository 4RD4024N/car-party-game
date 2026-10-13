
import bpy, sys, json, os, collections
sys.path.insert(0, r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\ZFix\_build")
import zfix_v12 as Z
a = sys.argv[sys.argv.index("--") + 1:]
car, CK = a[0], a[1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=os.path.join(CK, "Models", car + ".fbx"))
W = Z.World()
pairs = Z.find_pairs(W)
sub, imp, raise_, info, band = Z.plan(W, pairs)
c = collections.Counter(info)
print("DBG", car, len(pairs), json.dumps(c.most_common(10)))
rows = []
for (A, B), st in list(pairs.items())[:6]:
    rows.append((W.name(A[0]), A[1], W.name(B[0]), B[1], st["a_up"], st["b_up"], st["tie"], round(st["dmin"], 4), [tuple(round(x, 3) for x in p) for p in W.poly_world(*A)][:4]))
print("DBGR", json.dumps(rows))
