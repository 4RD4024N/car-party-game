
import sys, json
sys.path.insert(0, r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Tracks\_build")
from track_lib2 import *
import build_coastal as BC
tr, F = BC.make_track()
R = verify(tr, 1.5, spec={})
R["L"] = round(tr.L, 1)
sea = [v.co.z for v in bpy.data.objects["WATER_sea"].data.vertices]
R["sea_z"] = round(sea[0], 2); R["road_min_z"] = round(float(tr.z.min()), 2); R["sea_below_road_min"] = round(float(tr.z.min()) - sea[0], 2)
# tunnel: roof clearance over the whole road width, and the roof must stay collider-free (DECO_)
tun = build_trees(("DECO_tunnel",))
ts0, ts1 = F["tunnel"][0]
cl, n_cov = 1e9, 0
for i in range(int(ts0 / tr.ds), int(ts1 / tr.ds), 2):
    for lat in (-(tr.w[i] / 2), 0.0, tr.w[i] / 2):
        x = tr.x[i] + tr.nx[i] * lat; y = tr.y[i] + tr.ny[i] * lat; z = tr.z[i] + math.tan(tr.bank[i]) * lat
        h = cast(tun, (x, y, z + 0.05), (0, 0, 1), 30.0)
        if h: cl = min(cl, h[0] + 0.05); n_cov += 1
R["tunnel_len"] = round(ts1 - ts0, 1); R["tunnel_clearance_min"] = round(cl, 2); R["tunnel_rays_covered"] = n_cov
R["tunnel_objects"] = sorted(o.name for o in bpy.data.objects if "tunnel" in o.name or "hotel" in o.name)
# nothing (scenery included) may stick into the driving volume: up from the road, sideways to the walls
deco = build_trees(("DECO_", "SOLID_", "WATER_"))
for k in [k for k in deco if k.startswith(("DECO_startline", "DECO_tunnel", "DECO_hotel", "DECO_clouds"))]: deco.pop(k)
up, side = [], []
for i in range(0, tr.N, 3):
    for lat in (-(tr.w[i] / 2), 0.0, tr.w[i] / 2):
        x = tr.x[i] + tr.nx[i] * lat; y = tr.y[i] + tr.ny[i] * lat; z = tr.z[i] + math.tan(tr.bank[i]) * lat
        h = cast(deco, (x, y, z + 0.05), (0, 0, 1), 7.0)
        if h: up.append((round(i * tr.ds), lat, h[1]))
    for sd in (1, -1):
        for dz in (0.5, 2.0, 4.0):
            h = cast(deco, (tr.x[i], tr.y[i], tr.z[i] + dz), (sd * tr.nx[i], sd * tr.ny[i], 0), tr.w[i] / 2 + 1.5 + 0.25)
            if h: side.append((round(i * tr.ds), sd, dz, h[1]))
R["scenery_over_road_n"] = len(up); R["scenery_over_road"] = up[:10]
R["scenery_in_road_n"] = len(side); R["scenery_in_road"] = side[:10]
print("VJSON " + json.dumps(R, default=float))
