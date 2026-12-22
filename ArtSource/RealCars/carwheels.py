"""Wheels of the realistic cars, built inside Blender with carparts.

A wheel is one mesh on its node (the game measures the tyre radius on the first renderer), pivot at the centre, axle
along X. A brake caliper is a child object "caliper..." so it does not spin (CarController). Wheel space: a along the
axle, + outboard; r radius. Built for the left side and mirrored.
"""
import bpy, bmesh, math
from mathutils import Vector, Matrix
import carparts as cp
from carparts import Geo, lerp

X = Vector((1, 0, 0))
Y = Vector((0, 1, 0))
Z = Vector((0, 0, 1))


def flange_a(W):
    return 0.80 * W / 2


def tyre_profile(R, W, Rr, lip=0.014, grooves=3, groove_w=0.011, groove_d=0.007, crown=0.004, bulge=0.010):
    """[(a, r)] from the inner bead over the tread to the outer bead, and {index: rib number} for the points on the
    tread's running surface (the lands between the grooves, numbered across the tyre)."""
    hw = W / 2
    H = R - Rr
    af = flange_a(W)
    tw = hw * 0.80
    side = [(af - 0.012, Rr + 0.004), (af - 0.008, Rr + lip + 0.002), (af + 0.008, Rr + lip + 0.016),
            (hw + 0.2 * bulge, Rr + 0.30 * H), (hw + bulge, Rr + 0.55 * H), (hw + 0.4 * bulge, Rr + 0.82 * H),
            (0.92 * hw, R - 0.012 - crown)]
    def top(a):
        return R - crown * (a / tw) ** 2
    e = 0.0015
    cuts = [-tw + (k + 1) * 2 * tw / (grooves + 1) for k in range(grooves)]
    edges = [-tw] + [c + s * groove_w / 2 for c in cuts for s in (-1, 1)] + [tw]
    tread, ribs = [], {}
    n0 = len(side)
    for rib in range(grooves + 1):
        a0, a1 = edges[2 * rib], edges[2 * rib + 1]
        pts = [a0] + ([0.0] if a0 < -1e-6 and a1 > 1e-6 else []) + [a1]
        for a in pts:
            ribs[n0 + len(tread)] = rib
            tread.append((a, top(a)))
        if rib < grooves:
            gc = cuts[rib]
            tread += [(a1 + e, top(gc) - groove_d), (edges[2 * rib + 2] - e, top(gc) - groove_d)]
    prof = [(-a, r) for a, r in side] + tread + [(a, r) for a, r in reversed(side)]
    return prof, ribs


LUGS = 20           # blocks round an off-road tyre, each side; CarVisuals.Tyres.cs and KitWheels.cs count on it
LUG_GAP = 0.12      # half the gap between two, of their pitch; as drawn in Tread_terrain (ArtSource/Tyres/gen_tyres.py)


def _lug_tyre(g, s):
    """Off-road tyre: a round carcass with square shoulder blocks that hang over the wall, one side half a pitch on from the
    other. The pattern between the shoulders is drawn by the game."""
    R, W, Rr = s["R"], s["W"], s["rim_R"]
    t = s.get("tyre", {})
    lip, crown, bulge, d = s.get("lip", 0.014), t.get("crown", 0.004), t.get("bulge", 0.010), t["blocks"]
    hw, H, af = W / 2, R - Rr, flange_a(W)
    wide = hw + bulge
    carcass = [(af - 0.012, Rr + 0.004), (af - 0.008, Rr + lip + 0.002), (af + 0.008, Rr + lip + 0.016),
               (hw + 0.2 * bulge, Rr + 0.30 * H), (wide, Rr + 0.55 * H)]
    # (block, gap) from the wall up over the shoulder to the tread
    lug = [((hw + 0.85 * bulge, Rr + 0.68 * H),) * 2,
           ((hw + 0.75 * bulge, Rr + 0.72 * H), (hw + 0.55 * bulge, Rr + 0.72 * H)),
           ((0.99 * hw, R - 0.016), (0.93 * hw, R - 0.016 - 0.6 * d)),
           ((0.93 * hw, R - 0.004), (0.86 * hw, R - 0.004 - d)),
           ((0.66 * wide, R - 0.4 * crown), (0.68 * wide, R - 0.4 * crown - d)),
           ((0.61 * wide, R - 0.35 * crown),) * 2]
    pitch = 2 * math.pi / LUGS

    def even(a, r, n=2 * LUGS):
        return [(2 * math.pi * k / n, a, r) for k in range(n)]

    def cut(block, gap, side):
        # a block's edge lies on angle 0, so the tyre's box is its full diameter
        out = []
        for k in range(LUGS):
            c = (k + LUG_GAP + (0.5 if side < 0 else 0.0)) * pitch
            for at, (a, r) in ((-LUG_GAP, block), (-0.8 * LUG_GAP, gap), (0.8 * LUG_GAP, gap), (LUG_GAP, block)):
                out.append((c + at * pitch, side * a, r))
        return out

    rings = [even(-a, r) for a, r in carcass] + [cut(b, c, -1) for b, c in lug] + [even(0.0, R)]
    rings += [cut(b, c, 1) for b, c in reversed(lug)] + [even(a, r) for a, r in reversed(carcass)]
    made = [[(th, g.bm.verts.new(X * a + (Y * math.cos(th) + Z * math.sin(th)) * r)) for th, a, r in ring] for ring in rings]
    for ra, rb in zip(made, made[1:]):
        for vs in _zip(ra, rb):
            g._face(vs, "Tire", True)


def _zip(ra, rb):
    """Faces between two closed rings [(angle, vertex)]: squares where the angles agree, triangles where they do not."""
    na, nb, i, j = len(ra), len(rb), 0, 0
    # start both at the angle nearest to the first ring's first
    j0 = min(range(nb), key=lambda k: abs(math.remainder(rb[k][0] - ra[0][0], 2 * math.pi)))
    def at(ring, n, k, first):
        return ring[k % n][0] + 2 * math.pi * (k // n) - first
    shift = 2 * math.pi * round((rb[j0][0] - ra[0][0]) / (2 * math.pi))
    while i < na or j < nb:
        ta = at(ra, na, i + 1, 0.0) if i < na else 1e9
        tb = at(rb, nb, j0 + j + 1, shift) if j < nb else 1e9
        a, b = ra[i % na][1], rb[(j0 + j) % nb][1]
        if abs(ta - tb) < 1e-5:
            yield (a, ra[(i + 1) % na][1], rb[(j0 + j + 1) % nb][1], b)
            i, j = i + 1, j + 1
        elif ta < tb:
            yield (a, ra[(i + 1) % na][1], b)
            i += 1
        else:
            yield (a, rb[(j0 + j + 1) % nb][1], b)
            j += 1


def _tyre(g, s):
    R, W, Rr = s["R"], s["W"], s["rim_R"]
    t = s.get("tyre", {})
    if t.get("blocks", 0.0) > 0:
        return _lug_tyre(g, s)
    prof, ribs = tyre_profile(R, W, Rr, s.get("lip", 0.014), t.get("grooves", 3), t.get("groove_w", 0.011),
                              t.get("groove_d", 0.007), t.get("crown", 0.004), t.get("bulge", 0.010))
    return g.lathe(prof, "Tire", (0, 0, 0), X, s.get("N", 40), u=Y, w=Z)


def _rim(g, s):
    R, W, Rr = s["R"], s["W"], s["rim_R"]
    lip = s.get("lip", 0.014)
    af = flange_a(W)
    rim, shade = s.get("rim_mat", "Rim"), s.get("barrel_mat", "RimShade")
    drop = s.get("barrel_drop", 0.030)
    prof = [(af - 0.007, Rr + lip), (af + 0.003, Rr + lip), (af + 0.007, Rr + lip - 0.005), (af + 0.006, Rr + 0.004),
            (af - 0.002, Rr - 0.008), (af - 0.030, Rr - 0.014), (af * 0.3, Rr - drop), (-af + 0.03, Rr - drop),
            (-af + 0.002, Rr - 0.010), (-af - 0.006, Rr + 0.004), (-af - 0.007, Rr + lip - 0.005), (-af - 0.003, Rr + lip),
            (-af + 0.007, Rr + lip)]
    names = [rim, rim, rim, rim, shade, shade, shade, shade, shade, shade, shade, shade]
    N = s.get("N", 40)
    g.lathe(prof, names, (0, 0, 0), X, N, u=Y, w=Z)
    ab = s.get("back_a", -af * 0.55)
    rb = Rr - drop + 0.002
    g.lathe([(ab - 0.004, 0.0), (ab - 0.004, rb), (ab, rb), (ab, 0.0)], "RimDark", (0, 0, 0), X, max(16, N // 2), u=Y, w=Z)


def _brake(g, s):
    d = s.get("disc")
    if not d:
        return
    r, a, th = d.get("r", 0.13), d.get("a", 0.0), d.get("th", 0.022)
    r_in = d.get("r_in", r * 0.52)
    N = 28
    g.lathe([(a - th / 2, r_in), (a - th / 2, r), (a + th / 2, r), (a + th / 2, r_in), (a - th / 2, r_in)], "BrakeDisc",
            (0, 0, 0), X, N, u=Y, w=Z)
    hat_a = d.get("hat_a", a + 0.035)
    g.lathe([(a + th / 2, r_in + 0.004), (hat_a, r_in - 0.006), (hat_a, 0.0)], d.get("hat_mat", "RimShade"), (0, 0, 0), X, N, u=Y, w=Z)


def geo_boolean(g, cutter, op='DIFFERENCE'):
    a = g.to_object("_bool_a")
    b = cutter.to_object("_bool_b")
    cp.boolean(a, b, op)
    out = Geo.from_object(a)
    me = a.data
    bpy.data.objects.remove(a)
    bpy.data.meshes.remove(me)
    return out


def _hole_outlines(h):
    n = h["n"]
    shape = h.get("shape", "round")
    phase = math.radians(h.get("phase", 0.0))
    outs = []
    for k in range(n):
        phi = 2 * math.pi * k / n + phase
        er = (math.cos(phi), math.sin(phi))
        et = (-math.sin(phi), math.cos(phi))
        if shape == "round":
            d = h["d"]
            pts = [(h["r"] + d / 2 * math.cos(t), d / 2 * math.sin(t)) for t in [2 * math.pi * i / h.get("seg", 12) for i in range(h.get("seg", 12))]]
        elif shape == "slot":
            L, wd = h["len"], h["wid"]
            st = max(0.0, L - wd) / 2
            pts = []
            for i in range(7):
                t = -math.pi / 2 + math.pi * i / 6
                pts.append((st + wd / 2 * math.cos(t), wd / 2 * math.sin(t)))
            for i in range(7):
                t = math.pi / 2 + math.pi * i / 6
                pts.append((-st + wd / 2 * math.cos(t), wd / 2 * math.sin(t)))
            if h.get("tang"):
                pts = [(-q, p) for p, q in pts]
            pts = [(h["r"] + p, q) for p, q in pts]
        else:
            r0, r1, w0, w1 = h["r0"], h["r1"], h["w0"], h["w1"]
            raw = [(r0, -w0), (r1, -w1), (r1, w1), (r0, w0)]
            pts = [tuple(p) for p in cp.fillet(raw, h.get("fillet", 0.008), 3, closed=True)]
        outs.append([(p * er[0] + q * et[0], p * er[1] + q * et[1]) for p, q in pts])
    return outs


def _disc(g, el):
    """A dished disc: front profile [(a, r)] from the centre outward, 'th' thick, with holes cut through."""
    prof = el["prof"]
    th = el.get("th", 0.012)
    m = el.get("mat", "Rim")
    back = [(a - th, r) for a, r in prof]
    closed = back + [(prof[-1][0], prof[-1][1])] + list(reversed(prof[:-1]))
    if prof[0][1] > 1e-6:
        closed.append(back[0])
    names = [el.get("back_mat", m)] * (len(back) - 1) + [m] * (len(closed) - len(back))
    d = Geo()
    d.lathe(closed, names, (0, 0, 0), X, el.get("N", 48), u=Y, w=Z)
    holes = el.get("holes")
    if holes:
        c = Geo()
        a_lo = min(a for a, r in closed) - 0.05
        a_hi = max(a for a, r in closed) + 0.05
        for h in (holes if isinstance(holes, (list, tuple)) else [holes]):
            for out in _hole_outlines(h):
                va = [c.bm.verts.new((a_lo, y, z)) for y, z in out]
                vb = [c.bm.verts.new((a_hi, y, z)) for y, z in out]
                fs = [c._face((va[i], va[(i + 1) % len(out)], vb[(i + 1) % len(out)], vb[i]), el.get("wall", m)) for i in range(len(out))]
                fs += [c._face(va, el.get("wall", m)), c._face(vb, el.get("wall", m))]
                c.solid([f for f in fs if f])
        d = geo_boolean(d, c)
    d.shade(el.get("angle", 38))
    g.stamp(d)
    d.bm.free()


def _spokes(g, el):
    n = el["n"]
    r0, r1 = el["r0"], el["r1"]
    a0, a1 = el["a0"], el["a1"]
    w0, w1 = el["w0"], el["w1"]
    th0, th1 = el.get("th", 0.02), el.get("th1", el.get("th", 0.02))
    curve = el.get("curve", 1.0)
    twin = el.get("twin", 0.0)
    K = el.get("K", 5)
    m = el.get("mat", "Rim")
    side = el.get("side_mat", m)
    phase = math.radians(el.get("phase", 90.0))
    part = Geo()
    offs = (-twin / 2, twin / 2) if twin > 0 else (0.0,)
    for off in offs:
        rings = []
        for i in range(K + 1):
            s = i / K
            r = lerp(r0, r1, s)
            ac = lerp(a0, a1, s ** curve)
            w, th = lerp(w0, w1, s), lerp(th0, th1, s)
            ring = [(-w / 2, -th), (-w / 2, -0.30 * th), (-0.32 * w, 0.0), (0.32 * w, 0.0), (w / 2, -0.30 * th), (w / 2, -th)]
            rings.append([(ac + da, r, off + tau + el.get("sweep", 0.0) * s) for tau, da in ring])      # sweep: how far its outer end is carried round
        vr = [[part.bm.verts.new((a, tau, r)) for a, r, tau in ring] for ring in rings]
        fs = []
        names = [side, m, m, m, side, el.get("back_mat", side)]
        for i in range(K):
            for j in range(6):
                f = part._face((vr[i][j], vr[i][(j + 1) % 6], vr[i + 1][(j + 1) % 6], vr[i + 1][j]), names[j])
                if f:
                    fs.append(f)
        fs += [part._face(vr[0], side, False), part._face(vr[-1], side, False)]
        part.solid([f for f in fs if f])
    part.shade(el.get("angle", 40))
    for k in range(n):
        g.stamp(part, Matrix.Rotation(2 * math.pi * k / n + phase - math.pi / 2, 4, 'X'))
    part.bm.free()


def _cap(g, el):
    r, a, h = el["r"], el["a"], el.get("h", 0.012)
    m = el.get("mat", "Chrome")
    N = el.get("N", 16)
    kind = el.get("shape", "dome")
    if kind == "dome":
        g.dome((a, 0, 0), X, r, h, m, N, 3)
        g.lathe([(a - el.get("skirt", 0.02), r), (a, r)], m, (0, 0, 0), X, N, u=Y, w=Z)
    else:
        g.lathe([(a - el.get("skirt", 0.02), r), (a + h * 0.6, r), (a + h, r * 0.88), (a + h, 0.0)], m, (0, 0, 0), X, N, u=Y, w=Z)
    b = el.get("badge")
    if b:
        g.disc((a + h + 0.0032, 0, 0), X, b[1], b[0], 12)


def _lugs(g, el):
    n, r, a = el["n"], el["r"], el["a"]
    m = el.get("mat", "Chrome")
    size, h = el.get("size", 0.011), el.get("h", 0.014)
    phase = math.radians(el.get("phase", 90.0))
    for k in range(n):
        phi = 2 * math.pi * k / n + phase
        c = Vector((a, r * math.cos(phi), r * math.sin(phi)))
        g.lathe([(0.0, size), (h * 0.7, size), (h, size * 0.6), (h, 0.0)], m, c, X, 6, u=Y, w=Z)


def _ring(g, el):
    g.lathe(el["prof"], el.get("mat", "Rim"), (0, 0, 0), X, el.get("N", 40), u=Y, w=Z)


FACE = {"disc": _disc, "spokes": _spokes, "cap": _cap, "lugs": _lugs, "ring": _ring}


def build_wheel(s):
    """One wheel for the car's left side (outboard +X), centred on the origin. s: the wheel's spec -
    R (tyre radius), W (tyre width), rim_R (bead seat radius), tyre {grooves, groove_w, groove_d, crown, bulge,
    blocks}, face [elements: disc / spokes / cap / lugs / ring], disc {r, a, th} (the brake), N."""
    g = Geo()
    _tyre(g, s)
    _rim(g, s)
    _brake(g, s)
    g.shade(38)
    for el in s.get("face", []):
        part = Geo()
        FACE[el["kind"]](part, el)
        if el["kind"] not in ("disc", "spokes"):
            part.shade(el.get("angle", 38))
        g.stamp(part)
        part.bm.free()
    v = s.get("valve", True)
    if v:
        af = flange_a(s["W"])
        rr = s["rim_R"] - 0.022
        g.cyl((af - 0.03, 0.0, -rr), (af + 0.012, 0.0, -rr + 0.004), 0.0045, "RimDark", 6)
    return g


def caliper(s, front=True):
    """A brake caliper gripping the disc (a Geo, for the car's left; None without a disc or a caliper spec)."""
    c, d = s.get("caliper"), s.get("disc")
    if not c or not d:
        return None
    g = Geo()
    r, a, th = d.get("r", 0.13), d.get("a", 0.0), d.get("th", 0.022)
    mid = math.radians(c.get("angle", 38.0 if front else 142.0))
    half = math.radians(c.get("span", 30.0))
    m = c.get("mat", "Caliper")
    r_out = r + c.get("over", 0.014)
    r_in = r - c.get("depth", 0.062)
    a0, a1 = a - th / 2 - c.get("inner", 0.022), a + th / 2 + c.get("outer", 0.034)
    N = 6
    prof = [(a0, r_in), (a0, r_out - 0.008), (a0 + 0.008, r_out), (a1 - 0.008, r_out), (a1, r_out - 0.008), (a1, r_in), (a0, r_in)]
    fs = g.lathe(prof, m, (0, 0, 0), X, N, u=Y, w=Z, arc=(mid - half, mid + half))
    for t, sgn in ((mid - half, -1), (mid + half, 1)):
        ring = [(aa, rr * math.cos(t), rr * math.sin(t)) for aa, rr in prof[:-1]]
        fs += g.poly(ring, m, (0, -math.sin(t) * sgn, math.cos(t) * sgn))
    g.shade(40)
    for dt in (-half * 0.55, half * 0.55):
        t = mid + dt
        rr = (r_in + r_out) / 2
        g.cyl((a1 - 0.002, rr * math.cos(t), rr * math.sin(t)), (a1 + 0.004, rr * math.cos(t), rr * math.sin(t)), 0.009, "RimShade", 6)
    return g


def add_wheels(root, front, rear, track_f, track_r, y_f, y_r):
    """The four wheel nodes under root: 'front' / 'rear' specs, half tracks, axle positions. Returns the objects."""
    obs = []
    base = {}
    for key, spec in (("front", front), ("rear", rear)):
        if id(spec) not in base:
            base[id(spec)] = build_wheel(spec)
    for name, spec, sx, tr, y, is_front in (("wheel-front-left", front, 1, track_f, y_f, True), ("wheel-front-right", front, -1, track_f, y_f, True),
                                            ("wheel-back-left", rear, 1, track_r, y_r, False), ("wheel-back-right", rear, -1, track_r, y_r, False)):
        g = Geo()
        g.stamp(base[id(spec)], mirror=sx < 0)
        ob = g.to_object(name, root)
        ob.location = (sx * tr, y, spec["R"])
        obs.append(ob)
        cg = caliper(spec, is_front)
        if cg is not None:
            c2 = Geo()
            c2.stamp(cg, mirror=sx < 0)
            cg.bm.free()
            co = c2.to_object("caliper-" + name[6:], ob)
    for g in base.values():
        g.bm.free()
    return obs
