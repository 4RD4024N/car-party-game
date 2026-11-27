# Shared set dressing for the Blender-built maps: the things that make a place look used rather than generated.
#
#   import decor_lib as D
#   D.soft_cloud(mb, rnd, x, y, z, size)                 a rounded cumulus of soft puffs (no boxes)
#   D.ruts(mb, rnd, path, z, col)                        two worn wheel ruts along a path across grass
#   D.skid_pair(mb, rnd, path, z, col)                   a car's two black tyre marks along a path
#   D.donut(mb, rnd, x, y, z, r, col)                    the rings a car spinning on the spot leaves
#   D.oil_stain(mb, rnd, x, y, z, r, col)                an irregular dark stain
#   D.crack(mb, rnd, x, y, z, length, col)               a jagged branching crack
#   D.blob(mb, rnd, x, y, z, r, col)                     an irregular flat patch (worn grass, a damp spot)
#
# All of them are flat faces at the height the caller gives (a floor's top plus a centimetre or two - never on the
# floor itself) and none of a call's faces overlap each other, so they never z-fight; give marks that may cross each
# other different heights (2.5 mm apart or more). Colours are palette hexes (arena_lib.cell_of), the caller's.
import math


def _strip(mb, pts, widths, z, col):
    """A flat band along a polyline (x, y), its width per point; quads joined at mitred corners."""
    n = len(pts)
    if n < 2:
        return
    left, right = [], []
    for i in range(n):
        if i == 0:
            dx, dy = pts[1][0] - pts[0][0], pts[1][1] - pts[0][1]
        elif i == n - 1:
            dx, dy = pts[-1][0] - pts[-2][0], pts[-1][1] - pts[-2][1]
        else:
            dx, dy = pts[i + 1][0] - pts[i - 1][0], pts[i + 1][1] - pts[i - 1][1]
        l = math.hypot(dx, dy) or 1.0
        nx, ny = -dy / l, dx / l
        w = widths[i] / 2
        left.append((pts[i][0] + nx * w, pts[i][1] + ny * w, z))
        right.append((pts[i][0] - nx * w, pts[i][1] - ny * w, z))
    for i in range(n - 1):
        if widths[i] < 1e-4 and widths[i + 1] < 1e-4:
            continue
        q = [right[i], right[i + 1], left[i + 1], left[i]]
        if widths[i] < 1e-4:
            q = [right[i + 1], left[i + 1], left[i]]
        elif widths[i + 1] < 1e-4:
            q = [right[i], right[i + 1], left[i]]
        mb.face(q, col, hint=(0, 0, 1))


def resample(path, step):
    """A polyline (x, y) cut into pieces about step long, the corners kept."""
    out = [tuple(path[0][:2])]
    for a, b in zip(path, path[1:]):
        L = math.hypot(b[0] - a[0], b[1] - a[1])
        k = max(1, int(L / step))
        for i in range(1, k + 1):
            t = i / k
            out.append((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t))
    return out


def smooth(path, rounds=2):
    """Corners rounded off (Chaikin): a path drawn as a few points becomes a curve."""
    p = [tuple(q[:2]) for q in path]
    for _ in range(rounds):
        out = [p[0]]
        for a, b in zip(p, p[1:]):
            out.append((a[0] * 0.75 + b[0] * 0.25, a[1] * 0.75 + b[1] * 0.25))
            out.append((a[0] * 0.25 + b[0] * 0.75, a[1] * 0.25 + b[1] * 0.75))
        out.append(p[-1])
        p = out
    return p


def _offset(path, d):
    out = []
    n = len(path)
    for i in range(n):
        a, b = path[max(0, i - 1)], path[min(n - 1, i + 1)]
        dx, dy = b[0] - a[0], b[1] - a[1]
        l = math.hypot(dx, dy) or 1.0
        out.append((path[i][0] - dy / l * d, path[i][1] + dx / l * d))
    return out


def _broken(mb, rnd, pts, width, z, col, keep=0.85, fade=3):
    """A band along pts with gaps in it (worn away here and there), its ends tapering."""
    n = len(pts)
    i = 0
    while i < n - 1:
        run = rnd.randint(6, 18)
        j = min(n - 1, i + run)
        if rnd.random() < keep and j - i >= 2:
            seg = pts[i:j + 1]
            m = len(seg)
            ws = []
            for k in range(m):
                t = min(k, m - 1 - k)
                ws.append(width * (min(1.0, t / fade) if fade else 1.0) * rnd.uniform(0.8, 1.1))
            ws[0] = ws[-1] = 0.0
            _strip(mb, seg, ws, z, col)
        i = j + rnd.randint(1, 3)


def ruts(mb, rnd, path, z, col, gauge=1.6, width=0.42, step=1.2, wobble=0.18):
    """Two worn wheel ruts across grass along a path (x, y points, smoothed): a car's gauge apart, broken, wobbling."""
    p = resample(smooth(path), step)
    p = [(x + rnd.uniform(-wobble, wobble) * 0.3, y + rnd.uniform(-wobble, wobble) * 0.3) for x, y in p]
    for side in (-0.5, 0.5):
        _broken(mb, rnd, _offset(p, side * gauge), width, z, col)


def skid_pair(mb, rnd, path, z, col, gauge=1.55, width=0.24, step=0.6):
    """A car's two tyre marks along a path (smoothed), fading in and out."""
    p = resample(smooth(path, 3), step)
    for side in (-0.5, 0.5):
        q = _offset(p, side * gauge)
        m = len(q)
        ws = [width * min(1.0, min(k, m - 1 - k) / 5.0) * rnd.uniform(0.85, 1.05) for k in range(m)]
        ws[0] = ws[-1] = 0.0
        _strip(mb, q, ws, z, col)


def donut(mb, rnd, x, y, z, r, col, width=0.26, gap=1.5, turns=0.92):
    """Rear and front wheel rings of a car spinning on the spot (open arcs, never closing over themselves)."""
    for rr in (r, r + gap):
        a0 = rnd.uniform(0, 2 * math.pi)
        n = max(12, int(2 * math.pi * rr * turns / 0.5))
        pts = [(x + rr * math.cos(a0 + 2 * math.pi * turns * k / n), y + rr * math.sin(a0 + 2 * math.pi * turns * k / n)) for k in range(n + 1)]
        ws = [width * min(1.0, min(k, n - k) / 6.0) for k in range(n + 1)]
        _strip(mb, pts, ws, z, col)


def _wobbly(rnd, x, y, r, n, rough):
    ph = [rnd.uniform(0, 2 * math.pi) for _ in range(3)]
    out = []
    for i in range(n):
        a = 2 * math.pi * i / n
        k = 1 + rough * (0.5 * math.sin(2 * a + ph[0]) + 0.3 * math.sin(3 * a + ph[1]) + 0.2 * math.sin(5 * a + ph[2]))
        k *= rnd.uniform(0.92, 1.06)
        out.append((x + math.cos(a) * r * k, y + math.sin(a) * r * k))
    return out


def blob(mb, rnd, x, y, z, r, col, n=14, rough=0.35):
    """An irregular flat patch: a star-shaped polygon fanned from its middle (convex fan pieces only)."""
    ring = _wobbly(rnd, x, y, r, n, rough)
    for i in range(n):
        a, b = ring[i], ring[(i + 1) % n]
        mb.face([(x, y, z), (a[0], a[1], z), (b[0], b[1], z)], col, hint=(0, 0, 1))


def oil_stain(mb, rnd, x, y, z, r, col):
    """A dark stain: a blob and a few drips beside it (a step higher, so one that reaches the blob never z-fights)."""
    blob(mb, rnd, x, y, z, r, col, n=12, rough=0.45)
    for i in range(rnd.randint(1, 3)):
        a = rnd.uniform(0, 2 * math.pi)
        d = r * rnd.uniform(1.9, 2.6)
        blob(mb, rnd, x + math.cos(a) * d, y + math.sin(a) * d, z + 0.0025 * (i + 1), r * rnd.uniform(0.15, 0.3), col, n=7, rough=0.3)


def crack(mb, rnd, x, y, z, length, col, width=0.05, branches=2):
    """A jagged crack in a slab or asphalt, a branch or two off it (each piece at its own height step: no overlaps)."""
    def line(x0, y0, ang, L, w, zz):
        pts = [(x0, y0)]
        n = max(3, int(L / 0.35))
        a = ang
        for _ in range(n):
            a += rnd.uniform(-0.6, 0.6)
            px, py = pts[-1]
            seg = L / n
            pts.append((px + math.cos(a) * seg, py + math.sin(a) * seg))
        ws = [w * (1 - k / n) ** 0.7 * rnd.uniform(0.7, 1.2) for k in range(n + 1)]
        ws[-1] = 0.0
        _strip(mb, pts, ws, zz, col)
        return pts
    ang = rnd.uniform(0, 2 * math.pi)
    main = line(x, y, ang, length, width, z)
    for b in range(branches):
        p = main[rnd.randint(1, max(1, len(main) - 2))]
        line(p[0], p[1], ang + rnd.choice((-1, 1)) * rnd.uniform(0.6, 1.3), length * rnd.uniform(0.25, 0.5), width * 0.6, z + 0.0025 * (b + 1))


def _puff(mb, c, rx, ry, rz_top, rz_bot, n, rings, top_col, under_col, yaw=0.0):
    """A soft puff: an ellipsoid, rounder on top than underneath."""
    ca, sa = math.cos(yaw), math.sin(yaw)
    lat = []
    for k in range(1, rings):
        t = math.pi * k / rings
        up = math.cos(t)
        rr = math.sin(t)
        z = c[2] + up * (rz_top if up > 0 else rz_bot)
        ring = []
        for i in range(n):
            a = 2 * math.pi * (i + 0.5 * (k % 2)) / n
            lx, ly = math.cos(a) * rx * rr, math.sin(a) * ry * rr
            ring.append((c[0] + ca * lx - sa * ly, c[1] + sa * lx + ca * ly, z))
        lat.append((ring, up))
    top, bot = (c[0], c[1], c[2] + rz_top), (c[0], c[1], c[2] - rz_bot)
    first, last = lat[0][0], lat[-1][0]
    for i in range(n):
        j = (i + 1) % n
        mb.face([first[i], first[j], top], top_col, away=c)
        mb.face([last[j], last[i], bot], under_col, away=c)
    for k in range(len(lat) - 1):
        (a, ua), (b, ub) = lat[k], lat[k + 1]
        col = top_col if (ua + ub) / 2 > -0.25 else under_col
        for i in range(n):
            j = (i + 1) % n
            mb.face([a[i], a[j], b[j], b[i]], col, away=c)


def soft_cloud(mb, rnd, cx, cy, cz, size, cols=("f2f2ed", "ededeb"), yaw=None, puffs=None, detail=8):
    """A cumulus about size metres long: soft overlapping puffs, the big ones in the middle, a flatter, darker
    underside. No two puffs share a centre or a height, so their surfaces only ever cross, never lie on each other."""
    yaw = rnd.uniform(0, math.pi) if yaw is None else yaw
    k = puffs or rnd.randint(4, 7)
    ca, sa = math.cos(yaw), math.sin(yaw)
    for i in range(k):
        t = (i / (k - 1) - 0.5) if k > 1 else 0.0
        along = t * size * 0.85 + rnd.uniform(-0.06, 0.06) * size
        across = rnd.uniform(-0.12, 0.12) * size
        r = size * (0.36 - 0.36 * abs(t) + rnd.uniform(0.02, 0.08))
        x, y = cx + ca * along - sa * across, cy + sa * along + ca * across
        z = cz + r * 0.35 + 0.031 * i
        _puff(mb, (x, y, z), r * rnd.uniform(1.0, 1.2), r * rnd.uniform(0.75, 0.95), r * rnd.uniform(0.8, 1.0), r * 0.32,
              detail, max(4, detail // 2 + 1), cols[0], cols[1 % len(cols)], yaw + rnd.uniform(-0.4, 0.4))
