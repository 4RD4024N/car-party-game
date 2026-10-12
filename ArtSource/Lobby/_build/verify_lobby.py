
import sys, json, math
sys.path.insert(0, r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Lobby\_build")
import numpy as np, bpy
from mathutils import Vector
from track_lib2 import build_trees, cast, PREFIX
import kart as K
import lobby_a as A

R = {}
meta = json.load(open(r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Lobby\Lobby.meta.json"))
road = build_trees(("ROAD_",)); sol = build_trees(("SOLID_",)); col = build_trees(("COL_",)); cs = build_trees(("SOLID_", "COL_")); allc = build_trees(("ROAD_", "SOLID_"))
R["unprefixed"] = [o.name for o in bpy.data.objects if not o.name.startswith(PREFIX)]
tris = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in bpy.data.objects if o.type == "MESH"); R["tris"] = tris
brk = [o.name for o in bpy.data.objects if o.name.startswith("BRK_")]
R["brk_count"] = len(brk); R["brk_bad_types"] = [n for n in brk if not any(n.startswith("BRK_" + a + "_") for a in A.BRK_ALLOWED)]
# ---------------- (a) mini track
tr, F = K.make_track(); N = tr.N; HW = K.W / 2
miss = 0; zerr = 0.0; hitname = {}
for i in range(0, N, 2):
    h = cast(road, (tr.x[i], tr.y[i], tr.z[i] + 3.0), (0, 0, -1), 10.0)
    if h is None or abs(h[2].z - tr.z[i]) > 0.05 or not h[1].startswith("ROAD_kart"): miss += 1
    else: zerr = max(zerr, abs(h[2].z - tr.z[i]))
R["kart_road_miss"] = miss; R["kart_z_err"] = round(zerr, 4)
R["kart_L"] = round(float(tr.L), 1); R["kart_width"] = K.W
g = np.gradient(tr.z, tr.ds); R["kart_max_grade_pct"] = round(float(np.abs(g).max() * 100), 2)
gg = np.convolve(np.concatenate([g[-9:], g, g[:9]]), np.ones(19) / 19, "valid"); cc = np.gradient(gg, tr.ds)
mask = np.abs(((tr.s - F["s_hump"] + tr.L / 2) % tr.L) - tr.L / 2) > 25
R["kart_min_vert_radius_excl_hump"] = round(float(1 / np.abs(cc[mask]).max()), 0); R["kart_hump_crest_radius"] = round(float(1 / np.abs(cc[~mask]).max()), 0)
R["kart_max_bank_deg"] = round(float(np.degrees(np.abs(tr.bank)).max()), 2)
R["kart_min_turn_radius"] = round(float(1 / np.abs(tr.kappa).max()), 1)
ops = meta["openings"]; gap_ = 8.0
def in_open(s): return any(abs(((s - o + tr.L / 2) % tr.L) - tr.L / 2) < gap_ + 1.0 for o in ops)
bgap = []
for i in range(1, N, 2):
    if in_open(i * tr.ds): continue
    for side in (1, -1):
        z0 = tr.z[i] + math.tan(tr.bank[i]) * side * (HW + 1.5) + 0.6
        h = cast(sol, (tr.x[i], tr.y[i], z0), (side * tr.nx[i], side * tr.ny[i], 0), 20.0)
        hc = cast(col, (tr.x[i], tr.y[i], z0), (side * tr.nx[i], side * tr.ny[i], 0), 20.0)
        if h is None or h[0] > HW + 3.0 or hc is None or hc[0] > HW + 3.0: bgap.append((round(i * tr.ds), side))
R["kart_barrier_gaps_n"] = len(bgap); R["kart_barrier_gaps"] = bgap[:8]
# openings width
ow = []
for o in ops:
    i = tr.idx(o); c = 0.0
    for k in range(-40, 41):
        j = tr.idx(o + k); h = cast(cs, (tr.x[j], tr.y[j], tr.z[j] + 0.6), (tr.nx[j], tr.ny[j], 0), 14.0)
        if h is None: c += tr.ds
    ow.append(round(c, 1))
R["kart_opening_widths"] = ow
# chunk joins
names = sorted(n for n in bpy.data.objects.keys() if n.startswith("ROAD_kart_"))
j_ = []
for a in range(len(names)):
    oa, ob = bpy.data.objects[names[a]], bpy.data.objects[names[(a + 1) % len(names)]]
    va = {tuple(round(c, 5) for c in v.co) for v in oa.data.vertices}; vb = {tuple(round(c, 5) for c in v.co) for v in ob.data.vertices}
    j_.append(len(va & vb))
R["kart_chunk_joins_min_shared_verts"] = min(j_); R["kart_chunks"] = len(names)
# crossing clearance
sa = meta["sa"]; ia = tr.idx(sa); 
under = cast(road, (tr.x[ia], tr.y[ia], 0.5), (0, 0, 1), 30.0)
deck_under = cast(sol, (tr.x[ia], tr.y[ia], 0.5), (0, 0, 1), 30.0)
R["bridge_deck_top_z"] = round(float(tr.z[ia]), 2); R["bridge_clearance_under"] = round(deck_under[0] + 0.5 - 0.06, 2) if deck_under else None
# bridge approach grade
R["bridge_approach_max_grade_pct"] = round(float(np.abs(g[np.abs(((tr.s - sa + tr.L / 2) % tr.L) - tr.L / 2) < 160]).max() * 100), 2)
# gates
gl = sorted([o for o in bpy.data.objects if o.name.startswith("MK_KART_GATE_")], key=lambda o: o.name)
gs = []; bad = []
for o in gl:
    p = o.matrix_world.translation; i = int(np.argmin(np.hypot(tr.x - p.x, tr.y - p.y)))
    gs.append(i * tr.ds); clr = []
    for hz in (0.5, 1.5, 3.0, 5.0):
        for sd in (1, -1):
            h = cast(cs, (p.x, p.y, p.z + hz), (sd * tr.nx[i], sd * tr.ny[i], 0), 6.0)
            if h: clr.append(h[1])
    for lt in (-6, -3, 0, 3, 6):
        h = cast(cs, (p.x + tr.nx[i] * lt, p.y + tr.ny[i] * lt, p.z), (0, 0, 1), 5.0)
        if h: clr.append(h[1])
    if clr: bad.append((o.name, clr[:2]))
R["gate_count"] = len(gl); R["gate_order_ok"] = all(gs[k] < gs[k + 1] for k in range(len(gs) - 1))
sp_ = [gs[k + 1] - gs[k] for k in range(len(gs) - 1)] + [tr.L - gs[-1]]
R["gate_spacing_min_max"] = [round(min(sp_), 1), round(max(sp_), 1)]; R["gate_bad_clear"] = bad
# landing flat after the hump
sh = F["s_hump"] + 14.0; zz = [tr.z[tr.idx(sh + d)] for d in np.arange(0, 32, 2)]
R["hump_landing_flat_range_m"] = round(float(max(zz) - min(zz)), 3)
# ---------------- (b) whole-area sweep
holes = []; n = 0
x = -154.0
while x <= 154.1:
    y = -154.0
    while y <= 154.1:
        h = cast(allc, (x, y, 80.0), (0, 0, -1), 200.0); n += 1
        if h is None: holes.append((x, y))
        y += 4.0
    x += 4.0
R["grid_samples"] = n; R["grid_holes_n"] = len(holes); R["grid_holes"] = holes[:8]
leak = 0
for t in np.arange(-154.0, 154.1, 2.0):
    for (px, py, dx, dy) in ((t, 154.2, 0, 1), (t, -154.2, 0, -1), (154.2, t, 1, 0), (-154.2, t, -1, 0)):
        for z in (0.5, 2.5):
            h = cast(cs, (px - dx * 1.0, py - dy * 1.0, z), (dx, dy, 0), 3.0)
            if h is None: leak += 1
R["boundary_leaks_n"] = leak
hc = cast(col, (0, 154.5, 5.5), (0, 0, 1), 5.0); R["boundary_col_height_ok"] = bool(col and cast(col, (0, 156.0, 6.0), (0, 0, -1), 20.0) is not None)
# ---------------- headroom (>=5 m, >=7 m under bridge)
low = 1e9; lowat = None
x = -150.0
while x <= 150.1:
    y = -150.0
    while y <= 150.1:
        h = cast(road, (x, y, 80.0), (0, 0, -1), 200.0)
        if h is not None:
            u = cast(sol, (x, y, h[2].z + 0.3), (0, 0, 1), 60.0)
            if u is not None and u[3].z < -0.3 and u[0] + 0.3 < low: low = u[0] + 0.3; lowat = (x, y, u[1])
        y += 4.0
    x += 4.0
R["headroom_min_grid"] = round(low, 2); R["headroom_min_at"] = lowat
# ---------------- (c) pool
pf = bpy.data.objects["ROAD_pool_floor"]; wz = bpy.data.objects["WATER_pool"]
R["pool_floor_z"] = round(min(v.co.z for v in pf.data.vertices), 3); R["pool_water_z"] = round(max(v.co.z for v in wz.data.vertices), 3)
xs = [v.co.x for v in pf.data.vertices]; ys = [v.co.y for v in pf.data.vertices]
R["pool_size"] = [round(max(xs) - min(xs), 1), round(max(ys) - min(ys), 1)]
R["car_roof_above_water"] = round(-1.6 + 1.5 - (-0.5), 2)
rp = bpy.data.objects["ROAD_pool_ramps"]; sl = []
for pgn in rp.data.polygons:
    nz = pgn.normal.z; sl.append(round(math.tan(math.acos(min(1.0, nz))), 3))
R["pool_ramp_slopes_sorted"] = sorted(set(sl))
def ballistic(x0, y0, z0, ang, v, dirv):
    vx, vz = v * math.cos(ang), v * math.sin(ang); t = 0.0; prev = Vector((x0, y0, z0))
    while t < 6.0:
        t += 0.01
        cur = Vector((x0 + dirv[0] * vx * t, y0 + dirv[1] * vx * t, z0 + vz * t - 4.9 * t * t))
        d = cur - prev
        if d.length > 0:
            h = cast(road, prev, d, d.length)
            if h is not None and d.dot(Vector((0, 0, -1))) > 0: return (h[2].x, h[2].y, h[2].z, h[1], t)
        prev = cur
    return None
ang_j = math.atan2(2.0, 9.4); land = ballistic(-115.0, 85.0, 2.0 + 0.05, ang_j, 25.0, (1, 0))
R["pool_jump_landing"] = [round(land[0], 1), round(land[1], 1), round(land[2], 2), land[3]] if land else None
R["pool_jump_landing_inside"] = bool(land and -115 <= land[0] <= -65 and 72.5 <= land[1] <= 97.5)
# ---------------- (d) stunt ramps at 30 m/s
for nm, lip, hh, run in (("A", (-100.0, -65.0), 0.8, 5.7), ("B", (-100.0, -77.0), 1.6, 7.5)):
    ang = math.atan2(hh, run); ld = ballistic(lip[0], lip[1], hh + 0.05, ang, 30.0, (1, 0))
    flat = None; clear = None
    if ld:
        nrm = None
        h = cast(road, (ld[0], ld[1], ld[2] + 2.0), (0, 0, -1), 5.0)
        flat = bool(h and h[3].z > 0.99)
        clear = True
        for t in np.arange(4.0, ld[0] - lip[0], 2.0):
            for dy in (-6, 0, 6):
                hh_ = cast(sol, (lip[0] + t, lip[1] + dy, 1.0), (1, 0, 0), 2.0)
                if hh_: clear = False
    R["ramp_%s_landing" % nm] = [round(ld[0], 1), round(ld[1], 1), round(ld[2], 2), ld[3], "flat" if flat else "NOT flat", "lane clear" if clear else "lane BLOCKED"] if ld else None
    # run-up and landing straight
    ru = 0.0
    while ru < 60 and cast(sol, (lip[0] - run - ru, lip[1], 1.0), (-1, 0, 0), 1.0) is None and cast(road, (lip[0] - run - ru - 1, lip[1], 20.0), (0, 0, -1), 40.0) is not None: ru += 1.0
    R["ramp_%s_runup_m" % nm] = ru
# ---------------- (e) spawns
sp = []
for k in range(1, 9):
    o = bpy.data.objects["MK_LOBBY_SPAWN_%d" % k]; p = o.matrix_world.translation
    h = cast(road, (p.x, p.y, p.z + 3), (0, 0, -1), 10.0); f = o.matrix_world.to_3x3() @ Vector((0, -1, 0))
    front = cast(cs, (p.x, p.y, p.z + 0.6), (f.x, f.y, 0), 20.0)
    near = min(math.hypot(p.x - x, p.y - y) for (_, x, y) in [(o2.name, o2.matrix_world.translation.x, o2.matrix_world.translation.y) for o2 in bpy.data.objects if o2.name.startswith("BRK_")])
    sp.append(dict(k=k, above=round(p.z - h[2].z, 3), front_free_20m=front is None, dir=[round(f.x, 2), round(f.y, 2)], nearest_brk=round(near, 1)))
R["spawns"] = sp
P8 = [bpy.data.objects["MK_LOBBY_SPAWN_%d" % k].matrix_world.translation for k in range(1, 9)]
R["spawn_min_dist"] = round(min((P8[a] - P8[b]).length for a in range(8) for b in range(a + 1, 8)), 2)
mkn = {o.name: [round(c, 2) for c in o.matrix_world.translation] for o in bpy.data.objects if o.name.startswith("MK_") and "SPAWN" not in o.name and "GATE" not in o.name}
R["markers"] = mkn
print("VJSON " + json.dumps(R, default=float))
