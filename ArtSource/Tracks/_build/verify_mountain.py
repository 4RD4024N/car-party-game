
import sys, json
sys.path.insert(0, r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Tracks\_build")
from track_lib2 import *
import build_mountain as BM
tr, F = BM.make_track()
R = verify(tr, 1.5, spec=dict(tunnel=F["tunnel"]))
R["L"] = round(tr.L, 1)
print("VJSON " + json.dumps(R, default=float))
