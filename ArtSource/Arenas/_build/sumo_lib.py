
import math, random
import arena_lib as L
from arena_lib import MB, mk, offset_path, face_dir_deg

RED, WHITE, GOLD = "d91f1f", "f2f2ed", "d9ad33"
UP = (0, 0, 1)

def lnorm(a, b):
    dx, dy = b[0] - a[0], b[1] - a[1]
    l = math.hypot(dx, dy)
    return (-dy / l, dx / l)

def offset_loop(P, d):
    n = len(P)
    out = []
    for i in range(n):
        a, b, c = P[i - 1], P[i], P[(i + 1) % n]
        n1, n2 = lnorm(a, b), lnorm(b, c)
        s = max(1e-3, 1 + n1[0] * n2[0] + n1[1] * n2[1])
        out.append((b[0] + (n1[0] + n2[0]) / s * d, b[1] + (n1[1] + n2[1]) / s * d))
    return out

def circle(n, r, cx=0.0, cy=0.0, a0=0.0, ccw=True):
    pts = [(cx + r * math.cos(a0 + 2 * math.pi * i / n), cy + r * math.sin(a0 + 2 * math.pi * i / n)) for i in range(n)]
    return pts if ccw else pts[::-1]

def ringz(P2, z):
    return [(x, y, z) for x, y in P2]

def scaled(P2, s):
    return [(x * s, y * s) for x, y in P2]

def rect(sx, sy):
    return [(sx, -sy), (sx, sy), (-sx, sy), (-sx, -sy)]

def rot2(p, k):
    x, y = p
    for _ in range(k % 4):
        x, y = -y, x
    return (x, y)

def loft_out(mb, rings, colors, cap_top=None, cap_bottom=None, inward=False):
    for k in range(len(rings) - 1):
        r0, r1 = rings[k], rings[k + 1]
        n = len(r0)
        col = colors[k % len(colors)]
        for i in range(n):
            j = (i + 1) % n
            dx, dy = r0[j][0] - r0[i][0], r0[j][1] - r0[i][1]
            if math.hypot(dx, dy) < 1e-9:
                dx, dy = r1[j][0] - r1[i][0], r1[j][1] - r1[i][1]
            if math.hypot(dx, dy) < 1e-9:
                continue
            hint = (-dy, dx, 0) if inward else (dy, -dx, 0)
            mb.face([r0[i], r0[j], r1[j], r1[i]], col, hint=hint)
    if cap_top:
        mb.face(rings[0], cap_top, hint=(0, 0, 1))
    if cap_bottom:
        mb.face(rings[-1], cap_bottom, hint=(0, 0, -1))

def band_faces(mb, r0, r1, n, colorfn, z=0.0, a0=0.0, cx=0.0, cy=0.0):
    for i in range(n):
        a, b = a0 + 2 * math.pi * i / n, a0 + 2 * math.pi * (i + 1) / n
        c = colorfn(i)
        pa1 = (cx + r1 * math.cos(a), cy + r1 * math.sin(a), z)
        pb1 = (cx + r1 * math.cos(b), cy + r1 * math.sin(b), z)
        if r0 <= 0:
            mb.face([(cx, cy, z), pa1, pb1], c, hint=UP)
        else:
            pa0 = (cx + r0 * math.cos(a), cy + r0 * math.sin(a), z)
            pb0 = (cx + r0 * math.cos(b), cy + r0 * math.sin(b), z)
            mb.face([pa0, pa1, pb1, pb0], c, hint=UP)

def flat_strips(mb, P, Q, closed, z, colorfn, stripe=1.0):
    n = len(P)
    segs = n if closed else n - 1
    cnt = 0
    for i in range(segs):
        j = (i + 1) % n
        a, b, qa, qb = P[i], P[j], Q[i], Q[j]
        ln = math.hypot(b[0] - a[0], b[1] - a[1])
        m = max(1, int(round(ln / stripe)))
        for s in range(m):
            t0, t1 = s / m, (s + 1) / m
            p0 = (a[0] + (b[0] - a[0]) * t0, a[1] + (b[1] - a[1]) * t0, z)
            p1 = (a[0] + (b[0] - a[0]) * t1, a[1] + (b[1] - a[1]) * t1, z)
            q0 = (qa[0] + (qb[0] - qa[0]) * t0, qa[1] + (qb[1] - qa[1]) * t0, z)
            q1 = (qa[0] + (qb[0] - qa[0]) * t1, qa[1] + (qb[1] - qa[1]) * t1, z)
            mb.face([p0, p1, q1, q0], colorfn(cnt), hint=UP)
            cnt += 1

def rim_from(mb, P, Q, closed, h=0.08, z0=0.0, skip=None, stripe=1.0):
    n = len(P)
    segs = n if closed else n - 1
    cnt = 0
    for i in range(segs):
        j = (i + 1) % n
        if skip is not None and skip(i):
            cnt += 1
            continue
        a, b, qa, qb = P[i], P[j], Q[i], Q[j]
        ln = math.hypot(b[0] - a[0], b[1] - a[1])
        m = max(1, int(round(ln / stripe)))
        nx, ny = lnorm(a, b)
        for s in range(m):
            t0, t1 = s / m, (s + 1) / m
            p0 = (a[0] + (b[0] - a[0]) * t0, a[1] + (b[1] - a[1]) * t0)
            p1 = (a[0] + (b[0] - a[0]) * t1, a[1] + (b[1] - a[1]) * t1)
            q0 = (qa[0] + (qb[0] - qa[0]) * t0, qa[1] + (qb[1] - qa[1]) * t0)
            q1 = (qa[0] + (qb[0] - qa[0]) * t1, qa[1] + (qb[1] - qa[1]) * t1)
            col = RED if cnt % 2 == 0 else WHITE
            cnt += 1
            mb.face([(p0[0], p0[1], z0), (p1[0], p1[1], z0), (q1[0], q1[1], z0 + h), (q0[0], q0[1], z0 + h)], col, hint=UP)
            mb.face([(q0[0], q0[1], z0), (q1[0], q1[1], z0), (q1[0], q1[1], z0 + h), (q0[0], q0[1], z0 + h)], col, hint=(nx, ny, 0))

def crown(mb, cx, cy, z, s=1.0, color=GOLD):
    polys = [[(-1.2, -0.7), (1.2, -0.7), (1.2, -0.1), (-1.2, -0.1)],
             [(-1.2, -0.1), (-0.6, -0.1), (-0.9, 0.7)],
             [(-0.4, -0.1), (0.4, -0.1), (0.0, 0.9)],
             [(0.6, -0.1), (1.2, -0.1), (0.9, 0.7)]]
    for poly in polys:
        mb.face([(cx + x * s, cy + y * s, z) for x, y in poly], color, hint=UP)

def cyl(mb, r, z0, z1, n, color, top_color=None, ch=0.15, a0=0.0):
    base = circle(n, r, 0, 0, a0)
    top = circle(n, r - ch, 0, 0, a0)
    rings = [ringz(base, z0), ringz(base, z1 - ch), ringz(top, z1)]
    loft_out(mb, rings, [color, top_color or color])
    mb.face(rings[-1], top_color or color, hint=UP)

def cbox(mb, x0, x1, y0, y1, z0, z1, color, top_color=None, ch=0.15):
    r0 = [(x1, y0), (x1, y1), (x0, y1), (x0, y0)]
    r1 = [(x1 - ch, y0 + ch), (x1 - ch, y1 - ch), (x0 + ch, y1 - ch), (x0 + ch, y0 + ch)]
    rings = [ringz(r0, z0), ringz(r0, z1 - ch), ringz(r1, z1)]
    loft_out(mb, rings, [color, top_color or color])
    mb.face(rings[-1], top_color or color, hint=UP)

def bar_seg(mb, x0, x1, hw, z0, z1, ch, color, cap0=False, cap1=False):
    prof = [(-hw, z0), (hw, z0), (hw, z1 - ch), (hw - ch, z1), (-hw + ch, z1), (-hw, z1 - ch)]
    c = ((x0 + x1) / 2, 0, (z0 + z1) / 2)
    n = len(prof)
    for i in range(n):
        j = (i + 1) % n
        mb.face([(x0, prof[i][0], prof[i][1]), (x1, prof[i][0], prof[i][1]), (x1, prof[j][0], prof[j][1]), (x0, prof[j][0], prof[j][1])], color, away=c)
    if cap0:
        mb.face([(x0, y, z) for y, z in prof], color, hint=(-1, 0, 0))
    if cap1:
        mb.face([(x1, y, z) for y, z in prof], color, hint=(1, 0, 0))

def obox(mb, cx, cy, ang, hl, hw, z0, z1, color, top=None, skip=()):
    # skip: hidden faces to omit ("top", "bottom", "+x", "-x", "+y", "-y" in the box's local frame)
    ca, sa = math.cos(ang), math.sin(ang)
    def P(sx, sy, z):
        return (cx + ca * sx * hl - sa * sy * hw, cy + sa * sx * hl + ca * sy * hw, z)
    c = (cx, cy, (z0 + z1) / 2)
    if "top" not in skip:
        mb.face([P(-1, -1, z1), P(1, -1, z1), P(1, 1, z1), P(-1, 1, z1)], top or color, away=c)
    if "bottom" not in skip:
        mb.face([P(-1, -1, z0), P(1, -1, z0), P(1, 1, z0), P(-1, 1, z0)], color, away=c)
    for tag, (a, b) in (("+x", ((1, -1), (1, 1))), ("+y", ((1, 1), (-1, 1))), ("-x", ((-1, 1), (-1, -1))), ("-y", ((-1, -1), (1, -1)))):
        if tag in skip:
            continue
        mb.face([P(a[0], a[1], z0), P(b[0], b[1], z0), P(b[0], b[1], z1), P(a[0], a[1], z1)], color, away=c)

# ---------- break-away props (origin at base centre) ----------
def mb_cone():
    mb = MB()
    mb.box(-0.35, 0.35, -0.35, 0.35, 0, 0.05, "1f1f24")
    rings = [ringz(circle(8, 0.26), 0.05), ringz(circle(8, 0.19), 0.28), ringz(circle(8, 0.15), 0.42), ringz(circle(8, 0.06), 0.7)]
    loft_out(mb, rings, ["f2801a", "f2f2ed", "f2801a"])
    mb.face(rings[-1], "f2801a", hint=UP)
    return mb

def mb_barrel(color):
    mb = MB()
    lv = [(0.32, 0.0), (0.35, 0.12), (0.37, 0.45), (0.35, 0.78), (0.32, 0.9)]
    rings = [ringz(circle(8, r), z) for r, z in lv]
    loft_out(mb, rings, ["4d4d52", color, color, "4d4d52"])
    mb.face(rings[-1], color, hint=UP)
    mb.face(rings[0], "4d4d52", hint=(0, 0, -1))
    return mb

def mb_crate():
    mb = MB()
    mb.box(-0.45, 0.45, -0.45, 0.45, 0, 0.9, "9a5a3c", top="c66a3d")
    mb.box(-0.47, 0.47, -0.47, 0.47, 0.08, 0.2, "6e4330")
    mb.box(-0.47, 0.47, -0.47, 0.47, 0.7, 0.82, "6e4330")
    return mb

def mb_barrier():
    mb = MB()
    for k in range(4):
        mb.box(-0.9 + 0.45 * k, -0.9 + 0.45 * (k + 1), -0.2, 0.2, 0, 0.8, RED if k % 2 == 0 else WHITE)
    return mb

def make_brk(root, ctx, kind, loc, color="d91f1f"):
    ctx["brk"][kind] = ctx["brk"].get(kind, 0) + 1
    name = "BRK_%s_%d" % (kind, ctx["brk"][kind])
    mb = {"cone": mb_cone, "crate": mb_crate, "barrier": mb_barrier}.get(kind, None)
    mb = mb() if mb else mb_barrel(color)
    return mb.build(name, loc=loc, parent=root).name

# ---------- environment decor ----------
def person(mb, rnd, x, y, z, shirts, skins, dh=0.0):
    """A spectator (the shared one, crowd_lib); dh is kept for the callers (the shared figure's own jitter does it)."""
    import crowd_lib
    look = crowd_lib.look(rnd, shirts=shirts, skins=skins)
    crowd_lib.spectator(mb, x, y, z, rnd.uniform(0, 360), rnd, lod=1, look=look, height=rnd.uniform(1.6, 1.85) + dh)

def palm(mb, rnd, x, y, z, h=6.0):
    rings = [ringz(circle(6, 0.38, x, y), z), ringz(circle(6, 0.28, x, y, 0.2), z + h * 0.5), ringz(circle(6, 0.2, x, y, 0.4), z + h)]
    loft_out(mb, rings, ["9a5a3c", "734d29"])
    for k in range(7):
        a = 2 * math.pi * k / 7 + rnd.uniform(-0.2, 0.2)
        ca, sa = math.cos(a), math.sin(a)
        tip = (x + ca * 3.0, y + sa * 3.0, z + h - 1.2)
        mid = (x + ca * 1.5, y + sa * 1.5, z + h + 0.25)
        l = (mid[0] - sa * 0.7, mid[1] + ca * 0.7, mid[2])
        r_ = (mid[0] + sa * 0.7, mid[1] - ca * 0.7, mid[2])
        mb.face([(x, y, z + h), l, tip], "3f7a3a", hint=UP)
        mb.face([(x, y, z + h), tip, r_], "6ead4d", hint=UP)

def islet(mb, rnd, cx, cy, ztop, r, th, people=14, palms=0):
    P = circle(10, r, cx, cy)
    rings = [ringz(P, ztop), ringz(circle(10, r * 0.92, cx, cy), ztop - 0.6), ringz(circle(10, r * 0.55, cx, cy), ztop - 3.2), ringz(circle(10, r * 0.12, cx, cy), ztop - 6.0)]
    loft_out(mb, rings, th["rock"], cap_top=th["top"])
    if palms:
        for k in range(palms):
            a = 2 * math.pi * k / palms + rnd.uniform(0, 1)
            palm(mb, rnd, cx + math.cos(a) * r * 0.5, cy + math.sin(a) * r * 0.5, ztop, rnd.uniform(5.0, 6.5))
    else:
        placed = []
        for k in range(people):
            a = rnd.uniform(0, 2 * math.pi)
            rr = rnd.uniform(0.2, 0.62) * r
            x = _clear_axis(cx + math.cos(a) * rr, [p[0] for p in placed], (0.28, 0.17))
            y = _clear_axis(cy + math.sin(a) * rr, [p[1] for p in placed], (0.22, 0.17))
            placed.append((x, y))
            person(mb, rnd, x, y, ztop, th["shirts"], th["skins"], dh=0.006 * k)

def _clear_axis(v, others, halves, tol=0.004, step=0.01):
    # nudge a spectator along one axis until none of its side planes (v +- half) lies within tol of a side plane of an
    # already placed spectator on the same islet (coplanar side faces of overlapping boxes z-fight); no rnd draws
    def hit(v):
        for o in others:
            for h1 in halves:
                for h2 in halves:
                    for s1 in (-1, 1):
                        for s2 in (-1, 1):
                            if abs((v + s1 * h1) - (o + s2 * h2)) < tol:
                                return True
        return False
    while hit(v):
        v += step
    return v

def cloud(mb, rnd, cx, cy, cz, s, cols):
    """A soft cumulus (decor_lib.soft_cloud), about 2.4 s long."""
    import decor_lib
    decor_lib.soft_cloud(mb, rnd, cx, cy, cz, s * 2.4, tuple(cols[:2]) if len(cols) > 1 else (cols[0], cols[0]))


def cloud_boxes_old(mb, rnd, cx, cy, cz, s, cols):
    for k in range(rnd.randint(3, 5)):
        dx, dy = rnd.uniform(-s, s), rnd.uniform(-s, s)
        w, h, d = s * rnd.uniform(0.7, 1.3), s * rnd.uniform(0.25, 0.4), s * rnd.uniform(0.5, 0.9)
        # each puff sits a little higher (k * 4 cm) so overlapping puffs never share a coplanar underside
        mb.box(cx + dx - w / 2, cx + dx + w / 2, cy + dy - d / 2, cy + dy + d / 2, cz + 0.04 * k, cz + 0.04 * k + h, cols[k % len(cols)])

def light_frame(mb, cx, cy, z0, ang, th):
    ca, sa = math.cos(ang), math.sin(ang)
    for sgn in (-1, 1):
        obox(mb, cx - sa * 3.0 * sgn, cy + ca * 3.0 * sgn, ang, 0.25, 0.25, z0, z0 + 6.0, th["post"])
    # cross bar spans only the gap between the posts (it used to run through them, sharing their top/front/back/end
    # planes); its end caps sit against the posts' inner faces and are skipped
    obox(mb, cx, cy, ang, 0.25, 2.75, z0 + 5.4, z0 + 6.0, th["bar"], skip=("+y", "-y"))
    obox(mb, cx, cy, ang, 0.06, 2.6, z0 + 1.0, z0 + 5.2, th["banner"])
    for t in (-2.0, 0.0, 2.0):
        obox(mb, cx - sa * t, cy + ca * t, ang, 0.35, 0.35, z0 + 6.0, z0 + 6.5, "f3e3a0", skip=("bottom",))

def column_piece(mb, rnd, cx, cy, cz, r, h, cols):
    base = circle(8, r, cx, cy)
    rings = [ringz(base, cz), ringz(base, cz + h)]
    loft_out(mb, rings, [cols[0]])
    mb.face(rings[-1], cols[1], hint=UP)
    mb.face(rings[0], cols[1], hint=(0, 0, -1))

ENV_LIM = 72.0   # everything (decor included) stays within +-75 m of the arena root; 3 m spare

def add_env(root, tag, rmax, th, rnd, lim=ENV_LIM):
    names = []
    R = rmax + 16.0
    mb = MB()
    Ri = min(R, lim - 3.6)
    for k in range(6):
        a = math.radians(60 * k + 15)
        islet(mb, rnd, Ri * math.cos(a), Ri * math.sin(a), th.get("islet_z", -9.0), 3.4, th, people=14, palms=3 if th.get("palms") else 0)
    names.append(mb.build("DECO_%s_env_islets" % tag, parent=root).name)
    mb = MB()
    Rf = min(R + 4, lim - 3.5)
    for k in range(4):
        a = math.radians(30 + 90 * k)
        light_frame(mb, Rf * math.cos(a), Rf * math.sin(a), 18.0, a + math.pi / 2, th)
    names.append(mb.build("DECO_%s_env_frames" % tag, parent=root).name)
    mb = MB()
    for k in range(8):
        a = rnd.uniform(0, 2 * math.pi)
        rr = R + rnd.uniform(-2, 10)
        s = rnd.uniform(3.5, 6)
        rr = min(rr, lim - 1.7 * s)
        cloud(mb, rnd, rr * math.cos(a), rr * math.sin(a), rnd.uniform(-15, -11), s, th["cloud"])
    for k in range(4):
        a = rnd.uniform(0, 2 * math.pi)
        rr = R + rnd.uniform(0, 12)
        s = rnd.uniform(4, 7)
        rr = min(rr, lim - 1.7 * s)
        cloud(mb, rnd, rr * math.cos(a), rr * math.sin(a), rnd.uniform(22, 27), s, th["cloud"])
    names.append(mb.build("DECO_%s_env_clouds" % tag, parent=root).name)
    if th.get("columns"):
        mb = MB()
        for k in range(8):
            a = math.radians(45 * k + 10)
            rr = min(R + rnd.uniform(-1, 6), lim - 1.3)
            column_piece(mb, rnd, rr * math.cos(a), rr * math.sin(a), rnd.uniform(16, 22), rnd.uniform(0.8, 1.2), rnd.uniform(3, 6), th["columns"])
        names.append(mb.build("DECO_%s_env_columns" % tag, parent=root).name)
    return names

# Spawn numbering: player i gets MK_SPAWN_i, so 1-2, 1-4 and 1-8 must each be symmetric.
SPAWN_TAB = [0, 180, 90, 270, 45, 225, 135, 315]

def ring_spawns(r, theta, z=0.3, shifts=None):
    out = []
    for i, a in enumerate(SPAWN_TAB):
        d = math.radians(theta + a + (shifts[i] if shifts else 0.0))
        out.append((r * math.cos(d), r * math.sin(d), z))
    return out

def markers(root, nn, spawns, hill=None, center_z=0.0, hill_r=6.0):
    suf = "" if nn == 1 else ".%03d" % (nn - 1)
    mk("MK_ARENA_CENTER" + suf, (0, 0, center_z), parent=root)
    for i, (x, y, z) in enumerate(spawns, 1):
        mk("MK_SPAWN_%d%s" % (i, suf), (x, y, z), face_dir_deg(-x, -y), parent=root)
    if hill:
        mk("MK_HILL" + suf, hill, 0.0, (hill_r, 1, 1), parent=root)

def theme(**kw):
    t = dict(shirts=["d91f1f", "1f47b8", "f5cc1a", "1a8c40", "f2801a", "f2f2ed", "1f66d9", "5a4a7a"], skins=["f6c9a8", "c66a3d", "9a5a3c", "734d29"],
             cloud=["f2f2ed", "ededeb"])
    t.update(kw)
    return t
