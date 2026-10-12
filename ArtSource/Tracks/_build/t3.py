
import sys, json
sys.path.insert(0, r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Tracks\_build")
from track_lib2 import *
from coastal_pts import coastal_pts
tr = TrackXY(coastal_pts(), [(0, 0)], [(0, 16)])
R = 1.0 / np.maximum(np.abs(tr.kappa), 1e-6)
print("TRY", json.dumps(tr.stats()), "selfd", tr.self_distance(150, 4), "minR", round(float(R.min()), 1))
ap = auto_apex(tr, 1 / 70.0)
print("APEX", [round(a) for a in ap])
print(tr.ascii(110, 44))
