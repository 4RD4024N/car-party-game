
import sys, json
sys.path.insert(0, r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Tracks\_build")
from track_lib2 import *
import build_coastal as BC
tr, F = BC.make_track()
meta = json.load(open(r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Tracks\CoastalRoad.meta.json"))
RD = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Renders\Tracks\CoastalRoad_"
def eye(s, look=45.0, lat=0.0, h=1.6):
    i = tr.idx(s); j = tr.idx(s + look)
    f = lambda k: [tr.x[k] + tr.nx[k] * lat, tr.y[k] + tr.ny[k] * lat, tr.z[k] + math.tan(tr.bank[k]) * lat + h]
    return f(i), f(j)
labels = []
for k, s in enumerate(meta["gates"]):
    i = tr.idx(s); labels.append(("%d" % k, tr.x[i] + tr.nx[i] * 34, tr.y[i] + tr.ny[i] * 34, 0.0))
views = [dict(out=RD + "top.png", loc=[-80, -10, 700], ortho=1000, rotz=0, res=(2000, 1800), labels=True, label_size=26.0, label_z=500, hide_sub=["DECO_trees", "DECO_clouds"]),
         dict(out=RD + "3q.png", loc=[-560, -820, 480], target=[-80, 0, 10], lens=30, res=(1920, 1080))]
a, b_ = eye(tr.L - 30, 70); views.append(dict(out=RD + "eye_start_grid_quay.png", loc=a, target=b_, lens=22))
a, b_ = eye(F["town"][0][0] + 330, 60); views.append(dict(out=RD + "eye_town_street.png", loc=a, target=b_, lens=22))
a, b_ = eye(F["hilltop"] - 60, 60); views.append(dict(out=RD + "eye_windmill_hill.png", loc=a, target=b_, lens=22))
a, b_ = eye(F["light_s"] - 40, 60); views.append(dict(out=RD + "eye_lighthouse_bend.png", loc=a, target=b_, lens=22))
a, b_ = eye(F["breakwater"][0][0] + 20, 70); views.append(dict(out=RD + "eye_breakwater_bridge.png", loc=a, target=b_, lens=22))
render_views(views, world=(1.0, 0.62, 0.42))
print("RENDERED", len(views))
