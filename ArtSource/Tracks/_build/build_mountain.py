
import sys, json
sys.path.insert(0, r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Tracks\_build")
from track_lib2 import *
from sumo_lib import obox, person, cloud, circle, ringz, loft_out
from mountain_pts import mountain_pts, APEX, SAPEX

import os
OUT_BLEND = os.environ.get("MTN_OUT_BLEND") or r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Tracks\MountainPass.blend"

def cloud_nz(mb, rnd, cx, cy, cz, s, cols):
    """sumo_lib.cloud with the same random sequence, but each puff's flat underside sits 0.3 m above the previous
    one: all puffs started at cz, so their bottoms were coplanar and overlapping (z-fighting seen from below)."""
    for k in range(rnd.randint(3, 5)):
        dx, dy = rnd.uniform(-s, s), rnd.uniform(-s, s)
        w, h, d = s * rnd.uniform(0.7, 1.3), s * rnd.uniform(0.25, 0.4), s * rnd.uniform(0.5, 0.9)
        mb.box(cx + dx - w / 2, cx + dx + w / 2, cy + dy - d / 2, cy + dy + d / 2, cz + 0.3 * k, cz + h, cols[k % len(cols)])

def S_of(tr, x, y):
    d = np.hypot(tr.x - x, tr.y - y)
    return float(tr.s[int(np.argmin(d))])

def make_track():
    pts = mountain_pts()
    t0 = TrackXY(pts, [(0, 0)], [(0, 16)])
    S = lambda x, y: S_of(t0, x, y)
    L = t0.L
    f = lambda x, y: S(x, y) / L
    z_ctrl = [(0, 0), (f(235, -398), 0), (f(400, -280), 8), (f(388, -80), 18), (f(*APEX[0]), 22), (f(*APEX[1]), 28), (f(*APEX[2]), 35), (f(*APEX[3]), 43),
              (f(255, 310), 48), (f(60, 322), 56), (f(-50, 345), 62), (f(-235, 355), 68), (f(-295, 325), 80), (f(-322, 205), 70), (f(-298, 140), 58),
              (f(-306, 0), 44), (f(-305, -70), 36), (f(-272, -190), 20), (f(-328, -310), 8), (f(-215, -392), 0)]
    apex = list(APEX)
    w_ctrl = [(0, 16)]
    for (ax, ay) in apex:
        sa = S(ax, ay)
        w_ctrl += [((sa - 75) / L, 16), ((sa - 35) / L, 20), ((sa + 35) / L, 20), ((sa + 75) / L, 16)]
    tr = TrackXY(pts, z_ctrl, w_ctrl, bank_max=6.0, bank_gain=600.0, zsig=70.0, wsig=18.0)
    feats = dict(
        tunnel=(S(-50, 345) - 60, S(-50, 345) + 60),
        bridge=(S(-305, -40) - 26, S(-305, -40) + 26),
        balcony=(S(255, 310), S(-150, 362)),
        apex=[S(*a) for a in apex] + [S(*a) for a in SAPEX],
        summit=S(-295, 325),
        stand=(150.0, 240.0))
    return tr, feats

def build():
    L_ = L
    tr, F = make_track()
    L.new_scene()
    b = Builder(tr, "MountainPass", sh=1.5, colors=dict(asphalt="4d4d52", asphalt2="55555b", shoulder="8d8478"))
    hw = lambda i: tr.w[i % tr.N] / 2
    c0 = lambda i: tr.w[i % tr.N] / 2 + b.sh + 0.3
    hairpin_ranges = [(a - 60, a + 60) for a in F["apex"][:4]]
    b.road(kerb_zones=[(a - 40, a + 40, side) for a in F["apex"][:4] for side in (-1, 1)])
    tun = F["tunnel"]; brg = F["bridge"]; bal = F["balcony"]
    # --- collision walls, both sides, continuous
    for side, nm in ((1, "COL_L"), (-1, "COL_R")):
        def hfn(i, side=side):
            s = i * tr.ds
            return 6.0 if (side == -1 and bal[0] - 20 <= s <= bal[1] + 20) else 3.5
        b.walls(nm, side, c0, 0.5, 3.5, base_drop=3.0, colors=("2f4468",) * 3, hfn=hfn)
    # --- visible rails (stone/wood), skip tunnel & bridge
    free = [(0, tun[0]), (tun[1], brg[0]), (brg[1], tr.L)]
    for side, nm in ((1, "SOLID_rail_L"), (-1, "SOLID_rail_R")):
        b.walls(nm, side, c0, 0.3, 0.9, base_drop=0.3, colors=("d9c79e", "eae6dc", "9e9c94"), ranges=free)
    # --- rock wall on the mountain side of the balcony / hairpins climb
    for k, (a, bb) in enumerate([(bal[0], bal[1])] + [(h[0], h[1]) for h in hairpin_ranges[:0]]):
        b.walls("SOLID_rock_balcony", 1, lambda i: c0(i) + 0.4, 1.5, 0, base_drop=0.5, colors=("8d8478", "9e9c94", "6e4330"), ranges=[(a, bb)],
                hfn=lambda i: 9.0 + 6.0 * math.sin(i * 0.05) ** 2)
    # --- tunnel
    mb = MB()
    i0, i1 = tr.idx(tun[0]), tr.idx(tun[1])
    secs = []
    for i in range(i0, i1 + 1, 2):
        A = hw(i) + b.sh + 0.9
        poly = [(-A, -0.8), (-A, 5.0)] + [(-A * math.cos(math.pi * k / 8.0), 5.0 + 6.5 * math.sin(math.pi * k / 8.0)) for k in range(1, 8)] + [(A, 5.0), (A, -0.8)]
        secs.append((i, poly))
    def sp(i, lat, dz):
        return b.P(i, lat, dz)
    for a in range(len(secs) - 1):
        (i, pa), (j, pb) = secs[a], secs[a + 1]
        n = len(pa)
        for q in range(n - 1):
            A1, A2 = sp(i, pa[q][0], pa[q][1]), sp(i, pa[q + 1][0], pa[q + 1][1])
            B2, B1 = sp(j, pb[q + 1][0], pb[q + 1][1]), sp(j, pb[q][0], pb[q][1])
            cen = sp(i, 0, 3.0)
            cx = (A1[0] + A2[0] + B1[0] + B2[0]) / 4; cy = (A1[1] + A2[1] + B1[1] + B2[1]) / 4; cz = (A1[2] + A2[2] + B1[2] + B2[2]) / 4
            mb.face([A1, A2, B2, B1], "6f7f95" if q % 2 else "8d8478", hint=(cen[0] - cx, cen[1] - cy, cen[2] - cz))
            # outer rock skin
            def out(p, i_):
                c = sp(i_, 0, 3.0)
                return (c[0] + (p[0] - c[0]) * 1.0, c[1] + (p[1] - c[1]) * 1.0, p[2])
            o1 = [sp(i, pa[q][0] * 1.0 + (2.8 if pa[q][0] > 0 else -2.8 if pa[q][0] < 0 else 0), pa[q][1] + (3.0 if pa[q][1] > 4.5 else 0.0)),
                  sp(i, pa[q + 1][0] + (2.8 if pa[q + 1][0] > 0 else -2.8 if pa[q + 1][0] < 0 else 0), pa[q + 1][1] + (3.0 if pa[q + 1][1] > 4.5 else 0.0)),
                  sp(j, pb[q + 1][0] + (2.8 if pb[q + 1][0] > 0 else -2.8 if pb[q + 1][0] < 0 else 0), pb[q + 1][1] + (3.0 if pb[q + 1][1] > 4.5 else 0.0)),
                  sp(j, pb[q][0] + (2.8 if pb[q][0] > 0 else -2.8 if pb[q][0] < 0 else 0), pb[q][1] + (3.0 if pb[q][1] > 4.5 else 0.0))]
            mb.face(o1, "6e4330" if q % 2 else "8d8478", hint=(cx - cen[0], cy - cen[1], cz - cen[2]))
    for (ii, sgn) in ((i0, -1), (i1, 1)):
        i, pol = secs[0] if sgn == -1 else secs[-1]
        A = pol
        for q in range(len(A) - 1):
            def o(p):
                return (p[0] + (2.8 if p[0] > 0 else -2.8 if p[0] < 0 else 0), p[1] + (3.0 if p[1] > 4.5 else 0.0))
            a1, a2 = A[q], A[q + 1]
            b1, b2 = o(a1), o(a2)
            mb.face([sp(i, a1[0], a1[1]), sp(i, a2[0], a2[1]), sp(i, b2[0], b2[1]), sp(i, b1[0], b1[1])], "eae6dc", hint=(sgn * tr.tx[i], sgn * tr.ty[i], 0))
    b.add(mb, "SOLID_tunnel")
    # --- stone arch bridge
    bc = 0.5 * (brg[0] + brg[1]); ib = tr.idx(bc)
    mb = MB()
    zd = tr.z[ib]
    Aw = hw(ib) + b.sh + 0.9
    M = 12
    # z-fight fix: the arch side walls used to run up to the road (z - 0.05) in the same plane as the parapets'
    # outer faces, which hang 0.3 m below the road -> a coplanar overlap band. The walls are now sampled on the
    # parapets' own vertices (same indices, same lateral offset c0 + 0.6) and stop exactly at the parapet base,
    # so the two surfaces only share an edge.
    p_i0, p_i1 = int(round(brg[0] / tr.ds)), int(round(brg[1] / tr.ds))
    pidx = list(range(p_i0, p_i1 + 1, 2))
    if pidx[-1] != p_i1: pidx.append(p_i1)
    def snap(u):
        i = int(round((bc + u) / tr.ds))
        return min(pidx, key=lambda q: abs(q - i))
    def xy(i, sd_):
        p = b.P(i, sd_ * (c0(i) + 0.6))
        return p[0], p[1]
    def ptop(i, sd_):  # parapet base (track_lib2.Builder.walls: zr - base_drop, zr at the inner face c0)
        return xy(i, sd_) + (tr.z[i % tr.N] + math.tan(tr.bank[i % tr.N]) * sd_ * c0(i) - 0.3,)
    def bp(i, sd_, z):
        return xy(i, sd_) + (z,)
    def side_wall(ia, ib_, za, zb, sd_, col, n_out):
        top = [ptop(q, sd_) for q in pidx if ia <= q <= ib_]
        mb.face([bp(ia, sd_, za), bp(ib_, sd_, zb)] + top[::-1], col, hint=n_out)
    arch = [(-20.0 + 40.0 * k / M, zd - 10.0 + 8.0 * math.sqrt(max(0.0, 1 - ((-20.0 + 40.0 * k / M) / 20.0) ** 2))) for k in range(M + 1)]
    for sd_ in (-1, 1):
        n_out = (sd_ * tr.nx[ib], sd_ * tr.ny[ib], 0)
        for k in range(M):
            (u0, z0), (u1, z1) = arch[k], arch[k + 1]
            side_wall(snap(u0), snap(u1), z0, z1, sd_, "d9c79e" if k % 2 else "c8b88c", n_out)
        for (ua, ub) in ((-26.0, -20.0), (20.0, 26.0)):
            side_wall(snap(ua), snap(ub), zd - 15, zd - 15, sd_, "9e9c94", n_out)
    for k in range(M):
        (u0, z0), (u1, z1) = arch[k], arch[k + 1]
        mb.face([bp(snap(u0), -1, z0), bp(snap(u1), -1, z1), bp(snap(u1), 1, z1), bp(snap(u0), 1, z0)], "8d8478", hint=(0, 0, -1))
    for (ua, ub) in ((-26.0, -20.0), (20.0, 26.0)):
        mb.face([bp(snap(ua), -1, zd - 15), bp(snap(ub), -1, zd - 15), bp(snap(ub), 1, zd - 15), bp(snap(ua), 1, zd - 15)], "6e4330", hint=(0, 0, -1))
    # abutment end walls (towards the gorge) are closed by the slopes; parapets:
    b.add(mb, "SOLID_bridge_arch")
    b.walls("SOLID_bridge_parapet_L", 1, c0, 0.6, 1.1, base_drop=0.3, colors=("d9c79e", "eae6dc", "c8b88c"), ranges=[brg])
    b.walls("SOLID_bridge_parapet_R", -1, c0, 0.6, 1.1, base_drop=0.3, colors=("d9c79e", "eae6dc", "c8b88c"), ranges=[brg])
    # --- gorge depth for ground, stream, waterfall
    bx, by, tx_, ty_ = tr.x[ib], tr.y[ib], tr.tx[ib], tr.ty[ib]
    def gorge(x, y):
        u = (x - bx) * tx_ + (y - by) * ty_
        v = abs((x - bx) * (-ty_) + (y - by) * tx_)
        return 13.0 * math.exp(-(u / 16.0) ** 2) * (1.0 if v < 60 else max(0.0, 1 - (v - 60) / 40.0))
    g = ground_fn_factory(b, extra_depth=gorge)
    mb = MB()
    zs = zd - 12.5
    for k in range(-5, 5):
        v0, v1 = k * 18.0, (k + 1) * 18.0
        mb.face([(bx - ty_ * 0 + tr.nx[ib] * v0 - tx_ * 5, by + tr.ny[ib] * v0 - ty_ * 5, zs), (bx + tr.nx[ib] * v1 - tx_ * 5, by + tr.ny[ib] * v1 - ty_ * 5, zs),
                 (bx + tr.nx[ib] * v1 + tx_ * 5, by + tr.ny[ib] * v1 + ty_ * 5, zs), (bx + tr.nx[ib] * v0 + tx_ * 5, by + tr.ny[ib] * v0 + ty_ * 5, zs)], "3380bf" if k % 2 else "58a6b8", hint=(0, 0, 1))
    for (v0, v1) in ((90.0, 108.0),):
        mb.face([(bx + tr.nx[ib] * v0 - tx_ * 5, by + tr.ny[ib] * v0 - ty_ * 5, zs), (bx + tr.nx[ib] * v1 - tx_ * 5, by + tr.ny[ib] * v1 - ty_ * 5, zs - 5),
                 (bx + tr.nx[ib] * v1 + tx_ * 5, by + tr.ny[ib] * v1 + ty_ * 5, zs - 5), (bx + tr.nx[ib] * v0 + tx_ * 5, by + tr.ny[ib] * v0 + ty_ * 5, zs)], "f2f2ed", hint=(0, 0, 1))
    b.add(mb, "WATER_stream")
    # --- ground grid
    xs = np.arange(tr.x.min() - 120, tr.x.max() + 120, 12.0); ys = np.arange(tr.y.min() - 120, tr.y.max() + 120, 12.0)
    G = np.zeros((len(ys), len(xs)))
    for iy, y in enumerate(ys):
        for ix, x in enumerate(xs):
            G[iy, ix] = g(x, y)
    mb = MB()
    for iy in range(len(ys) - 1):
        for ix in range(len(xs) - 1):
            q = [(xs[ix], ys[iy], G[iy, ix]), (xs[ix + 1], ys[iy], G[iy, ix + 1]), (xs[ix + 1], ys[iy + 1], G[iy + 1, ix + 1]), (xs[ix], ys[iy + 1], G[iy + 1, ix])]
            zc = sum(p[2] for p in q) / 4
            col = "3f7a3a" if zc < 18 else ("38853d" if zc < 45 else ("8d8478" if zc < 70 else "ededeb"))
            mb.face(q, col, hint=(0, 0, 1))
    b.add(mb, "DECO_ground")
    # --- trees
    rnd = random.Random(21)
    mbt = MB(); nt = 0; tries = 0; part = 0
    # z-fight fix: pines all share the same shape ratios and azimuths, so two overlapping trees can end up with
    # coplanar faces (flat foliage-ring undersides at the same height, or cone facets on the same plane). Nudge the new
    # tree up in 2 cm steps until no plane of an overlapping neighbour is within 5 mm. Mirrors track_lib2.pine();
    # does not touch rnd, so the forest layout is unchanged.
    tgrid = {}
    def pine_planes(x, y, z, h):
        out = {}
        r = h * 0.28
        for k in range(3):
            zb = z + h * (0.15 + 0.25 * k); zt = zb + h * 0.42; rr = r * (1.0 - 0.22 * k)
            out[("ring", k)] = zb
            ring = [(x + rr * math.cos(a), y + rr * math.sin(a), zb) for a in [2 * math.pi * q / 6 + 0.3 * k for q in range(6)]]
            for q in range(6):
                p0, p1, p2 = np.array(ring[q]), np.array(ring[(q + 1) % 6]), np.array((x, y, zt))
                n = np.cross(p1 - p0, p2 - p0); n /= np.linalg.norm(n)
                out[("cone", k, q)] = float(n.dot(p2))
        return out
    def tree_z(x, y, z, h):
        r = h * 0.28; cx_, cy_ = int(x // 10), int(y // 10)
        near = [t for gx in range(cx_ - 1, cx_ + 2) for gy in range(cy_ - 1, cy_ + 2) for t in tgrid.get((gx, gy), ())
                if math.hypot(t[0] - x, t[1] - y) < t[2] + r]
        for _ in range(40):
            mine = pine_planes(x, y, z, h)
            if not any(abs(t[3][key] - d) < 0.005 for t in near for key, d in mine.items()): break
            z += 0.02
        tgrid.setdefault((cx_, cy_), []).append((x, y, r, mine))
        return z
    zmax_tree = 72
    while nt < 2300 and tries < 30000:
        tries += 1
        x = rnd.uniform(xs[0] + 60, xs[-1] - 60); y = rnd.uniform(ys[0] + 60, ys[-1] - 60)
        near = b.kd.find((x, y, 0))
        d = near[2]
        if d < tr.w.max() / 2 + b.sh + 8.0 or d > 110: continue
        zz = g(x, y)
        if zz > zmax_tree or abs(math.hypot(x - bx, y - by)) < 45 and gorge(x, y) > 1.0: continue
        h_ = rnd.uniform(7, 13)
        pine(mbt, x, y, tree_z(x, y, zz, h_), h_, rnd)
        nt += 1
        if nt % 700 == 0:
            part += 1; b.add(mbt, "DECO_trees_%02d" % part); mbt = MB()
    part += 1; b.add(mbt, "DECO_trees_%02d" % part)
    # --- far peaks and clouds
    mb = MB()
    rnd2 = random.Random(5)
    cx0, cy0 = 60.0, 0.0
    for k in range(14):
        a = 2 * math.pi * k / 14 + rnd2.uniform(-0.1, 0.1)
        rr = rnd2.uniform(620, 760)
        px, py = cx0 + rr * math.cos(a), cy0 + rr * math.sin(a)
        H = rnd2.uniform(180, 300); R_ = rnd2.uniform(130, 210)
        z0 = -30.0
        rings = [ringz(circle(8, R_, px, py, a), z0), ringz(circle(8, R_ * 0.45, px, py, a), z0 + H * 0.62), ringz(circle(8, R_ * 0.2, px, py, a), z0 + H * 0.85), ringz(circle(8, 1.0, px, py, a), z0 + H)]
        loft_out(mb, rings, ["6f7f95", "8b8f93", "f2f2ed"], cap_bottom="6f7f95")
    b.add(mb, "DECO_peaks")
    mb = MB()
    for k in range(18):
        a = rnd2.uniform(0, 2 * math.pi); rr = rnd2.uniform(250, 520)
        cloud_nz(mb, rnd2, cx0 + rr * math.cos(a), cy0 + rr * math.sin(a), rnd2.uniform(130, 190), rnd2.uniform(18, 30), ["f2f2ed", "ededeb"])
    b.add(mb, "DECO_clouds")
    # --- wooden grandstand near start (left side) + checkpoint flags on the summit
    mb = MB(); rnd3 = random.Random(8)
    ist = tr.idx(F["stand"][0]); jst = tr.idx(F["stand"][1])
    ang = math.atan2(tr.ty[ist], tr.tx[ist])
    cs = 0.5 * (F["stand"][0] + F["stand"][1]); ic = tr.idx(cs)
    for k in range(3):
        lat = 18.0 + 2.2 * k
        x, y, z = b.P(ic, lat)
        obox(mb, x, y, ang, 45.0, 1.1, z - 0.2, z + 1.0 + 0.9 * k, "9a5a3c", top="c66a3d")
        for q in range(-22, 23):
            u = q * 1.9
            px_, py_ = x + math.cos(ang) * u, y + math.sin(ang) * u
            person(mb, rnd3, px_, py_, z + 1.0 + 0.9 * k, ["d91f1f", "1f47b8", "f5cc1a", "f2f2ed", "1a8c40"], ["f6c9a8", "c66a3d", "9a5a3c"])
    b.add(mb, "DECO_stands")
    mb = MB()
    isu = tr.idx(F["summit"])
    for sgn in (-1, 1):
        for k in range(3):
            x, y, z = b.P(isu + 12 * k, sgn * 13.0)
            obox(mb, x, y, 0.0, 0.1, 0.1, z, z + 9.0, "f2f2ed")
            a_ = math.atan2(tr.ty[isu], tr.tx[isu])
            obox(mb, x + 0.9 * math.cos(a_ + math.pi / 2), y + 0.9 * math.sin(a_ + math.pi / 2), a_, 0.02, 0.9, z + 6.0, z + 8.5, ["d91f1f", "f5cc1a", "1f47b8"][k])
    xs_, ys_, zs_ = b.P(isu, 0)
    for sgn in (-1, 1):
        x, y, z = b.P(isu, sgn * 12.0)
        obox(mb, x, y, 0, 0.3, 0.3, z, z + 10.5, "d91f1f")
    obox(mb, xs_, ys_, math.atan2(tr.ty[isu], tr.tx[isu]) + math.pi / 2, 0.3, 12.3, zs_ + 10.0, zs_ + 11.0, "d91f1f")
    b.add(mb, "DECO_checkpoint")
    # --- start line (decal 1.5 cm above road)
    mb = MB()
    for lane in range(-8, 8):
        for rowk in range(2):
            col = "f2f2ed" if (lane + rowk) % 2 == 0 else "1f1f24"
            i = tr.idx(0.0 + rowk * 1.0); j = tr.idx(1.0 + rowk * 1.0)
            mb.face([b.P(i, lane * 1.0, 0.015), b.P(i, lane * 1.0 + 1.0, 0.015), b.P(j, lane * 1.0 + 1.0, 0.015), b.P(j, lane * 1.0, 0.015)], col, hint=(0, 0, 1))
    b.add(mb, "DECO_startline")
    # --- gates
    req = sorted(F["apex"])
    gates = auto_gates(req, tr.L, avoid=[(tun[0] - 20, tun[1] + 20), (brg[0] - 15, brg[1] + 15)])
    for s in gates: b.gate(s)
    b.spawns()
    b.fall_marker()
    # --- breakables
    for k in range(6):
        b.brk_add("cone", 25 + 18 * k, -6.8); b.brk_add("cone", 25 + 18 * k, 6.8)
    for a in F["apex"][:4]:
        i = tr.idx(a); sd = -1 if tr.kappa[i] > 0 else 1
        for q, kind in enumerate(("barrier", "barrier", "crate", "barrier", "crate")):
            b.brk_add(kind, a - 14 + 7 * q, sd * (tr.w[i] / 2 + 0.2))
    for k in range(8):
        b.brk_add("fence", 700 + 120 * k, (1 if k % 2 else -1) * (tr.w[tr.idx(700 + 120 * k)] / 2 + 0.6))
    b.brk_add("sign", 330, 11.0); b.brk_add("sign", F["summit"] - 30, -11.0)
    new = L_.finish(OUT_BLEND)
    per, total = L_.stats()
    meta = dict(gates=[float(s) for s in gates], feats={k: (v if not isinstance(v, np.floating) else float(v)) for k, v in F.items()}, brk=len(b.brk), tris=total, L=tr.L, newcells=new)
    json.dump(meta, open(OUT_BLEND.replace(".blend", ".meta.json"), "w"), default=float)
    print("BUILT", json.dumps(meta, default=float))
    print("PER", json.dumps({k: v for k, v in per.items() if v > 3000}))

from track_lib2 import auto_gates

if __name__ == "__main__":
    build()
