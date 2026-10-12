
import sys, json, itertools, importlib
sys.path.insert(0, r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Tracks\_build")
from track_lib import *
import gp_pts as G
for nx, t1r, llr, ovr, cx in itertools.product((-262, -270, -278), (36, 40), (100, 105), (76, 80), (270, 290)):
    G.NORTH_X, G.T1_R, G.LL_R, G.OV_R, G.T1_CX = nx, t1r, llr, ovr, cx
    G.RET_Y = G.TOP - 2 * G.T1_R; G.BACK_Y = G.RET_Y - 2 * G.LL_R
    P = G.gp_pts()
    tr = TrackXY(P, [(0, 0)], [(0, 18)])
    ms = 0.0
    for sgn in (1, -1):
        d = 0.0
        while d < 900 and abs(tr.kappa[tr.idx(sgn * d)]) <= 0.0025: d += 2.0
        ms += d
    sd = tr.self_distance(150, 4)[0]
    if tr.L <= 3190 and ms >= 455 and sd > 70:
        R = 1.0 / np.maximum(np.abs(tr.kappa), 1e-6)
        print("OK", nx, t1r, llr, ovr, cx, "L", round(tr.L), "main", ms, "selfd", round(sd), "minR", round(float(R.min()), 1), "bbox", tr.stats()["bbox"])
