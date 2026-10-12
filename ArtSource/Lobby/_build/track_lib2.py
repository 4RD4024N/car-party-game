
from track_lib import *
import track_lib as TL

PREFIX = ("ROAD_", "SOLID_", "COL_", "DECO_", "WATER_", "BRK_", "MK_")
BRK_TYPES = ("cone", "barrier", "crate", "fence", "sign", "bench", "trash", "lamp")

def rot_pts(cx, cy, ang, pts):
    ca, sa = math.cos(ang), math.sin(ang)
    return [(cx + ca * x - sa * y, cy + sa * x + ca * y) for x, y in pts]

class Builder:
    def __init__(self, tr, name, sh=1.5, colors=None):
        self.tr, self.name, self.sh = tr, name, sh
        self.objs = []
        self.c = dict(asphalt="4d4d52", asphalt2="5a5a60", line="f2f2ed", center="f5cc1a", shoulder="6ead4d", kerb1="d91f1f", kerb2="f2f2ed")
        if colors: self.c.update(colors)
        self.cnt = {}
        self.color_override = None
        self.brk = []
        self.n_gates = 0
        self.kd = kdtree.KDTree(tr.N // 4 + 1)
        for k, i in enumerate(range(0, tr.N, 4)):
            self.kd.insert((tr.x[i], tr.y[i], 0), i)
        self.kd.balance()

    # ---- geometry helpers
    def P(self, i, lat, dz=0.0):
        t = self.tr; i %= t.N
        return (t.x[i] + t.nx[i] * lat, t.y[i] + t.ny[i] * lat, t.z[i] + math.tan(t.bank[i]) * lat + dz)

    def rows(self, step=2):
        r = list(range(0, self.tr.N, step))
        return r

    def add(self, mb, name, parent=None):
        o = mb.build(name)
        self.objs.append(o.name)
        return o

    # ---- road
    def road(self, kerb_zones=(), shoulder_fn=None, chunk_m=150.0, step=2, extra_col=None):
        t = self.tr
        rows = list(range(0, t.N, step)) + [t.N]
        per = max(2, int(chunk_m / (t.ds * step)))
        k = 0; start = 0; n_ch = 0
        while start < len(rows) - 1:
            end = min(start + per, len(rows) - 1)
            mb = MB()
            for a in range(start, end):
                i, j = rows[a], rows[a + 1]
                hw_i, hw_j = t.w[i % t.N] / 2, t.w[j % t.N] / 2
                sh = self.sh
                def cols(ii, hw):
                    return [-hw - sh, -hw, -hw + 0.25, -0.1, 0.1, hw - 0.25, hw, hw + sh]
                ci, cj = cols(i, hw_i), cols(j, hw_j)
                for c in range(7):
                    col = self.col_for(a, rows[a], c, kerb_zones, shoulder_fn)
                    A = self.P(i, ci[c]); Bp = self.P(i, ci[c + 1]); C = self.P(j, cj[c + 1]); D = self.P(j, cj[c])
                    mb.face([A, Bp, C, D], col, hint=(0, 0, 1))
            n_ch += 1
            self.add(mb, "ROAD_%03d" % n_ch)
            start = end
        self.n_road = n_ch

    def col_for(self, a, i, c, kerb_zones, shoulder_fn):
        C = self.c
        s = i * self.tr.ds
        if self.color_override:
            r_ = self.color_override(s, c, a)
            if r_: return r_
        if c in (0, 6):
            side = 1 if c == 6 else -1
            for (s0, s1, sd) in kerb_zones:
                if s0 <= s < s1 and sd == side:
                    return C["kerb1"] if (a // 2) % 2 == 0 else C["kerb2"]
            if shoulder_fn:
                r = shoulder_fn(s, side)
                if r: return r
            return C["shoulder"]
        if c in (1, 5): return C["line"]
        if c == 3: return C["center"] if (a // 3) % 2 == 0 else C["asphalt"]
        return C["asphalt"] if (a // 8) % 2 == 0 else C["asphalt2"]

    # ---- walls (box strips along a side)
    def walls(self, prefix, side, lat_in, thick, height, base_drop=1.0, colors=("9e9c94", "d9c79e", "8b8f93"), ranges=None, chunk_m=150.0, step=2, hfn=None, name_fmt="%s_%03d", zfn=None):
        t = self.tr
        ranges = ranges or [(0.0, t.L)]
        n = 0
        for (sa, sb) in ranges:
            s0 = sa
            while s0 < sb - 1e-6:
                s1 = min(sb, s0 + chunk_m)
                i0, i1 = int(round(s0 / t.ds)), int(round(s1 / t.ds))
                idx = list(range(i0, i1 + 1, step))
                if idx[-1] != i1: idx.append(i1)
                mb = MB()
                for a in range(len(idx) - 1):
                    i, j = idx[a], idx[a + 1]
                    def prof(ii):
                        li = lat_in(ii) if callable(lat_in) else lat_in
                        h = hfn(ii) if hfn else height
                        zr = zfn(ii, side, li) if zfn else t.z[ii % t.N] + math.tan(t.bank[ii % t.N]) * side * li
                        return li, zr, h
                    li, zi, hi = prof(i); lj, zj, hj = prof(j)
                    A_in, B_in = self.P(i, side * li), self.P(j, side * lj)
                    A_out, B_out = self.P(i, side * (li + thick)), self.P(j, side * (lj + thick))
                    zb_i, zb_j = zi - base_drop, zj - base_drop
                    zt_i, zt_j = zi + hi, zj + hj
                    n_in = (-side * t.nx[i % t.N], -side * t.ny[i % t.N], 0)
                    f = lambda p, z: (p[0], p[1], z)
                    mb.face([f(A_in, zb_i), f(B_in, zb_j), f(B_in, zt_j), f(A_in, zt_i)], colors[0], hint=n_in)
                    mb.face([f(A_in, zt_i), f(B_in, zt_j), f(B_out, zt_j), f(A_out, zt_i)], colors[1], hint=(0, 0, 1))
                    mb.face([f(A_out, zb_i), f(B_out, zb_j), f(B_out, zt_j), f(A_out, zt_i)], colors[2], hint=(-n_in[0], -n_in[1], 0))
                n += 1
                self.add(mb, name_fmt % (prefix, n))
                s0 = s1
        return n

    # ---- markers
    def gate(self, s):
        t = self.tr; i = t.idx(s)
        x, y, z = self.P(i, 0.0)
        o = mk("MK_GATE_%02d" % self.n_gates, (x, y, z), face_dir_deg(t.tx[i], t.ty[i]))
        self.n_gates += 1
        return o

    def spawns(self, stagger=0.0):
        t = self.tr
        rows = [17.0, 26.0]
        k = 1
        for r in rows:
            for lat in (-4.5, 4.5):
                back = r + (stagger if lat > 0 else 0.0)
                i = t.idx(t.L - back)
                x, y, z = self.P(i, lat, 0.3)
                mk("MK_SPAWN_%d" % k, (x, y, z), face_dir_deg(t.tx[i], t.ty[i]))
                k += 1

    def fall_marker(self, depth=15.0):
        mk("MK_FALL_Y", (0, 0, float(self.tr.z.min()) - depth))
        mk("MK_TRACK_CENTER", (0, 0, 0))

    # ---- props
    def brk_add(self, kind, s, lat, rot_extra=0.0, n_extra=None):
        assert kind in BRK_TYPES
        t = self.tr; i = t.idx(s)
        x, y, z = self.P(i, lat)
        self.cnt[kind] = self.cnt.get(kind, 0) + 1
        nm = "BRK_%s_%02d" % (kind, self.cnt[kind])
        mb = MB()
        BRK_BUILD[kind](mb)
        o = mb.build(nm, loc=(x, y, z))
        o.rotation_euler = (0, 0, math.atan2(t.ty[i], t.tx[i]) + rot_extra)
        self.brk.append(o.name)
        self.objs.append(o.name)
        return o

    def brk_xy(self, kind, x, y, z, rot=0.0):
        self.cnt[kind] = self.cnt.get(kind, 0) + 1
        nm = "BRK_%s_%02d" % (kind, self.cnt[kind])
        mb = MB(); BRK_BUILD[kind](mb)
        o = mb.build(nm, loc=(x, y, z)); o.rotation_euler = (0, 0, rot)
        self.brk.append(o.name); self.objs.append(o.name)
        return o

def _cone(mb):
    mb.box(-0.25, 0.25, -0.25, 0.25, 0, 0.04, "1f1f24")
    r = lambda rad, z: [(rad * math.cos(a), rad * math.sin(a), z) for a in [2 * math.pi * k / 8 for k in range(8)]]
    rings = [r(0.2, 0.04), r(0.14, 0.3), r(0.11, 0.42), r(0.05, 0.7)]
    for k, col in enumerate(("f2801a", "f2f2ed", "f2801a")):
        for i in range(8):
            j = (i + 1) % 8
            mb.face([rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]], col, away=(0, 0, 0.3))
    mb.face(rings[-1], "f2801a", hint=(0, 0, 1))
def _barrier(mb):
    for k in range(4):
        mb.box(-1.2 + 0.6 * k, -1.2 + 0.6 * (k + 1), -0.25, 0.25, 0, 0.9, "d91f1f" if k % 2 == 0 else "f2f2ed")
def _crate(mb):
    mb.box(-0.5, 0.5, -0.5, 0.5, 0, 1.0, "9a5a3c", top="c66a3d")
    mb.box(-0.52, 0.52, -0.52, 0.52, 0.08, 0.2, "6e4330"); mb.box(-0.52, 0.52, -0.52, 0.52, 0.8, 0.92, "6e4330")
def _fence(mb):
    for k in range(3):
        mb.box(-1.5 + 1.5 * k - 0.06, -1.5 + 1.5 * k + 0.06, -0.06, 0.06, 0, 1.2, "734d29")
    mb.box(-1.5, 1.5, -0.03, 0.03, 0.9, 1.05, "9a5a3c"); mb.box(-1.5, 1.5, -0.03, 0.03, 0.45, 0.6, "9a5a3c")
def _sign(mb):
    mb.box(-0.05, 0.05, -0.05, 0.05, 0, 2.2, "7a7f86"); mb.box(-0.6, 0.6, -0.04, 0.04, 1.6, 2.4, "f5cc1a")
def _bench(mb):
    mb.box(-0.8, 0.8, -0.25, 0.25, 0.4, 0.5, "9a5a3c"); mb.box(-0.8, 0.8, 0.2, 0.28, 0.5, 0.9, "9a5a3c")
    mb.box(-0.7, -0.6, -0.2, 0.2, 0, 0.4, "4d4d52"); mb.box(0.6, 0.7, -0.2, 0.2, 0, 0.4, "4d4d52")
def _trash(mb):
    mb.box(-0.3, 0.3, -0.3, 0.3, 0, 0.9, "1a8c40", top="29292e")
def _lamp(mb):
    mb.box(-0.07, 0.07, -0.07, 0.07, 0, 4.5, "4d4d52"); mb.box(-0.5, 0.15, -0.12, 0.12, 4.4, 4.6, "4d4d52"); mb.box(-0.55, -0.2, -0.15, 0.15, 4.25, 4.4, "f3e3a0")
BRK_BUILD = dict(cone=_cone, barrier=_barrier, crate=_crate, fence=_fence, sign=_sign, bench=_bench, trash=_trash, lamp=_lamp)

# ------------------------------------------------------------ deco helpers
def ground_fn_factory(b, extra_depth=None, k_slope=0.1, margin=1.6, reach=70.0, far_z=None):
    t = b.tr
    kd = b.kd
    zarr = t.z; xs, ys = t.x, t.y
    zmin = float(t.z.min())
    far = far_z if far_z is not None else zmin - 25.0
    def g(x, y):
        best = None
        for (co, i, d) in kd.find_range((x, y, 0), reach):
            hw = t.w[i] / 2 + b.sh + 1.0
            z = zarr[i] - margin - k_slope * max(0.0, d - hw)
            if best is None or z < best: best = z
        if best is None: best = far
        else: best = max(best, far)
        if extra_depth: best -= extra_depth(x, y)
        return best
    return g

def pine(mb, x, y, z, h, rnd):
    r = h * 0.28
    tr_ = [(x + 0.18 * math.cos(a), y + 0.18 * math.sin(a)) for a in [2 * math.pi * k / 5 for k in range(5)]]
    for i in range(5):
        j = (i + 1) % 5
        mb.face([(tr_[i][0], tr_[i][1], z - 0.4), (tr_[j][0], tr_[j][1], z - 0.4), (tr_[j][0], tr_[j][1], z + h * 0.25), (tr_[i][0], tr_[i][1], z + h * 0.25)], "734d29", away=(x, y, z))
    cols = ("266b33", "38853d", "266b33")
    for k in range(3):
        zb = z + h * (0.15 + 0.25 * k); zt = zb + h * 0.42; rr = r * (1.0 - 0.22 * k)
        ring = [(x + rr * math.cos(a), y + rr * math.sin(a), zb) for a in [2 * math.pi * q / 6 + 0.3 * k for q in range(6)]]
        for i in range(6):
            j = (i + 1) % 6
            mb.face([ring[i], ring[j], (x, y, zt)], cols[k], away=(x, y, zb))
        mb.face(ring, "1a5c28", hint=(0, 0, -1))


def auto_gates(req, Ltot, avoid=(), lo=125.0, hi=244.0):
    def ok(s): return not any(a <= s <= b for a, b in avoid)
    def nearest_ok(s):
        if ok(s): return s
        cands = []
        for a, b in avoid:
            if a <= s <= b: cands += [a - 5.0, b + 5.0]
        return min(cands, key=lambda c: abs(c - s))
    reqs = sorted(set([nearest_ok(r) for r in req if 30 < r < Ltot - 30]))
    g = sorted(set([0.0] + reqs))
    for _ in range(80):
        pts = g + [Ltot]
        gaps = [(pts[k + 1] - pts[k], k) for k in range(len(pts) - 1)]
        big = [x for x in gaps if x[0] > hi]
        if not big: break
        gap, k = max(big)
        a, b = pts[k], pts[k + 1]
        cand = [a + d for d in np.arange(lo, hi + 0.1, 5.0) if ok(a + d) and (b - (a + d)) >= lo]
        mid = min(cand, key=lambda c: abs(c - 0.5 * (a + b))) if cand else nearest_ok(0.5 * (a + b))
        g.append(mid); g = sorted(g)
    # drop optional gates that crowd their neighbours
    for gg in list(g):
        if gg == 0.0 or gg in reqs: continue
        k = g.index(gg); prev = g[k - 1]; nxt = g[k + 1] if k + 1 < len(g) else Ltot
        if (gg - prev < lo or nxt - gg < lo) and (nxt - prev) <= hi:
            g.remove(gg)
    return [round(x, 1) for x in g]

# ------------------------------------------------------------ verification
def build_trees(prefixes):
    bpy.context.view_layer.update()
    out = {}
    for o in bpy.data.objects:
        if o.type != "MESH" or not o.name.startswith(prefixes): continue
        o.data.calc_loop_triangles()
        mw = o.matrix_world
        verts = [mw @ v.co for v in o.data.vertices]
        out[o.name] = BVHTree.FromPolygons(verts, [tuple(t.vertices) for t in o.data.loop_triangles])
    return out

def cast(trees, o, d, maxd=1000.0):
    best = None
    d = Vector(d).normalized(); o = Vector(o)
    for nm, t in trees.items():
        loc, nor, idx, dist = t.ray_cast(o, d, maxd)
        if loc is not None and (best is None or dist < best[0]): best = (dist, nm, loc, nor)
    return best

def verify(tr, b_sh=1.5, spec=None):
    spec = spec or {}
    R = {}
    road = build_trees(("ROAD_",)); col = build_trees(("COL_",)); sol = build_trees(("SOLID_",)); cs = build_trees(("COL_", "SOLID_"))
    N = tr.N
    # unprefixed / counts
    R["unprefixed"] = [o.name for o in bpy.data.objects if not o.name.startswith(PREFIX)]
    per, total = L.stats(); R["tris"] = total
    brk = [o.name for o in bpy.data.objects if o.name.startswith("BRK_")]
    R["brk_count"] = len(brk)
    R["brk_bad_names"] = [n for n in brk if n.split("_")[1] not in BRK_TYPES]
    # 1 road under centreline + edges
    miss, zerr, wmiss = [], 0.0, []
    zs = []
    for i in range(0, N, 2):
        for lat in (0.0, -(tr.w[i] / 2 - 0.05), tr.w[i] / 2 - 0.05):
            x = tr.x[i] + tr.nx[i] * lat; y = tr.y[i] + tr.ny[i] * lat
            ze = tr.z[i] + math.tan(tr.bank[i]) * lat
            h = cast(road, (x, y, ze + 3.0), (0, 0, -1), 10.0)
            if h is None or abs(h[2].z - ze) > 0.05:
                (miss if lat == 0 else wmiss).append(round(i * tr.ds))
            else:
                zerr = max(zerr, abs(h[2].z - ze))
                if lat == 0: zs.append(h[2].z)
    R["road_miss_center"] = miss[:10]; R["road_miss_center_n"] = len(miss); R["road_miss_edge_n"] = len(wmiss); R["road_miss_edge"] = wmiss[:10]
    R["road_z_err_max"] = round(zerr, 4)
    R["width_min"] = round(float(tr.w.min()), 2); R["width_max"] = round(float(tr.w.max()), 2)
    zs = np.array(zs); g = np.gradient(zs, 2.0)
    gs = np.convolve(np.concatenate([g[-5:], g, g[:5]]), np.ones(11) / 11, "valid")
    c = np.gradient(gs, 2.0)
    R["max_grade_pct"] = round(float(np.abs(g).max() * 100), 2)
    R["max_grade_pct_smoothed10m"] = round(float(np.abs(gs).max() * 100), 2)
    R["min_vertical_radius"] = round(float(1.0 / max(np.abs(c).max(), 1e-9)), 0)
    R["z_range"] = [round(float(zs.min()), 2), round(float(zs.max()), 2)]
    R["max_bank_deg"] = round(float(np.degrees(np.abs(tr.bank)).max()), 2)
    R["min_turn_radius"] = round(float(1.0 / np.abs(tr.kappa).max()), 1)
    # 4 chunk joins
    names = sorted(n for n in bpy.data.objects.keys() if n.startswith("ROAD_") and n[5:].isdigit())
    joins = []
    for a in range(len(names)):
        oa, ob = bpy.data.objects[names[a]], bpy.data.objects[names[(a + 1) % len(names)]]
        va = {tuple(round(c, 5) for c in (oa.matrix_world @ v.co)) for v in oa.data.vertices}
        vb = {tuple(round(c, 5) for c in (ob.matrix_world @ v.co)) for v in ob.data.vertices}
        joins.append(len(va & vb))
    R["road_chunks"] = len(names); R["road_joins_shared_verts_min"] = min(joins)
    # 5 walls both sides
    wf = {"COL": [], "COLorSOLID": []}
    for i in range(1, N, 2):
        for side in (1, -1):
            o = (tr.x[i], tr.y[i], tr.z[i] + math.tan(tr.bank[i]) * side * (tr.w[i] / 2 + b_sh) + 1.2)
            d = (side * tr.nx[i], side * tr.ny[i], 0)
            hc = cast(col, o, d, 75.0)
            lim = tr.w[i] / 2 + b_sh + 2.5 + (spec['ro'][side][i] if spec.get('ro') else 0.0)
            if hc is None or hc[0] > lim + 0.01 or hc[0] < tr.w[i] / 2: wf["COL"].append((round(i * tr.ds), side, None if hc is None else (round(hc[0], 2), hc[1])))
    R["col_wall_gaps_n"] = len(wf["COL"]); R["col_wall_gaps"] = wf["COL"][:12]
    # 6 shortcuts: compare nearby non-adjacent centreline points
    kd = kdtree.KDTree(N // 4 + 1)
    for k, i in enumerate(range(0, N, 4)): kd.insert((tr.x[i], tr.y[i], 0), i)
    kd.balance()
    sc = []; npair = 0
    for i in range(0, N, 8):
        for (co, j, dd) in kd.find_range((tr.x[i], tr.y[i], 0), 90.0):
            sd = abs(j - i) * tr.ds; sd = min(sd, tr.L - sd)
            if sd < 120 or dd < 8: continue
            npair += 1
            o = (tr.x[i], tr.y[i], tr.z[i] + 1.2)
            d = (tr.x[j] - tr.x[i], tr.y[j] - tr.y[i], 0)
            h = cast(cs, o, d, dd)
            if h is None: sc.append((round(i * tr.ds), round(j * tr.ds), round(dd)))
    R["shortcut_pairs_checked"] = npair; R["shortcut_open_n"] = len(sc); R["shortcut_open"] = sc[:10]
    # 7 headroom
    head = 1e9; headfail = []; tmin = 1e9
    tun = spec.get("tunnel")
    for i in range(0, N, 2):
        for lat in (-(tr.w[i] / 2 - 1.0), 0.0, tr.w[i] / 2 - 1.0):
            x = tr.x[i] + tr.nx[i] * lat; y = tr.y[i] + tr.ny[i] * lat; z = tr.z[i] + math.tan(tr.bank[i]) * lat + 0.3
            h = cast(sol, (x, y, z), (0, 0, 1), 40.0)
            if h:
                cl = h[0] + 0.3
                head = min(head, cl)
                if cl < 6.0: headfail.append(round(i * tr.ds))
                if tun and tun[0] <= i * tr.ds <= tun[1]: tmin = min(tmin, cl)
    R["headroom_min"] = round(head, 2) if head < 1e8 else None; R["headroom_fail_n"] = len(headfail); R["tunnel_ceiling_min"] = round(tmin, 2) if tmin < 1e8 else None
    # 8 gates
    gates = sorted([o for o in bpy.data.objects if o.name.startswith("MK_GATE_")], key=lambda o: o.name)
    gs_ = []; gerr = []
    for o in gates:
        p = o.matrix_world.translation
        i = int(np.argmin(np.hypot(tr.x - p.x, tr.y - p.y)))
        lat = (p.x - tr.x[i]) * tr.nx[i] + (p.y - tr.y[i]) * tr.ny[i]
        f = o.matrix_world.to_3x3() @ Vector((0, -1, 0))
        dot = f.x * tr.tx[i] + f.y * tr.ty[i]
        clr = []
        for hz in (0.5, 1.5, 3.0, 5.0):
            for sd_ in (1, -1):
                h = cast(cs, (p.x, p.y, p.z + hz), (sd_ * tr.nx[i], sd_ * tr.ny[i], 0), 7.0)
                if h: clr.append(("side", hz, sd_, h[1]))
        for lt in (-7, -3.5, 0, 3.5, 7):
            h = cast(cs, (p.x + tr.nx[i] * lt, p.y + tr.ny[i] * lt, p.z), (0, 0, 1), 5.0)
            if h: clr.append(("up", lt, h[1]))
        gs_.append(dict(name=o.name, s=round(i * tr.ds, 1), lat=round(lat, 3), dz=round(p.z - tr.z[i], 3), dir_dot=round(dot, 4), clear_hits=clr))
    R["gates"] = gs_
    ss = [g["s"] for g in gs_]
    R["gate_count"] = len(gs_)
    R["gate_order_ok"] = all(ss[k] < ss[k + 1] for k in range(len(ss) - 1)) and ss[0] < 5
    sp = [ss[k + 1] - ss[k] for k in range(len(ss) - 1)] + [tr.L - ss[-1] + ss[0]]
    R["gate_spacing_min_max"] = [round(min(sp), 1), round(max(sp), 1)]
    R["gate_bad_clear"] = [g["name"] for g in gs_ if g["clear_hits"] or abs(g["lat"]) > 0.3 or g["dir_dot"] < 0.99]
    # 9 spawns
    spw = []
    for k in range(1, 5):
        o = bpy.data.objects["MK_SPAWN_%d" % k]; p = o.matrix_world.translation
        h = cast(road, (p.x, p.y, p.z + 3), (0, 0, -1), 10.0)
        i = int(np.argmin(np.hypot(tr.x - p.x, tr.y - p.y)))
        lat = (p.x - tr.x[i]) * tr.nx[i] + (p.y - tr.y[i]) * tr.ny[i]
        f = o.matrix_world.to_3x3() @ Vector((0, -1, 0))
        back = (tr.L - i * tr.ds) % tr.L
        spw.append(dict(k=k, above=round(p.z - h[2].z, 3) if h else None, lat=round(lat, 2), back=round(back, 1), dot=round(f.x * tr.tx[i] + f.y * tr.ty[i], 4)))
    R["spawns"] = spw
    P4 = [bpy.data.objects["MK_SPAWN_%d" % k].matrix_world.translation for k in range(1, 5)]
    R["spawn_min_dist"] = round(min((P4[a] - P4[c]).length for a in range(4) for c in range(a + 1, 4)), 2)
    # 10 markers
    fy = bpy.data.objects["MK_FALL_Y"].matrix_world.translation.z
    R["fall_y"] = round(fy, 2); R["fall_y_expected"] = round(float(zs.min()) - 15, 2)
    R["track_center"] = [round(c, 3) for c in bpy.data.objects["MK_TRACK_CENTER"].matrix_world.translation]
    R["start_z"] = round(float(zs[0]), 3)
    # 11 start straight (flat & straight around s = 0)
    flat = 0.0
    for sgn in (1, -1):
        d = 0.0
        while d < 800:
            i = tr.idx(sgn * d)
            if abs(tr.kappa[i]) > 0.0012 or abs(tr.z[i] - tr.z[0]) > 0.15: break
            d += 2.0
        flat += d
    R["start_flat_straight_len"] = flat
    R["self_min_dist"] = round(tr.self_distance(150, 4)[0], 1)
    # 12 brk not on racing line
    onl = []
    for o in bpy.data.objects:
        if o.name.startswith("BRK_"):
            p = o.matrix_world.translation
            i = int(np.argmin(np.hypot(tr.x - p.x, tr.y - p.y)))
            lat = (p.x - tr.x[i]) * tr.nx[i] + (p.y - tr.y[i]) * tr.ny[i]
            if abs(lat) < 5.0 and np.hypot(tr.x[i] - p.x, tr.y[i] - p.y) < 20: onl.append((o.name, round(lat, 1)))
    R["brk_near_centre"] = onl
    return R


def render_views(views, res=(1600, 900), labels=None, label_z=300.0, world=(0.62, 0.78, 0.95)):
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_WORKBENCH"
    sc.render.image_settings.file_format = "PNG"
    sh = sc.display.shading
    sh.light = "STUDIO"; sh.color_type = "TEXTURE"; sh.show_cavity = False; sh.show_shadows = False; sh.show_object_outline = False
    w = bpy.data.worlds.new("W"); w.color = world; sc.world = w
    for o in bpy.data.objects:
        if o.name.startswith(("COL_", "MK_")): o.hide_render = True
    mat = bpy.data.materials.new("LBL"); mat.diffuse_color = (1, 0.05, 0.05, 1)
    for v in views:
        sc.render.resolution_x, sc.render.resolution_y = v.get("res", res)
        cd = bpy.data.cameras.new("cam"); cam = bpy.data.objects.new("_cam_tmp", cd); sc.collection.objects.link(cam)
        cam.location = v["loc"]
        if v.get("ortho"):
            cd.type = "ORTHO"; cd.ortho_scale = v["ortho"]; cam.rotation_euler = (0, 0, math.radians(v.get("rotz", 0)))
        else:
            cd.lens = v.get("lens", 24)
            d = Vector(v["target"]) - Vector(v["loc"])
            cam.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
        cd.clip_start = 0.1; cd.clip_end = 5000
        sc.camera = cam; sc.render.filepath = v["out"]
        hidden = []
        for o in bpy.data.objects:
            if any(sub in o.name for sub in v.get("hide_sub", [])):
                hidden.append(o); o.hide_render = True
        texts = []
        if v.get("labels") and labels:
            for (txt, x, y, z) in labels:
                cu = bpy.data.curves.new("t", "FONT"); cu.body = txt; cu.size = v.get("label_size", 24.0); cu.align_x = "CENTER"; cu.align_y = "CENTER"
                ob = bpy.data.objects.new("_lbl", cu); ob.data.materials.append(mat); sc.collection.objects.link(ob)
                ob.location = (x, y, z + label_z); texts.append(ob)
        bpy.ops.render.render(write_still=True)
        for ob in texts: bpy.data.objects.remove(ob)
        for o in hidden: o.hide_render = False
        bpy.data.objects.remove(cam)


def auto_apex(tr, kmin, sep=130.0, smooth=1):
    k = np.abs(tr.kappa)
    idx = [i for i in range(1, tr.N - 1) if k[i] >= kmin and k[i] >= k[i - 1] and k[i] >= k[i + 1]]
    idx.sort(key=lambda i: -k[i])
    chosen = []
    for i in idx:
        s = i * tr.ds
        if all(min(abs(s - c), tr.L - abs(s - c)) >= sep for c in chosen): chosen.append(s)
    return sorted(chosen)
