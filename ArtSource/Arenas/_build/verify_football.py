
import sys, math, json
sys.path.insert(0, r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Arenas\_build")
import bpy
from mathutils import Vector
import verify_lib as V
import arena_lib as L

HX, HY, R, NS = 35.0, 24.0, 10.0, 10
MH, GH, GD, GT = 7.0, 6.0, 6.5, 0.6
M = MH + GT
CEIL = 18.0

res = {}
res["unprefixed"] = V.unprefixed()
solid = V.build_trees(("SOLID_",))
col = V.build_trees(("COL_",))
road = V.build_trees(("ROAD_",))
coll = V.build_trees(("SOLID_", "COL_"))
allc = V.build_trees(("SOLID_", "COL_", "ROAD_"))

# --- dimensions
hx = V.cast(solid, (0, 8, 1.5), (1, 0, 0)); hx2 = V.cast(solid, (0, 8, 1.5), (-1, 0, 0))
hy = V.cast(solid, (0, 0, 1.5), (0, 1, 0)); hy2 = V.cast(solid, (0, 0, 1.5), (0, -1, 0))
res["inner_X"] = round(hx[0] + hx2[0], 4); res["inner_Y"] = round(hy[0] + hy2[0], 4)
res["wall_hits"] = [hx[1], hx2[1], hy[1], hy2[1]]
res["inner_X_other_y"] = [round(V.cast(solid, (0, yy, 1.5), (1, 0, 0))[0] + V.cast(solid, (0, yy, 1.5), (-1, 0, 0))[0], 4) for yy in (-12, -9, 9, 12)]
res["inner_Y_other_x"] = [round(V.cast(solid, (xx, 0, 1.5), (0, 1, 0))[0] + V.cast(solid, (xx, 0, 1.5), (0, -1, 0))[0], 4) for xx in (-20, -10, 10, 20)]
mouth = {}
for s, nm in ((1, "blue"), (-1, "red")):
    ox = s * (HX - 0.25)
    a = V.cast(solid, (ox, 0, 2), (0, 1, 0)); b = V.cast(solid, (ox, 0, 2), (0, -1, 0))
    up = V.cast(solid, (ox, 0, 0.5), (0, 0, 1))
    dep = V.cast(solid, (s * HX, 0, 1.0), (s, 0, 0))
    post_t = V.cast(solid, (ox, a[2].y + 0.01, 2), (0, 1, 0))
    mouth[nm] = {"width": round(a[0] + b[0], 4), "height": round(0.5 + up[0], 4), "depth": round(dep[0], 4), "back": dep[1], "post_thickness": round(post_t[0], 4),
                 "crossbar_thickness": round(V.cast(solid, (ox, 0, GH + 0.01), (0, 0, 1))[0], 4)}
res["mouth"] = mouth

# --- corners
corn = []
for sx in (1, -1):
    for sy in (1, -1):
        h = V.cast(solid, (0, 0, 2), (sx * HX, sy * HY, 0))
        n = h[3]
        corn.append({"dir": (sx, sy), "hit": [round(h[2].x, 2), round(h[2].y, 2)], "normal": [round(n.x, 3), round(n.y, 3)], "obj": h[1],
                     "axis_aligned": bool(abs(n.x) > 0.99 or abs(n.y) > 0.99)})
res["corners"] = corn

# --- closure
def sample_path(P, step=0.5):
    out = []
    for i in range(len(P) - 1):
        a, b = P[i], P[i + 1]
        l = math.hypot(b[0] - a[0], b[1] - a[1])
        n = max(1, int(math.ceil(l / step)))
        dx, dy = (b[0] - a[0]) / l, (b[1] - a[1]) / l
        for k in range(n):
            t = l * k / n + (0.02 if (i == 0 and k == 0) else 0.0)
            out.append(((a[0] + dx * t, a[1] + dy * t), (-dy, dx)))
    # last sample nudged 2 cm back along the path (a ray lying exactly in a seam plane is a numerical artifact)
    a, b = P[-2], P[-1]
    l = math.hypot(b[0] - a[0], b[1] - a[1])
    out.append(((b[0] - (b[0] - a[0]) / l * 0.02, b[1] - (b[1] - a[1]) / l * 0.02), out[-1][1]))
    return out
A = [(HX, M), (HX, HY - R)] + L.arc(HX - R, HY - R, R, 0, 90, NS)[1:] + [(0.0, HY)] + L.arc(-(HX - R), HY - R, R, 90, 180, NS) + [(-HX, M)]
B = [(-x, -y) for (x, y) in A]
fails2, n2, maxd2 = [], 0, 0
for P in (A, B):
    for (p, inw) in sample_path(P):
        o = (p[0] + inw[0] * 0.1, p[1] + inw[1] * 0.1, 2.0)
        h = V.cast(coll, o, (-inw[0], -inw[1], 0), 1.0)
        n2 += 1
        if h is None or h[0] > 0.6:
            fails2.append((round(p[0], 2), round(p[1], 2)))
        else:
            maxd2 = max(maxd2, h[0])
res["z2_samples"] = n2; res["z2_nfail"] = len(fails2); res["z2_fails"] = fails2[:10]
res["z2_max_hit_dist"] = round(maxd2, 3)
full = [A, [(-HX, M), (-HX, -M)], B, [(HX, -M), (HX, M)]]
for zlev in (10.0, 17.5):
    fails, n = [], 0
    for P in full:
        for (p, inw) in sample_path(P):
            o = (p[0] + inw[0] * 0.1, p[1] + inw[1] * 0.1, zlev)
            h = V.cast(col, o, (-inw[0], -inw[1], 0), 1.0)
            n += 1
            if h is None or h[0] > 0.6:
                fails.append((round(p[0], 2), round(p[1], 2)))
    res["z%s_samples" % zlev] = n; res["z%s_nfail" % zlev] = len(fails); res["z%s_fails" % zlev] = fails[:10]
mm = []
for s in (1, -1):
    for yy in (-6.5, -4, -2, 0, 2, 4, 6.5):
        for zz in (6.3, 9, 15, 17.5):
            h = V.cast(coll, (s * (HX - 1.0), yy, zz), (s, 0, 0), 3.0)
            mm.append(bool(h is not None))
res["above_mouth_closed"] = all(mm)
def inside(x, y):
    ax, ay = abs(x), abs(y)
    if ax > HX or ay > HY: return False
    if ax > HX - R and ay > HY - R:
        return (ax - (HX - R)) ** 2 + (ay - (HY - R)) ** 2 <= R * R
    return True
upf, nu = [], 0
xx = -34.0
while xx <= 34.01:
    yy = -23.0
    while yy <= 23.01:
        if inside(xx, yy):
            h = V.cast(coll, (xx, yy, 0.5), (0, 0, 1), 100)
            nu += 1
            if h is None or not h[1].startswith("COL_ceiling") or abs(h[2].z - CEIL) > 0.01:
                upf.append((xx, yy, h[1] if h else None))
        yy += 2.0
    xx += 2.0
res["up_samples"] = nu; res["up_nfail"] = len(upf); res["up_fail"] = upf[:6]
# upward rays inside the goals must hit the goal roof
gu = []
for s in (1, -1):
    for xg in (1.0, 3.0, 5.5):
        for yy in (-6.0, 0.0, 6.0):
            h = V.cast(coll, (s * (HX + xg), yy, 0.5), (0, 0, 1), 100)
            gu.append(bool(h is not None and h[1].startswith("SOLID_goal_") and abs(h[2].z - GH) < 0.01))
res["goal_roof_ok"] = all(gu)
# sideways rays out of the goal cavity at z=3 must be blocked by the box
gs = []
for s in (1, -1):
    for xg in (1.0, 3.0, 5.5):
        for d in ((0, 1, 0), (0, -1, 0)):
            h = V.cast(coll, (s * (HX + xg), 0.0, 3.0), d, 20)
            gs.append(bool(h is not None and h[0] < MH + 0.01 and h[1].startswith("SOLID_goal_")))
        h = V.cast(coll, (s * (HX + xg), 0.0, 3.0), (s, 0, 0), 20)
        gs.append(bool(h is not None and h[1].startswith("SOLID_goal_")))
res["goal_cavity_closed"] = all(gs)

# --- goal rays along X
gr = []
for s in (1, -1):
    for z in (1.0, 3.0):
        h = V.cast(allc, (s * HX, 0, z), (s, 0, 0))
        gr.append({"side": s, "z": z, "dist": round(h[0], 4), "obj": h[1]})
res["goal_rays"] = gr

# --- ROAD normals / flatness
roadinfo = {}
for o in bpy.data.objects:
    if o.name.startswith("ROAD_"):
        me = o.data
        minnz = min(p.normal.z for p in me.polygons)
        zs = [v.co.z for v in me.vertices]
        roadinfo[o.name] = {"min_nz": round(minnz, 4), "zmin": round(min(zs), 4), "zmax": round(max(zs), 4), "faces": len(me.polygons)}
res["road"] = roadinfo

# --- markers
mk = {}
for o in bpy.data.objects:
    if o.name.startswith("MK_"):
        d = o.matrix_world.to_3x3() @ Vector((0, -1, 0))
        mk[o.name] = {"loc": [round(c, 3) for c in o.matrix_world.translation], "rot_z_deg": round(math.degrees(o.rotation_euler.z), 3),
                      "scale": [round(c, 3) for c in o.scale], "fwd_-Y": [round(d.x, 3), round(d.y, 3), round(d.z, 3)]}
res["markers"] = mk
sp = {}
for i in range(1, 5):
    o = bpy.data.objects["MK_SPAWN_%d" % i]
    d = o.matrix_world.to_3x3() @ Vector((0, -1, 0))
    t = Vector((-o.location.x, -o.location.y, 0)).normalized()
    sp[i] = round(Vector((d.x, d.y, 0)).dot(t), 4)
res["spawn_dot_to_center"] = sp
gm = {}
for nm, s in (("MK_GOAL_RED", -1), ("MK_GOAL_BLUE", 1)):
    o = bpy.data.objects[nm]
    d = o.matrix_world.to_3x3() @ Vector((0, -1, 0))
    gm[nm] = {"faces_field": round(d.x * -s, 4)}
res["goal_marker_faces_field"] = gm

# --- decor must stay out of the play area
bad = {}
for o in bpy.data.objects:
    if o.name.startswith("DECO_") and not o.name.startswith("DECO_net"):
        cnt = 0
        for v in o.data.vertices:
            w = o.matrix_world @ v.co
            if inside(w.x, w.y) and w.z > 0.001 and not (o.name == "DECO_stadium_base"):
                cnt += 1
        if cnt: bad[o.name] = cnt
res["deco_in_play_area"] = bad
res["no_deco_lines_object"] = "DECO_lines" not in bpy.data.objects
per, total = L.stats()
res["tris_total"] = total
print("VERIFY_JSON " + json.dumps(res))
