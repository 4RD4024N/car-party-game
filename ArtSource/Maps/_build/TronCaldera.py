# -*- coding: utf-8 -*-
# tron map "Volkan Kalderası" (parts for the code-built arena, TronMode.Map.Caldera.cs): an obsidian floor in a volcano's crater
# run: blender -b --factory-startup --python ArtSource/Maps/_build/TronCaldera.py
# out: Assets/_Game/Art/Resources/Party/TronCaldera<Part>.fbx, ArtSource/Maps/TronCaldera.blend, TronCaldera_report.json
# Blender (x, y, z) is Unity (x, z, height) once ArenaKit has turned the model. Floor, cracks, crater and lava share one origin,
# the middle of the floor's top (z = 0). A rock stands on its own origin; the code puts it on a circle and scales it to that
# circle's radius (ROCK_RADIUS here is CalderaMap.RockModels there). Cracks and lava are shown glowing by the code, which
# keeps their palette colours as the glow's tones.
# Second UV set, read by the map's shaders (Assets/_Game/Resources/Shaders/TronCaldera*.shader): on the floor two random
# numbers per plate (0.1..1; 0 on the rim), on the lava how far across a fall (-1..1) and how many metres down it.
import bpy, math, os, sys, json, random
from mathutils import Vector, noise

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402
A = F.A

OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "TronCaldera.blend")
OUT_REPORT = os.path.join(HERE, "TronCaldera_report.json")

FLOOR_R = 98.0
OBSIDIAN = ["#050508", "#050508", "#050508", "#18181A", "#18181A", "#18181A", "#1C1C1E", "#1C1C1E", "#1F1D1C", "#1F1F24"]
BASALT = ["#2B2B30", "#33373D", "#3A3C41", "#2A2826", "#3A3A40", "#2B2D33"]
BASALT_L = ["#47494F", "#4A4D55"]
BASALT_D = ["#232428", "#1F1F24", "#1C1C1E"]
SCORCH = "#5A1618"
FOOT = ["#2A231F", "#382B20", "#1F1D1C", "#2B2620", "#2A231F", "#5A1618"]
LOW = ["#2A2826", "#2D2B29", "#232428", "#3A3836", "#2E2C2A"]
MID = ["#3D3A37", "#45423D", "#4A4034", "#3A3836", "#4B3524"]
HIGH = ["#575246", "#5B5146", "#4A4540", "#45423D", "#6F6A5C"]
FLANK = ["#3A3836", "#45423D", "#3D3A37", "#2D2B29"]
LAVA_HOT = ["#FFE27A", "#FFD933"]
LAVA = ["#FF8A1F", "#FF591A"]
LAVA_COOL = ["#E63C32", "#D91F1F"]
CRACK = "#FF591A"
CRACK_THIN = "#E63C32"

ROCK_RADIUS = {"TronCalderaSpireA": 3.0, "TronCalderaSpireB": 3.0, "TronCalderaPillar": 1.6}


def J(seed):
    r = random.Random(seed)
    return lambda a, b: r.uniform(a, b)


def pick(j, cols):
    return cols[int(j(0, len(cols) - 0.001))]


def same(j, cols):
    """pick() that still draws its random number, but always gives the list's first colour: one colour per surface, the shader does the rest"""
    pick(j, cols)
    return cols[0]


def second_uv(mb, name):
    """A second UV set on a part that has no faces yet; the palette's stays the first."""
    layer = mb.bm.loops.layers.uv.new(name)
    mb.uvl = mb.bm.loops.layers.uv["UVMap"]
    mb.cl = mb.bm.faces.layers.int["cellcode"]
    return layer



def clip_half(poly, nx, ny, c):
    """The part of a convex polygon where nx * x + ny * y <= c."""
    out = []
    n = len(poly)
    for i in range(n):
        a, b = poly[i], poly[(i + 1) % n]
        da = nx * a[0] + ny * a[1] - c
        db = nx * b[0] + ny * b[1] - c
        if da <= 0.0:
            out.append(a)
        if (da < 0.0 < db) or (db < 0.0 < da):
            t = da / (da - db)
            out.append((a[0] + t * (b[0] - a[0]), a[1] + t * (b[1] - a[1])))
    return out


_PLATES = None


def plates():
    """Seeds and their cells: [(seed, polygon)], the same for the floor and the cracks."""
    global _PLATES
    if _PLATES is not None:
        return _PLATES
    j = J(7331)
    step = 7.2
    seeds = []
    row = 0
    y = -112.0
    while y <= 112.0:
        x = -112.0 + (step / 2 if row % 2 else 0.0)
        while x <= 112.0:
            p = (x + j(-0.38, 0.38) * step, y + j(-0.38, 0.38) * step)
            if math.hypot(*p) < 107.0:
                seeds.append(p)
            x += step
        y += step * 0.866
        row += 1
    disc = [(FLOOR_R * math.cos(2 * math.pi * i / 64), FLOOR_R * math.sin(2 * math.pi * i / 64)) for i in range(64)]
    buckets = {}
    cell = 20.0
    for n, p in enumerate(seeds):
        buckets.setdefault((int(p[0] // cell), int(p[1] // cell)), []).append(n)
    out = []
    for n, p in enumerate(seeds):
        poly = disc
        bx, by = int(p[0] // cell), int(p[1] // cell)
        for gx in range(bx - 1, bx + 2):
            for gy in range(by - 1, by + 2):
                for m in buckets.get((gx, gy), ()):
                    if m == n:
                        continue
                    q = seeds[m]
                    if (q[0] - p[0]) ** 2 + (q[1] - p[1]) ** 2 > 20.0 ** 2:
                        continue
                    poly = clip_half(poly, q[0] - p[0], q[1] - p[1], (q[0] ** 2 + q[1] ** 2 - p[0] ** 2 - p[1] ** 2) / 2)
                    if len(poly) < 3:
                        break
                if len(poly) < 3:
                    break
            if len(poly) < 3:
                break
        poly = A.dedupe(poly, 1e-4) if len(poly) >= 3 else []
        if len(poly) >= 3:
            out.append((p, poly))
    _PLATES = out
    return out


# FLOOR 196 across, 1 thick: the top at z = 0, flat (the code's box is what cars drive on)
def floor(mb):
    plate = second_uv(mb, "Plate")
    j = J(1907)
    own = J(2711)
    for (seed, poly) in plates():
        shade = noise.noise(Vector((seed[0] / 31.0, seed[1] / 31.0, 4.2)))
        cols = OBSIDIAN[:6] if shade < -0.1 else OBSIDIAN
        f = mb.face([(p[0], p[1], 0.0) for p in poly], pick(j, cols), hint=(0, 0, 1))
        if f is None:
            continue
        uv = (own(0.1, 1.0), own(0.1, 1.0))
        for l in f.loops:
            l[plate].uv = uv
    n = 64
    for i in range(n):
        a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        p, q = (FLOOR_R * math.cos(a0), FLOOR_R * math.sin(a0)), (FLOOR_R * math.cos(a1), FLOOR_R * math.sin(a1))
        mb.face([(p[0], p[1], -1.0), (q[0], q[1], -1.0), (q[0], q[1], 0.0), (p[0], p[1], 0.0)], OBSIDIAN[0], away=(0, 0, -0.5))


CRACK_STATS = {}


# CRACKS: flat strips on z = 0 along the joints where two slow noise fields change sign, so they run on as long jagged veins
def cracks(mb):
    cells = plates()
    edges = {}
    for n, (seed, poly) in enumerate(cells):
        for i in range(len(poly)):
            a, b = poly[i], poly[(i + 1) % len(poly)]
            key = tuple(sorted(((round(a[0], 2), round(a[1], 2)), (round(b[0], 2), round(b[1], 2)))))
            edges.setdefault(key, []).append((n, a, b))

    def wide(p):
        return noise.noise(Vector((p[0] / 46.0, p[1] / 46.0, 1.3)))

    def thin(p):
        return noise.noise(Vector((p[0] / 30.0 + 7.1, p[1] / 30.0 - 3.3, 5.9))) - 0.24

    length = {"wide": 0.0, "thin": 0.0}
    for key, users in edges.items():
        if len(users) != 2:
            continue
        (n0, a, b), (n1, _, _) = users
        s0, s1 = cells[n0][0], cells[n1][0]
        if wide(s0) * wide(s1) < 0.0:
            w, col, kind = 0.2, CRACK, "wide"
        elif thin(s0) * thin(s1) < 0.0:
            w, col, kind = 0.12, CRACK_THIN, "thin"
        else:
            continue
        dx, dy = b[0] - a[0], b[1] - a[1]
        d = math.hypot(dx, dy)
        if d < 0.05 or max(math.hypot(*a), math.hypot(*b)) > FLOOR_R - 0.5:
            continue
        dx, dy = dx / d, dy / d
        nx, ny = -dy * w / 2, dx * w / 2
        ex, ey = dx * w / 2, dy * w / 2
        mb.face([(a[0] - ex - nx, a[1] - ey - ny, 0.0), (b[0] + ex - nx, b[1] + ey - ny, 0.0),
                 (b[0] + ex + nx, b[1] + ey + ny, 0.0), (a[0] - ex + nx, a[1] - ey + ny, 0.0)], col, hint=(0, 0, 1))
        length[kind] += d
    CRACK_STATS.update({k: round(v, 1) for k, v in length.items()})



def shard(mb, cx, cy, z0, r, h, lean=(0.0, 0.0), n=6, seed=0, cols=BASALT, tip=0.0, base=None):
    """A jagged spike standing on (cx, cy, z0): r wide at the foot, h tall, its top carried off by lean (metres per metre of height)."""
    j = J(seed)
    rot = j(0.0, 2 * math.pi)
    levels = [(0.0, 1.0), (0.16, 0.9), (0.42, 0.74), (0.74, 0.4), (1.0, tip)]
    rings = []
    for (t, s) in levels:
        ox, oy = cx + lean[0] * t * h, cy + lean[1] * t * h
        twist = rot + t * j(-0.5, 0.5)
        ring = []
        for i in range(n):
            a = twist + 2 * math.pi * i / n
            rr = r * s * (j(0.78, 1.0) if s > 0 else 0.0)
            zz = z0 + h * t + (j(-0.035, 0.035) * h if 0.0 < t < 1.0 else 0.0)
            ring.append((ox + rr * math.cos(a), oy + rr * math.sin(a), zz))
        rings.append(ring)
    for k in range(len(rings) - 1):
        ta, tb = levels[k][0], levels[k + 1][0]
        mid = (cx + lean[0] * (ta + tb) / 2 * h, cy + lean[1] * (ta + tb) / 2 * h, z0 + h * (ta + tb) / 2)
        for i in range(n):
            q = (i + 1) % n
            a, b, c, d = rings[k][i], rings[k][q], rings[k + 1][q], rings[k + 1][i]
            use = base if (base and k == 0) else cols
            mb.face([a, b, c], same(j, use), away=mid)
            use2 = use if j(0, 1) < 0.85 else BASALT_L
            pick(j, use2)  # drawn to keep the stream
            mb.face([a, c, d], use[0], away=mid)
    if tip > 0.0:
        mb.face(rings[-1], same(j, BASALT_L), hint=(0, 0, 1))


def skirt(mb, r, h, seed):
    """Low broken apron that fills a rock's circle out to r."""
    j = J(seed)
    n = 11
    foot = [(r * j(0.9, 1.0) * math.cos(2 * math.pi * i / n), r * j(0.9, 1.0) * math.sin(2 * math.pi * i / n), -0.3) for i in range(n)]
    top = [(r * 0.5 * j(0.8, 1.1) * math.cos(2 * math.pi * (i + 0.5) / n), r * 0.5 * j(0.8, 1.1) * math.sin(2 * math.pi * (i + 0.5) / n),
            h * j(0.6, 1.0)) for i in range(n)]
    for i in range(n):
        q = (i + 1) % n
        mb.face([foot[i], foot[q], top[i]], same(j, BASALT_D + [SCORCH]), away=(0, 0, 0))
        mb.face([foot[q], top[q], top[i]], same(j, BASALT_D + BASALT[:2]), away=(0, 0, 0))
    mb.face(top, same(j, BASALT_D), hint=(0, 0, 1))


# SPIRE A, in a 3 m circle, 15 high: one tall leaning blade with lesser ones round its foot
def spire_a(mb):
    skirt(mb, 2.95, 1.5, 411)
    shard(mb, 0.3, 0.2, -0.3, 1.9, 15.3, lean=(0.05, 0.03), n=7, seed=412, base=BASALT_D)
    shard(mb, -1.4, 0.9, -0.3, 1.3, 9.3, lean=(-0.04, 0.03), n=6, seed=413)
    shard(mb, 1.2, -1.5, -0.3, 1.05, 7.2, lean=(0.03, -0.05), n=5, seed=414)
    shard(mb, -0.6, -1.7, -0.3, 1.0, 5.2, lean=(-0.03, -0.04), n=5, seed=415)
    shard(mb, 1.9, 0.9, -0.3, 0.9, 4.6, lean=(0.05, 0.02), n=5, seed=416)


# SPIRE B, in a 3 m circle, 11 high: a broad crag split in two
def spire_b(mb):
    skirt(mb, 2.95, 1.4, 521)
    shard(mb, -0.9, 0.2, -0.3, 1.9, 11.3, lean=(-0.06, 0.02), n=7, seed=522, base=BASALT_D, tip=0.12)
    shard(mb, 1.0, -0.3, -0.3, 1.8, 8.8, lean=(0.07, -0.02), n=6, seed=523, base=BASALT_D)
    shard(mb, 0.2, 1.7, -0.3, 1.1, 4.3, lean=(0.0, 0.05), n=5, seed=524)
    shard(mb, 0.1, -1.9, -0.3, 1.0, 3.7, lean=(0.02, -0.05), n=5, seed=525)


# PILLAR, in a 1.6 m circle, 11 high: a clump of six-sided basalt columns broken off at different heights
def pillar(mb):
    j = J(631)
    spots = [(0.0, 0.0, 11.0)] + [(0.96 * math.cos(math.pi / 3 * i + 0.3), 0.96 * math.sin(math.pi / 3 * i + 0.3), h)
                                  for i, h in enumerate((8.2, 5.4, 9.6, 3.6, 7.0, 4.4))]
    for (x, y, h) in spots:
        # a dark foot, then the shaft up to its broken top; no faces inside
        levels = [(-0.3, 0.57), (1.0, 0.56), (h, 0.53)]
        rings = [[(x + r * math.cos(0.3 + math.pi / 3 * i), y + r * math.sin(0.3 + math.pi / 3 * i), z) for i in range(6)] for (z, r) in levels]
        for k, col in ((0, pick(j, BASALT_D)), (1, pick(j, BASALT))):
            for i in range(6):
                q = (i + 1) % 6
                mb.face([rings[k][i], rings[k][q], rings[k + 1][q], rings[k + 1][i]], col, away=(x, y, (levels[k][0] + levels[k + 1][0]) / 2))
        mb.face(rings[2], pick(j, BASALT_L), hint=(0, 0, 1))



NA = 96
# radius, height, how far a point strays in and out, and up and down
RINGS = [
    (96.6, -0.4, 0.9, 0.0),
    (98.6, 4.5, 1.0, 1.2),
    (102.5, 12.5, 1.6, 2.5),
    (108.5, 21.0, 2.0, 3.0),
    (116.0, 24.5, 2.4, 3.0),
    (122.0, 38.0, 2.6, 5.0),
    (131.0, 52.0, 3.0, 5.0),
    (140.0, 56.5, 3.0, 5.0),
    (148.0, 72.0, 3.5, 7.0),
    (160.0, 88.0, 4.0, 9.0),
    (174.0, 80.0, 5.0, 8.0),
    (200.0, 60.0, 8.0, 8.0),
    (250.0, 34.0, 10.0, 6.0),
    (320.0, 13.0, 12.0, 4.0),
    (410.0, 1.0, 6.0, 0.0),
]
CREST = 9
BANDS = [FOOT, FOOT, LOW, LOW, LOW, MID, MID, MID, HIGH, HIGH, HIGH, FLANK, FLANK, FLANK, FLANK]
# where lava spills over the rim (degrees): the crest dips there
FALLS = [14.0, 68.0, 127.0, 171.0, 233.0, 289.0, 338.0]

_GRID = None


def notch(deg):
    best = 0.0
    for f in FALLS:
        d = abs((deg - f + 180.0) % 360.0 - 180.0)
        best = max(best, max(0.0, 1.0 - d / 9.0) ** 1.5)
    return best


def grid():
    global _GRID
    if _GRID is not None:
        return _GRID
    j = J(8086)
    step = 2 * math.pi / NA
    out = []
    for k, (r, h, jr, jh) in enumerate(RINGS):
        ring = []
        for i in range(NA):
            a = i * step + (j(-0.28, 0.28) * step if k else 0.0)
            ca, sa = math.cos(a), math.sin(a)
            rr = r + jr * (0.6 * noise.noise(Vector((ca * 2.4, sa * 2.4, k * 0.41))) * 2.0 + j(-0.5, 0.5))
            hh = h + jh * (0.7 * noise.noise(Vector((ca * 3.3 + 5.0, sa * 3.3, k * 0.53 + 2.0))) * 2.0 + j(-0.4, 0.4))
            if k >= CREST - 1:
                swell = 14.0 * noise.noise(Vector((ca * 1.1 + 9.0, sa * 1.1, 0.7))) * 2.0
                dip = notch(math.degrees(a))
                share = {CREST - 1: 0.45, CREST: 1.0, CREST + 1: 0.8}.get(k, max(0.0, 0.5 - 0.15 * (k - CREST - 2)))
                hh += share * (swell - 20.0 * dip)
            if k == 0:
                rr = min(max(rr, 95.6), 97.6)
            ring.append((rr * ca, rr * sa, hh))
        out.append(ring)
    _GRID = out
    return out


def surface(k, u):
    """A point on ring k, u counted in columns round it."""
    ring = grid()[k]
    i = int(math.floor(u))
    f = u - i
    a, b = ring[i % NA], ring[(i + 1) % NA]
    return tuple(a[n] + (b[n] - a[n]) * f for n in range(3))


# CRATER about 830 across, 88 to the rim: the walls round the floor from their foot at 96.6 m, the outer flank, and rocks in the moat
def crater(mb):
    g = grid()
    j = J(2203)
    for k in range(len(RINGS) - 1):
        for i in range(NA):
            q = (i + 1) % NA
            a, b, c, d = g[k][i], g[k][q], g[k + 1][q], g[k + 1][i]
            cols = BANDS[k]
            if (i + k) % 2:
                mb.face([a, b, c], same(j, cols), hint=(0, 0, 1))
                mb.face([a, c, d], same(j, cols), hint=(0, 0, 1))
            else:
                mb.face([a, b, d], same(j, cols), hint=(0, 0, 1))
                mb.face([b, c, d], same(j, cols), hint=(0, 0, 1))
    for n in range(54):
        a = 2 * math.pi * (n + j(0.0, 0.8)) / 54
        r = j(93.8, 97.2)
        size = j(0.8, 1.8)
        shard(mb, r * math.cos(a), r * math.sin(a), -0.4, size, size * j(1.4, 3.4), lean=(j(-0.12, 0.12), j(-0.12, 0.12)),
              n=5, seed=3000 + n, cols=FOOT[:5] + BASALT[:2], base=FOOT)


# LAVA: the falls from the rim's notches down the inner wall into the moat, lying just over the crater's surface
def lava(mb):
    flow = second_uv(mb, "Flow")
    across = (-1.0, -0.42, 0.42, 1.0)
    j = J(5150)
    step = 360.0 / NA
    for f in FALLS:
        u = f / step
        rows = []
        for k in range(CREST + 1, -2, -1):
            if k < CREST + 1:
                u += j(-0.32, 0.32)
            t = (CREST + 1 - k) / (CREST + 2.0)
            half = (1.5 + 2.4 * t) * (1.5 if k in (4, 7, CREST + 1) else 1.0)
            if k >= 0:
                r = RINGS[k][0]
                du = half / (r * 2 * math.pi / NA)
                pts = [surface(k, u + du * s) for s in (-1.0, -0.42, 0.42, 1.0)]
                lift = 1.15 if k > 0 else 0.6
                row = []
                for p in pts:
                    d = math.hypot(p[0], p[1])
                    inward = 0.7 if k <= CREST else -0.7
                    row.append((p[0] - p[0] / d * inward, p[1] - p[1] / d * inward, p[2] + lift))
            else:
                # the pool it runs out into, on the moat
                a = math.radians(u * step)
                side = (-math.sin(a), math.cos(a))
                row = [(92.6 * math.cos(a) + side[0] * half * 1.7 * s, 92.6 * math.sin(a) + side[1] * half * 1.7 * s, 0.12)
                       for s in (-1.0, -0.42, 0.42, 1.0)]
            rows.append((k, row))
        # metres run from the top of the fall to each row, along its middle
        run = [0.0]
        for n in range(len(rows) - 1):
            a = sum((Vector(p) for p in rows[n][1]), Vector()) / 4
            b = sum((Vector(p) for p in rows[n + 1][1]), Vector()) / 4
            run.append(run[-1] + (b - a).length)
        for n in range(len(rows) - 1):
            (k, ra), (_, rb) = rows[n], rows[n + 1]
            core = LAVA_HOT if k >= 6 else LAVA
            rim = LAVA if k >= 6 else LAVA_COOL
            for s, cols in ((0, rim), (1, core), (2, rim)):
                corners = [(ra[s], across[s], run[n]), (ra[s + 1], across[s + 1], run[n]),
                           (rb[s + 1], across[s + 1], run[n + 1]), (rb[s], across[s], run[n + 1])]
                f = mb.face([c[0] for c in corners], pick(j, cols), hint=(0, 0, 1))
                if f is None:
                    continue
                for l in f.loops:
                    at = min(corners, key=lambda c: (Vector(c[0]) - l.vert.co).length_squared)
                    l[flow].uv = (at[1], at[2])


PARTS = [
    ("TronCalderaFloor", floor),
    ("TronCalderaCracks", cracks),
    ("TronCalderaCrater", crater),
    ("TronCalderaLava", lava),
    ("TronCalderaSpireA", spire_a),
    ("TronCalderaSpireB", spire_b),
    ("TronCalderaPillar", pillar),
]
TRI_MAX = {"TronCalderaFloor": 4500, "TronCalderaCracks": 2500, "TronCalderaCrater": 5500, "TronCalderaLava": 600,
           "TronCalderaSpireA": 600, "TronCalderaSpireB": 500, "TronCalderaPillar": 250}


def main():
    A.new_scene()
    objs = []
    for key, fn in PARTS:
        mb = A.MB()
        fn(mb)
        ob = mb.build(key)
        me = ob.data
        # the palette's UVs stay the ones in use: a second set is only data for the shaders
        me.uv_layers.active_index = 0
        me.uv_layers[0].active_render = True
        lo = [min(v.co[i] for v in me.vertices) for i in range(3)]
        hi = [max(v.co[i] for v in me.vertices) for i in range(3)]
        objs.append((key, ob, lo, hi, None))
    x = 0.0
    for key, ob, lo, hi, _ in objs:
        ob.location = (x - lo[0], 0, 0)
        x += hi[0] - lo[0] + 12
    rep = []
    for key, ob, lo, hi, _ in objs:
        tris, uv_ok = F.check_mesh(ob)
        row = {"key": key, "min": [round(v, 3) for v in lo], "max": [round(v, 3) for v in hi],
               "tris": tris, "tris_ok": tris <= TRI_MAX.get(key, 3000), "uv_in_cells": uv_ok}
        if len(ob.data.uv_layers) > 1:
            second = ob.data.uv_layers[1]
            row["second_uv"] = second.name
            row["second_uv_max"] = [round(max(d.uv[i] for d in second.data), 3) for i in range(2)]
        if key in ROCK_RADIUS:
            # how far the rock reaches from its axis: where a car is (under 3 m) and anywhere; the code's circle is "circle"
            vs = [v.co for v in ob.data.vertices]
            row["circle"] = ROCK_RADIUS[key]
            row["reach_low"] = round(max(math.hypot(v.x, v.y) for v in vs if v.z < 3.0), 3)
            row["reach"] = round(max(math.hypot(v.x, v.y) for v in vs), 3)
        rep.append(row)
    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    A.finish(OUT_BLEND)
    F.export_all(objs)
    with open(OUT_REPORT, "w", encoding="utf-8") as fh:
        json.dump({"parts": rep, "plates": len(plates()), "crack_metres": CRACK_STATS, "falls_deg": FALLS,
                   "crater_foot": RINGS[0][0], "crest": RINGS[CREST][:2]}, fh, indent=1)
    for r in rep:
        print("CALDERA_PART", r["key"], r["min"], r["max"], r["tris"], r["tris_ok"], r["uv_in_cells"],
              r.get("reach_low", ""), r.get("reach", ""))
    print("CALDERA_CRACKS", CRACK_STATS, "plates", len(plates()))


if __name__ == "__main__":
    main()
