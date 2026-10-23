
import sys, json, math
sys.path.insert(0, r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Arenas\_build")
import bpy, numpy as np
from mathutils import Vector, kdtree
from mathutils.bvhtree import BVHTree
import verify_lib as V
import importlib, verify_sumo8 as S8
importlib.reload(S8)

META = json.load(open(r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Arenas\_build\sumo_meta.json"))
bpy.context.view_layer.update()
BASEOBJ = {1: ["ROAD_dohyo_floor"], 2: ["ROAD_hexagon_floor"], 3: ["ROAD_cross_floor"], 4: ["ROAD_donut_floor"], 5: ["ROAD_tiers_floor"], 6: ["ROAD_islands_floor", "ROAD_islands_bridges"]}
OUT = {"set": {}, "arenas": {}}
allobjs = list(bpy.data.objects)
OUT["set"]["unprefixed"] = V.unprefixed()
OUT["set"]["n_objects"] = len(allobjs)
OUT["set"]["tris_total"] = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in allobjs if o.type == "MESH")
OUT["set"]["dup_suffix_names"] = sorted([o.name for o in allobjs if "." in o.name and o.name.split(".")[-1].isdigit()])

def trees_of(objs, pref=None, names=None):
    t = {}
    for o in objs:
        if o.type != "MESH": continue
        if pref and not o.name.startswith(pref): continue
        if names is not None and o.name not in names: continue
        o.data.calc_loop_triangles()
        mw = o.matrix_world
        verts = [mw @ v.co for v in o.data.vertices]
        t[o.name] = BVHTree.FromPolygons(verts, [tuple(tr.vertices) for tr in o.data.loop_triangles])
    return t

def hull(pts):
    pts = sorted(set(pts))
    if len(pts) <= 2: return pts
    def cr(o, a, b): return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])
    lo = []
    for p in pts:
        while len(lo) >= 2 and cr(lo[-2], lo[-1], p) <= 0: lo.pop()
        lo.append(p)
    up = []
    for p in reversed(pts):
        while len(up) >= 2 and cr(up[-2], up[-1], p) <= 0: up.pop()
        up.append(p)
    return lo[:-1] + up[:-1]

def sample_poly(P, step=0.1, closed=True):
    out = []
    n = len(P)
    for i in range(n if closed else n - 1):
        a, b = P[i], P[(i + 1) % n]
        l = math.hypot(b[0] - a[0], b[1] - a[1])
        m = max(1, int(math.ceil(l / step)))
        for s in range(m):
            t = s / m
            out.append((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t))
    return out

def kd_of(pts):
    k = kdtree.KDTree(len(pts))
    for i, p in enumerate(pts): k.insert((p[0], p[1], 0), i)
    k.balance()
    return k

for m in META:
    nn, name = m["nn"], m["name"]
    rootname = "ARENA_%02d_%s" % (nn, name)
    root = bpy.data.objects[rootname]
    ox = 150.0 * (nn - 1)
    R = {}
    objs = [o for o in allobjs if o.parent == root]
    R["root_loc"] = [round(c, 4) for c in root.matrix_world.translation]
    R["root_ok"] = abs(root.matrix_world.translation.x - ox) < 1e-6 and abs(root.matrix_world.translation.y) < 1e-6 and abs(root.matrix_world.translation.z) < 1e-6
    R["n_children"] = len(objs)
    R["tris"] = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in objs if o.type == "MESH")
    R["bad_scale_rot"] = [o.name for o in objs if any(abs(s - 1) > 1e-6 for s in o.scale) and not o.name.startswith("MK_HILL")] 
    roads = [o for o in objs if o.name.startswith("ROAD_")]
    # --- ROAD checks
    zmin = min(v.co.z for o in roads for v in o.data.vertices)
    minnz = min(p.normal.z for o in roads for p in o.data.polygons)
    R["road_zmin"] = round(zmin, 4)
    R["road_min_nz"] = round(minnz, 4)
    R["max_slope_deg"] = round(math.degrees(math.acos(min(1.0, minnz))), 3)
    road_t = trees_of(objs, "ROAD_")
    # --- raster
    ext = math.ceil(m["rmax"] + 1.0)
    step = 0.5
    n = int(round(2 * ext / step))
    xs = [-ext + step * (i + 0.5) for i in range(n)]
    H = np.full((n, n), np.nan)
    for iy, y in enumerate(xs):
        for ix, x in enumerate(xs):
            h = V.cast(road_t, (ox + x, y, 300.0), (0, 0, -1), 1000.0)
            if h: H[iy, ix] = h[2].z
    play = ~np.isnan(H)
    R["play_area_raster"] = round(float(play.sum()) * step * step, 1)
    # analytic area of base layer (projected top faces)
    area = 0.0
    for bn in BASEOBJ[nn]:
        o = bpy.data.objects[bn]
        o.data.calc_loop_triangles()
        for tr in o.data.loop_triangles:
            a, b, c = [o.data.vertices[i].co for i in tr.vertices]
            area += abs((b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y)) / 2
    R["play_area_analytic"] = round(area, 1)
    # --- obstacles footprint
    obst = [o for o in objs if o.name in m["obstacles"]]
    blocked = np.zeros((n, n), bool)
    for o in obst:
        ot = trees_of([o])
        for iy, y in enumerate(xs):
            for ix, x in enumerate(xs):
                if V.cast(ot, (ox + x, y, 300.0), (0, 0, -1), 1000.0): blocked[iy, ix] = True
    free = play & ~blocked
    def opening(rc):
        k = int(math.ceil(rc / step))
        offs = [(dx, dy) for dx in range(-k, k + 1) for dy in range(-k, k + 1) if (dx * dx + dy * dy) * step * step <= rc * rc + 1e-9]
        pad = k + 1
        F = np.pad(free, pad, constant_values=False)
        er = np.ones_like(free)
        for dx, dy in offs:
            er &= F[pad + dy:pad + dy + n, pad + dx:pad + dx + n]
        E = np.pad(er, pad, constant_values=False)
        di = np.zeros_like(free)
        for dx, dy in offs:
            di |= E[pad + dy:pad + dy + n, pad + dx:pad + dx + n]
        lost = free & ~di
        seen = np.zeros_like(lost)
        comps = []
        for iy in range(n):
            for ix in range(n):
                if lost[iy, ix] and not seen[iy, ix]:
                    st = [(iy, ix)]; seen[iy, ix] = True; c = 0
                    while st:
                        y, x = st.pop(); c += 1
                        for ddy, ddx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                            yy, xx = y + ddy, x + ddx
                            if 0 <= yy < n and 0 <= xx < n and lost[yy, xx] and not seen[yy, xx]:
                                seen[yy, xx] = True; st.append((yy, xx))
                    comps.append(c * step * step)
        comps.sort(reverse=True)
        return [round(c, 1) for c in comps[:4]]
    R["narrow_lost_area_r3.0"] = opening(3.0)
    R["narrow_lost_area_r2.75"] = opening(2.75)
    # --- boundary of base layer + gaps
    ecount = {}
    for bn in BASEOBJ[nn]:
        o = bpy.data.objects[bn]
        for p in o.data.polygons:
            vs = [tuple(round(c, 3) for c in (o.matrix_world @ o.data.vertices[i].co))[:2] for i in p.vertices]
            for i in range(len(vs)):
                a, b = vs[i], vs[(i + 1) % len(vs)]
                if a == b: continue
                k = (a, b) if a < b else (b, a)
                ecount[k] = ecount.get(k, 0) + 1
    bedges = [k for k, c in ecount.items() if c == 1]
    bpts = []
    for (a, b) in bedges: bpts += sample_poly([a, b], 0.1, closed=False)
    kdb = kd_of([(p[0] - ox, p[1]) for p in bpts]) if bpts else None
    hulls = {}
    for o in obst:
        pts = [((o.matrix_world @ v.co).x - ox, (o.matrix_world @ v.co).y) for v in o.data.vertices]
        hulls[o.name] = sample_poly(hull(pts), 0.1)
    gaps = {}
    for nm, S in hulls.items():
        ge = min(kdb.find((p[0], p[1], 0))[2] for p in S)
        gaps[nm] = {"to_edge": round(ge, 3)}
        others = {}
        for nm2, S2 in hulls.items():
            if nm2 == nm: continue
            k2 = kd_of(S2)
            others[nm2] = min(k2.find((p[0], p[1], 0))[2] for p in S[::3])
        if others:
            gaps[nm]["to_nearest_obstacle"] = round(min(others.values()), 3)
    R["gaps"] = gaps
    bad = []
    for nm, g in gaps.items():
        for key, v in g.items():
            if not (v < 0.05 or v >= 5.99): bad.append((nm, key, v))
    R["gap_violations"] = bad
    # --- steps (height jumps between neighbouring playable cells)
    solid_t = trees_of(objs, "SOLID_")
    jumps_bare = 0; jumps_wall = 0
    for iy in range(n):
        for ix in range(n):
            if np.isnan(H[iy, ix]): continue
            for dy, dx in ((0, 1), (1, 0)):
                yy, xx = iy + dy, ix + dx
                if yy < n and xx < n and not np.isnan(H[yy, xx]) and abs(H[yy, xx] - H[iy, ix]) > 0.2:
                    hi = (iy, ix) if H[iy, ix] > H[yy, xx] else (yy, xx)
                    lo = (yy, xx) if hi == (iy, ix) else (iy, ix)
                    o3 = Vector((ox + xs[hi[1]], xs[hi[0]], (H[hi] + H[lo]) / 2))
                    d3 = Vector((xs[lo[1]] - xs[hi[1]], xs[lo[0]] - xs[hi[0]], 0))
                    h = V.cast(solid_t, o3, d3, 0.7)
                    if h: jumps_wall += 1
                    else: jumps_bare += 1
    R["height_jumps_at_walls"] = jumps_wall
    R["height_jumps_bare_steps"] = jumps_bare
    # --- rim height
    rimmax = 0.0
    for o in objs:
        if "_rim" in o.name:
            for v in o.data.vertices:
                z = v.co.z
                rel = z - (2.5 if z > 1.0 else 0.0)
                rimmax = max(rimmax, rel)
    R["rim_max_h"] = round(rimmax, 4)
    # --- edge obstruction
    coll = trees_of([o for o in objs if o.name.startswith(("SOLID_", "ROT_", "COL_")) and "_rim" not in o.name])
    hits = {}
    nsamp = 0
    for (a, b) in bedges:
        pts = sample_poly([a, b], 1.0, closed=False)
        dx, dy = b[0] - a[0], b[1] - a[1]
        l = math.hypot(dx, dy)
        nx, ny = -dy / l, dx / l
        for p in pts:
            p0 = (p[0] + nx * 0.3, p[1] + ny * 0.3)
            ins0 = V.cast(road_t, (p0[0], p0[1], 300.0), (0, 0, -1), 1000.0)
            if ins0: sgn = 1
            else: sgn = -1
            ox_, oy_ = nx * sgn, ny * sgn   # direction pointing INTO playable
            pin = (p[0] + ox_ * 0.3, p[1] + oy_ * 0.3)
            hz = V.cast(road_t, (pin[0], pin[1], 300.0), (0, 0, -1), 1000.0)
            if not hz: continue
            zs = hz[2].z
            nsamp += 1
            for dz in (0.5, 1.2):
                h = V.cast(coll, (pin[0], pin[1], zs + dz), (-ox_, -oy_, 0), 2.0)
                if h: hits[h[1]] = hits.get(h[1], 0) + 1
    R["edge_samples"] = nsamp
    R["edge_hits"] = hits
    # --- ROT
    rots = []
    for o in objs:
        if o.name.startswith("ROT_"):
            vs = [v.co for v in o.data.vertices]
            cx = (max(v.x for v in vs) + min(v.x for v in vs)) / 2
            cy = (max(v.y for v in vs) + min(v.y for v in vs)) / 2
            rots.append({"name": o.name, "origin_local": [round(c, 4) for c in o.location], "bbox_centre_off_axis": [round(cx, 4), round(cy, 4)],
                         "z_clear": round(min(v.z for v in vs), 3), "height": round(max(v.z for v in vs) - min(v.z for v in vs), 3),
                         "max_radius": round(max(math.hypot(v.x, v.y) for v in vs), 2)})
    R["rot"] = rots
    # --- env decor rule
    kdp = kd_of([(xs[ix], xs[iy]) for iy in range(n) for ix in range(n) if play[iy, ix]])
    top = m["top"]
    ev = {}
    for en in m["env"]:
        o = bpy.data.objects[en]
        mind = 1e9; badz = 0
        for v in o.data.vertices:
            w = o.matrix_world @ v.co
            lx, ly, lz = w.x - ox, w.y, w.z
            d = kdp.find((lx, ly, 0))[2]
            mind = min(mind, d)
            if not (lz <= -4.0 or lz >= top + 12.0): badz += 1
        ev[en] = {"min_horiz_dist": round(mind, 2), "verts_in_forbidden_height_band": badz}
    R["env"] = ev
    R["env_ok"] = all(e["min_horiz_dist"] >= 6 - 0.4 and e["verts_in_forbidden_height_band"] == 0 for e in ev.values())
    isl = {}
    for nm in m["island"]:
        o = bpy.data.objects[nm]
        mx = 0.0; zmx = -1e9; zmn = 1e9
        for v in o.data.vertices:
            w = o.matrix_world @ v.co
            mx = max(mx, kdp.find((w.x - ox, w.y, 0))[2]); zmx = max(zmx, w.z); zmn = min(zmn, w.z)
        isl[nm] = {"max_outside_footprint": round(mx, 2), "z_top": round(zmx, 3), "depth": round(-zmn, 2)}
    R["island"] = isl
    # --- clear fall column outside edges
    allt = trees_of([o for o in allobjs if o.parent == root and not o.name.startswith(("MK_",)) and o.name not in m["island"]])
    fall_hits = {}
    ns = 0
    for (a, b) in bedges:
        for p in sample_poly([a, b], 3.0, closed=False):
            dx, dy = b[0] - a[0], b[1] - a[1]
            l = math.hypot(dx, dy); nx, ny = -dy / l, dx / l
            p0 = (p[0] + nx * 0.3, p[1] + ny * 0.3)
            sgn = 1 if V.cast(road_t, (p0[0], p0[1], 300.0), (0, 0, -1), 1000.0) else -1
            for off in (-0.4, -1.5, -3.0, -5.5):   # outward is -(into)
                q = (p[0] - nx * sgn * off * -1, p[1] - ny * sgn * off * -1)
            for off in (0.5, 1.5, 3.0, 5.5):
                q = (p[0] - nx * sgn * off, p[1] - ny * sgn * off)
                if V.cast(road_t, (q[0], q[1], 300.0), (0, 0, -1), 1000.0): continue
                ns += 1
                h = V.cast(allt, (q[0], q[1], top + 3.0), (0, 0, -1), 100.0)
                if h: fall_hits[h[1]] = fall_hits.get(h[1], 0) + 1
    R["fall_column_samples"] = ns
    R["fall_column_hits"] = fall_hits
    # --- markers
    mk = {}
    for o in objs:
        if o.name.startswith("MK_"):
            w = o.matrix_world
            lx, ly, lz = w.translation.x - ox, w.translation.y, w.translation.z
            hz = V.cast(road_t, (w.translation.x, ly, 300.0), (0, 0, -1), 1000.0)
            f = w.to_3x3() @ Vector((0, -1, 0))
            t = Vector((-lx, -ly, 0))
            dot = None
            if t.length > 1e-6 and o.name.startswith("MK_SPAWN"):
                dot = round(Vector((f.x, f.y, 0)).normalized().dot(t.normalized()), 4)
            mk[o.name] = {"local": [round(lx, 3), round(ly, 3), round(lz, 3)], "surface_z": (round(hz[2].z, 3) if hz else None),
                          "above_surface": (round(lz - hz[2].z, 3) if hz else None), "scale": [round(c, 3) for c in o.scale], "facing_dot": dot}
    R["markers"] = mk
    sp = [Vector(s) for s in m["spawns"]]
    NS = len(sp)
    R["spawn_min_dist"] = round(min((sp[i] - sp[j]).length for i in range(NS) for j in range(i + 1, NS)), 2)
    # --- 8-player checks (footprint based)
    R["spawn8"] = S8.check(m, objs, ox, road_t, bedges)
    R["spawn_min_footprint_gap"] = R["spawn8"]["pair_min"]
    R["area8"] = S8.play_area(m, objs, ox)
    R["bounds"] = S8.bounds(objs, ox, root)
    # --- BRK
    brk = {}
    for o in objs:
        if o.name.startswith("BRK_"):
            vs = [v.co for v in o.data.vertices]
            brk[o.name] = {"zmin": round(min(v.z for v in vs), 3), "centre_off": [round((max(v.x for v in vs) + min(v.x for v in vs)) / 2, 3), round((max(v.y for v in vs) + min(v.y for v in vs)) / 2, 3)]}
    R["brk_count"] = len(brk)
    R["brk_origin_bad"] = [k for k, v in brk.items() if abs(v["zmin"]) > 1e-3 or abs(v["centre_off"][0]) > 0.02 or abs(v["centre_off"][1]) > 0.02]
    R["non_prefixed_in_arena"] = [o.name for o in objs if not o.name.startswith(V.PREFIXES)]
    OUT["arenas"][name] = R
OUT["summary"] = {k: {"spawns_ok": a["spawn8"]["all_spawns_ok"], "pair_min": a["spawn8"]["pair_min"], "edge_min": a["spawn8"]["edge_min"],
    "obst_min": a["spawn8"]["obst_min"], "area_pp": a["area8"]["per_player"], "area_ok": a["area8"]["ok"], "hill_ok": a["spawn8"]["hill_ok"],
    "bounds_ok": a["bounds"]["ok"], "env_ok": a["env_ok"], "gap_violations": a["gap_violations"], "tris": a["tris"]} for k, a in OUT["arenas"].items()}
json.dump(OUT, open(r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Arenas\_build\vsumo_last.json", "w"), indent=1)
print("VJSON " + json.dumps(OUT))
