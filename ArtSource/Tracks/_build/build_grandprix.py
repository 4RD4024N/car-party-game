
import sys, json, os
sys.path.insert(0, r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Tracks\_build")
from track_lib2 import *
from sumo_lib import obox, person, cloud, circle, ringz, loft_out
import gp_pts as G
from gp_pts import gp_pts, arcpts

OUT_BLEND = os.environ.get("GP_OUT_BLEND") or r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Tracks\GrandPrix.blend"  # GP_OUT_BLEND: build to a scratch path
SH = 1.5

ZE = 0.031   # plane separation used for z-fighting fixes (>= the 3 cm the ZFix pass targeted)
DZ = 0.0306  # start-line decal height above the asphalt
GATES_SHIPPED = (0.0, 203.0, 406.0, 610.1, 769.1, 928.1, 1168.1, 1327.9, 1487.7, 1694.2, 1934.2, 2174.2, 2340.2, 2506.3, 2746.3, 2986.3)

def gp_cloud(mb, rnd, cx, cy, cz, s, cols):
    """sumo_lib.cloud with the puffs' bottoms staggered (they all sat on cz -> coplanar overlapping undersides)"""
    for k in range(rnd.randint(3, 5)):
        dx, dy = rnd.uniform(-s, s), rnd.uniform(-s, s)
        w, h, d = s * rnd.uniform(0.7, 1.3), s * rnd.uniform(0.25, 0.4), s * rnd.uniform(0.5, 0.9)
        mb.box(cx + dx - w / 2, cx + dx + w / 2, cy + dy - d / 2, cy + dy + d / 2, cz - ZE * k, cz + h, cols[k % len(cols)])

class _Rec:
    """records MB.face calls so a piece can be checked against its neighbours before it is emitted"""
    def __init__(self): self.f = []
    def face(self, pts, color, **kw): self.f.append(([tuple(map(float, q)) for q in pts], color, kw))

class Stagger:
    """Places pieces (trees, boards) with a vertical offset chosen from 0, ZE, 2*ZE ... so that none of their
    faces is coplanar (within PLANE_TOL) with a face of an overlapping, already placed piece."""
    PLANE_TOL = 0.025
    def __init__(self, cell=8.0): self.cell = cell; self.grid = {}
    @staticmethod
    def _planes(faces):
        out = []
        for pts, _, _ in faces:
            P = np.array(pts); n = np.cross(P[1] - P[0], P[2] - P[0]); L_ = np.linalg.norm(n)
            if L_ < 1e-9: continue
            n = n / L_; out.append((n, float(n @ P[0])))
        return out
    def place(self, mb, rec, cx, cy, R, first=0, tries=6):
        base = self._planes(rec.f)
        c0, c1 = int(math.floor(cx / self.cell)), int(math.floor(cy / self.cell)); rr = int(math.ceil(2 * R / self.cell)) + 1
        near = []
        for gx in range(c0 - rr, c0 + rr + 1):
            for gy in range(c1 - rr, c1 + rr + 1):
                for (ox, oy, oR, opl) in self.grid.get((gx, gy), ()):
                    if math.hypot(ox - cx, oy - cy) < R + oR: near += opl
        pick = first
        for t in range(tries):
            k = (first + t) % tries; e = ZE * k
            bad = False
            for (n, d) in base:
                d2 = d + n[2] * e
                for (m, dm) in near:
                    dot = float(n @ m)
                    if abs(dot) > 0.995 and abs(d2 - math.copysign(1.0, dot) * dm) < self.PLANE_TOL:
                        bad = True; break
                if bad: break
            if not bad: pick = k; break
        e = ZE * pick
        for pts, col, kw in rec.f:
            mb.face([(q[0], q[1], q[2] + e) for q in pts], col, **kw)
        self.grid.setdefault((c0, c1), []).append((cx, cy, R, [(n, d + n[2] * e) for (n, d) in base]))
        return e

def S_of(tr, x, y):
    return float(tr.s[int(np.argmin(np.hypot(tr.x - x, tr.y - y)))])

def smoothstep(a):
    a = np.clip(a, 0, 1); return a * a * (3 - 2 * a)

def make_track():
    pts = gp_pts()
    t0 = TrackXY(pts, [(0, 0)], [(0, 18)])
    S = lambda x, y: S_of(t0, x, y); L_ = t0.L; f = lambda x, y: S(x, y) / L_
    TOP, R1 = G.TOP, G.T1_R
    ap = {}
    ap["t1"] = (G.T1_CX + R1, TOP - R1)
    ap["chic1"] = (G.T1_CX - 125, G.RET_Y - 17); ap["chic2"] = (G.T1_CX - 160, G.RET_Y - 19)
    ap["chicm"] = (G.T1_CX - 142.5, G.RET_Y - 18)
    ap["left"] = (G.LL_CX - G.LL_R, G.RET_Y - G.LL_R)
    ap["s1"] = (G.BACK_X1 + G.S_R * math.cos(math.radians(45)), G.BACK_Y - G.S_R + G.S_R * math.sin(math.radians(45)))
    ap["s2"] = (G.BACK_X1 + 2 * G.S_R + G.S_R * math.cos(math.radians(225)), G.BACK_Y - G.S_R + G.S_R * math.sin(math.radians(225)))
    ex, ey = G.BACK_X1 + 2 * G.S_R, G.BACK_Y - 2 * G.S_R
    ap["oval"] = (ex + 25 + G.OV_R, ey - G.OV_R)
    by = ey - 2 * G.OV_R
    ap["corner"] = (G.NORTH_X + G.FIN_R - G.FIN_R * math.cos(math.radians(45)), by + G.FIN_R - G.FIN_R * math.sin(math.radians(45)))
    ap["final"] = (G.NORTH_X + G.FIN_R - G.FIN_R * math.cos(math.radians(45)), TOP - G.FIN_R + G.FIN_R * math.sin(math.radians(45)))
    sp = {k: S(*v) for k, v in ap.items()}
    z_ctrl = [(0, 0), (f(*ap["t1"]), 0), (f(*ap["chicm"]), 1.5), (f(*ap["left"]), 3.5), (f(G.LL_CX + 90, G.BACK_Y), 4.5), (f(G.BACK_X1, G.BACK_Y), 9.0), (f(*ap["oval"]), 10.0),
              (f(G.BACK_X1 - 100, by), 7.5), (f(-50, by), 4.0), (f(G.NORTH_X, by + 150), 1.0), (f(G.NORTH_X, TOP - 80), 0.0)]
    z_ctrl.sort()
    w_ctrl = [(0, 22), (f(G.T1_CX - 20, TOP) , 22), (f(G.T1_CX + 20, TOP - 4), 18), (f(G.NORTH_X, TOP - 130), 18), (f(G.NORTH_X + G.FIN_R + 20, TOP), 22)]
    w_ctrl.sort()
    bz = [(sp["left"] / L_ - 0.045, sp["left"] / L_ + 0.045, 560.0), (sp["oval"] / L_ - 0.08, sp["oval"] / L_ + 0.08, 780.0)]
    tr = TrackXY(pts, z_ctrl, w_ctrl, bank_max=10.0, bank_gain=0.0, bank_zones=bz, zsig=60.0, wsig=18.0)
    return tr, dict(ap=ap, sp=sp, by=by)

def runoff_arrays(tr, F):
    sp = F["sp"]; N = tr.N
    zones = [("t1", +1, 28, 130, "gravel"), ("left", -1, 22, 110, "asphalt"), ("s1", +1, 14, 55, "asphalt"), ("s2", -1, 14, 55, "asphalt"),
             ("oval", +1, 20, 150, "asphalt"), ("corner", +1, 20, 70, "gravel"), ("final", +1, 18, 60, "gravel")]
    ro = {1: np.zeros(N), -1: np.zeros(N)}
    kind = {1: [None] * N, -1: [None] * N}
    s = tr.s
    for (k, side, wd, half, kd) in zones:
        d = np.abs(s - sp[k]); d = np.minimum(d, tr.L - d)
        prof = wd * smoothstep((half - d) / (half * 0.45))
        for i in np.nonzero(prof > ro[side])[0]:
            kind[side][i] = kd
        ro[side] = np.maximum(ro[side], prof)
    return ro, kind

def build():
    tr, F = make_track(); sp = F["sp"]; L_ = tr.L
    L.new_scene()
    b = Builder(tr, "GrandPrix", sh=SH, colors=dict(asphalt="4d4d52", asphalt2="55555b", shoulder="6f7f95", line="f2f2ed", center="4d4d52"))
    ro, kind = runoff_arrays(tr, F)
    hw = lambda i: tr.w[i % tr.N] / 2
    kz = []
    for k in ("t1", "chic1", "chic2", "left", "s1", "s2", "oval", "corner", "final"):
        for side in (-1, 1):
            kz.append((sp[k] - 45, sp[k] + 45, side))
    b.road(kerb_zones=kz)
    def zedge(i, side, li):
        i %= tr.N
        e0 = hw(i) + SH
        return tr.z[i] + math.tan(tr.bank[i]) * side * min(li, e0) - 0.03 * max(0.0, li - e0)
    # --- run-off areas (drivable ROAD_, plane continues the shoulder edge and falls 3 %)
    nro = 0
    for side, nm in ((1, "L"), (-1, "R")):
        i = 0; step = 2
        rows = list(range(0, tr.N, step))
        runs = []; cur = []
        for r in rows:
            if ro[side][r] > 0.8: cur.append(r)
            else:
                if len(cur) > 1: runs.append(cur)
                cur = []
        if len(cur) > 1: runs.append(cur)
        for run in runs:
            mb = MB()
            for a in range(len(run) - 1):
                i, j = run[a], run[a + 1]
                def lat_pts(ii):
                    e0 = hw(ii) + SH
                    w_ = ro[side][ii]
                    cuts = [0.0, min(7.0, w_), w_] if w_ > 7.5 else [0.0, w_]
                    return [(e0 + c, zedge(ii, side, e0 + c)) for c in cuts]
                pi, pj = lat_pts(i), lat_pts(j)
                for q in range(min(len(pi), len(pj)) - 1):
                    def P3(ii, lt, z): 
                        return (tr.x[ii % tr.N] + tr.nx[ii % tr.N] * side * lt, tr.y[ii % tr.N] + tr.ny[ii % tr.N] * side * lt, z)
                    col = ("6f7f95" if (kind[side][i] == "asphalt" or q == 0) else "d8c68a")
                    if kind[side][i] == "asphalt" and q == 0 and (a // 4) % 2: col = "a6402f"
                    mb.face([P3(i, pi[q][0], pi[q][1]), P3(i, pi[q + 1][0], pi[q + 1][1]), P3(j, pj[q + 1][0], pj[q + 1][1]), P3(j, pj[q][0], pj[q][1])], col, hint=(0, 0, 1))
            nro += 1
            b.add(mb, "ROAD_runoff_%s_%02d" % (nm, nro))
    # --- walls: COL (invisible) + visible concrete, at the outer edge of shoulder/run-off
    lat_fn = lambda side: (lambda i: hw(i) + SH + 0.3 + ro[side][i % tr.N])
    for side, nm in ((1, "COL_L"), (-1, "COL_R")):
        b.walls(nm, side, lat_fn(side), 0.5, 3.0, base_drop=3.0, colors=("2f4468",) * 3, zfn=zedge)
    for side, nm in ((1, "SOLID_wall_L"), (-1, "SOLID_wall_R")):
        b.walls(nm, side, lat_fn(side), 0.5, 1.3, base_drop=0.4, colors=("d9d9d3", "eae6dc", "9e9c94"), zfn=zedge)
    # --- pit lane (left side of the main straight): wall already exists; lane is a separate walled strip
    pit_a, pit_b = L_ - 100.0, 200.0
    seq = [(pit_a, L_), (0.0, pit_b)]
    mbp = MB(); k = 0
    P0 = lambda i, lat: b.P(i, lat)
    pl0, pl1 = None, None
    for (sa, sb) in seq:
        i0, i1 = int(sa / tr.ds), int(sb / tr.ds)
        for i in range(i0, i1, 2):
            j = min(i + 2, i1)
            e0 = hw(i) + SH + 1.6; e1 = e0 + 11.0
            e0j = hw(j) + SH + 1.6; e1j = e0j + 11.0
            col = "5a5a60" if (i // 10) % 2 == 0 else "55555b"
            mbp.face([b.P(i, e0), b.P(i, e1), b.P(j, e1j), b.P(j, e0j)], col, hint=(0, 0, 1))
    b.add(mbp, "ROAD_pit_01")
    for (sa, sb) in seq:
        b.walls("COL_pit_%s" % ("a" if sa > 100 else "b"), 1, lambda i: hw(i) + SH + 1.6 + 11.0 + 0.3, 0.5, 3.0, base_drop=2.0, colors=("2f4468",) * 3, ranges=[(sa, sb)], name_fmt="%s_%02d")
        b.walls("SOLID_pitgarage_%s" % ("a" if sa > 100 else "b"), 1, lambda i: hw(i) + SH + 1.6 + 11.0 + 0.3, 0.5, 2.6, base_drop=0.4, colors=("d9d9d3", "f2f2ed", "9e9c94"), ranges=[(sa, sb)], name_fmt="%s_%02d")
    # pit lane end caps (COL)
    for ss in (pit_a, pit_b):
        i = tr.idx(ss); mbc = MB()
        e0 = hw(i) + SH + 1.2; e1 = hw(i) + SH + 1.6 + 11.0 + 0.4
        sgn = -1 if ss == pit_a else 1
        p = [b.P(i, e0), b.P(i, e1)]
        for h_ in (-1.0,):
            mbc.face([(p[0][0], p[0][1], p[0][2] - 2), (p[1][0], p[1][1], p[1][2] - 2), (p[1][0], p[1][1], p[1][2] + 3), (p[0][0], p[0][1], p[0][2] + 3)], "2f4468", hint=(sgn * tr.tx[i], sgn * tr.ty[i], 0))
        b.add(mbc, "COL_pit_cap_%d" % (1 if ss == pit_a else 2))
    # --- start portal (beam 8 m above the road, columns outside the walls)
    mb = MB(); i0 = tr.idx(0.0); ang = math.atan2(tr.ty[i0], tr.tx[i0])
    for side in (-1, 1):
        x, y, z = b.P(i0, side * 17.0)
        obox(mb, x, y, ang, 0.9, 0.9, z - 0.5, z + 11.0, "d91f1f")
    xs_, ys_, zs_ = b.P(i0, 0.0)
    obox(mb, xs_, ys_, ang, 1.2, 18.5, zs_ + 8.0, zs_ + 10.6, "f2f2ed", top="d91f1f")
    obox(mb, xs_, ys_, ang, 1.3, 18.6, zs_ + 8.0 - ZE, zs_ + 8.4 - ZE, "1f1f24")  # band bottom off the beam bottom plane
    b.add(mb, "SOLID_portal")
    # --- start line + grid boxes
    mb = MB()
    for lane in range(-11, 11):
        for rk in range(2):
            col = "f2f2ed" if (lane + rk) % 2 == 0 else "1f1f24"
            i = tr.idx(rk * 1.0); j = tr.idx(rk * 1.0 + 1.0)
            mb.face([b.P(i, lane * 1.0, DZ), b.P(i, lane + 1.0, DZ), b.P(j, lane + 1.0, DZ), b.P(j, lane * 1.0, DZ)], col, hint=(0, 0, 1))
    for k in range(4):
        sb = L_ - 17.0 - 9.0 * (k // 2) - (4.0 if (k % 2) else 0.0)
        lat = 4.5 if k % 2 else -4.5
        i = tr.idx(sb); j = tr.idx(sb + 5.5)
        for off in (-1.4, 1.4):
            mb.face([b.P(i, lat + off - 0.06, DZ), b.P(i, lat + off + 0.06, DZ), b.P(j, lat + off + 0.06, DZ), b.P(j, lat + off - 0.06, DZ)], "f2f2ed", hint=(0, 0, 1))
    b.add(mb, "DECO_startline")
    # --- pit building, grandstands, ads, lights, towers
    rnd = random.Random(4); mb = MB(); ang_at = lambda i: math.atan2(tr.ty[i], tr.tx[i])
    n = 0
    for sc_ in np.arange(-150.0, 190.0, 24.0):
        i = tr.idx(sc_ + 12.0); x, y, z = b.P(i, hw(i) + SH + 1.6 + 11.0 + 14.0)
        e = ZE * (n % 2)  # odd buildings: roof 3 cm higher, floor 3 cm lower -> no shared plane with the neighbour
        obox(mb, x, y, ang_at(i), 12.0, 7.0, z - 0.2 - e, z + 9.0 + e, "eae6dc", top="9e9c94")
        for d in (-6.0, 0.0, 6.0):
            xx, yy, zz = b.P(i + int(d), hw(i) + SH + 1.6 + 11.0 + 7.0 - 0.1)
            obox(mb, xx, yy, ang_at(i), 2.2, 0.12, zz, zz + 3.6, ["d91f1f", "1f47b8", "f5cc1a"][n % 3])
        n += 1
    b.add(mb, "DECO_pit_building")
    mb = MB(); mbc = MB()
    for k in range(5):
        for sc_ in np.arange(-130.0, 270.0, 16.0):
            i = tr.idx(sc_); lat = -(hw(i) + SH + 24.0 + 3.2 * k)
            x, y, z = b.P(i, lat)
            obox(mb, x, y, ang_at(i), 8.0, 1.6, z - 0.3, z + 1.5 + 1.3 * k, "8b8f93", top="d9d9d3")
            for q in range(-6, 7):
                u = q * 1.25
                px_, py_ = x + math.cos(ang_at(i)) * u, y + math.sin(ang_at(i)) * u
                person(mbc, rnd, px_, py_, z + 1.5 + 1.3 * k, ["d91f1f", "f2f2ed", "f5cc1a", "1f47b8", "1a8c40"], ["f6c9a8", "c66a3d", "9a5a3c"])
    b.add(mb, "DECO_grandstand"); b.add(mbc, "DECO_crowd")
    mb = MB()
    stg_ads = Stagger(cell=12.0)
    ADS = ["f5cc1a", "1f66d9", "f2801a", "f2f2ed", "1a8c40", "d91f1f", "5a4a7a"]
    for side in (1, -1):
        for sc_ in np.arange(0.0, L_ - 20, 12.0):
            i = tr.idx(sc_ + 6.0)
            if side == 1 and (sc_ > pit_a - 20 or sc_ < pit_b + 20) and False: continue
            lat = hw(i) + SH + 0.3 + ro[side][i] + 0.25
            x, y, z = b.P(i, side * lat); z = zedge(i, side, lat)
            rec = _Rec(); obox(rec, x, y, ang_at(i), 5.5, 0.1, z + 1.3, z + 2.3, ADS[int(sc_ / 12) % 7])
            stg_ads.place(mb, rec, x, y, 5.6, first=0, tries=3)  # neighbours overlap on bends -> board heights differ by >= 3 cm
    b.add(mb, "DECO_ads")
    mb = MB()
    for sc_ in np.arange(0.0, L_, 90.0):
        for side in (1, -1):
            i = tr.idx(sc_); lat = hw(i) + SH + 0.3 + ro[side][i] + 7.0
            if side == 1 and (sc_ > pit_a - 30 or sc_ < pit_b + 30): lat += 40.0
            x, y, z = b.P(i, side * lat); z = zedge(i, side, lat)
            obox(mb, x, y, 0, 0.25, 0.25, z, z + 16.0, "7a7f86")
            obox(mb, x, y, ang_at(i), 0.6, 2.4, z + 16.0, z + 17.0, "f3e3a0")
    b.add(mb, "DECO_lights")
    mb = MB()
    for k in ("t1", "left", "oval", "corner"):
        i = tr.idx(sp[k]); side = -1 if tr.kappa[i] > 0 else 1
        lat = hw(i) + SH + 0.3 + ro[side][i] + 10.0
        x, y, z = b.P(i, side * lat); z = zedge(i, side, lat)
        obox(mb, x, y, 0, 1.6, 1.6, z, z + 18.0, "4d4d52"); obox(mb, x, y, 0, 3.0, 3.0, z + 18.0, z + 22.0, "9e9c94", top="1f1f24")
    b.add(mb, "DECO_towers")
    # tire stacks
    mb = MB(); nt = 0
    for k in ("t1", "left", "s1", "s2", "oval", "corner", "final"):
        i0 = tr.idx(sp[k])
        for dd in range(-60, 61, 6):
            i = tr.idx(sp[k] + dd); side = -1 if tr.kappa[i0] > 0 else 1
            if ro[side][i] < 5: continue
            lat = hw(i) + SH + 0.3 + ro[side][i] - 0.8
            x, y, z = b.P(i, side * lat); z = zedge(i, side, lat)
            for lv in range(3):
                rings = [ringz(circle(8, 0.55, x, y), z + 0.45 * lv), ringz(circle(8, 0.55, x, y), z + 0.45 * lv + 0.4)]
                loft_out(mb, rings, ["1f1f24" if lv % 2 == 0 else "29292e"]); mb.face(rings[-1], "4d4d52", hint=(0, 0, 1))
            nt += 1
    b.add(mb, "DECO_tires")
    # ground + trees + clouds
    g = ground_fn_factory(b, k_slope=0.03, margin=1.2, reach=95.0, far_z=float(tr.z.min()) - 1.5)
    xs = np.arange(tr.x.min() - 160, tr.x.max() + 160, 16.0); ys = np.arange(tr.y.min() - 160, tr.y.max() + 160, 16.0)
    G_ = np.zeros((len(ys), len(xs)))
    for iy, y in enumerate(ys):
        for ix, x in enumerate(xs): G_[iy, ix] = g(x, y)
    mb = MB()
    for iy in range(len(ys) - 1):
        for ix in range(len(xs) - 1):
            q = [(xs[ix], ys[iy], G_[iy, ix]), (xs[ix + 1], ys[iy], G_[iy, ix + 1]), (xs[ix + 1], ys[iy + 1], G_[iy + 1, ix + 1]), (xs[ix], ys[iy + 1], G_[iy + 1, ix])]
            mb.face(q, "6ead4d" if (ix + iy) % 2 == 0 else "5f7a6b" if False else "579940", hint=(0, 0, 1))
    b.add(mb, "DECO_ground")
    mbt = MB(); nt = 0; tries = 0; part = 0; stg_trees = Stagger(cell=8.0)
    while nt < 700 and tries < 20000:
        tries += 1
        x = rnd.uniform(xs[0] + 40, xs[-1] - 40); y = rnd.uniform(ys[0] + 40, ys[-1] - 40)
        d = b.kd.find((x, y, 0))[2]
        if d < 62.0 or d > 160: continue
        hh = rnd.uniform(6, 11); rec = _Rec(); pine(rec, x, y, g(x, y) - 5 * ZE, hh, rnd)  # trunk is sunk 0.4 m, so the <=15 cm stagger is invisible
        stg_trees.place(mbt, rec, x, y, hh * 0.28, first=5, tries=6); nt += 1  # overlapping pines: no shared canopy/ring planes
    b.add(mbt, "DECO_trees_01")
    mb = MB(); r2 = random.Random(9)
    for k in range(14):
        gp_cloud(mb, r2, r2.uniform(-500, 600), r2.uniform(-450, 450), r2.uniform(110, 160), r2.uniform(22, 36), ["f2f2ed", "ededeb"])
    b.add(mb, "DECO_clouds")
    # --- gates / spawns / fall
    req = sorted([sp["t1"], sp["chicm"], sp["left"], 0.5 * (sp["s1"] + sp["s2"]), sp["oval"], sp["corner"], sp["final"]])
    gates = auto_gates(req, L_)
    if len(gates) == len(GATES_SHIPPED) and max(abs(a - b) for a, b in zip(gates, GATES_SHIPPED)) < 5.0:
        gates = list(GATES_SHIPPED)  # keep the checkpoints of the shipped FBX (auto_gates later moved some by 1-2 m)
    for s in gates: b.gate(s)
    b.spawns(stagger=4.0); b.fall_marker()
    # --- breakables
    for k in range(7):
        sc = sp["chic1"] - 60 + k * 9
        b.brk_add("cone", sc, -8.2 if k % 2 else 8.2)
    for k in range(6):
        b.brk_add("cone", sp["t1"] - 80 + k * 8, 8.4)
    for kname in ("t1", "left", "oval", "corner", "s1", "s2"):
        i = tr.idx(sp[kname]); side = -1 if tr.kappa[i] > 0 else 1
        base = hw(i) + SH + 0.3
        for q in range(4):
            b.brk_add("barrier", sp[kname] - 10 + q * 6, side * (base + 5 + (q % 2) * 4))
    for q in range(8): b.brk_add("sign", pit_b - 20 + (q * 40) % 380 if False else (pit_a + q * 40) % L_, 0.0 + (hw(tr.idx(pit_a + q * 40)) + SH + 1.6 + 10.0))
    for q in range(3):
        b.brk_add("crate", sp["oval"] + 20 + q * 4, (hw(tr.idx(sp["oval"])) + SH + 4 + ro[1][tr.idx(sp["oval"])] * 0.5))
    new = L.finish(OUT_BLEND)
    per, total = L.stats()
    meta = dict(gates=[float(s) for s in gates], brk=len(b.brk), tris=total, L=float(tr.L), sp={k: float(v) for k, v in sp.items()}, pit=[pit_a, pit_b], newcells=new)
    json.dump(meta, open(OUT_BLEND.replace(".blend", ".meta.json"), "w"), default=float)
    print("BUILT", json.dumps(meta, default=float))

from track_lib2 import auto_gates
if __name__ == "__main__":
    build()
