# the one football pitch every map is built on: floor with its markings, curved cove up the walls, rounded corners,
# goals with nets, collision walls and ceiling, markers for 4 v 4. FootballMode needs goal line 41 m, mouth 14 x 6 m
# (PrototypeBuilder.FootballMaps FootballGoalLine; football_textures.py paints the same HX, HY).
# a theme: S.snap_palette(); L.new_scene(); info = S.build(colours); its own surroundings; S.finish("Name", info, lights)
import os, math, json
import bpy, bmesh
from mathutils import Vector
from mathutils.geometry import delaunay_2d_cdt
import mathutils.geometry as MG
import arena_lib as L
from arena_lib import MB, offset_path, arc, wall_strip, mk, face_dir_deg

HX, HY, R, NS = 41.0, 28.0, 10.0, 16       # wall line half sizes, corner radius, arc segments
MH, GT, GH, GD = 7.0, 0.6, 6.0, 6.5        # goal mouth half width, post thickness, mouth height, depth
M = MH + GT
G = -0.05                                  # ground outside the walls
W = 0.2                                    # line width
STRIPE = 4.0
COVE, COVE_END, TAPER, NK = 2.5, 1.0, 5.0, 8   # cove radius, its radius at a goal post, taper length, profile segments
WALL, CEIL = 3.0, 18.0
RED, BLUE = "d91f1f", "1f47b8"
SPAWNS = [(-22, -9), (22, -9), (-22, 9), (22, 9), (-33, -4), (33, -4), (-33, 4), (33, 4)]

_orig = L.cell_of
_snap, _pal = {}, []


def near(h):
    h = h.lower().lstrip("#")
    if h in _snap:
        return _snap[h]
    if not _pal:
        for cy in range(16):
            for cx in range(16):
                r, g, b, a = L._cellpx(cx, cy)
                _pal.append(("%02x%02x%02x" % (r, g, b), (r, g, b)))
    rgb = tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))
    best = min(_pal, key=lambda e: sum((e[1][k] - rgb[k]) ** 2 for k in range(3)))
    _snap[h] = best[0]
    return best[0]


def snap_palette():
    """Colours snap to the nearest existing palette cell: no new cells."""
    L.cell_of = lambda h: _orig(near(h))


def snapped():
    return {k: v for k, v in _snap.items() if k != v}


def team(x):
    return RED if x < 0 else BLUE


def smooth(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3 - 2 * t)


def _wall_path():
    """Half the wall line (the +Y side), from Mavi's post round to Kirmizi's, with the taper's own points."""
    run = [(HX, M + TAPER * k / 6.0) for k in range(7)]
    a = run + [(HX, HY - R)] + arc(HX - R, HY - R, R, 0, 90, NS)[1:] + [(0.0, HY)] + arc(-(HX - R), HY - R, R, 90, 180, NS)
    a += [(-HX, M + TAPER * k / 6.0) for k in range(6, -1, -1)]
    out = []
    for p in a:
        if not out or abs(p[0] - out[-1][0]) > 1e-6 or abs(p[1] - out[-1][1]) > 1e-6:
            out.append(p)
    return out


def cove_radius(x, y):
    if abs(abs(x) - HX) < 1e-4 and abs(y) < HY - R + 1e-4:
        return COVE_END + (COVE - COVE_END) * smooth((abs(y) - M) / TAPER)
    return COVE


A = _wall_path()
B = [(-x, -y) for (x, y) in A]


def _miters(P):
    Q = offset_path(P, 1.0)
    return [(Q[i][0] - P[i][0], Q[i][1] - P[i][1]) for i in range(len(P))]


def foot_path(P):
    m = _miters(P)
    return [(P[i][0] + m[i][0] * cove_radius(*P[i]), P[i][1] + m[i][1] * cove_radius(*P[i])) for i in range(len(P))]


FA, FB = foot_path(A), foot_path(B)


def area2(p):
    return 0.5 * sum(p[i][0] * p[(i + 1) % len(p)][1] - p[(i + 1) % len(p)][0] * p[i][1] for i in range(len(p)))


def ccw(p):
    return list(p) if area2(p) > 0 else list(reversed(p))


def pip(px, py, poly):
    inside = False
    n = len(poly)
    for i in range(n):
        x0, y0 = poly[i]
        x1, y1 = poly[(i + 1) % n]
        if (y0 > py) != (y1 > py) and px < (x1 - x0) * (py - y0) / (y1 - y0) + x0:
            inside = not inside
    return inside


def net_panel(mb, O, U, lu, V, lv, nu, nv, w, N, col):
    """grid of node squares + bar segments, no crossing strips"""
    def pt(u, v):
        return tuple(O[i] + U[i] * u + V[i] * v for i in range(3))
    us = [(max(lu * i / nu - w / 2, 0.0), min(lu * i / nu + w / 2, lu)) for i in range(nu + 1)]
    vs = [(max(lv * j / nv - w / 2, 0.0), min(lv * j / nv + w / 2, lv)) for j in range(nv + 1)]

    def quad(ua, ub, va, vb):
        mb.face([pt(ua, va), pt(ub, va), pt(ub, vb), pt(ua, vb)], col, hint=N)
    for j in range(nv + 1):
        for i in range(nu + 1):
            quad(us[i][0], us[i][1], vs[j][0], vs[j][1])
            if i < nu:
                quad(us[i][1], us[i + 1][0], vs[j][0], vs[j][1])
            if j < nv:
                quad(us[i][0], us[i][1], vs[j][1], vs[j + 1][0])


def _foot_x(y):
    """Where a line across the pitch at y meets the end wall's cove foot (distance from the wall)."""
    return cove_radius(HX, y) if abs(y) < HY - R else COVE


def _pitch(T, info):
    outline = ccw(FA + [(-HX, M), (-HX, -M)] + FB + [(HX, -M), (HX, M)])
    tests, loops = [], []   # tests: point -> on a line; loops: constraint edges

    def poly(p):
        loops.append(p)
        tests.append(lambda x, y, p=p: pip(x, y, p))

    def rect(x0, x1, y0, y1):
        x0, x1 = min(x0, x1), max(x0, x1)
        poly([(x0, y0), (x1, y0), (x1, y1), (x0, y1)])

    def ring(cx, cy, r, keep, n=72):
        """A circle line, the part where keep(x, y) holds; whole when keep is None."""
        ri, ro = r - W / 2, r + W / 2

        def at(rad, i):
            a = 2 * math.pi * (i % n) / n
            return (cx + rad * math.cos(a), cy + rad * math.sin(a))
        if keep is None:
            loops.append([at(ri, i) for i in range(n)])
            loops.append([at(ro, i) for i in range(n)])
            tests.append(lambda x, y: ri * math.cos(math.pi / n) < math.hypot(x - cx, y - cy) < ro)
            return
        on = [bool(keep(cx + r * math.cos(2 * math.pi * (i + 0.5) / n), cy + r * math.sin(2 * math.pi * (i + 0.5) / n))) for i in range(n)]
        start = next(i for i in range(n) if on[i] and not on[i - 1])
        i = start
        while True:
            if on[i % n] and not on[(i - 1) % n]:
                j = i
                while on[(j + 1) % n]:
                    j += 1
                poly([at(ri, k) for k in range(i, j + 2)] + [at(ro, k) for k in range(j + 1, i - 1, -1)])
                i = j
            i += 1
            if i % n == start:
                break

    def disc(cx, cy, r, n=16):
        poly([(cx + r * math.cos(2 * math.pi * i / n), cy + r * math.sin(2 * math.pi * i / n)) for i in range(n)])

    yc = HY - COVE - 0.3
    rect(-W / 2, W / 2, -yc, yc)
    ring(0, 0, 6.0, None)
    disc(0, 0, 0.5, 20)
    PXD, PY = 13.0, 13.0       # penalty area: depth from the goal line, half width
    GXD, GY = 5.0, 9.5         # goal area
    SPOT = 9.0
    for s in (-1, 1):
        rect(s * (HX - PXD) - W / 2, s * (HX - PXD) + W / 2, -PY - W / 2, PY + W / 2)
        rect(s * (HX - GXD) - W / 2, s * (HX - GXD) + W / 2, -GY - W / 2, GY + W / 2)
        for sy in (-1, 1):
            rect(s * (HX - PXD + W / 2), s * (HX - _foot_x(PY) - 0.05), sy * PY - W / 2, sy * PY + W / 2)
            rect(s * (HX - GXD + W / 2), s * (HX - _foot_x(GY) - 0.05), sy * GY - W / 2, sy * GY + W / 2)
        rect(s * (HX - W), s * HX, -MH, MH)
        disc(s * (HX - SPOT), 0, 0.35)
        ring(s * (HX - SPOT), 0, 6.0, lambda x, y, s=s: abs(x) < HX - PXD - W / 2 - 0.02, 48)

    verts, faces, edges = [], [], []
    faces.append(list(range(len(outline))))
    verts.extend(Vector(q) for q in outline)
    for lp in loops:
        base = len(verts)
        verts.extend(Vector(q) for q in lp)
        for i in range(len(lp)):
            edges.append((base + i, base + (i + 1) % len(lp)))
    ns = math.ceil(HX / STRIPE)
    for j in range(-ns, ns + 1):
        x = STRIPE * j
        edges.append((len(verts), len(verts) + 1))
        verts.extend([Vector((x, -HY - 2)), Vector((x, HY + 2))])
    vc, ed, fc, ov, oe, of = delaunay_2d_cdt(verts, edges, faces, 5, 1e-5)
    mb = MB()
    nface = nline = nfail = 0
    area = 0.0
    for f, orig in zip(fc, of):
        if 0 not in orig:
            continue
        pts = [vc[i] for i in f]
        tris = MG.tessellate_polygon([[Vector((p.x, p.y, 0.0)) for p in pts]])
        t0 = tris[0]
        rx = sum(pts[k].x for k in t0) / 3.0
        ry = sum(pts[k].y for k in t0) / 3.0
        line = any(t(rx, ry) for t in tests)
        col = T["line"] if line else (T["pitch_a"] if int(math.floor(rx / STRIPE)) % 2 == 0 else T["pitch_b"])
        if mb.face([(p.x, p.y, 0.0) for p in pts], col, hint=(0, 0, 1)) is None:
            nfail += 1
            info.setdefault("failed_faces", []).append({"n": len(pts), "at": [round(rx, 2), round(ry, 2)], "dups": len(f) - len(set(f)),
                                                        "area": round(abs(area2([(p.x, p.y) for p in pts])), 2)})
        else:
            nface += 1
            nline += 1 if line else 0
            area += abs(area2([(p.x, p.y) for p in pts]))
    mb.build("ROAD_pitch")
    info["pitch"] = {"polys": nface, "line_polys": nline, "failed": nfail, "area": round(area, 3), "outline_area": round(abs(area2(outline)), 3)}

    for nm, s, col in (("ROAD_goal_red", -1, T["goal_red"]), ("ROAD_goal_blue", 1, T["goal_blue"])):
        mb = MB()
        x0, x1 = sorted((s * HX, s * (HX + GD)))
        mb.face([(x0, -MH, 0), (x1, -MH, 0), (x1, MH, 0), (x0, MH, 0)], col, hint=(0, 0, 1))
        mb.build(nm)


def _cove_and_walls(T):
    cove, walls = MB(), MB()
    for P in (A, B):
        m = _miters(P)
        rad = [cove_radius(*p) for p in P]

        def at(i, k):
            ph = math.pi / 2 * k / NK
            d = rad[i] * (1 - math.sin(ph))
            return (P[i][0] + m[i][0] * d, P[i][1] + m[i][1] * d, rad[i] * (1 - math.cos(ph)))
        for i in range(len(P) - 1):
            mx = (P[i][0] + P[i + 1][0]) / 2
            col = T["ramp_red"] if mx < 0 else T["ramp_blue"]
            nx, ny = m[i][0] + m[i + 1][0], m[i][1] + m[i + 1][1]
            nl = math.hypot(nx, ny)
            nx, ny = nx / nl, ny / nl
            for k in range(NK):
                ph = math.pi / 2 * (k + 0.5) / NK
                hint = (nx * math.sin(ph), ny * math.sin(ph), math.cos(ph))
                q = [at(i, k), at(i + 1, k), at(i + 1, k + 1), at(i, k + 1)]
                if abs(rad[i] - rad[i + 1]) < 1e-6:
                    cove.face(q, col, hint=hint)
                else:
                    cove.face([q[0], q[1], q[2]], col, hint=hint)
                    cove.face([q[0], q[2], q[3]], col, hint=hint)
        # the cove's cut ends by the goal posts, kept out of ROAD_ (not a floor)
        for idx, sg in ((0, -1), (len(P) - 1, 1)):
            j = 1 if idx == 0 else len(P) - 2
            d = (P[idx][0] - P[j][0], P[idx][1] - P[j][1])
            col = T["ramp_red"] if P[idx][0] < 0 else T["ramp_blue"]
            corner = (P[idx][0], P[idx][1], 0.0)
            for k in range(NK):
                walls.face([corner, at(idx, k), at(idx, k + 1)], col, hint=(d[0], d[1], 0))

        Po = offset_path(P, -1.0)
        for i in range(len(P) - 1):
            a, b, ao, bo = P[i], P[i + 1], Po[i], Po[i + 1]
            mx = (a[0] + b[0]) / 2
            inw = (-(b[1] - a[1]), b[0] - a[0], 0)
            band = WALL - 0.5
            low = T.get("wall_low") or team(mx)
            walls.face([(a[0], a[1], rad[i]), (b[0], b[1], rad[i + 1]), (b[0], b[1], band), (a[0], a[1], band)], low, hint=inw)
            walls.face([(a[0], a[1], band), (b[0], b[1], band), (b[0], b[1], WALL), (a[0], a[1], WALL)], T["wall_top"], hint=inw)
            walls.face([(a[0], a[1], WALL), (b[0], b[1], WALL), (bo[0], bo[1], WALL), (ao[0], ao[1], WALL)], T["wall_top"], hint=(0, 0, 1))
            walls.face([(ao[0], ao[1], G), (bo[0], bo[1], G), (bo[0], bo[1], WALL), (ao[0], ao[1], WALL)], T["wall_out"],
                       hint=(-inw[0], -inw[1], 0))
    cove.build("ROAD_wall_cove")
    walls.build("SOLID_walls")

    mb = MB()
    grey = "8b8f93"
    cb = [(WALL, CEIL, lambda x, y: grey)]
    for P in (A, B):
        wall_strip(mb, P, 1.0, cb, cb, lambda x, y: grey, lambda x, y: grey)
    mo = [(GH, CEIL, lambda x, y: grey)]
    wall_strip(mb, [(HX, -M), (HX, M)], 1.0, mo, mo, lambda x, y: grey, lambda x, y: grey)
    wall_strip(mb, [(-HX, M), (-HX, -M)], 1.0, mo, mo, lambda x, y: grey, lambda x, y: grey)
    mb.build("COL_high_walls")
    mb = MB()
    mb.box(-(HX + GD + 1.5), HX + GD + 1.5, -(HY + 1.5), HY + 1.5, CEIL, CEIL + 1, grey)
    mb.build("COL_ceiling")


def _goals(T):
    for nm, s, col in (("red", -1, T.get("frame_red", RED)), ("blue", 1, T.get("frame_blue", BLUE))):
        xg, xi, xo = s * HX, s * (HX + GD), s * (HX + GD + GT)
        inner = T["goal_red"] if s < 0 else T["goal_blue"]
        # frame: U profile (posts + crossbar), GT thick and deep, sticks GT into the field
        mb = MB()
        xf = s * (HX - GT)
        prof = [(-M, G), (-MH, G), (-MH, GH), (MH, GH), (MH, G), (M, G), (M, GH + GT), (-M, GH + GT)]
        n = len(prof)
        mb.face([(xf, y, z) for (y, z) in prof], col, hint=(-s, 0, 0))
        for i in range(n):
            (ya, za), (yb, zb) = prof[i], prof[(i + 1) % n]
            if za == G and zb == G:
                continue
            mb.face([(xf, ya, za), (xg, ya, za), (xg, yb, zb), (xf, yb, zb)], col, hint=(0, zb - za, -(yb - ya)))
        mb.build("SOLID_goal_%s_frame" % nm)
        mb = MB()
        out = T.get("goal_out", col)
        mb.face([(xo, -M, G), (xo, M, G), (xo, M, GH + GT), (xo, -M, GH + GT)], out, hint=(s, 0, 0))
        for sy in (-1, 1):
            mb.face([(xg, sy * M, G), (xo, sy * M, G), (xo, sy * M, GH + GT), (xg, sy * M, GH + GT)], out, hint=(0, sy, 0))
            mb.face([(xg, sy * MH, 0), (xi, sy * MH, 0), (xi, sy * MH, GH), (xg, sy * MH, GH)], inner, hint=(0, -sy, 0))
        mb.face([(xg, -M, GH + GT), (xo, -M, GH + GT), (xo, M, GH + GT), (xg, M, GH + GT)], out, hint=(0, 0, 1))
        mb.face([(xg, -MH, GH), (xi, -MH, GH), (xi, MH, GH), (xg, MH, GH)], inner, hint=(0, 0, -1))
        mb.face([(xi, -MH, 0), (xi, MH, 0), (xi, MH, GH), (xi, -MH, GH)], inner, hint=(-s, 0, 0))
        mb.build("SOLID_goal_%s_box" % nm)
        # net: 4 grids that never cross, 5 cm inside the cavity
        mb = MB()
        o = 0.05
        net = T["net"]
        net_panel(mb, (xi - s * o, -(MH - o), 0), (0, 1, 0), 2 * (MH - o), (0, 0, 1), GH - o, 18, 8, 0.1, (-s, 0, 0), net)
        net_panel(mb, (xg, MH - o, 0), (s, 0, 0), GD - o, (0, 0, 1), GH - o, 9, 8, 0.1, (0, -1, 0), net)
        net_panel(mb, (xg, -(MH - o), 0), (s, 0, 0), GD - o, (0, 0, 1), GH - o, 9, 8, 0.1, (0, 1, 0), net)
        net_panel(mb, (xg, -(MH - o), GH - o), (s, 0, 0), GD - o, (0, 1, 0), 2 * (MH - o), 9, 18, 0.1, (0, 0, -1), net)
        mb.build("DECO_net_%s" % nm)


def markers():
    mk("MK_FIELD_CENTER", (0, 0, 0))
    mk("MK_GOAL_RED", (-HX, 0, 0), 90.0, (2 * MH, 1, GH))
    mk("MK_GOAL_BLUE", (HX, 0, 0), -90.0, (2 * MH, 1, GH))
    mk("MK_BALL_SPAWN", (0, 0, 2.5))
    for k, (x, y) in enumerate(SPAWNS):
        mk("MK_SPAWN_%d" % (k + 1), (x, y, 0.3), face_dir_deg(-x, -y))


def build(T):
    """T: pitch_a pitch_b line wall_top wall_out ramp_red ramp_blue goal_red goal_blue net [wall_low frame_red frame_blue goal_out]"""
    info = {}
    _pitch(T, info)
    _cove_and_walls(T)
    _goals(T)
    markers()
    return info


# kit the themes share

def bx(mb, x0, x1, y0, y1, z0, z1, color, top=None, skip=()):
    x0, x1, y0, y1 = min(x0, x1), max(x0, x1), min(y0, y1), max(y0, y1)
    c = ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)
    f = mb.face
    if "top" not in skip: f([(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)], top or color, away=c)
    if "bottom" not in skip: f([(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)], color, away=c)
    if "xp" not in skip: f([(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)], color, away=c)
    if "xm" not in skip: f([(x0, y0, z0), (x0, y1, z0), (x0, y1, z1), (x0, y0, z1)], color, away=c)
    if "yp" not in skip: f([(x0, y1, z0), (x1, y1, z0), (x1, y1, z1), (x0, y1, z1)], color, away=c)
    if "ym" not in skip: f([(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)], color, away=c)


def cylz(mb, cx, cy, z0, z1, r0, r1, n, col, top=None):
    ra = [(cx + r0 * math.cos(2 * math.pi * i / n), cy + r0 * math.sin(2 * math.pi * i / n)) for i in range(n)]
    rb = [(cx + r1 * math.cos(2 * math.pi * i / n), cy + r1 * math.sin(2 * math.pi * i / n)) for i in range(n)]
    for i in range(n):
        j = (i + 1) % n
        mb.face([(ra[i][0], ra[i][1], z0), (ra[j][0], ra[j][1], z0), (rb[j][0], rb[j][1], z1), (rb[i][0], rb[i][1], z1)], col, away=(cx, cy, (z0 + z1) / 2))
    if r1 > 1e-4:
        mb.face([(p[0], p[1], z1) for p in rb], top or col, hint=(0, 0, 1))


def beam(mb, p0, p1, w, col):
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    if d.length < 1e-6:
        return
    dn = d.normalized()
    ref = Vector((0, 0, 1)) if abs(dn.z) < 0.9 else Vector((1, 0, 0))
    a = dn.cross(ref).normalized() * (w / 2)
    b = dn.cross(a).normalized() * (w / 2)
    c = (p0 + p1) / 2
    q0 = [p0 + a + b, p0 - a + b, p0 - a - b, p0 + a - b]
    q1 = [p1 + a + b, p1 - a + b, p1 - a - b, p1 + a - b]
    for i in range(4):
        j = (i + 1) % 4
        mb.face([q0[i], q0[j], q1[j], q1[i]], col, away=c)


def oval(rx, ry, z, n=48, power=1.0):
    """Ring of n points; power < 1 squares it off (0.5: a rounded rectangle)."""
    out = []
    for i in range(n):
        a = 2 * math.pi * i / n
        c, s = math.cos(a), math.sin(a)
        out.append((rx * math.copysign(abs(c) ** power, c), ry * math.copysign(abs(s) ** power, s), z))
    return out


def sheets(mb, rings, cols):
    """Flat or sloping ground between successive rings (first ring filled)."""
    mb.face(rings[0], cols[0], hint=(0, 0, 1))
    n = len(rings[0])
    for k in range(len(rings) - 1):
        for i in range(n):
            j = (i + 1) % n
            mb.face([rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]], cols[(k + 1) % len(cols)], hint=(0, 0, 1))


def rock(mb, x, y, z0, r, h, cols, rnd, n=7, tiers=3, taper=0.8):
    rings = []
    for t in range(tiers + 1):
        f = t / tiers
        rr = r * (1 - taper * f ** 1.3)
        ox, oy = rnd.uniform(-1, 1) * r * 0.15 * f, rnd.uniform(-1, 1) * r * 0.15 * f
        zz = z0 + h * f
        rings.append([(x + ox + rr * rnd.uniform(0.82, 1.15) * math.cos(2 * math.pi * i / n + t * 0.35),
                       y + oy + rr * rnd.uniform(0.82, 1.15) * math.sin(2 * math.pi * i / n + t * 0.35), zz) for i in range(n)])
    mb.loft(rings, cols)
    mb.face(rings[-1], cols[-1], hint=(0, 0, 1))


def uv_mesh(name, quads, loc=(0, 0, 0)):
    """A mesh with its own UVs (scrolling lava, aurora): quads of (points, uvs, facing); the builder gives it its material."""
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    for pts, uvs, facing in quads:
        P = [Vector(p) for p in pts]
        nrm = (P[1] - P[0]).cross(P[2] - P[0])
        if nrm.dot(Vector(facing)) < 0:
            P.reverse()
            uvs = list(reversed(uvs))
        f = bm.faces.new([bm.verts.new(p) for p in P])
        for l, uv in zip(f.loops, uvs):
            l[uvl].uv = uv
    bm.normal_update()
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    me.materials.append(L.get_material())
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    ob.location = loc
    return ob


def finish(name, info, lights=()):
    """Markers for the lamps, then ArtSource/Arenas/Football_<name>.blend and Assets/_Game/Art/Arenas/Football_<name>.fbx."""
    for i, p in enumerate(lights):
        mk("MK_LIGHT_%d" % (i + 1), tuple(p))
    blend = os.path.join(L.BASE, "ArtSource", "Arenas", "Football_%s.blend" % name)
    fbx = os.path.join(L.BASE, "Assets", "_Game", "Art", "Arenas", "Football_%s.fbx" % name)
    new = L.finish(blend)
    per, total = L.stats()
    info.update(theme=name, new_palette_cells=new, tris=total, per=per, snapped=snapped())
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in bpy.data.objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.export_scene.fbx(filepath=fbx, use_selection=True, object_types={'EMPTY', 'MESH'}, apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                             use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='AUTO',
                             colors_type='LINEAR')
    print("BUILD_INFO " + json.dumps(info))
    print("EXPORTED", fbx, os.path.getsize(fbx))
