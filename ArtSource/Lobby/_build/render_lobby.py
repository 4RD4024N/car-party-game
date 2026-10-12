
import sys, json
sys.path.insert(0, r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Lobby\_build")
from track_lib2 import *
import kart as K
tr, F = K.make_track(); meta = json.load(open(r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Lobby\Lobby.meta.json"))
RD = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Renders\Lobby\Lobby_"
labels = [("MEYDAN (0,0)", 0, 38, 0), ("HAVUZ (-90,85)", -90, 112, 0), ("MINI PIST (95,30)", 95, 30, 0), ("RAMPA PARKI (-82,-90)", -82, -50, 0), ("TOP SAHASI (95,-125)", 95, -150, 0),
          ("SUMO (0,-75)", 0, -95, 0), ("CAR PARTY", 0, 30, 0), ("PODYUM", -22, 30, 0), ("POOL_CENTER", -90, 85, 0), ("BALL_SPAWN", 95, -125, 0), ("SPAWN 1-8", 0, 2, 0), ("FALL_Y -11", 0, -20, 0)]
for k, s in enumerate(meta["gates"]):
    i = tr.idx(s); labels.append(("G%d" % k, tr.x[i] + tr.nx[i] * 12, tr.y[i] + tr.ny[i] * 12, 0.0))
def eye(x, y, z, tx, ty, tz): return dict(loc=[x, y, z], target=[tx, ty, tz], lens=22)
views = [dict(out=RD + "top.png", loc=[0, 0, 600], ortho=350, rotz=0, res=(2000, 2000), labels=True, label_size=6.0, label_z=40, hide_sub=["DECO_clouds", "DECO_balloons", "DECO_hills"]),
         dict(out=RD + "3q.png", loc=[-250, -300, 210], target=[0, 0, 0], lens=26, res=(1920, 1080))]
i0 = tr.idx(0.0); ia = tr.idx(F["sa"] - 18.0)
views += [dict(out=RD + "eye_spawn_to_plaza.png", **eye(3.5, -1, 1.9, 0, 24, 7)),
          dict(out=RD + "eye_pool_beach.png", **eye(-58, 85, 1.6, -100, 85, -0.5)),
          dict(out=RD + "eye_jump_to_pool.png", **eye(-116.0, 85, 3.6, -85, 85, -1.5)),
          dict(out=RD + "eye_kart_start.png", **eye(tr.x[i0], tr.y[i0], tr.z[i0] + 1.6, tr.x[tr.idx(60)], tr.y[tr.idx(60)], tr.z[tr.idx(60)] + 1.5)),
          dict(out=RD + "eye_bridge.png", **eye(tr.x[ia], tr.y[ia], tr.z[ia] + 1.6, tr.x[tr.idx(F["sa"] + 40)], tr.y[tr.idx(F["sa"] + 40)], tr.z[tr.idx(F["sa"] + 40)] + 1.0)),
          dict(out=RD + "eye_stunt_park.png", **eye(-135, -71, 1.6, -80, -71, 1.2)),
          dict(out=RD + "eye_goal.png", **eye(72.5, -120, 1.6, 112, -120, 1.5)),
          dict(out=RD + "eye_sumo.png", **eye(-24, -75, 1.6, 4, -75, 1.4))]
render_views(views, labels=labels)
print("RENDERED", len(views))
