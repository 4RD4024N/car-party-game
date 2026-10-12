
import sys, json
sys.path.insert(0, r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Tracks\_build")
from track_lib import *
from mountain_pts import mountain_pts
pts = mountain_pts()
tr = TrackXY(pts, [(0, 0)], [(0, 16)])
R = 1.0 / np.maximum(np.abs(tr.kappa), 1e-6)
print("TRY L", round(tr.L), "selfd", tr.self_distance(150, 4), "minR", round(float(R.min()), 1), "bbox", tr.stats()["bbox"])
# hairpin radii
for (cx, cy) in ((250, -3), (400, 67), (250, 137), (400, 207)):
    m = (np.hypot(tr.x - cx, tr.y - cy) < 45)
    print("HP", cx, cy, "minR", round(float(R[m].min()), 1))
print(tr.ascii(100, 46))
