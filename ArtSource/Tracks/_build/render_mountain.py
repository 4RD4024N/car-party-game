
import sys, json
sys.path.insert(0, r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Tracks\_build")
from track_lib2 import *
import build_mountain as BM
tr, F = BM.make_track()
meta = json.load(open(r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Tracks\MountainPass.meta.json"))
RD = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Renders\Tracks\MountainPass_"
def eye(s, look=40.0, back=0.0, lat=0.0, h=1.6):
    i = tr.idx(s - back); j = tr.idx(s + look)
    x, y, z = tr.x[i] + tr.nx[i] * lat, tr.y[i] + tr.ny[i] * lat, tr.z[i] + math.tan(tr.bank[i]) * lat
    return [x, y, z + h], [tr.x[j] + tr.nx[j] * lat, tr.y[j] + tr.ny[j] * lat, tr.z[j] + h * 0.9]
gl = [("%02d" % k, *tr_xyz) for k, tr_xyz in []]
labels = []
for k, s in enumerate(meta["gates"]):
    i = tr.idx(s); labels.append(("%d" % k, tr.x[i] + tr.nx[i] * 30, tr.y[i] + tr.ny[i] * 30, 0.0))
cx, cy = 50.0, 0.0
views = []
views.append(dict(out=RD + "top.png", loc=[cx, cy, 700], ortho=1000, rotz=0, res=(2000, 2000), labels=True, label_size=26.0, label_z=700 - 100,
                  hide_sub=["DECO_trees", "DECO_peaks", "DECO_clouds"]))
views.append(dict(out=RD + "3q.png", loc=[-650, -700, 520], target=[40, 0, 20], lens=30, res=(1920, 1080)))
a, b_ = eye(tr.L - 30, 70)
views.append(dict(out=RD + "eye_start_grid.png", loc=a, target=b_, lens=22))
ap = F["apex"][0]
a, b_ = eye(ap - 70, 60)
views.append(dict(out=RD + "eye_hairpin.png", loc=a, target=b_, lens=22))
a, b_ = eye(F["tunnel"][0] - 30, 60)
views.append(dict(out=RD + "eye_tunnel_entrance.png", loc=a, target=b_, lens=22))
a, b_ = eye(0.5 * (F["bridge"][0] + F["bridge"][1]) - 45, 60)
views.append(dict(out=RD + "eye_bridge.png", loc=a, target=b_, lens=22))
a, b_ = eye(F["summit"] - 45, 60)
views.append(dict(out=RD + "eye_summit.png", loc=a, target=b_, lens=22))
render_views(views)
print("RENDERED", len(views))
