
import sys, json
sys.path.insert(0, r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Lobby\_build")
import kart as K
from track_lib2 import *
orig = K.raw_pts
cands = {"a": [(78, -52), (67, -30), (60, -14), (67, 1), (76, 16)], "b": [(80, -54), (70, -34), (62, -16), (66, 2), (76, 16)], "c": [(78, -52), (64, -30), (66, -12), (70, 2), (76, 16)]}
for name, seg in cands.items():
    def rp(seg=seg):
        base = [(122, 12), (136, -15), (127, -44), (100, -60)] + seg + [(120, 58), (134, 78), (139, 100), (125, 118), (97, 128), (70, 115), (60, 85), (74, 58)]
        return [(K.CX + (x - 97.0) * K.SX, K.CY + (y - 35.0) * K.SY) for x, y in base]
    K.raw_pts = rp
    tr, F = K.make_track()
    R = 1.0 / np.maximum(np.abs(tr.kappa), 1e-6)
    i = int(np.argmin(R))
    print("TRY", name, "L", round(tr.L), "minR", round(float(R.min()), 1), "at", round(float(tr.x[i])), round(float(tr.y[i])), "selfd", round(tr.self_distance(80, 3)[0], 1))
