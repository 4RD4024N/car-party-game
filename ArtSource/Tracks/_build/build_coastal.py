
import sys, json, os
sys.path.insert(0, r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Tracks\_build")
from track_lib2 import *
from sumo_lib import obox, person, cloud, circle, ringz, loft_out, palm
from coastal_pts import coastal_pts

OUT_BLEND = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Tracks\CoastalRoad.blend"
# COASTAL_OUT=<path.blend> builds into another file (scratch build, e.g. to patch only some objects of the shipped .blend)
OUT_BLEND = os.environ.get("COASTAL_OUT") or OUT_BLEND
SH = 1.5
SEA_Z = -2.8

def S_of(tr, x, y):
    return float(tr.s[int(np.argmin(np.hypot(tr.x - x, tr.y - y)))])

def inr(s, rs):
    return any(a <= s < b for a, b in rs)

def obox_s(mb, cx, cy, ang, hl, hw, z0, z1, color, top=None, skip=(), inward=None):
    """sumo_lib.obox with face skipping: "top", "bottom", and "in" = the side face whose outward normal points
    along vector `inward` (the face pressed against / hidden inside the body behind it)."""
    ca, sa = math.cos(ang), math.sin(ang)
    def P(sx, sy, z):
        return (cx + ca * sx * hl - sa * sy * hw, cy + sa * sx * hl + ca * sy * hw, z)
    c = (cx, cy, (z0 + z1) / 2)
    if "top" not in skip: mb.face([P(-1, -1, z1), P(1, -1, z1), P(1, 1, z1), P(-1, 1, z1)], top or color, away=c)
    if "bottom" not in skip: mb.face([P(-1, -1, z0), P(1, -1, z0), P(1, 1, z0), P(-1, 1, z0)], color, away=c)
    for (a, b) in (((1, -1), (1, 1)), ((1, 1), (-1, 1)), ((-1, 1), (-1, -1)), ((-1, -1), (1, -1))):
        if "in" in skip and inward is not None:
            m = P((a[0] + b[0]) / 2, (a[1] + b[1]) / 2, 0)
            if (m[0] - cx) * inward[0] + (m[1] - cy) * inward[1] > 1e-6:
                continue
        mb.face([P(a[0], a[1], z0), P(b[0], b[1], z0), P(b[0], b[1], z1), P(a[0], a[1], z1)], color, away=c)

def cloud_nz(mb, rnd, cx, cy, cz, s, cols):
    """sumo_lib.cloud (same random stream) but every puff's flat bottom is lifted by a growing 6 cm step so the
    overlapping puffs no longer share one bottom plane (z-fight seen from below)."""
    for k in range(rnd.randint(3, 5)):
        dx, dy = rnd.uniform(-s, s), rnd.uniform(-s, s)
        w, h, d = s * rnd.uniform(0.7, 1.3), s * rnd.uniform(0.25, 0.4), s * rnd.uniform(0.5, 0.9)
        mb.box(cx + dx - w / 2, cx + dx + w / 2, cy + dy - d / 2, cy + dy + d / 2, cz + 0.06 * k, cz + h, cols[k % len(cols)])

def make_track():
    pts = coastal_pts()
    t0 = TrackXY(pts, [(0, 0)], [(0, 16)])
    S = lambda x, y: S_of(t0, x, y); L_ = t0.L; f = lambda x, y: S(x, y) / L_
    z_ctrl = [(0, 0), (f(235, -272), 0), (f(292, -225), 3), (f(298, -112), 12), (f(150, -90), 17), (f(92, -2), 24), (f(214, 50), 31), (f(318, 130), 38), (f(178, 295), 44),
              (f(95, 322), 45), (f(-60, 284), 43), (f(-250, 334), 35), (f(-425, 246), 28), (f(-478, 62), 21), (f(-458, -120), 14), (f(-392, -254), 6),
              (f(-335, -280), 1.8), (f(-270, -302), 0.8), (f(-200, -308), 0.0), (f(-120, -305), 0.0), (f(-30, -301), 0.0), (f(235, -272), 0.0)]
    z_ctrl.sort()
    w_ctrl = [(0, 20), (f(235, -272), 20), (f(292, -225), 16), (f(-270, -302), 16), (f(-215, -308), 20), (f(-30, -301), 20)]
    w_ctrl.sort()
    tr = TrackXY(pts, z_ctrl, w_ctrl, bank_max=4.0, bank_gain=300.0, zsig=60.0, wsig=15.0)
    F = dict(
        quay=[(S(-30, -301), L_), (0.0, S(235, -272))],
        breakwater=[(S(-200, -308), S(-30, -301))],
        boardwalk=[(S(-335, -280), S(-200, -308))],
        town=[(S(235, -272), S(178, 295))],
        hill=[(S(178, 295), S(20, 285))],
        cliff=[(S(20, 285), S(-392, -254))],
        sea_right=[(S(95, 322), S(-200, -308))] + [(S(-30, -301), L_), (0.0, S(235, -272))],
        sea_both=[(S(-200, -308), S(-30, -301))],
        light_s=S(-455, -178), mills_s=S(95, 322), hilltop=S(150, 334))
    return tr, F

def build():
    tr, F = make_track(); L_ = tr.L
    L.new_scene()
    b = Builder(tr, "CoastalRoad", sh=SH, colors=dict(asphalt="5a5a60", asphalt2="62626a", shoulder="d9c79e", line="f2f2ed", center="f5cc1a"))
    hw = lambda i: tr.w[i % tr.N] / 2
    N = tr.N
    sea_r = np.array([inr(i * tr.ds, F["sea_right"]) for i in range(N)]); sea_b = np.array([inr(i * tr.ds, F["sea_both"]) for i in range(N)])
    def over(s, c, a):
        if inr(s, F["boardwalk"]):
            if c in (2, 3, 4): return "9a5a3c" if int(s) % 2 == 0 else "b0703f"
            if c in (1, 5): return "6e4330"
            return "c8b88c"
        if inr(s, F["quay"]) or inr(s, F["breakwater"]):
            if c in (2, 3, 4): return "8b8f93" if (a // 8) % 2 == 0 else "9a9ea2"
            if c == 0 or c == 6: return "9e9c94"
        if inr(s, F["town"]):
            if c in (2, 3, 4): return "8d8478" if (a // 4) % 2 == 0 else "7d746a"
        return None
    b.color_override = over
    b.road()
    # --- collision walls
    def hfn_for(side):
        def h(i):
            i %= N
            return 4.5 if (sea_b[i] or (sea_r[i] and side == -1)) else 3.5
        return h
    for side, nm in ((1, "COL_L"), (-1, "COL_R")):
        b.walls(nm, side, lambda i: hw(i) + SH + 0.3, 0.5, 3.5, base_drop=3.0, colors=("2f4468",) * 3, hfn=hfn_for(side))
    # --- low stone walls (all along), quay wall & breakwater bodies (go below the waterline)
    skip_bw = [(0.0, F["breakwater"][0][0])] + [(F["breakwater"][0][1], L_)]
    for side, nm in ((1, "SOLID_wall_L"), (-1, "SOLID_wall_R")):
        b.walls(nm, side, lambda i: hw(i) + SH + 0.3, 0.45, 0.95, base_drop=0.4, colors=("f2f2ed", "d9c79e", "d9d9d3"), ranges=skip_bw)
    for side, nm in ((1, "SOLID_breakwater_L"), (-1, "SOLID_breakwater_R")):
        b.walls(nm, side, lambda i: hw(i) + SH + 0.3, 0.9, 0.95, base_drop=6.2, colors=("9e9c94", "d9d9d3", "8b8f93"), ranges=F["breakwater"])
    for (a_, b_) in F["quay"]:
        if b_ - a_ > 5:
            b.walls("SOLID_quaywall", -1, lambda i: hw(i) + SH + 0.3, 0.9, 0.95, base_drop=4.6, colors=("9e9c94", "d9d9d3", "8b8f93"), ranges=[(a_, b_)], name_fmt="%s_%03d")
    # soffit under breakwater and quay
    mb = MB()
    for (a_, b_) in F["breakwater"]:
        for i in range(int(a_ / tr.ds), int(b_ / tr.ds), 2):
            j = i + 2
            lat = hw(i) + SH + 0.3
            mb.face([b.P(i, -lat - 0.4, -0.6), b.P(i, lat + 0.4, -0.6), b.P(j, lat + 0.4, -0.6), b.P(j, -lat - 0.4, -0.6)], "7a7f86", hint=(0, 0, -1))
    b.add(mb, "SOLID_breakwater_soffit")
    # --- town facades (SOLID_), windows, roofs
    rnd = random.Random(12)
    mbL, mbR = MB(), MB()
    ang_at = lambda i: math.atan2(tr.ty[i % N], tr.tx[i % N])
    t0, t1 = F["town"][0]
    st = 0
    # z-fight fixes (2026-11): neighbouring houses overlap by 3.2 m along the street (11.2 m long every 8 m), so their
    # facades/backs/roofs were (near-)coplanar on flat or straight bits. Every other house is set back STAG m and its
    # roof raised ROOF_UP m; bottoms (below the road, never seen) are skipped; shutters/doors are placed in the house's
    # own frame so they always stand exactly 8/9 cm proud of their facade (on curves they used to sink into it).
    STAG, ROOF_UP = 0.12, 0.12
    for side, mb in ((1, mbL), (-1, mbR)):
        s = t0 + 4.0
        k = 0
        houses = []
        while s < t1 - 4:
            i = tr.idx(s); k += 1
            if k % 15 == 0 and side == 1:
                s += 8.0; continue
            odd = k % 2 == 1
            lat0 = hw(i) + SH + 0.95 + (STAG if odd else 0.0)
            dep = 9.0; hgt = rnd.choice([6.5, 8.0, 9.5, 11.0]); wall = "f2f2ed" if rnd.random() < 0.8 else "f3e3a0"
            x, y, z = b.P(i, side * (lat0 + dep / 2)); z -= 1.5
            roof = "c66a3d" if rnd.random() < 0.6 else "f2f2ed"
            houses.append(dict(i=i, lat0=lat0, x=x, y=y, z=z, hgt=hgt, wall=wall, roof=roof, odd=odd, zr=z + hgt + 1.5 + (ROOF_UP if odd else 0.0)))
            s += 8.0
        # odd houses: pick the first roof lift that keeps >= 8 cm from both (even) neighbours' roofs
        for hi, h in enumerate(houses):
            if not h["odd"]: continue
            nb = [houses[j]["zr"] for j in (hi - 1, hi + 1) if 0 <= j < len(houses)]
            base = h["z"] + h["hgt"] + 1.5
            for lift in (ROOF_UP, 0.27, -ROOF_UP, 0.42):
                if all(abs(base + lift - r) >= 0.08 for r in nb): break
            h["zr"] = base + lift
        for hi, h in enumerate(houses):
            i, lat0, x, y, z, hgt = h["i"], h["lat0"], h["x"], h["y"], h["z"], h["hgt"]
            ca = ang_at(i); tx_, ty_ = math.cos(ca), math.sin(ca)
            inw = (side * tr.nx[i], side * tr.ny[i])
            obox_s(mb, x, y, ca, 5.6, dep / 2, z, h["zr"], h["wall"], top=h["roof"], skip=("bottom",))
            # shutters / windows on the street-facing plane (thin boxes). A shutter near the house's end can poke into
            # the overlapping neighbour; if its top would then sit flush with that neighbour's roof, drop it 6 cm.
            nroofs = [houses[j]["zr"] for j in (hi - 1, hi + 1) if 0 <= j < len(houses)]
            def sh(xx, yy, za, zb, col):
                if any(abs(zb - r) < 0.03 for r in nroofs): za, zb = za - 0.06, zb - 0.06
                obox_s(mb, xx, yy, ca, 0.5, 0.06, za, zb, col, skip=("in",), inward=inw)
            fx, fy, _ = b.P(i, side * (lat0 - 0.02))
            for off in (-2.8, 2.8):
                xx, yy, zz = b.P(i + int(off), side * (lat0 - 0.02))
                al = (xx - fx) * tx_ + (yy - fy) * ty_
                xx, yy = fx + tx_ * al, fy + ty_ * al
                sh(xx, yy, zz + 2.2, zz + 4.3, "3380bf")
                if hgt > 8: sh(xx, yy, zz + 5.6, zz + 7.6, "1f66d9")
            xx, yy, zz = b.P(i, side * (lat0 - 0.02)); obox_s(mb, xx, yy, ca, 0.6, 0.07, zz, zz + 2.4, "734d29", skip=("bottom", "in"), inward=inw)
    b.add(mbL, "SOLID_town_L"); b.add(mbR, "SOLID_town_R")
    # --- stairs alleys, pots, awnings (decor)
    # hidden faces skipped: stair bottoms (below the road), each step's outer riser (covered by the taller next step),
    # pot bottoms and the plant's bottom (sits on the pot's top)
    mb = MB()
    for kk in range(6):
        i = tr.idx(t0 + 60 + kk * 150)
        for q in range(14):
            x, y, z = b.P(i, hw(i) + SH + 2.0 + q * 0.7); ca = ang_at(i)
            obox_s(mb, x, y, ca, 2.0, 0.35, z - 1.5, z - 1.5 + 0.5 + 0.35 * q, "d9d9d3" if q % 2 else "eae6dc",
                   skip=("bottom", "in") if q < 13 else ("bottom",), inward=(tr.nx[i], tr.ny[i]))
    for s in np.arange(t0 + 6, t1, 10.0):
        for side in (1, -1):
            i = tr.idx(s); x, y, z = b.P(i, side * (hw(i) + SH + 0.65)); ca = ang_at(i)
            obox_s(mb, x, y, ca, 0.3, 0.3, z, z + 0.45, "9a5a3c", skip=("bottom",)); obox_s(mb, x, y, ca, 0.28, 0.28, z + 0.45, z + 0.9, "f0b8c0", skip=("bottom",))
    b.add(mb, "DECO_town_details")
    # --- quay: containers (SOLID), cranes, cafes, fishing boats
    mb = MB()
    cols = ["d91f1f", "1f47b8", "f5cc1a", "1a8c40", "f2801a"]
    for (a_, b_) in F["quay"]:
        for s in np.arange(a_ + 10, b_ - 10, 20.0):
            i = tr.idx(s); x, y, z = b.P(i, hw(i) + SH + 4.0 + 3.0); 
            obox(mb, x, y, ang_at(i), 6.0, 1.3, z - 0.3, z + 2.6, cols[int(s) % 5])
            if int(s) % 3 == 0: obox(mb, x, y, ang_at(i), 6.0, 1.3, z + 2.6, z + 5.2, cols[(int(s) + 2) % 5])
    b.add(mb, "SOLID_containers")
    mb = MB(); i = tr.idx(40.0)
    for off in (-60, 90):
        x, y, z = b.P(tr.idx(off % L_), hw(0) + SH + 14.0); a = ang_at(tr.idx(off % L_))
        obox(mb, x, y, a, 1.0, 1.0, z, z + 22.0, "d91f1f"); obox(mb, x, y, a + math.pi / 2, 14.0, 0.6, z + 21.0, z + 23.0, "d91f1f")
        obox(mb, x, y, a + math.pi / 2, 0.2, 0.2, z + 3.0, z + 21.0, "4d4d52")
    b.add(mb, "DECO_cranes")
    mb = MB()
    for s in np.arange(10.0, 190.0, 16.0):
        i = tr.idx(s); x, y, z = b.P(i, hw(i) + SH + 12.0); a = ang_at(i)
        obox(mb, x, y, a, 5.0, 3.5, z, z + 3.6, "f2f2ed", top="3380bf")
        for q in (-3.0, 3.0):
            xx, yy, zz = b.P(i + int(q), hw(i) + SH + 3.0)
            obox(mb, xx, yy, a, 0.05, 0.05, zz, zz + 2.4, "7a7f86"); obox(mb, xx, yy, a, 1.2, 1.2, zz + 2.4, zz + 2.7, ["d91f1f", "f5cc1a", "1f66d9"][int(q + s) % 3])
    b.add(mb, "DECO_cafes")
    mb = MB(); rb = random.Random(3)
    for k in range(10):
        s = rb.uniform(-60, 200) % L_; i = tr.idx(s); lat = -(hw(i) + SH + rb.uniform(9, 40))
        x, y, z = b.P(i, lat); a = ang_at(i) + rb.uniform(-0.4, 0.4)
        obox(mb, x, y, a, 4.0, 1.3, SEA_Z - 0.2, SEA_Z + 1.0, ["f2f2ed", "1f47b8", "d91f1f", "f5cc1a"][k % 4], top="9a5a3c")
        obox(mb, x, y, a, 1.2, 1.0, SEA_Z + 1.0, SEA_Z + 2.4, "f2f2ed")
    for k in range(9):
        x, y = rb.uniform(-380, 350), rb.uniform(-470, -360); a = rb.uniform(0, 3.14)
        obox(mb, x, y, a, 3.0, 1.0, SEA_Z - 0.1, SEA_Z + 0.8, "f2f2ed"); obox(mb, x, y, a, 0.05, 0.05, SEA_Z + 0.8, SEA_Z + 9.0, "7a7f86")
        mb.face([(x, y, SEA_Z + 1.2), (x + 2.5 * math.cos(a), y + 2.5 * math.sin(a), SEA_Z + 1.2), (x, y, SEA_Z + 8.5)], "f2f2ed", hint=(-math.sin(a), math.cos(a), 0))
        mb.face([(x, y, SEA_Z + 1.2), (x + 2.5 * math.cos(a), y + 2.5 * math.sin(a), SEA_Z + 1.2), (x, y, SEA_Z + 8.5)], "f2f2ed", hint=(math.sin(a), -math.cos(a), 0))
    b.add(mb, "DECO_boats")
    # --- windmills on the hill, lighthouse, beach furniture
    mb = MB(); ih = tr.idx(F["hilltop"])
    for k, (s_off, lat) in enumerate(((0, 38), (90, 44), (-80, 42), (170, 40), (-170, 46), (260, 40))):
        i = tr.idx(F["hilltop"] + s_off); x, y, z = b.P(i, lat)
        rings = [ringz(circle(8, 4.0, x, y), z - 0.5), ringz(circle(8, 2.6, x, y), z + 9.0)]
        loft_out(mb, rings, ["f2f2ed"]); mb.face(rings[-1], "c66a3d", hint=(0, 0, 1))
        apex_ = [(x, y, z + 12.5)]
        ring2 = [(x + 3.0 * math.cos(a), y + 3.0 * math.sin(a), z + 9.0) for a in [2 * math.pi * q / 8 for q in range(8)]]
        for q in range(8):
            mb.face([ring2[q], ring2[(q + 1) % 8], apex_[0]], "c66a3d", away=(x, y, z + 9.0))
        for bl in range(4):
            a = bl * math.pi / 2 + 0.4 * k
            obox(mb, x + 2.6 * math.cos(a - math.pi / 2) * 0, y - 3.2, a, 0.1, 0.1, z + 9.0, z + 9.1, "f2f2ed") if False else None
            ax, ay = x + 3.2 * math.cos(math.pi / 2 * 0), y - 3.4
            ca = 0.0
            ang = a
            yb = y - 3.1 - 0.035 * bl   # each sail on its own plane: the 4 sails used to overlap at the hub (z-fight)
            mb.face([(x - 0.4, yb, z + 9.0), (x + 0.4, yb, z + 9.0), (x + 0.4 + 9.0 * math.cos(ang), yb, z + 9.0 + 9.0 * math.sin(ang)), (x - 0.4 + 9.0 * math.cos(ang), yb, z + 9.0 + 9.0 * math.sin(ang))], "eae6dc", hint=(0, -1, 0))
            mb.face([(x - 0.4, yb, z + 9.0), (x + 0.4, yb, z + 9.0), (x + 0.4 + 9.0 * math.cos(ang), yb, z + 9.0 + 9.0 * math.sin(ang)), (x - 0.4 + 9.0 * math.cos(ang), yb, z + 9.0 + 9.0 * math.sin(ang))], "eae6dc", hint=(0, 1, 0))
    b.add(mb, "DECO_windmills")
    mb = MB(); il = tr.idx(F["light_s"]); x, y, z = b.P(il, 30.0)
    zs = [z - 1.0]
    levels = [(5.2, z - 1), (4.4, z + 8), (4.0, z + 16), (3.4, z + 24), (3.0, z + 30)]
    for k in range(4):
        rings = [ringz(circle(10, levels[k][0], x, y), levels[k][1]), ringz(circle(10, levels[k + 1][0], x, y), levels[k + 1][1])]
        loft_out(mb, rings, ["d91f1f" if k % 2 == 0 else "f2f2ed"])
    mb.box(x - 2.4, x + 2.4, y - 2.4, y + 2.4, z + 30.0, z + 33.0, "f3e3a0", top="f3e3a0"); 
    top = [(x + 3.4 * math.cos(a), y + 3.4 * math.sin(a), z + 33.0) for a in [2 * math.pi * q / 8 for q in range(8)]]
    for q in range(8): mb.face([top[q], top[(q + 1) % 8], (x, y, z + 36.5)], "d91f1f", away=(x, y, z + 33.0))
    mb.face(top, "1f1f24", hint=(0, 0, -1))
    b.add(mb, "DECO_lighthouse")
    mb = MB(); rg = random.Random(31)
    for (a_, b_) in F["boardwalk"]:
        for s in np.arange(a_ + 5, b_, 12.0):
            i = tr.idx(s); lat = hw(i) + SH + rg.uniform(8, 26); x, y, z = b.P(i, lat)
            palm(mb, rg, x, y, z - 0.3, rg.uniform(5, 7))
            lat2 = hw(i) + SH + rg.uniform(6, 16); x2, y2, z2 = b.P(i + 3, lat2); a = ang_at(i)
            obox(mb, x2, y2, a, 1.0, 1.0, z2 + 0.3, z2 + 0.35, "f2f2ed")
            obox(mb, x2 - 0.2, y2, a, 1.6, 1.6, z2 + 2.2, z2 + 2.5, ["d91f1f", "f5cc1a", "1f66d9", "f2801a"][int(s) % 4]); obox(mb, x2, y2, a, 0.04, 0.04, z2 + 0.3, z2 + 2.2, "7a7f86")
            lat3 = hw(i) + SH + rg.uniform(4, 9); x3, y3, z3 = b.P(i - 2, lat3)
            obox(mb, x3, y3, a, 1.0, 0.35, z3 + 0.0, z3 + 0.45, "f2f2ed", top="1f66d9")
    b.add(mb, "DECO_beach")
    # --- sea + islands
    mb = MB()
    X0, X1, Y0, Y1 = -540.0, 440.0, -460.0, 440.0
    nx_, ny_ = 14, 13
    for ix in range(nx_):
        for iy in range(ny_):
            xa, xb = X0 + (X1 - X0) * ix / nx_, X0 + (X1 - X0) * (ix + 1) / nx_; ya, yb = Y0 + (Y1 - Y0) * iy / ny_, Y0 + (Y1 - Y0) * (iy + 1) / ny_
            mb.face([(xa, ya, SEA_Z), (xb, ya, SEA_Z), (xb, yb, SEA_Z), (xa, yb, SEA_Z)], "3380bf" if (ix + iy) % 2 else "4f7fb0", hint=(0, 0, 1))
    b.add(mb, "WATER_sea")
    mb = MB(); r3 = random.Random(5)
    for (cx_, cy_, rr, hh) in ((-500, -430, 30, 26), (380, -420, 24, 18), (420, 120, 28, 22), (-100, 410, 26, 20), (-520, 300, 22, 16)):
        rings = [ringz(circle(8, rr, cx_, cy_), SEA_Z - 3), ringz(circle(8, rr * 0.8, cx_, cy_), SEA_Z + 1.5), ringz(circle(8, rr * 0.4, cx_, cy_), SEA_Z + hh), ringz(circle(8, 1.0, cx_, cy_), SEA_Z + hh + 2)]
        loft_out(mb, rings, ["9a5a3c", "8d8478", "6ead4d"])
    b.add(mb, "DECO_sea_islands")
    # --- ground
    kd = b.kd
    def ground(x, y):
        near = kd.find((x, y, 0)); i = near[1]; d = near[2]
        side = (x - tr.x[i]) * tr.nx[i] + (y - tr.y[i]) * tr.ny[i]
        gap = max(0.0, d - (hw(i) + SH + 1.0))
        if sea_b[i] or (sea_r[i] and side < 0): z = tr.z[i] - 0.8 - 0.85 * gap
        else: z = tr.z[i] - 0.8 - 0.1 * max(0.0, gap - 40.0)
        return max(z, -6.0)
    xs = np.arange(X0 + 20, X1 - 20, 14.0); ys = np.arange(Y0 + 20, Y1 - 20, 14.0)
    Gm = np.zeros((len(ys), len(xs)))
    for iy, y in enumerate(ys):
        for ix, x in enumerate(xs): Gm[iy, ix] = ground(x, y)
    mb = MB()
    for iy in range(len(ys) - 1):
        for ix in range(len(xs) - 1):
            q = [(xs[ix], ys[iy], Gm[iy, ix]), (xs[ix + 1], ys[iy], Gm[iy, ix + 1]), (xs[ix + 1], ys[iy + 1], Gm[iy + 1, ix + 1]), (xs[ix], ys[iy + 1], Gm[iy + 1, ix])]
            if max(p[2] for p in q) < SEA_Z - 0.3: continue
            zc = sum(p[2] for p in q) / 4
            col = "e6d3a8" if zc < 1.5 else ("d8c68a" if zc < 8 else ("8fc35a" if zc < 30 else "8a8a4a"))
            mb.face(q, col, hint=(0, 0, 1))
    b.add(mb, "DECO_ground")
    mbt = MB(); nt = 0; tries = 0
    while nt < 450 and tries < 20000:
        tries += 1
        x, y = rnd.uniform(xs[0] + 20, xs[-1] - 20), rnd.uniform(ys[0] + 20, ys[-1] - 20)
        near = kd.find((x, y, 0))
        if near[2] < 22.0 or near[2] > 160: continue
        zz = ground(x, y)
        if zz < 1.0: continue
        from track_lib2 import pine
        pine(mbt, x, y, zz, rnd.uniform(5, 9), rnd); nt += 1
    b.add(mbt, "DECO_trees_01")
    mb = MB(); r4 = random.Random(9)
    for k in range(10):
        cloud_nz(mb, r4, r4.uniform(-500, 420), r4.uniform(-420, 420), r4.uniform(110, 170), r4.uniform(20, 34), ["f3e3a0", "f6c9a8", "f0b8c0"])
    b.add(mb, "DECO_clouds")
    # --- start line, gates, spawns
    mb = MB()
    for lane in range(-10, 10):
        for rk in range(2):
            col = "f2f2ed" if (lane + rk) % 2 == 0 else "1f1f24"
            i = tr.idx(rk * 1.0); j = tr.idx(rk * 1.0 + 1.0)
            mb.face([b.P(i, lane * 1.0, 0.015), b.P(i, lane + 1.0, 0.015), b.P(j, lane + 1.0, 0.015), b.P(j, lane * 1.0, 0.015)], col, hint=(0, 0, 1))
    b.add(mb, "DECO_startline")
    req = auto_apex(tr, 1 / 70.0)
    gates = auto_gates(sorted(req), L_)
    for s in gates: b.gate(s)
    b.spawns(); b.fall_marker()
    # --- breakables
    for k in range(8): b.brk_add("crate", 20 + (k // 2) * 6 + 90 * (k % 2), (hw(0) - 1.7) * (1 if k % 2 else -1))
    for k in range(6): b.brk_add("barrier", 150 + 10 * k, -(hw(0) - 1.5) if k % 2 else hw(0) - 1.5)
    for k in range(6):
        s = F["town"][0][0] + 40 + 140 * k; i = tr.idx(s)
        b.brk_add("trash", s, hw(i) + 0.7); b.brk_add("bench", s + 20, -(hw(i) + 0.8)); b.brk_add("lamp", s + 10, hw(i) + 0.8); b.brk_add("lamp", s + 30, -(hw(i) + 0.8))
    for k in range(8):
        s = F["boardwalk"][0][0] + 10 + k * 16; i = tr.idx(s); b.brk_add("fence", s, (hw(i) + 0.6) * (1 if k % 2 else -1))
    for k in range(6):
        s = F["cliff"][0][0] + 120 + 200 * k; i = tr.idx(s); b.brk_add("sign", s, -(hw(i) + 0.7))
    new = L.finish(OUT_BLEND)
    per, total = L.stats()
    meta = dict(gates=[float(s) for s in gates], brk=len(b.brk), tris=total, L=float(tr.L), newcells=new, F={k: v for k, v in F.items()})
    json.dump(meta, open(OUT_BLEND.replace(".blend", ".meta.json"), "w"), default=float)
    print("BUILT", json.dumps({k: meta[k] for k in ("gates", "brk", "tris", "L", "newcells")}, default=float))

from track_lib2 import auto_gates, auto_apex
if __name__ == "__main__":
    build()
