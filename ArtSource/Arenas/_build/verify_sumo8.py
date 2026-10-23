
"""8-player spawn / hill / area / bounds checks for the sumo arenas (called from verify_sumo.py)."""
import math, bpy
from mathutils import Vector
import verify_lib as V

CAR_W, CAR_L = 2.2, 5.2          # car footprint: marker = car XY centre, facing the marker's -Y
TAB = [0, 180, 90, 270, 45, 225, 135, 315]
LIM = dict(pair=3.5, edge=3.0, obst=3.5, flat_dz=0.05, slope_deg=3.0, ang=10.0, sym=2.0, area_pp=150.0, bound=75.0, hill_r=6.0)

def _cross(o, a, b):
    return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])

def hull(pts):
    pts = sorted(set((round(p[0], 4), round(p[1], 4)) for p in pts))
    if len(pts) <= 2: return pts
    lo, up = [], []
    for p in pts:
        while len(lo) >= 2 and _cross(lo[-2], lo[-1], p) <= 0: lo.pop()
        lo.append(p)
    for p in reversed(pts):
        while len(up) >= 2 and _cross(up[-2], up[-1], p) <= 0: up.pop()
        up.append(p)
    return lo[:-1] + up[:-1]

def _pt_seg(p, a, b):
    dx, dy = b[0] - a[0], b[1] - a[1]
    l2 = dx * dx + dy * dy
    t = 0.0 if l2 < 1e-12 else max(0.0, min(1.0, ((p[0] - a[0]) * dx + (p[1] - a[1]) * dy) / l2))
    return math.hypot(p[0] - a[0] - t * dx, p[1] - a[1] - t * dy)

def _seg_x(a, b, c, d):
    d1, d2, d3, d4 = _cross(c, d, a), _cross(c, d, b), _cross(a, b, c), _cross(a, b, d)
    return ((d1 > 0) != (d2 > 0)) and ((d3 > 0) != (d4 > 0))

def _inside(p, poly):
    n, c = len(poly), False
    for i in range(n):
        a, b = poly[i], poly[(i + 1) % n]
        if (a[1] > p[1]) != (b[1] > p[1]) and p[0] < (b[0] - a[0]) * (p[1] - a[1]) / (b[1] - a[1] + 1e-15) + a[0]:
            c = not c
    return c

def seg_seg(a, b, c, d):
    if _seg_x(a, b, c, d): return 0.0
    return min(_pt_seg(a, c, d), _pt_seg(b, c, d), _pt_seg(c, a, b), _pt_seg(d, a, b))

def poly_poly(P, Q):
    if len(Q) >= 3 and _inside(P[0], Q): return 0.0
    if len(P) >= 3 and _inside(Q[0], P): return 0.0
    best = 1e9
    for i in range(len(P)):
        a, b = P[i], P[(i + 1) % len(P)]
        for j in range(len(Q)):
            best = min(best, seg_seg(a, b, Q[j], Q[(j + 1) % len(Q)]))
            if best == 0.0: return 0.0
    return best

def poly_segs(P, segs):
    return min(min(seg_seg(P[i], P[(i + 1) % len(P)], a, b) for i in range(len(P))) for a, b in segs)

def footprint(o):
    w = o.matrix_world
    c = w.translation
    f = w.to_3x3() @ Vector((0, -1, 0)); f.z = 0; f.normalize()
    s = Vector((-f.y, f.x, 0))
    hl, hw = CAR_L / 2, CAR_W / 2
    pts = [c + f * hl + s * hw, c - f * hl + s * hw, c - f * hl - s * hw, c + f * hl - s * hw]
    return [(p.x, p.y) for p in pts], (c.x, c.y, c.z), (f.x, f.y)

def obj_xy_polys(o, per_tri):
    me = o.data
    mw = o.matrix_world
    if not per_tri:
        return [hull([((mw @ v.co).x, (mw @ v.co).y) for v in me.vertices])]
    me.calc_loop_triangles()
    vs = [mw @ v.co for v in me.vertices]
    out = []
    for t in me.loop_triangles:
        tri = [(vs[i].x, vs[i].y) for i in t.vertices]
        out.append(tri)
    return out

def check(m, objs, ox, road_t, bedges):
    R = {}
    byname = {o.name: o for o in objs}
    sp = {}
    for o in objs:
        if o.name.startswith("MK_SPAWN_"):
            sp[int(o.name.split("_")[2].split(".")[0])] = o
    R["count"] = len(sp)
    R["count_ok"] = sorted(sp) == list(range(1, 9))
    idx = sorted(sp)
    FP = {i: footprint(sp[i]) for i in idx}
    # pairwise
    pairs = {}
    for a in idx:
        for b in idx:
            if b > a: pairs["%d-%d" % (a, b)] = poly_poly(FP[a][0], FP[b][0])
    R["pair_min"] = round(min(pairs.values()), 3)
    R["pair_min_which"] = min(pairs, key=pairs.get)
    # edges (base-layer boundary, world coords)
    segs = [((a[0], a[1]), (b[0], b[1])) for a, b in bedges]
    # obstacles
    obst = []
    for o in objs:
        if o.type != "MESH": continue
        n = o.name
        if n in m["obstacles"] or n.startswith(("BRK_", "ROT_")):
            obst.append((n, obj_xy_polys(o, False)))
        elif n in ("ROAD_tiers_ramps", "SOLID_tiers_ramp_sides", "SOLID_tiers_deck_sides", "ROAD_hexagon_hill"):
            obst.append((n, obj_xy_polys(o, True)))
    per = {}
    for i in idx:
        P, c, f = FP[i]
        d = {}
        d["edge"] = round(poly_segs(P, segs), 3)
        ob = {}
        for n, polys in obst:
            ob[n] = min(poly_poly(P, q) for q in polys)
        if ob:
            k = min(ob, key=ob.get)
            d["obst"], d["obst_name"] = round(ob[k], 3), k
        else:
            d["obst"], d["obst_name"] = None, None
        # floor: 4 corners + centre, ROAD only (DECO ignored)
        hz, nz, hitn = [], [], []
        for q in P + [(c[0], c[1])]:
            h = V.cast(road_t, (q[0], q[1], c[2] + 50.0), (0, 0, -1), 200.0)
            if h:
                hz.append(h[2].z); nz.append(h[3].z); hitn.append(h[1])
        d["floor_hits"] = len(hz)
        d["floor_dz"] = round(max(hz) - min(hz), 4) if hz else None
        d["floor_max_slope_deg"] = round(math.degrees(math.acos(min(1.0, min(abs(z) for z in nz)))), 3) if nz else None
        d["floor_objs"] = sorted(set(hitn))
        d["above_floor"] = round(c[2] - max(hz), 3) if hz else None
        ang = math.degrees(math.atan2(c[1], c[0] - ox)) % 360
        d["angle"] = round(ang, 2)
        tc = Vector((ox - c[0], -c[1], 0)).normalized()
        d["facing_dot"] = round(f[0] * tc.x + f[1] * tc.y, 4)
        ok = (d["edge"] >= LIM["edge"] and (d["obst"] is None or d["obst"] >= LIM["obst"]) and d["floor_hits"] == 5
              and d["floor_dz"] <= 2 * LIM["flat_dz"] and d["floor_max_slope_deg"] < LIM["slope_deg"])
        d["ok"] = ok
        per[str(i)] = d
    R["per_spawn"] = per
    R["edge_min"] = min(v["edge"] for v in per.values())
    ov = [v["obst"] for v in per.values() if v["obst"] is not None]
    R["obst_min"] = min(ov) if ov else None
    # order: angles / symmetry
    loc = {i: (FP[i][1][0] - ox, FP[i][1][1]) for i in idx}
    def cen(ids):
        return math.hypot(sum(loc[i][0] for i in ids) / len(ids), sum(loc[i][1] for i in ids) / len(ids))
    R["centroid_12"] = round(cen([1, 2]), 3)
    R["centroid_14"] = round(cen([1, 2, 3, 4]), 3)
    R["centroid_18"] = round(cen(idx), 3)
    if m.get("layout") == "ring":
        th = m["theta"]
        dev = {}
        for i in idx:
            want = (th + TAB[i - 1]) % 360
            dev[str(i)] = round(abs((per[str(i)]["angle"] - want + 180) % 360 - 180), 2)
        R["angle_dev"] = dev
        R["order_ok"] = max(dev.values()) <= LIM["ang"] + 1e-6
    else:
        R["order_ok"] = R["centroid_12"] <= LIM["sym"] and R["centroid_14"] <= LIM["sym"]
    if m.get("layout") == "cross":
        hits = []
        for o_i, i_i in m["arm_pairs"]:
            P, c, f = FP[o_i]
            n0 = (c[0] + f[0] * CAR_L / 2, c[1] + f[1] * CAR_L / 2)
            n1 = (n0[0] + f[0] * 5.0, n0[1] + f[1] * 5.0)
            Q = FP[i_i][0]
            dd = min(seg_seg(n0, n1, Q[k], Q[(k + 1) % 4]) for k in range(4))
            if _inside(n0, Q) or dd == 0.0: hits.append([o_i, i_i])
        R["nose_line_hits"] = hits
    R["all_spawns_ok"] = all(v["ok"] for v in per.values()) and R["pair_min"] >= LIM["pair"] and R["count_ok"] and R["order_ok"] and not R.get("nose_line_hits")
    # hill
    hills = [o for o in objs if o.name.startswith("MK_HILL")]
    R["hill"] = [{"name": o.name, "scale": [round(s, 4) for s in o.scale], "world_scale_x": round(o.matrix_world.to_scale().x, 4), "rot": [round(r, 4) for r in o.rotation_euler]} for o in hills]
    if m.get("hill_r") is not None:
        R["hill_ok"] = len(hills) == 1 and abs(hills[0].matrix_world.to_scale().x - LIM["hill_r"]) <= 0.01
    else:
        R["hill_ok"] = len(hills) == 0
    return R

def play_area(m, objs, ox, step=0.25):
    road = [o for o in objs if o.name.startswith("ROAD_")]
    trees = {}
    for o in road:
        o.data.calc_loop_triangles()
        mw = o.matrix_world
        from mathutils.bvhtree import BVHTree
        trees[o.name] = BVHTree.FromPolygons([mw @ v.co for v in o.data.vertices], [tuple(t.vertices) for t in o.data.loop_triangles])
    ext = m["rmax"] + 1.0
    n = int(2 * ext / step)
    cnt = 0
    c15 = math.cos(math.radians(15))
    for iy in range(n):
        y = -ext + step * (iy + 0.5)
        for ix in range(n):
            x = -ext + step * (ix + 0.5)
            h = V.cast(trees, (ox + x, y, 100.0), (0, 0, -1), 300.0)
            if not h or h[1] == "ROAD_tiers_ramps": continue
            if abs(h[3].z) >= c15: cnt += 1
    a = cnt * step * step
    return {"area": round(a, 1), "per_player": round(a / 8, 1), "ok": a / 8 >= LIM["area_pp"]}

def bounds(objs, ox, root):
    worst = 0.0
    who = None
    for o in objs + [root]:
        if o.type == "MESH":
            mw = o.matrix_world
            xs = [abs((mw @ v.co).x - ox) for v in o.data.vertices]
            d = max(xs) if xs else 0
        else:
            d = abs(o.matrix_world.translation.x - ox)
        if d > worst: worst, who = d, o.name
    return {"max_abs_dx": round(worst, 2), "obj": who, "ok": worst <= LIM["bound"]}
