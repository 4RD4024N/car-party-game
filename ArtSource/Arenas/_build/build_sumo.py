
import os, sys, json, random
HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Arenas", "_build"))
import bpy, traceback
import arena_lib as L
from arena_lib import mk
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Maps", "_build"))
import sumo_arenas_b as B
import SumoPikap

L.new_scene()
ctx = {"brk": {}, "rnd": random.Random(11)}
# The sumo maps of this set (MapPlan 3.2): 01 Dev Pikap (the turntable) and 05 the tiers, which Unity swaps for Kıyamet
# Stadyumu (SumoRuin.fbx, PrototypeBuilder.SumoRuin). The old names stay so their scenes keep theirs (Map_Sumo_01_dohyo,
# _05_tiers). Dev Langırt (was 02 hexagon), Gökdelen Tepesi (03 cross), Yörünge İstasyonu (04 donut) and Yüzen Pazar
# (06 islands) are scenes of their own (SumoPinball / SumoRoof / SumoStation / SumoMarket.fbx), so they are out of this
# set; the numbers, and so the spots 150 m apart, stay. (The SumoArenas.fbx in Assets was exported while the station was
# still its part 04: the editor leaves that node out, PrototypeBuilder.SumoMaps.SumoRetiredArenas.)
spec = [(1, "dohyo", SumoPikap.a01), (5, "tiers", B.a05)]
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
