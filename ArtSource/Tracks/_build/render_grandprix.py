
import sys, json
sys.path.insert(0, r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Tracks\_build")
from track_lib2 import *
import build_grandprix as BG
tr, F = BG.make_track(); sp = F["sp"]
meta = json.load(open(r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Tracks\GrandPrix.meta.json"))
RD = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Renders\Tracks\GrandPrix_"
def eye(s, look=45.0, lat=0.0, h=1.6):
    i = tr.idx(s); j = tr.idx(s + look)
    f = lambda k: [tr.x[k] + tr.nx[k] * lat, tr.y[k] + tr.ny[k] * lat, tr.z[k] + math.tan(tr.bank[k]) * lat + h]
    return f(i), f(j)
labels = []
for k, s in enumerate(meta["gates"]):
    i = tr.idx(s); labels.append(("%d" % k, tr.x[i] + tr.nx[i] * 38, tr.y[i] + tr.ny[i] * 38, 0.0))
views = [dict(out=RD + "top.png", loc=[135, 15, 600], ortho=900, rotz=0, res=(2000, 1500), labels=True, label_size=26.0, label_z=500, hide_sub=["DECO_trees", "DECO_clouds"]),
         dict(out=RD + "3q.png", loc=[-420, -520, 380], target=[130, 0, 0], lens=30, res=(1920, 1080), hide_sub=[])]
a, b_ = eye(tr.L - 30, 70); views.append(dict(out=RD + "eye_start_grid.png", loc=a, target=b_, lens=22))
a, b_ = eye(sp["t1"] - 70, 60); views.append(dict(out=RD + "eye_turn1.png", loc=a, target=b_, lens=22))
a, b_ = eye(sp["chic1"] - 60, 60); views.append(dict(out=RD + "eye_chicane.png", loc=a, target=b_, lens=22))
a, b_ = eye(sp["oval"] - 90, 70); views.append(dict(out=RD + "eye_banked_oval.png", loc=a, target=b_, lens=22))
a, b_ = eye(tr.L - 80, 60, lat=17.8); views.append(dict(out=RD + "eye_pit_lane.png", loc=a, target=b_, lens=22))
render_views(views)
print("RENDERED", len(views))
