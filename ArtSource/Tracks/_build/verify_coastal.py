
import sys, json
sys.path.insert(0, r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Tracks\_build")
from track_lib2 import *
import build_coastal as BC
tr, F = BC.make_track()
R = verify(tr, 1.5, spec={})
R["L"] = round(tr.L, 1)
sea = [v.co.z for v in bpy.data.objects["WATER_sea"].data.vertices]
R["sea_z"] = round(sea[0], 2); R["road_min_z"] = round(float(tr.z.min()), 2); R["sea_below_road_min"] = round(float(tr.z.min()) - sea[0], 2)
print("VJSON " + json.dumps(R, default=float))
