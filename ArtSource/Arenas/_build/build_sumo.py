
import sys, json, random
sys.path.insert(0, r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Arenas\_build")
import bpy, traceback
import arena_lib as L
from arena_lib import mk
import sumo_arenas_a as A
try:
    import sumo_arenas_b as B
except ImportError:
    B = None

L.new_scene()
ctx = {"brk": {}, "rnd": random.Random(11)}
spec = [(1, "dohyo", A.a01), (2, "hexagon", A.a02), (3, "cross", A.a03)]
if B is not None:
    spec += [(4, "donut", B.a04), (5, "tiers", B.a05), (6, "islands", B.a06)]
meta = []
for nn, name, fn in spec:
    root = mk("ARENA_%02d_%s" % (nn, name), (150.0 * (nn - 1), 0, 0), display="PLAIN_AXES", size=3.0)
    try:
        meta.append(fn(nn, root, ctx))
    except Exception:
        print("ARENA_ERROR", nn, traceback.format_exc())
        raise
new = L.finish(r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Arenas\SumoArenas.blend")
per, total = L.stats()
for m in meta:
    for k in ("spawns", "hill"):
        if m.get(k) is not None:
            m[k] = json.loads(json.dumps(m[k]))
json.dump(meta, open(r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Arenas\_build\sumo_meta.json", "w"), indent=1)
print("NEWCELLS", json.dumps(new))
print("TRIS", total)
print("PER", json.dumps(per))
