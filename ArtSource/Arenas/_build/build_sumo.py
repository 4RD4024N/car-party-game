
import sys, json, random
sys.path.insert(0, r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Arenas\_build")
import bpy, traceback
import arena_lib as L
from arena_lib import mk
sys.path.insert(0, r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Maps\_build")
import sumo_arenas_b as B
import SumoPikap
import SumoStation

L.new_scene()
ctx = {"brk": {}, "rnd": random.Random(11)}
# The sumo maps of this set (MapPlan 3.2): 01 Dev Pikap (the turntable), 04 Yörünge İstasyonu (the orbital station),
# 05 the tiers, which Unity swaps for Kıyamet Stadyumu (SumoRuin.fbx, PrototypeBuilder.SumoRuin). The old names stay so
# their scenes keep theirs (Map_Sumo_01_dohyo, _04_donut, _05_tiers). Dev Langırt (was 02 hexagon), Gökdelen Tepesi
# (03 cross) and Yüzen Pazar (06 islands) are scenes of their own (SumoPinball / SumoRoof / SumoMarket.fbx), so they are
# out of this set; the numbers, and so the spots 150 m apart, stay.
spec = [(1, "dohyo", SumoPikap.a01), (4, "donut", SumoStation.build), (5, "tiers", B.a05)]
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
