
import os, sys, json, random
HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Arenas", "_build"))
import bpy, traceback
import arena_lib as L
from arena_lib import mk
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Maps", "_build"))
import sumo_arenas_b as B

L.new_scene()
ctx = {"brk": {}, "rnd": random.Random(11)}
# only 05 tiers is left in this set (Unity swaps it for SumoRuin.fbx); the others have their own
# fbx scenes. Number kept so the spot stays 150 m apart. The editor skips the retired 01/04 nodes
# in the old SumoArenas.fbx (PrototypeBuilder.SumoMaps.SumoRetiredArenas)
spec = [(5, "tiers", B.a05)]
meta = []
for nn, name, fn in spec:
    root = mk("ARENA_%02d_%s" % (nn, name), (150.0 * (nn - 1), 0, 0), display="PLAIN_AXES", size=3.0)
    try:
        meta.append(fn(nn, root, ctx))
    except Exception:
        print("ARENA_ERROR", nn, traceback.format_exc())
        raise
new = L.finish(os.path.join(BASE, "ArtSource", "Arenas", "SumoArenas.blend"))
per, total = L.stats()
for m in meta:
    for k in ("spawns", "hill"):
        if m.get(k) is not None:
            m[k] = json.loads(json.dumps(m[k]))
json.dump(meta, open(os.path.join(BASE, "ArtSource", "Arenas", "_build", "sumo_meta.json"), "w"), indent=1)
print("NEWCELLS", json.dumps(new))
print("TRIS", total)
print("PER", json.dumps(per))
