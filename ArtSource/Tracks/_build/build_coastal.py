
# Ege Sahil Yolu: a wide, party-game version of the Circuit de Monaco dressed as an Aegean harbour town (clockwise).
# Boulevard start straight -> Sainte Devote -> Beau Rivage climb -> Massenet / Casino -> Mirabeau -> Grand Hotel
# hairpin -> Mirabeau Bas / Portier -> curving seafront tunnel -> Nouvelle Chicane -> Tabac -> swimming pool chicanes
# -> La Rascasse -> Anthony Noghes. Centre line: coastal_pts.py. Road >= 16 m everywhere (22 m in the hairpin).
#   blender -b --factory-startup --python build_coastal.py
import sys, json, os
sys.path.insert(0, r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Tracks\_build")
from track_lib2 import *
from sumo_lib import obox, person, cloud, circle, ringz, loft_out, palm
from coastal_pts import coastal_pts, coastal_marks

OUT_BLEND = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Tracks\CoastalRoad.blend"
# COASTAL_OUT=<path.blend> builds into another file (scratch build, e.g. to patch only some objects of the shipped .blend)
OUT_BLEND = os.environ.get("COASTAL_OUT") or OUT_BLEND
SH = 1.5
SEA_Z = -2.8
TUNNEL_H = 8.0          # tunnel ceiling above the road centre (no collider: DECO_, as the old track had no roof at all)
X0, X1, Y0, Y1 = -580.0, 580.0, -580.0, 600.0   # sea / ground extent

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
    pts = coastal_pts(); M = coastal_marks()
    t0 = TrackXY(pts, [(0, 0)], [(0, 16)])
    L_ = t0.L
    S = lambda nm: S_of(t0, *M[nm]); f = lambda nm: S(nm) / L_
    # heights (m): flat harbour / boulevard, ~7 % up Beau Rivage to the Casino (36 m), down past Mirabeau and the
    # hairpin to the sea at Portier, gently down through the tunnel to the harbour
    z_ctrl = [(0.0, 0.0), (f("devote_in"), 0.4), (f("devote_out"), 1.2), (f("rivage_a"), 8.5), (f("rivage_b"), 17.0),
              (f("massenet_in"), 30.0), (f("massenet_out"), 34.5), (f("casino_in"), 35.5), (f("casino_out"), 36.0),
              (f("mirabeau_in"), 30.0), (f("mirabeau_out"), 28.0), (f("hairpin_in"), 22.0), (f("hairpin_out"), 20.5),
              (f("mbas_in"), 15.5), (f("mbas_out"), 13.5), (f("portier_in"), 9.0), (f("portier_out"), 7.5),
              (f("tunnel_in"), 6.5), (f("tunnel_mid"), 3.6), (f("tunnel_out"), 2.6), (f("chicane_in"), 0.8),
              (f("chicane_out"), 0.3), (f("tabac_in"), 0.0), (f("noghes_out"), 0.0)]
    z_ctrl.sort()
    # widths (m): 20 on the boulevard (start grid), 16 minimum, wider through the slow corners, 22 in the hairpin
    W = [("noghes_out", 20), ("devote_in", 20), ("devote_out", 18), ("rivage_a", 16), ("massenet_in", 16), ("casino_in", 17),
         ("casino_out", 17), ("mirabeau_in", 17), ("mirabeau_out", 18)]
    w_ctrl = [(f(n), v) for n, v in W]
    sh_in, sh_out = S("hairpin_in"), S("hairpin_out")
    w_ctrl += [((sh_in - 45) / L_, 18), ((sh_in - 10) / L_, 22), ((sh_out + 10) / L_, 22), ((sh_out + 45) / L_, 17),
               (f("mbas_out"), 17), (f("portier_in"), 17), (f("portier_out"), 17), (f("tunnel_in"), 16),
               (f("chicane_in"), 16), (f("tabac_in"), 16), (f("tabac_out"), 17), (f("pool1_in"), 16),
               (f("pool2_out"), 16), (f("rascasse_in"), 18), (f("rascasse_out"), 18), (f("noghes_in"), 18)]
    w_ctrl.append((0.0, 20))
    w_ctrl.sort()
    tr = TrackXY(pts, z_ctrl, w_ctrl, bank_max=4.0, bank_gain=300.0, zsig=30.0, wsig=8.0)
    F = dict(
        boulevard=[(S("noghes_out"), L_), (0.0, S("devote_in"))],
        town=[(S("devote_out"), S("portier_in"))],
        hill=[(S("massenet_in"), S("mirabeau_in"))],
        seafront=[(S("portier_out"), S("tunnel_in"))],
        tunnel=[(S("tunnel_in") + 10.0, S("tunnel_mid") + 45.0)],
        quay=[(S("chicane_in") - 40.0, S("noghes_out"))],
        pool=[(S("pool1_in"), S("rascasse_in"))],
        sea_left=[(S("portier_in"), S("noghes_out"))],
        hilltop=S("casino_in"), hotel=[(S("tunnel_in") + 70.0, S("tunnel_in") + 260.0)],
        marks={k: S(k) for k in M})
    return tr, F

def build():
    tr, F = make_track(); L_ = tr.L
    L.new_scene()
    b = Builder(tr, "CoastalRoad", sh=SH, colors=dict(asphalt="5a5a60", asphalt2="62626a", shoulder="d9c79e", line="f2f2ed", center="f5cc1a"))
    hw = lambda i: tr.w[i % tr.N] / 2
    N = tr.N
    kd = b.kd
    MS = F["marks"]
    sea_l = np.array([inr(i * tr.ds, F["sea_left"]) for i in range(N)])
    ang_at = lambda i: math.atan2(tr.ty[i % N], tr.tx[i % N])

    def clear(x, y, need=0.9):
        """True if (x, y) is at least `need` m outside every bit of road + shoulder (any leg of the loop)."""
        for (co, j, d) in kd.find_range((x, y, 0), 32.0):
            if d < hw(j) + SH + need: return False
        return True
    def box_clear(cx, cy, ang, hl, hw_, need=0.9):
        ca, sa = math.cos(ang), math.sin(ang)
        for sx in (-1, 0, 1):
            for sy in (-1, 0, 1):
                if not clear(cx + ca * sx * hl - sa * sy * hw_, cy + sa * sx * hl + ca * sy * hw_, need): return False
        return True
    keepout = []        # (x, y, r): no trees here (pool, hotel, windmills, moles...)

    def over(s, c, a):
        if inr(s, F["quay"]):
            if c in (2, 3, 4): return "8b8f93" if (a // 8) % 2 == 0 else "9a9ea2"
            if c == 0 or c == 6: return "9e9c94"
        if inr(s, F["town"]):
            if c in (2, 3, 4): return "8d8478" if (a // 4) % 2 == 0 else "7d746a"
        return None
    b.color_override = over
    b.road()
    # --- collision walls (taller on the sea side)
    def hfn_for(side):
        def h(i):
            i %= N
            return 4.5 if (sea_l[i] and side == 1) else 3.5
        return h
    for side, nm in ((1, "COL_L"), (-1, "COL_R")):
        b.walls(nm, side, lambda i: hw(i) + SH + 0.3, 0.5, 3.5, base_drop=3.0, colors=("2f4468",) * 3, hfn=hfn_for(side))
    # --- low white walls; on the sea side the stone sea/quay wall instead, its body going down below the water
    sl0, sl1 = F["sea_left"][0]
    b.walls("SOLID_wall_L", 1, lambda i: hw(i) + SH + 0.3, 0.45, 0.95, base_drop=0.4, colors=("f2f2ed", "d9c79e", "d9d9d3"), ranges=[(0.0, sl0), (sl1, L_)])
    b.walls("SOLID_wall_R", -1, lambda i: hw(i) + SH + 0.3, 0.45, 0.95, base_drop=0.4, colors=("f2f2ed", "d9c79e", "d9d9d3"))
    b.walls("SOLID_quaywall", 1, lambda i: hw(i) + SH + 0.3, 0.9, 0.95, base_drop=13.0, colors=("9e9c94", "d9d9d3", "8b8f93"), ranges=[(sl0, sl1)])

    # --- curved strips along the road (tunnel, hotel, grandstand)
    def strip(mb, s0, s1, la, lb, za, zb, col, faces=("in", "out", "top", "bot", "e0", "e1"), cols=None, step=2):
        """Box following the centre line from s0 to s1 between laterals la < lb (+ = left), heights za..zb above the
        road centre. faces picks which of its 6 sides are made ("in" = the la side, "out" = the lb side)."""
        cols = cols or {}
        i0, i1 = int(round(s0 / tr.ds)), int(round(s1 / tr.ds))
        idx = list(range(i0, i1 + 1, step))
        if idx[-1] != i1: idx.append(i1)
        def Q(i, lat, dz):
            i %= N
            return (tr.x[i] + tr.nx[i] * lat, tr.y[i] + tr.ny[i] * lat, tr.z[i] + dz)
        for a in range(len(idx) - 1):
            i, j = idx[a], idx[a + 1]
            nrm = (tr.nx[i % N], tr.ny[i % N], 0)
            if "in" in faces: mb.face([Q(i, la, za), Q(j, la, za), Q(j, la, zb), Q(i, la, zb)], cols.get("in", col), hint=(-nrm[0], -nrm[1], 0))
            if "out" in faces: mb.face([Q(i, lb, za), Q(j, lb, za), Q(j, lb, zb), Q(i, lb, zb)], cols.get("out", col), hint=nrm)
            if "top" in faces: mb.face([Q(i, la, zb), Q(j, la, zb), Q(j, lb, zb), Q(i, lb, zb)], cols.get("top", col), hint=(0, 0, 1))
            if "bot" in faces: mb.face([Q(i, la, za), Q(j, la, za), Q(j, lb, za), Q(i, lb, za)], cols.get("bot", col), hint=(0, 0, -1))
        for (i, sg, key) in ((idx[0], -1, "e0"), (idx[-1], 1, "e1")):
            if key in faces:
                mb.face([Q(i, la, za), Q(i, lb, za), Q(i, lb, zb), Q(i, la, zb)], cols.get(key, col), hint=(sg * tr.tx[i % N], sg * tr.ty[i % N], 0))

    # --- the tunnel along the sea (Portier -> harbour), curving right; roof and walls are DECO (no collider)
    ts0, ts1 = F["tunnel"][0]
    lw_max = max(hw(tr.idx(s)) for s in np.arange(ts0, ts1, 2.0)) + SH + 0.3
    mb = MB()
    strip(mb, ts0, ts1, -(lw_max + 0.6), lw_max + 0.6, TUNNEL_H, TUNNEL_H + 1.2, "9e9c94", cols=dict(bot="4d4d52", top="8d8478", e0="d9d9d3", e1="d9d9d3"))
    for side in (1, -1):
        la, lb = (lw_max + 0.1, lw_max + 0.6) if side == 1 else (-(lw_max + 0.6), -(lw_max + 0.1))
        strip(mb, ts0, ts1, la, lb, 0.95, TUNNEL_H, "d9d9d3", faces=("in", "out", "bot", "e0", "e1"), cols={"out" if side == 1 else "in": "9e9c94"})
    b.add(mb, "DECO_tunnel")
    mb = MB()      # strip lights 5 cm under the ceiling, a lane line of them every 12 m
    for s in np.arange(ts0 + 6.0, ts1 - 4.0, 12.0):
        i = tr.idx(s)
        for lat in (-4.0, 4.0):
            x, y, _ = b.P(i, lat)
            obox_s(mb, x, y, ang_at(i), 1.6, 0.25, tr.z[i] + TUNNEL_H - 0.17, tr.z[i] + TUNNEL_H - 0.05, "f3e3a0")
    b.add(mb, "DECO_tunnel_lights")
    # the grand hotel built over the tunnel, its block running inland (base down to the ground on the land side)
    hs0, hs1 = F["hotel"][0]
    mb = MB()
    strip(mb, hs0, hs1, -(lw_max + 22.0), lw_max + 0.6, TUNNEL_H + 1.2, TUNNEL_H + 24.0, "f2f2ed", faces=("in", "out", "top", "e0", "e1"), cols=dict(top="c66a3d"))
    strip(mb, hs0, hs1, -(lw_max + 22.0), -(lw_max + 0.7), -6.0, TUNNEL_H + 1.2, "f2f2ed", faces=("in", "e0", "e1"))
    for k in range(5):      # balcony window bands on the sea face, 8 cm proud
        z0 = TUNNEL_H + 3.0 + 4.0 * k
        strip(mb, hs0 + 3.0, hs1 - 3.0, lw_max + 0.6, lw_max + 0.68, z0, z0 + 1.6, "3380bf", faces=("out", "top", "bot", "e0", "e1"))
    b.add(mb, "DECO_hotel")
    for s in np.arange(hs0, hs1, 15.0):
        x, y, _ = b.P(tr.idx(s), -(lw_max + 11.0)); keepout.append((x, y, 16.0))

    # --- town facades (SOLID_), windows, roofs: Sainte Devote up to Portier, both sides, clear of every road leg
    rnd = random.Random(12)
    mbL, mbR = MB(), MB()
    t0, t1 = F["town"][0]
    # z-fight fixes (2026-11): neighbouring houses overlap by 3.2 m along the street (11.2 m long every 8 m), so their
    # facades/backs/roofs were (near-)coplanar on flat or straight bits. Every other house is set back STAG m and its
    # roof raised ROOF_UP m; bottoms (below the road, never seen) are skipped; shutters/doors are placed in the house's
    # own frame so they always stand exactly 8/9 cm proud of their facade (on curves they used to sink into it).
    STAG, ROOF_UP = 0.12, 0.12
    dep = 9.0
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
            hgt = rnd.choice([6.5, 8.0, 9.5, 11.0]); wall = "f2f2ed" if rnd.random() < 0.8 else "f3e3a0"
            x, y, z = b.P(i, side * (lat0 + dep / 2)); z -= 1.5
            roof = "c66a3d" if rnd.random() < 0.6 else "f2f2ed"
            s += 8.0
            if not box_clear(x, y, ang_at(i), 5.6, dep / 2, 0.85): continue
            houses.append(dict(i=i, lat0=lat0, x=x, y=y, z=z, hgt=hgt, wall=wall, roof=roof, odd=odd, zr=z + hgt + 1.5 + (ROOF_UP if odd else 0.0)))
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
    # --- stairs alleys, pots (decor)
    # hidden faces skipped: stair bottoms (below the road), each step's outer riser (covered by the taller next step),
    # pot bottoms and the plant's bottom (sits on the pot's top)
    mb = MB()
    for kk in range(8):
        i = tr.idx(t0 + 60 + kk * 150)
        if not clear(*b.P(i, hw(i) + SH + 2.0 + 13 * 0.7)[:2], 2.5): continue
        for q in range(14):
            x, y, z = b.P(i, hw(i) + SH + 2.0 + q * 0.7); ca = ang_at(i)
            obox_s(mb, x, y, ca, 2.0, 0.35, z - 1.5, z - 1.5 + 0.5 + 0.35 * q, "d9d9d3" if q % 2 else "eae6dc",
                   skip=("bottom", "in") if q < 13 else ("bottom",), inward=(tr.nx[i], tr.ny[i]))
    for s in np.arange(t0 + 6, t1, 10.0):
        for side in (1, -1):
            i = tr.idx(s); x, y, z = b.P(i, side * (hw(i) + SH + 0.65)); ca = ang_at(i)
            if not clear(x, y, 0.3): continue
            obox_s(mb, x, y, ca, 0.3, 0.3, z, z + 0.45, "9a5a3c", skip=("bottom",)); obox_s(mb, x, y, ca, 0.28, 0.28, z + 0.45, z + 0.9, "f0b8c0", skip=("bottom",))
    b.add(mb, "DECO_town_details")

    # --- the boulevard: cafes and palms on the town side, the grandstand on the infield side
    mb = MB(); rg = random.Random(31)
    for s in np.arange(30.0, F["boulevard"][1][1] - 30.0, 16.0):
        i = tr.idx(s); x, y, z = b.P(i, hw(i) + SH + 12.0); a = ang_at(i)
        obox(mb, x, y, a, 5.0, 3.5, z, z + 3.6, "f2f2ed", top="3380bf")
        for q in (-3.0, 3.0):
            xx, yy, zz = b.P(i + int(q), hw(i) + SH + 3.0)
            obox(mb, xx, yy, a, 0.05, 0.05, zz, zz + 2.4, "7a7f86"); obox(mb, xx, yy, a, 1.2, 1.2, zz + 2.4, zz + 2.7, ["d91f1f", "f5cc1a", "1f66d9"][int(q + s) % 3])
    b.add(mb, "DECO_cafes")
    mb = MB()
    for (a_, b_) in F["boulevard"]:
        for s in np.arange(a_ + 6.0, b_ - 4.0, 18.0):
            i = tr.idx(s); x, y, z = b.P(i, hw(i) + SH + 7.0)
            if clear(x, y, 3.0): palm(mb, rg, x, y, z - 0.3, rg.uniform(6, 8))
    b.add(mb, "DECO_palms")
    mb = MB()
    for s in np.arange(40.0, F["boulevard"][1][1] - 60.0, 24.0):
        i = tr.idx(s); a = ang_at(i)
        for q in range(6):
            lat = -(hw(i) + SH + 2.5 + q * 1.4)
            x, y, z = b.P(i, lat)
            obox_s(mb, x, y, a, 12.0, 0.7, z - 1.0, z + 0.6 + 0.75 * q, "d9d9d3" if q % 2 else "eae6dc",
                   skip=("bottom", "in") if q < 5 else ("bottom",), inward=(-tr.nx[i], -tr.ny[i]))
            seat = ["d91f1f", "1f66d9", "f5cc1a"][(q + int(s // 24)) % 3]
            obox_s(mb, x, y, a, 11.6, 0.2, z + 0.6 + 0.75 * q, z + 0.6 + 0.75 * q + 0.35, seat, skip=("bottom",))
        x, y, z = b.P(i, -(hw(i) + SH + 2.5 + 5 * 1.4)); keepout.append((x, y, 14.0))
        x, y, z = b.P(i, -(hw(i) + SH + 2.5 + 5 * 1.4 + 0.35))
        obox(mb, x, y, a, 12.0, 0.15, z + 4.35, z + 9.0, "f2f2ed")                       # back wall
        x, y, z = b.P(i, -(hw(i) + SH + 2.5 + 3.5))
        obox(mb, x, y, a, 12.2, 4.4, z + 9.0, z + 9.3, "1f47b8")                          # roof
    b.add(mb, "DECO_grandstand")

    # --- the swimming pool in the infield (beside the pool chicanes), sun loungers / umbrellas along the pool section
    pa, pb_ = F["pool"][0]
    i = tr.idx(0.5 * (pa + pb_)); a = ang_at(i)
    lat = -(hw(i) + SH + 4.0 + 13.0)
    px, py, pz = b.P(i, lat); pz = -0.8
    mb = MB()
    obox_s(mb, px, py, a, 26.0, 9.0, pz - 0.2, pz + 0.45, "f2f2ed", skip=("bottom",))
    mb2 = MB()
    obox_s(mb2, px, py, a, 24.5, 7.5, pz + 0.45, pz + 0.52, "3380bf", skip=("bottom",))
    keepout.append((px, py, 30.0))
    for (a_, b_) in F["pool"]:
        for s in np.arange(a_ + 5, b_, 12.0):
            i = tr.idx(s); a = ang_at(i)
            x2, y2, z2 = b.P(i + 3, -(hw(i) + SH + 3.5))
            obox(mb, x2, y2, a, 1.0, 1.0, z2 + 0.3, z2 + 0.35, "f2f2ed")
            obox(mb, x2 - 0.2, y2, a, 1.6, 1.6, z2 + 2.2, z2 + 2.5, ["d91f1f", "f5cc1a", "1f66d9", "f2801a"][int(s) % 4]); obox(mb, x2, y2, a, 0.04, 0.04, z2 + 0.3, z2 + 2.2, "7a7f86")
            x3, y3, z3 = b.P(i - 2, -(hw(i) + SH + 2.6))
            obox(mb, x3, y3, a, 1.0, 0.35, z3 + 0.0, z3 + 0.45, "f2f2ed", top="1f66d9")
    b.add(mb, "DECO_beach"); b.add(mb2, "DECO_pool_water")

    # --- harbour moles (SOLID, out of reach behind the sea wall), containers, cranes, the lighthouse
    M = coastal_marks()
    xs_c = M["chicane_in"][0]; yq = M["chicane_in"][1]
    ex = M["tunnel_out"][0] + 30.0                               # east mole: from the tunnel exit's sea wall south
    ey0 = yq - (hw(tr.idx(MS["tunnel_out"])) + SH + 0.3 + 0.9 + 0.8)
    ey1 = M["rascasse_in"][1] + 140.0
    sy = M["rascasse_out"][1] - 45.0                             # south mole: off La Rascasse, running east
    sx0, sx1 = M["rascasse_in"][0] + 25.0, M["rascasse_in"][0] + 200.0
    MOLE_Z = 0.6
    mb = MB()
    mb.box(ex - 6, ex + 6, ey1, ey0, -6.0, MOLE_Z, "9e9c94", top="d9d9d3", bottom=False)
    mb.box(sx0, sx1, sy - 6, sy + 6, -6.0, MOLE_Z, "9e9c94", top="d9d9d3", bottom=False)
    b.add(mb, "SOLID_moles")
    for x_ in np.arange(ex, ex + 1, 1):
        for y_ in np.arange(ey1, ey0, 15.0): keepout.append((x_, y_, 12.0))
    for x_ in np.arange(sx0, sx1, 15.0): keepout.append((x_, sy, 12.0))
    mb = MB()
    cols = ["d91f1f", "1f47b8", "f5cc1a", "1a8c40", "f2801a"]
    for k, x_ in enumerate(np.arange(sx0 + 40, sx1 - 10, 14.0)):
        obox(mb, x_, sy - 2.0, 0.0, 6.0, 1.3, MOLE_Z, MOLE_Z + 2.6, cols[k % 5])
        if k % 3 == 0: obox(mb, x_, sy - 2.0, 0.0, 6.0, 1.3, MOLE_Z + 2.6, MOLE_Z + 5.2, cols[(k + 2) % 5])
    b.add(mb, "SOLID_containers")
    mb = MB()
    for x_ in (sx0 + 12.0, sx0 + 30.0):
        z = MOLE_Z; a = 0.0; y_ = sy + 3.0
        obox(mb, x_, y_, a, 1.0, 1.0, z, z + 22.0, "d91f1f"); obox(mb, x_, y_, a + math.pi / 2, 14.0, 0.6, z + 21.0, z + 23.0, "d91f1f")
        obox(mb, x_, y_ - 9.0, a, 0.2, 0.2, z + 3.0, z + 21.0, "4d4d52")
    b.add(mb, "DECO_cranes")
    mb = MB(); x, y, z = ex, ey1 - 8.0, MOLE_Z
    mb.box(ex - 7, ex + 7, ey1 - 15, ey1, -6.0, MOLE_Z, "9e9c94", top="d9d9d3", bottom=False)
    levels = [(5.2, z), (4.4, z + 8), (4.0, z + 16), (3.4, z + 24), (3.0, z + 30)]
    for k in range(4):
        rings = [ringz(circle(10, levels[k][0], x, y), levels[k][1]), ringz(circle(10, levels[k + 1][0], x, y), levels[k + 1][1])]
        loft_out(mb, rings, ["d91f1f" if k % 2 == 0 else "f2f2ed"])
    mb.box(x - 2.4, x + 2.4, y - 2.4, y + 2.4, z + 30.0, z + 33.0, "f3e3a0", top="f3e3a0")
    top = [(x + 3.4 * math.cos(a), y + 3.4 * math.sin(a), z + 33.0) for a in [2 * math.pi * q / 8 for q in range(8)]]
    for q in range(8): mb.face([top[q], top[(q + 1) % 8], (x, y, z + 36.5)], "d91f1f", away=(x, y, z + 33.0))
    mb.face(top, "1f1f24", hint=(0, 0, -1))
    b.add(mb, "DECO_lighthouse")

    # --- windmills on the hill around the Casino
    mb = MB()
    nmill = 0
    for k, (s_off, lat) in enumerate(((0, 40), (90, 44), (-80, 42), (170, 40), (-170, 46), (260, 40), (-260, 42), (340, -46))):
        i = tr.idx(F["hilltop"] + s_off); x, y, z = b.P(i, lat)
        if not clear(x, y, 9.0): continue
        nmill += 1; keepout.append((x, y, 12.0))
        rings = [ringz(circle(8, 4.0, x, y), z - 0.5), ringz(circle(8, 2.6, x, y), z + 9.0)]
        loft_out(mb, rings, ["f2f2ed"]); mb.face(rings[-1], "c66a3d", hint=(0, 0, 1))
        apex_ = [(x, y, z + 12.5)]
        ring2 = [(x + 3.0 * math.cos(a), y + 3.0 * math.sin(a), z + 9.0) for a in [2 * math.pi * q / 8 for q in range(8)]]
        for q in range(8):
            mb.face([ring2[q], ring2[(q + 1) % 8], apex_[0]], "c66a3d", away=(x, y, z + 9.0))
        for bl in range(4):
            ang = bl * math.pi / 2 + 0.4 * k
            yb = y - 3.1 - 0.035 * bl   # each sail on its own plane: the 4 sails used to overlap at the hub (z-fight)
            mb.face([(x - 0.4, yb, z + 9.0), (x + 0.4, yb, z + 9.0), (x + 0.4 + 9.0 * math.cos(ang), yb, z + 9.0 + 9.0 * math.sin(ang)), (x - 0.4 + 9.0 * math.cos(ang), yb, z + 9.0 + 9.0 * math.sin(ang))], "eae6dc", hint=(0, -1, 0))
            mb.face([(x - 0.4, yb, z + 9.0), (x + 0.4, yb, z + 9.0), (x + 0.4 + 9.0 * math.cos(ang), yb, z + 9.0 + 9.0 * math.sin(ang)), (x - 0.4 + 9.0 * math.cos(ang), yb, z + 9.0 + 9.0 * math.sin(ang))], "eae6dc", hint=(0, 1, 0))
    b.add(mb, "DECO_windmills")

    # --- ground: on the sea side of the return leg it dives under the water; inland it follows the roads (highest
    # descending cone) but never rises over a road faster than 35 % (from 5 m past its shoulder), so a lower leg is never buried
    def ground(x, y):
        near = kd.find((x, y, 0)); i = near[1]; d = near[2]
        side = (x - tr.x[i]) * tr.nx[i] + (y - tr.y[i]) * tr.ny[i]
        if sea_l[i] and side > 0:
            gap = max(0.0, d - (hw(i) + SH + 1.0))
            return max(tr.z[i] - 0.8 - 0.85 * gap, -6.0)
        hi, cap = -1.5, 1e9
        for (co, j, dj) in kd.find_range((x, y, 0), 140.0):
            gap = max(0.0, dj - (hw(j) + SH + 1.0))
            hi = max(hi, tr.z[j] - 0.8 - 0.12 * gap)
            cap = min(cap, tr.z[j] - 0.8 + 0.35 * max(0.0, gap - 4.0))   # flat 4 m first: the 14 m grid interpolates
        return min(hi, cap)
    def is_sea(x, y, margin=0.0):
        near = kd.find((x, y, 0)); i = near[1]
        side = (x - tr.x[i]) * tr.nx[i] + (y - tr.y[i]) * tr.ny[i]
        return bool(sea_l[i] and side > 0 and near[2] > hw(i) + SH + 1.0 + margin)
    def off_moles(x, y, m=4.0):
        return not ((ex - 6 - m <= x <= ex + 6 + m and ey1 - 15 - m <= y <= ey0 + m) or (sx0 - m <= x <= sx1 + m and sy - 6 - m <= y <= sy + 6 + m))

    # --- boats: yachts in the harbour and off the quays, sailing boats further out
    mb = MB(); rb = random.Random(3)
    nb = 0; tries = 0; spots = []
    while nb < 26 and tries < 4000:
        tries += 1
        x, y = rb.uniform(M["pool1_in"][0] + 10, ex - 10), rb.uniform(ey1 + 10, yq - 15)
        if not (is_sea(x, y, 8.0) and off_moles(x, y, 6.0)) or any(math.hypot(x - u, y - v) < 12.0 for u, v in spots): continue
        spots.append((x, y))
        a = rb.choice((0.0, math.pi / 2)) + rb.uniform(-0.25, 0.25)
        obox(mb, x, y, a, 4.0, 1.3, SEA_Z - 0.2, SEA_Z + 1.0, ["f2f2ed", "1f47b8", "d91f1f", "f5cc1a"][nb % 4], top="9a5a3c")
        obox(mb, x, y, a, 1.2, 1.0, SEA_Z + 1.0, SEA_Z + 2.4, "f2f2ed")
        nb += 1
    ns = 0; tries = 0
    while ns < 12 and tries < 4000:
        tries += 1
        x, y = rb.uniform(X0 + 40, X1 - 40), rb.uniform(Y0 + 40, Y1 - 40)
        if not (is_sea(x, y, 40.0) and off_moles(x, y, 20.0)) or any(math.hypot(x - u, y - v) < 12.0 for u, v in spots): continue
        spots.append((x, y))
        a = rb.uniform(0, 3.14)
        obox(mb, x, y, a, 3.0, 1.0, SEA_Z - 0.1, SEA_Z + 0.8, "f2f2ed"); obox(mb, x, y, a, 0.05, 0.05, SEA_Z + 0.8, SEA_Z + 9.0, "7a7f86")
        mb.face([(x, y, SEA_Z + 1.2), (x + 2.5 * math.cos(a), y + 2.5 * math.sin(a), SEA_Z + 1.2), (x, y, SEA_Z + 8.5)], "f2f2ed", hint=(-math.sin(a), math.cos(a), 0))
        mb.face([(x, y, SEA_Z + 1.2), (x + 2.5 * math.cos(a), y + 2.5 * math.sin(a), SEA_Z + 1.2), (x, y, SEA_Z + 8.5)], "f2f2ed", hint=(math.sin(a), -math.cos(a), 0))
        ns += 1
    b.add(mb, "DECO_boats")

    # --- sea + islands
    mb = MB()
    nx_, ny_ = 16, 16
    for ix in range(nx_):
        for iy in range(ny_):
            xa, xb = X0 + (X1 - X0) * ix / nx_, X0 + (X1 - X0) * (ix + 1) / nx_; ya, yb = Y0 + (Y1 - Y0) * iy / ny_, Y0 + (Y1 - Y0) * (iy + 1) / ny_
            mb.face([(xa, ya, SEA_Z), (xb, ya, SEA_Z), (xb, yb, SEA_Z), (xa, yb, SEA_Z)], "3380bf" if (ix + iy) % 2 else "4f7fb0", hint=(0, 0, 1))
    b.add(mb, "WATER_sea")
    mb = MB(); nisl = 0
    for (cx_, cy_, rr, hh) in ((470, -470, 30, 26), (520, -60, 24, 18), (180, -520, 28, 22), (-120, -545, 22, 16), (-500, -540, 24, 18), (540, 330, 22, 16)):
        if not (is_sea(cx_, cy_, rr + 25.0) and off_moles(cx_, cy_, rr + 10.0)): continue
        if any(math.hypot(cx_ - u, cy_ - v) < rr + 6.0 for u, v in spots): continue
        nisl += 1
        rings = [ringz(circle(8, rr, cx_, cy_), SEA_Z - 3), ringz(circle(8, rr * 0.8, cx_, cy_), SEA_Z + 1.5), ringz(circle(8, rr * 0.4, cx_, cy_), SEA_Z + hh), ringz(circle(8, 1.0, cx_, cy_), SEA_Z + hh + 2)]
        loft_out(mb, rings, ["9a5a3c", "8d8478", "6ead4d"])
    b.add(mb, "DECO_sea_islands")
    xs = np.arange(X0 + 20, X1 - 20 + 1e-6, 14.0); ys = np.arange(Y0 + 20, Y1 - 20 + 1e-6, 14.0)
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
        if any(math.hypot(x - kx, y - ky) < kr for kx, ky, kr in keepout): continue
        zz = ground(x, y)
        if zz < SEA_Z + 1.6 or is_sea(x, y): continue
        pine(mbt, x, y, zz, rnd.uniform(5, 9), rnd); nt += 1
    b.add(mbt, "DECO_trees_01")
    mb = MB(); r4 = random.Random(9)
    for k in range(10):
        cloud_nz(mb, r4, r4.uniform(X0 + 40, X1 - 40), r4.uniform(Y0 + 40, Y1 - 40), r4.uniform(110, 170), r4.uniform(20, 34), ["f3e3a0", "f6c9a8", "f0b8c0"])
    b.add(mb, "DECO_clouds")
    # --- start line, gates, spawns
    mb = MB()
    for lane in range(-10, 10):
        for rk in range(2):
            col = "f2f2ed" if (lane + rk) % 2 == 0 else "1f1f24"
            i = tr.idx(rk * 1.0); j = tr.idx(rk * 1.0 + 1.0)
            mb.face([b.P(i, lane * 1.0, 0.015), b.P(i, lane + 1.0, 0.015), b.P(j, lane + 1.0, 0.015), b.P(j, lane * 1.0, 0.015)], col, hint=(0, 0, 1))
    b.add(mb, "DECO_startline")
    # gates at the named corners' apexes, the long runs split evenly: 150-300 m apart (the 5.6 m arch fits the 8 m tunnel)
    apex = lambda c: 0.5 * (MS[c + "_in"] + MS[c + "_out"])
    gates = [0.0, 0.5 * apex("devote"), apex("devote"), 0.5 * (apex("devote") + apex("massenet")), apex("massenet"),
             MS["casino_out"] + 8.0, apex("mirabeau"), apex("hairpin"), apex("portier")]
    gates += [apex("portier") + (apex("chicane") - apex("portier")) * k / 3.0 for k in (1, 2)]
    gates += [apex("chicane"), apex("tabac"), 0.5 * (apex("tabac") + apex("rascasse")), apex("rascasse")]
    gates = [round(g, 1) for g in gates]
    gaps = [gates[k + 1] - gates[k] for k in range(len(gates) - 1)] + [L_ - gates[-1]]
    assert all(150.0 <= g <= 300.0 for g in gaps), gaps
    for s in gates: b.gate(s)
    b.spawns(); b.fall_marker()
    # --- breakables
    for k in range(8): b.brk_add("crate", 20 + (k // 2) * 6 + 90 * (k % 2), (hw(0) - 1.7) * (1 if k % 2 else -1))
    for k in range(6): b.brk_add("barrier", 150 + 10 * k, -(hw(0) - 1.5) if k % 2 else hw(0) - 1.5)
    for k in range(7):
        s = t0 + 40 + 170 * k; i = tr.idx(s)
        b.brk_add("trash", s, hw(i) + 0.7); b.brk_add("bench", s + 20, -(hw(i) + 0.8)); b.brk_add("lamp", s + 10, hw(i) + 0.8); b.brk_add("lamp", s + 30, -(hw(i) + 0.8))
    for k in range(8):
        s = F["pool"][0][0] + 10 + k * 22; i = tr.idx(s); b.brk_add("fence", s, (hw(i) + 0.6) * (1 if k % 2 else -1))
    for k in range(6):
        s = F["seafront"][0][0] + 20 + 110 * k; i = tr.idx(s); b.brk_add("sign", s, -(hw(i) + 0.7))
    new = L.finish(OUT_BLEND)
    per, total = L.stats()
    Fm = {k: v for k, v in F.items() if k != "marks"}
    meta = dict(gates=[float(s) for s in gates], brk=len(b.brk), tris=total, L=float(tr.L), newcells=new, F=Fm)
    json.dump(meta, open(OUT_BLEND.replace(".blend", ".meta.json"), "w"), default=float)
    print("BUILT", json.dumps({k: meta[k] for k in ("gates", "brk", "tris", "L", "newcells")}, default=float))
    print("DRESS", json.dumps(dict(boats=nb, sail=ns, islands=nisl, windmills=nmill, trees=nt)))

from track_lib2 import auto_gates, auto_apex
if __name__ == "__main__":
    build()
