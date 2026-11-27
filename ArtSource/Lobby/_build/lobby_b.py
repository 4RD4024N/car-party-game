
import sys, json
sys.path.insert(0, r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Lobby\_build")
import lobby_a as A
from lobby_a import *
sys.path.insert(0, r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Arenas\_build")
import decor_lib as D

KART_JSON = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Lobby\Lobby.kart.path.json"
SPAWNS = [(x, y) for y in (6.0, -1.0) for x in (-10.5, -3.5, 3.5, 10.5)]

def cloud_stacked(mb, rnd, cx, cy, cz, s, cols):
    """sumo_lib.cloud with each puff's underside raised 5 cm more than the previous (same random sequence):
    the puffs all started at cz, so their bottom faces were coplanar and overlapping."""
    for k in range(rnd.randint(3, 5)):
        dx, dy = rnd.uniform(-s, s), rnd.uniform(-s, s)
        w, h, d = s * rnd.uniform(0.7, 1.3), s * rnd.uniform(0.25, 0.4), s * rnd.uniform(0.5, 0.9)
        mb.box(cx + dx - w / 2, cx + dx + w / 2, cy + dy - d / 2, cy + dy + d / 2, cz + 0.05 * k, cz + h, cols[k % len(cols)])

def build_rest(rnd):
    tr, F = K.make_track(); N = tr.N; Lk = tr.L
    b = Builder(tr, "Kart", sh=1.5)
    HW = K.W / 2
    def add_(mb, nm): return A.add(mb, nm)
    # ---------------------------------------------------------------- kart road
    kerb = np.abs(tr.kappa) > 1 / 48.0
    rows = list(range(0, N, 2)) + [N]
    per = 60; start = 0; n_ch = 0
    cols_lat = lambda: [-(HW + 1.5), -HW, -HW + 0.8, HW - 0.8, HW, HW + 1.5]
    dzs = [-0.06, 0, 0, 0, 0, -0.06]
    while start < len(rows) - 1:
        end = min(start + per, len(rows) - 1); mb = MB()
        for a in range(start, end):
            i, j = rows[a], rows[a + 1]
            lat = cols_lat()
            for c in range(5):
                if c in (0, 4): col = "6ead4d"
                elif c in (1, 3):
                    col = ("d91f1f" if (a // 2) % 2 == 0 else "f2f2ed") if (kerb[i % N] or kerb[j % N]) else "f2f2ed"
                else: col = "5a5a60" if (a // 6) % 2 == 0 else "62626a"
                pts = [b.P(i, lat[c], dzs[c]), b.P(i, lat[c + 1], dzs[c + 1]), b.P(j, lat[c + 1], dzs[c + 1]), b.P(j, lat[c], dzs[c])]
                mb.face(pts, col, hint=UP)
        n_ch += 1; add_(mb, "ROAD_kart_%02d" % n_ch); start = end
    # ---------------------------------------------------------------- openings, barriers, collision
    def s_near(x, y): return float(tr.s[int(np.argmin(np.hypot(tr.x - x, tr.y - y)))])
    o1 = s_near(K.CX + (60 - 97) * K.SX, K.CY + (85 - 35) * K.SY); o2 = s_near(K.CX + (74 - 97) * K.SX, K.CY + (58 - 35) * K.SY)
    os_ = sorted([o1, o2]); gap = 8.0
    ranges = [(0.0, os_[0] - gap), (os_[0] + gap, os_[1] - gap), (os_[1] + gap, Lk)]
    c0 = HW + 1.5 + 0.35
    for side, nm in ((1, "L"), (-1, "R")):
        b.walls("SOLID_kart_barrier_%s" % nm, side, c0, 0.7, 1.2, base_drop=0.4, colors=("29292e", "4d4d52", "1f1f24"), ranges=ranges, name_fmt="%s_%02d")
        b.walls("COL_kart_%s" % nm, side, c0, 0.5, 3.2, base_drop=3.0, colors=("2f4468",) * 3, ranges=ranges, name_fmt="%s_%02d")
    for oo in os_:   # barrier end caps are implicit; add small bollards at the opening mouths
        pass
    # ---------------------------------------------------------------- bridge body (embankments + soffit)
    sa = F["sa"]; mb = MB()
    lat_e = HW + 1.5
    def zedge(i, side): return tr.z[i % N] + math.tan(tr.bank[i % N]) * side * lat_e - 0.06
    SPAN = 17.0
    i0, i1 = tr.idx(sa - 150.0), tr.idx(sa + 150.0)
    seq = [(i % N) for i in range(tr.idx(sa - 150), tr.idx(sa - 150) + int(300 / tr.ds))]
    for k in range(0, len(seq) - 2, 2):
        i, j = seq[k], seq[k + 2]
        sm = ((i * tr.ds - sa + Lk / 2) % Lk) - Lk / 2
        if max(tr.z[i], tr.z[j]) < 0.4: continue
        for side in (1, -1):
            A_, B_ = b.P(i, side * lat_e), b.P(j, side * lat_e)
            ze_i, ze_j = zedge(i, side), zedge(j, side)
            n_out = (side * tr.nx[i], side * tr.ny[i], 0)
            if abs(sm) > SPAN:
                mb.face([(A_[0], A_[1], 0.0), (B_[0], B_[1], 0.0), (B_[0], B_[1], ze_j), (A_[0], A_[1], ze_i)], "9e9c94" if (k // 2) % 2 else "8b8f93", hint=n_out)
            else:
                mb.face([(A_[0], A_[1], ze_i - 1.0), (B_[0], B_[1], ze_j - 1.0), (B_[0], B_[1], ze_j), (A_[0], A_[1], ze_i)], "9e9c94", hint=n_out)
        if abs(sm) <= SPAN:
            Pa, Pb, Pc, Pd = b.P(i, -lat_e, -1.06), b.P(i, lat_e, -1.06), b.P(j, lat_e, -1.06), b.P(j, -lat_e, -1.06)
            mb.face([Pa, Pb, Pc, Pd], "6f7f95", hint=(0, 0, -1))
    for sgn, ss in ((1, sa - SPAN), (-1, sa + SPAN)):   # end caps of the embankment towards the opening
        i = tr.idx(ss)
        pa, pb = b.P(i, -lat_e), b.P(i, lat_e)
        zi_a, zi_b = zedge(i, -1), zedge(i, 1)
        mb.face([(pa[0], pa[1], 0), (pb[0], pb[1], 0), (pb[0], pb[1], zi_b - 1.0), (pa[0], pa[1], zi_a - 1.0)], "8b8f93", hint=(-sgn * tr.tx[i] * -1 if False else (sgn * tr.tx[i]) * -1, (sgn * tr.ty[i]) * -1, 0)) if False else None
        mb.face([(pa[0], pa[1], 0), (pb[0], pb[1], 0), (pb[0], pb[1], zi_b - 1.0), (pa[0], pa[1], zi_a - 1.0)], "8b8f93", hint=(sgn * tr.tx[i], sgn * tr.ty[i], 0))
    add_(mb, "SOLID_kart_bridge")
    # ---------------------------------------------------------------- start line + portal
    mb = MB()
    for lane in range(-7, 7):
        for rk in range(2):
            col = "f2f2ed" if (lane + rk) % 2 == 0 else "1f1f24"
            i, j = tr.idx(rk * 1.0), tr.idx(rk * 1.0 + 1.0)
            mb.face([b.P(i, lane, 0.015), b.P(i, lane + 1.0, 0.015), b.P(j, lane + 1.0, 0.015), b.P(j, lane, 0.015)], col, hint=UP)
    add_(mb, "DECO_kart_startline")
    mb = MB(); i0_ = tr.idx(0.0); ang = math.atan2(tr.ty[i0_], tr.tx[i0_])
    for side in (-1, 1):
        x, y, z = b.P(i0_, side * (c0 + 1.8)); obox(mb, x, y, ang, 0.5, 0.5, z - 0.3, z + 7.6, "d91f1f")
    x, y, z = b.P(i0_, 0.0)
    obox(mb, x, y, ang, 0.7, c0 + 2.3, z + 6.6, z + 7.8, "f2f2ed", top="d91f1f")
    add_(mb, "SOLID_kart_portal")
    # ---------------------------------------------------------------- gates
    apex = auto_apex(tr, 1 / 48.0, sep=70.0)
    gates = auto_gates(apex, Lk, avoid=[(sa - 20, sa + 20)], lo=60.0, hi=110.0)
    k_ = 1
    while k_ < len(gates):
        if gates[k_] - gates[k_ - 1] < 60.0 and k_ > 1:
            mid = 0.5 * (gates[k_] + gates[k_ - 1]); gates[k_ - 1:k_ + 1] = [mid]
            if mid - gates[k_ - 2] < 60.0: gates.pop(k_ - 1)
        elif gates[k_] - gates[k_ - 1] < 60.0: gates.pop(k_)
        else: k_ += 1
    if Lk - gates[-1] < 60.0: gates.pop()
    gg_ = [g for g in gates] + [Lk]
    for k_ in range(len(gg_) - 1, 0, -1):
        if gg_[k_] - gg_[k_ - 1] > 110.0: gates.insert(k_, 0.5 * (gg_[k_] + gg_[k_ - 1]))
    gates.sort()
    for k, s in enumerate(gates):
        i = tr.idx(s); x, y, z = b.P(i, 0.0, 0.3)
        mk("MK_KART_GATE_%02d" % k, (x, y, z), face_dir_deg(tr.tx[i], tr.ty[i]))
    # ---------------------------------------------------------------- boundary
    mb = MB(); mc = MB()
    for (x0, x1, y0, y1) in ((-157, 157, 155, 155.6), (-157, 157, -155.6, -155), (155, 155.6, -155, 155), (-155.6, -155, -155, 155)):
        mb.box(x0, x1, y0, y1, -0.5, 3.0, "8d8478", top="d9c79e")
    for (x0, x1, y0, y1) in ((-158, 158, 155.6, 156.6), (-158, 158, -156.6, -155.6), (155.6, 156.6, -156, 156), (-156.6, -155.6, -156, 156)):
        mc.box(x0, x1, y0, y1, -1.0, 6.5, "2f4468")
    A.add(mb, "SOLID_fence"); A.add(mc, "COL_boundary")
    # ---------------------------------------------------------------- inside trees (SOLID trunks, DECO crowns), kerb-side only
    kdk = b.kd
    def ok_tree(x, y):
        if abs(x) < 11 or abs(y) < 11: return False
        if abs(x) < 36 and abs(y) < 36: return False
        if POOL[0] - 6 < x < POOL[1] + 6 and POOL[2] - 6 < y < POOL[3] + 6: return False
        if PARK[0] - 6 < x < PARK[1] + 40 and PARK[2] - 8 < y < PARK[3] + 8: return False
        if FIELD[0] - 8 < x < FIELD[1] + 8 and FIELD[2] - 8 < y < FIELD[3] + 8: return False
        if abs(x - SUMO_C[0]) < 30 and abs(y - SUMO_C[1]) < 30: return False
        if kdk.find((x, y, 0))[2] < 16.0: return False
        if abs(x + 140) < 30 and 70 < y < 100: return False
        return True
    mt = MB(); mcr = MB(); n = 0
    for t in range(2000):
        if n >= 34: break
        x, y = rnd.uniform(-150, 150), rnd.uniform(-150, 150)
        if not ok_tree(x, y) or not (abs(x) > 128 or abs(y) > 128 or rnd.random() < 0.2): continue
        cyl(mt, 0.0, 0, 0, 0, 0, 0, "734d29") if False else None
        rings = [ringz(circle(8, 0.35, x, y), 0.0), ringz(circle(8, 0.3, x, y), 2.2)]
        loft_out(mt, rings, ["734d29"]); mt.face(rings[-1], "5f3e22", hint=UP)
        pine(mcr, x, y, 1.6, rnd.uniform(6, 9), rnd); n += 1
    A.add(mt, "SOLID_tree_trunks"); A.add(mcr, "DECO_tree_crowns")
    # ---------------------------------------------------------------- scenery outside the fence
    mb = MB()
    for t in range(70):
        a = rnd.uniform(0, 2 * math.pi); r = rnd.uniform(1.0, 1.0)
        side = rnd.choice(("x", "y")); u = rnd.uniform(-185, 185); v = rnd.choice((-1, 1)) * rnd.uniform(160, 190)
        x, y = (v, u) if side == "x" else (u, v)
        pine(mb, x, y, -0.2, rnd.uniform(8, 14), rnd)
    A.add(mb, "DECO_scenery_trees")
    mb = MB()
    for k in range(14):
        a = 2 * math.pi * k / 14 + rnd.uniform(-0.1, 0.1); rr = rnd.uniform(205, 225); px, py = rr * math.cos(a), rr * math.sin(a)
        H = rnd.uniform(25, 55); R_ = rnd.uniform(40, 62)
        rings = [ringz(circle(8, R_, px, py, a), -1.0), ringz(circle(8, R_ * 0.5, px, py, a), H * 0.6), ringz(circle(8, 2.0, px, py, a), H)]
        loft_out(mb, rings, ["3f7a3a", "6ead4d"], cap_bottom="3f7a3a")
    A.add(mb, "DECO_hills")
    mb = MB(); wy = 184.0
    for k in range(24):
        a0, a1 = 2 * math.pi * k / 24, 2 * math.pi * (k + 1) / 24
        p0 = (-40 + 24 * math.cos(a0), 28 + 24 * math.sin(a0)); p1 = (-40 + 24 * math.cos(a1), 28 + 24 * math.sin(a1))
        for yy, hint in ((wy - 0.4, (0, -1, 0)), (wy - 0.4, (0, 1, 0))):
            mb.face([(p0[0], wy - 0.4, p0[1]), (p1[0], wy - 0.4, p1[1]), (p1[0], wy + 0.4, p1[1]), (p0[0], wy + 0.4, p0[1])], "f2f2ed" if k % 2 else "d91f1f", away=(-40, wy, 28))
        if k % 2 == 0:
            obox(mb, -40 + 24 * math.cos(a0), wy, 0, 1.2, 1.0, 28 + 24 * math.sin(a0) - 1.2, 28 + 24 * math.sin(a0) + 0.2, ["f5cc1a", "1f66d9", "1a8c40", "f2801a"][k % 4])
        s0 = (-40 + 1.25 * math.cos(a0), 28 + 1.25 * math.sin(a0))   # spokes start at the hub: they used to overlap each other at the axle
        mb.face([(s0[0], wy - 0.15, s0[1]), (p0[0], wy - 0.15, p0[1]), (p0[0] + 0.3, wy - 0.15, p0[1]), (s0[0] + 0.3, wy - 0.15, s0[1])], "9e9c94", hint=(0, -1, 0))
    obox(mb, -40, wy, 0, 1.25, 0.35, 26.75, 29.25, "7a7f86")   # hub
    obox(mb, -52, wy, 0, 0.4, 1.4, 0, 28, "7a7f86"); obox(mb, -28, wy, 0, 0.4, 1.4, 0, 28, "7a7f86"); obox(mb, -40, wy, 0, 12.0, 0.4, 26, 28.4, "7a7f86")
    A.add(mb, "DECO_ferris_wheel")
    mb = MB()
    for k in range(26):
        x, y, z = rnd.uniform(-150, 150), rnd.uniform(-150, 150), rnd.uniform(45, 90); col = ["d91f1f", "f5cc1a", "1f66d9", "1a8c40", "f2801a", "ff2bd6"][k % 6]
        rings = [ringz(circle(6, 0.2, x, y), z - 2.2), ringz(circle(6, 1.6, x, y), z), ringz(circle(6, 0.2, x, y), z + 2.4)]
        loft_out(mb, rings, [col, col]); obox(mb, x, y, 0, 0.02, 0.02, z - 8.0, z - 2.2, "f2f2ed")
    A.add(mb, "DECO_balloons")
    # A few soft cumulus over the park, drifting high (the sky itself draws the far clouds): rounded puffs, no boxes.
    mb = MB(); r4 = random.Random(3)
    for k in range(9):
        D.soft_cloud(mb, r4, r4.uniform(-220, 220), r4.uniform(-220, 220), r4.uniform(100, 140) + 0.4 * k, r4.uniform(40, 70), ("f2f2ed", "ededeb"))
    A.add(mb, "DECO_clouds")
    # ---------------------------------------------------------------- breakables
    for x in range(-24, 25, 6): brk("cone", x, -29.0)
    for oo in os_:
        i = tr.idx(oo)
        for side in (-1, 1):
            for q in (-1, 1):
                x, y, z = b.P(i + q * 5, side * 10.2); brk("cone", x, y, 0.0)
    for k in range(4):
        brk("crate", -110 + 10 * k, -57.0); brk("crate", -110 + 10 * k + 1.2, -57.0)
        brk("crate", -108 + 10 * k, -57.0 - 1.4) if False else None
    for (x, y) in ((-54, -98.0), (-54, -100.5), (-52.5, -99.0), (-52.5, -101.5)): brk("crate", x, y)
    for (x, y) in ((-110, 101.5), (-69, 101.5), (-110, 68.5), (-69, 68.5)): brk("bench", x, y, 0.0, math.pi / 2)
    for (x, y) in ((-104, 100.85), (-86, 100.85), (-104, 69), (-86, 69)): brk("planter", x, y)   # north pair clear of the loungers at y>=101.5
    for (x, y) in ((-112, 100), (-66, 100), (-88, 66)): brk("trash", x, y)
    for (x, y) in ((30.5, 10), (30.5, -10), (-30.5, -10), (-30.5, 10), (10, 30.5), (-10, 30.5)): brk("lamp", x, y)
    for (x, y) in ((50, 0), (-50, 0), (0, 50)): brk("sign", x, y)
    for x in (-10, -6, 6, 10): brk("bollard", x, -58.0)
    for (x, y) in ((16, -62), (-16, -62), (16, -88), (-16, -88)): brk("tree_small", x, y)
    for (x, y) in ((85, -120), (100, -118), (92, -128), (104, -126)): brk("piece", x, y)
    for (x, y) in ((-130, 75), (-130, 95), (-30, 60)): brk("fence", x, y)
    # ---------------------------------------------------------------- markers
    mk("MK_LOBBY_CENTER", (0, 0, 0))
    for k, (x, y) in enumerate(SPAWNS, 1): mk("MK_LOBBY_SPAWN_%d" % k, (x, y, 0.3), face_dir_deg(0, -1))
    for k, (y, h) in enumerate(((16.0, 1.6), (9.5, 1.0), (22.5, 0.6)), 1): mk("MK_PODIUM_%d" % k, (-22.0, y, h + 0.3), face_dir_deg(1, 0))
    mk("MK_BALL_SPAWN", (95.0, -125.0, 2.0))
    mk("MK_POOL_CENTER", (-90.0, 85.0, -0.5))
    mk("MK_FALL_Y", (0.0, 0.0, -BOWL_D - 8.0))
    new = L.finish(OUT)
    per, total = L.stats()
    # kart path json
    step = max(1, int(round(8.0 / tr.ds)))
    gp = []
    for o in sorted((o for o in bpy.data.objects if o.name.startswith("MK_KART_GATE_")), key=lambda o: o.name): gp += [round(float(c), 3) for c in o.matrix_world.translation]
    path = [round(float(c), 3) for i in range(0, N, step) for c in (tr.x[i], tr.y[i], tr.z[i])]
    json.dump({"gates": gp, "path": path}, open(KART_JSON, "w"))
    meta = dict(L=float(Lk), gates=[float(s) for s in gates], openings=os_, sa=float(sa), tris=total, brk=len(A.BRKS), newcells=new, per={k: v for k, v in per.items() if v > 4000})
    json.dump(meta, open(OUT.replace(".blend", ".meta.json"), "w"), default=float)
    print("BUILT", json.dumps(meta, default=float))
