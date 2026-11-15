
import sys, json
sys.path.insert(0, r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Tracks\_build")
from track_lib2 import *
from sumo_lib import obox, person, cloud, circle, ringz, loft_out
from mountain_pts import layout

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

def _merge(zones):
    out = []
    for a, b, w in sorted(zones):
        if out and a <= out[-1][1] + 40.0:
            out[-1] = (out[-1][0], max(out[-1][1], b), max(out[-1][2], w))
        else:
            out.append((a, b, w))
    return out

def make_track():
    """Kartal Gecidi: a ~0.62 scale Spa-Francorchamps (mountain_pts.SEGS), clockwise, start/finish on the pit straight."""
    pts, rng, Lraw = layout()
    ds_raw = Lraw / len(pts)
    t0 = TrackXY(pts, [(0, 0)], [(0, 16)])
    L = t0.L
    def at(name, f=0.0):  # arc length on the final spline of a point f of the way through a named layout segment
        a, b = rng[name]
        p = pts[int(round((a + f * (b - a)) / ds_raw)) % len(pts)]
        return S_of(t0, p[0], p[1])
    s_bridge = at("eaurouge") - 24.0                # stone arch over the Eau Rouge stream, just before the left flick
    # elevation (m): the start is 0; Eau Rouge the valley floor, Les Combes the top, Stavelot the lowest point
    z_pts = [(0.0, 0.0), (at("lasource", 0.5), 1.0), (at("oldpits1", 0.6), -2.0), (at("oldpits2", 0.5), -12.0),
             (s_bridge, -20.0), (at("eaurouge", 0.6), -20.0), (at("raidillon", 0.5), -10.0), (at("raid_top", 0.7), 1.5),
             (at("kemmel_bend", 0.5), 13.0), (at("kemmel2", 0.95), 30.0), (at("combes_l", 0.5), 30.0), (at("malmedy", 0.5), 27.0),
             (at("rivage", 0.5), 15.0), (at("t11", 0.5), 11.0), (at("pouhon1"), 1.0), (at("pouhon2", 1.0), -7.0),
             (at("fagnes_l", 0.5), -11.0), (at("campus", 0.5), -16.0), (at("stavelot", 0.7), -24.0), (at("carriere", 0.6), -17.0),
             (at("blanchimont1", 0.5), -9.0), (at("blanchimont2", 0.5), -5.0), (at("busstop_r", 0.5), -1.0), (at("pit", 0.4), 0.0)]
    z_ctrl = [(sv / L, zv) for sv, zv in z_pts]
    # width: 16 m, 20 m through the slow corners
    zones = _merge([(at("lasource") - 40, at("lasource", 1) + 30, 20.0), (at("combes_r") - 30, at("malmedy", 1) + 20, 19.0),
                    (at("rivage") - 30, at("rivage", 1) + 20, 20.0), (at("t11") - 15, at("t11", 1) + 15, 18.0),
                    (at("campus") - 20, at("campus", 1) + 20, 18.0), (at("busstop_r") - 40, at("busstop_l", 1) + 30, 20.0)])
    w_ctrl = [(0.0, 16.0)]
    for a, b, w in zones:
        w_ctrl += [((a - 35) / L, 16.0), (a / L, w), (b / L, w), ((b + 35) / L, 16.0)]
    tr = TrackXY(pts, z_ctrl, w_ctrl, bank_max=6.0, bank_gain=600.0, zsig=30.0, wsig=18.0)
    feats = dict(
        tunnel=(at("carriere", 0.15), at("carriere", 0.15) + 120.0),     # through the ridge on the forest climb
        bridge=(s_bridge - 26, s_bridge + 26),
        balcony=(at("kemmel1") + 20.0, at("kemmel_bend", 1.0)),       # Kemmel climbs along the mountainside
        rock=[(at("raidillon") - 10.0, at("raid_top", 1.0))],             # extra cliff on the outside of Raidillon
        # corners: hairpins (kerbs both sides + barrier stacks), other kerbed corners, and corners that must carry a gate
        hairpins=[at("lasource", 0.5), at("rivage", 0.5), at("busstop_r", 0.5)],
        kerbs=[at(n, 0.5) for n in ("combes_r", "combes_l", "malmedy", "t11", "campus", "busstop_l", "fagnes_r", "fagnes_l")],
        apex=[at("lasource", 0.5), at("raidillon", 0.5), at("combes_r", 1.0), at("rivage", 0.5), at("pouhon1", 1.0), at("fagnes_r", 1.0),
              at("stavelot", 0.5), at("blanchimont2", 0.5), at("busstop_r", 0.5)],
        corners={n: at(n, 0.5) for n in ("lasource", "eaurouge", "raidillon", "combes_r", "malmedy", "rivage", "pouhon1", "pouhon2",
                                          "fagnes_r", "campus", "stavelot", "blanchimont1", "blanchimont2", "busstop_r")},
        summit=at("kemmel2", 0.75),
        stand=(L - 185.0, L - 5.0))
    return tr, feats

def build():
    L_ = L
    tr, F = make_track()
    L.new_scene()
    b = Builder(tr, "MountainPass", sh=1.5, colors=dict(asphalt="4d4d52", asphalt2="55555b", shoulder="8d8478"))
    hw = lambda i: tr.w[i % tr.N] / 2
    c0 = lambda i: tr.w[i % tr.N] / 2 + b.sh + 0.3
    kz = [(a - 40, a + 40, side) for a in F["hairpins"] for side in (-1, 1)] + [(a - 25, a + 25, side) for a in F["kerbs"] for side in (-1, 1)]
    b.road(kerb_zones=kz)
    tun = F["tunnel"]; brg = F["bridge"]; bal = F["balcony"]
    # --- collision walls, both sides, continuous
    for side, nm in ((1, "COL_L"), (-1, "COL_R")):
        def hfn(i, side=side):
            s = i * tr.ds
            return 6.0 if (side == -1 and bal[0] - 20 <= s <= bal[1] + 20) else 3.5
        b.walls(nm, side, c0, 0.5, 3.5, base_drop=3.0, colors=("2f4468",) * 3, hfn=hfn)
    # --- visible rails (stone/wood), skip tunnel & bridge
    free, s_ = [], 0.0
    for (a, bb) in sorted([tun, brg]):
        free.append((s_, a)); s_ = bb
    free.append((s_, tr.L))
    for side, nm in ((1, "SOLID_rail_L"), (-1, "SOLID_rail_R")):
        b.walls(nm, side, c0, 0.3, 0.9, base_drop=0.3, colors=("d9c79e", "eae6dc", "9e9c94"), ranges=free)
    # --- rock wall on the mountain side of the balcony / hairpins climb
    # (one call: the names count up across all ranges)
    b.walls("SOLID_rock_balcony", 1, lambda i: c0(i) + 0.4, 1.5, 0, base_drop=0.5, colors=("8d8478", "9e9c94", "6e4330"), ranges=sorted([bal] + F["rock"]),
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
    z0r = float(tr.z.min())  # colour bands relative to the lowest road point (the old lap's lowest point was z = 0)
    mb = MB()
    for iy in range(len(ys) - 1):
        for ix in range(len(xs) - 1):
            q = [(xs[ix], ys[iy], G[iy, ix]), (xs[ix + 1], ys[iy], G[iy, ix + 1]), (xs[ix + 1], ys[iy + 1], G[iy + 1, ix + 1]), (xs[ix], ys[iy + 1], G[iy + 1, ix])]
            zc = sum(p[2] for p in q) / 4 - z0r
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
    zmax_tree = z0r + 72
    while nt < 2800 and tries < 40000:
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
    # a ring of peaks on an ellipse ~360 m outside the lap's bounding box (centred on the origin)
    cx0, cy0 = 0.5 * float(tr.x.min() + tr.x.max()), 0.5 * float(tr.y.min() + tr.y.max())
    hx, hy = 0.5 * float(tr.x.max() - tr.x.min()), 0.5 * float(tr.y.max() - tr.y.min())
    for k in range(18):
        a = 2 * math.pi * k / 18 + rnd2.uniform(-0.08, 0.08)
        rr = rnd2.uniform(300, 420)
        px, py = cx0 + (hx + rr) * math.cos(a), cy0 + (hy + rr) * math.sin(a)
        H = rnd2.uniform(180, 300); R_ = rnd2.uniform(130, 210)
        z0 = z0r - 30.0
        rings = [ringz(circle(8, R_, px, py, a), z0), ringz(circle(8, R_ * 0.45, px, py, a), z0 + H * 0.62), ringz(circle(8, R_ * 0.2, px, py, a), z0 + H * 0.85), ringz(circle(8, 1.0, px, py, a), z0 + H)]
        loft_out(mb, rings, ["6f7f95", "8b8f93", "f2f2ed"], cap_bottom="6f7f95")
    b.add(mb, "DECO_peaks")
    mb = MB()
    for k in range(18):
        a = rnd2.uniform(0, 2 * math.pi); rr = rnd2.uniform(0.6, 1.25)
        cloud_nz(mb, rnd2, cx0 + rr * (hx + 30) * math.cos(a), cy0 + rr * (hy + 30) * math.sin(a), rnd2.uniform(130, 190), rnd2.uniform(18, 30), ["f2f2ed", "ededeb"])
    b.add(mb, "DECO_clouds")
    # --- wooden grandstand near start (left side) + checkpoint flags on the summit
    mb = MB(); rnd3 = random.Random(8)
    ist = tr.idx(F["stand"][0]); jst = tr.idx(F["stand"][1])
    ang = math.atan2(tr.ty[ist], tr.tx[ist])
    cs = 0.5 * (F["stand"][0] + F["stand"][1]); ic = tr.idx(cs)
    # on the pit straight: take the side whose footprint keeps clear of the rest of the lap (La Source's return leg)
    far = np.array([((k_ * tr.ds - cs + tr.L / 2) % tr.L - tr.L / 2) for k_ in range(tr.N)])
    others = np.abs(far) > 130.0
    def stand_clear(sd_):
        best = 1e9
        for u in (-46.0, -23.0, 0.0, 23.0, 46.0):
            for lat in (17.0, 24.0):
                x_, y_, _ = b.P(ic, sd_ * lat)
                x_ += math.cos(ang) * u; y_ += math.sin(ang) * u
                d_ = np.hypot(tr.x - x_, tr.y - y_) - tr.w / 2 - b.sh - 1.0
                best = min(best, float(d_[others].min()))
        return best
    st_side = max((1, -1), key=stand_clear)
    F["stand_side"] = st_side; F["stand_clear"] = round(stand_clear(st_side), 1)
    for k in range(3):
        lat = st_side * (18.0 + 2.2 * k)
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
    # --- eagles: a stone eagle on a rock pillar by the summit banner, and a few soaring over the valleys
    def eagle(mb_, x, y, z, ang_, sc):
        ca, sa = math.cos(ang_), math.sin(ang_)
        fwd = lambda u: (x + ca * u * sc, y + sa * u * sc)
        obox(mb_, x, y, ang_, 0.9 * sc, 0.26 * sc, z, z + 0.42 * sc, "6e4330")                              # body
        hx_, hy_ = fwd(1.0); obox(mb_, hx_, hy_, ang_, 0.22 * sc, 0.17 * sc, z + 0.12 * sc, z + 0.5 * sc, "f2f2ed")  # white head
        bx_, by_ = fwd(1.27); obox(mb_, bx_, by_, ang_, 0.1 * sc, 0.06 * sc, z + 0.2 * sc, z + 0.32 * sc, "f5cc1a")  # beak
        tx2, ty2 = fwd(-1.0); obox(mb_, tx2, ty2, ang_, 0.3 * sc, 0.34 * sc, z + 0.17 * sc, z + 0.27 * sc, "f2f2ed")  # tail
        for sd_ in (-1, 1):                                                                                   # wings
            for k_, (off, half, col) in enumerate(((0.95, 0.75, "9a5a3c"), (2.4, 0.75, "6e4330"))):
                wx = x - sa * sd_ * off * sc + ca * 0.1 * sc * k_; wy = y + ca * sd_ * off * sc + sa * 0.1 * sc * k_
                zl = z + (0.22 + 0.04 * k_) * sc
                obox(mb_, wx, wy, ang_, (0.42 - 0.08 * k_) * sc, half * sc, zl, zl + 0.07 * sc, col)
    mb = MB()
    x, y, z = b.P(isu - 40, -17.5)
    obox(mb, x, y, 0.3, 2.2, 2.2, z - 3.0, z + 5.0, "8d8478", top="9e9c94")
    obox(mb, x, y, 1.1, 1.6, 1.6, z - 3.2, z + 5.6, "6e4330")
    eagle(mb, x, y, z + 5.5, math.atan2(tr.ty[tr.idx(isu - 40)], tr.tx[tr.idx(isu - 40)]) + math.pi * 0.5, 1.8)
    rnd4 = random.Random(31)
    for name, n_ in (("raidillon", 3), ("combes_r", 2), ("pouhon1", 2), ("stavelot", 2)):
        i0_ = tr.idx(F["corners"][name])
        for q in range(n_):
            a_ = rnd4.uniform(0, 2 * math.pi); r_ = rnd4.uniform(25, 70)
            ex_, ey_ = tr.x[i0_] + r_ * math.cos(a_), tr.y[i0_] + r_ * math.sin(a_)
            eagle(mb, ex_, ey_, tr.z[i0_] + rnd4.uniform(38, 65), a_ + math.pi / 2, rnd4.uniform(1.6, 2.2))
    b.add(mb, "DECO_eagles")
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
    gates = auto_gates(req, tr.L, avoid=[(tun[0] - 20, tun[1] + 20), (brg[0] - 15, brg[1] + 15)], lo=150.0, hi=300.0)
    for s in gates: b.gate(s)
    b.spawns()
    b.fall_marker()
    # --- breakables
    for k in range(6):
        b.brk_add("cone", 25 + 18 * k, -6.8); b.brk_add("cone", 25 + 18 * k, 6.8)
    for a in F["hairpins"]:
        i = tr.idx(a); sd = -1 if tr.kappa[i] > 0 else 1
        for q, kind in enumerate(("barrier", "barrier", "crate", "barrier", "crate")):
            b.brk_add(kind, a - 14 + 7 * q, sd * (tr.w[i] / 2 + 0.2))
    for k in range(8):  # along the Kemmel straight
        sf = bal[0] + 20 + 50 * k
        b.brk_add("fence", sf, (1 if k % 2 else -1) * (tr.w[tr.idx(sf)] / 2 + 0.6))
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
