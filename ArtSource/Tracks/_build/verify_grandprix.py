
import sys, json
sys.path.insert(0, r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Tracks\_build")
from track_lib2 import *
import build_grandprix as BG
tr, F = BG.make_track()
ro, kind = BG.runoff_arrays(tr, F)
R = verify(tr, 1.5, spec=dict(ro={1: ro[1], -1: ro[-1]}))
R["L"] = round(tr.L, 1)
# GP specific: portal height over the start line, main straight length, pit lane road present
sol = build_trees(("SOLID_portal",))
h = cast(sol, (tr.x[0], tr.y[0], tr.z[0] + 0.5), (0, 0, 1), 40.0)
R["portal_clearance"] = round(h[0] + 0.5, 2) if h else None
ms = 0.0
for sgn in (1, -1):
    d = 0.0
    while d < 900:
        if abs(tr.kappa[tr.idx(sgn * d)]) > 0.0025: break
        d += 2.0
    ms += d
R["main_straight_len_kappa<0.0025"] = ms
print("VJSON " + json.dumps(R, default=float))
