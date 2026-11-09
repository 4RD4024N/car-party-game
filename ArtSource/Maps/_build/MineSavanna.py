# MAYIN TARLASI "Savana" (MapPlan 3.15 #3): the parts of a golden savanna at sunset, placed in code by MineSavannaArena.cs.
#
# Parts (Assets/_Game/Art/Resources/Party/<Key>.fbx). dims = (X, Y, Z) in Blender = (Unity x, Unity z, height); fronts face +Y.
#   MineSavannaKopje    20 x 40 x 8      a granite outcrop: boulders piled in tiers, a balancing rock, bushes in the cracks
#   MineSavannaAcacia   13 x 13 x 8.5    flat-topped umbrella tree
#   MineSavannaGiraffe  1.2 x 3.3 x 5.4  faceted, patches as whole facets (nothing laid over anything)
#   MineSavannaZebra    0.9 x 2.5 x 1.7  stripes as whole rings of facets
#   MineSavannaFence    1.6 x 20 x 5.4   stone plinth from 3 m under the ground up to 0.6 m, posts and three rails to 2.4 m;
#                                        no end caps, laid end to end
#   MineSavannaBoulder  3.4 x 3.4 x 3.4  covers every fence corner
#   MineSavannaGate     46 x 2.4 x 11    log arch over the 40 m stem (start and finish)
#   MineSavannaTussock  3 x 3 x 1.3      dry grass tuft
#   MineSavannaBird     3 x 1.2 x 0.35   a vulture, for the circling flock
#   MineSavannaGround   1400 x 1600 x 60 the plain and the far ridge, a hole of 90 x 450 in the middle (the field and its
#                                        ends: the code fills what is outside the fence); flat at the hole, z = 0 is the
#                                        lowest point. Far trees, termite mounds and rocks are part of it.
#
# Use: blender -b --factory-startup --python ArtSource/Maps/_build/MineSavanna.py
import bpy, math, os, sys, json, random

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402

A = F.A
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "MineSavanna.blend")
OUT_REPORT = os.path.join(HERE, "mine_savanna_report.json")

# palette cells by surface
ROCK = ["#9E9C94", "#8D8478", "#7D746A", "#665C52"]
ROCK_WARM = ["#A89F8C", "#8C8578", "#8A8270"]
BARK, BARK_D = "#6A4A28", "#211F14"
LEAF = ["#557A48", "#4E7343", "#6B9E5C", "#4C5A3A"]
LOG, LOG_L, LOG_D = "#6B4A2E", "#997040", "#45331F"
THATCH, THATCH_D = "#B8A56A", "#6B5C33"
HAY = ["#B8A56A", "#8E7F4C", "#6B5C33", "#C99A12"]
SKIN, PATCH = "#E6C35A", "#8A4A22"
BONE = "#E8E4D4"
Z_WHITE, Z_BLACK = "#F2F2ED", "#1A1A1C"
HOOF = "#2E2C2A"
BIRD, BIRD_L = "#2A2A2A", "#4A4846"
STONE = ["#8A8270", "#8C8578", "#7C7F76", "#A89F8C"]
RIDGE = ["#5B5146", "#665C52", "#4C4729"]
DIRT = ["#8C806B", "#B08A5A"]


# ---------------------------------------------------------------- shapes
def ico(subdiv=1):
    t = (1 + 5 ** 0.5) / 2
    v = [(-1, t, 0), (1, t, 0), (-1, -t, 0), (1, -t, 0), (0, -1, t), (0, 1, t), (0, -1, -t), (0, 1, -t), (t, 0, -1), (t, 0, 1), (-t, 0, -1), (-t, 0, 1)]
    v = [tuple(c / math.sqrt(sum(a * a for a in p)) for c in p) for p in v]
    f = [(0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6), (7, 1, 8),
         (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1)]
    for _ in range(subdiv):
        mid = {}
        nf = []

        def m(a, b):
            k = (min(a, b), max(a, b))
            if k not in mid:
                p = tuple((v[a][i] + v[b][i]) / 2 for i in range(3))
                n = math.sqrt(sum(c * c for c in p))
                v.append(tuple(c / n for c in p))
                mid[k] = len(v) - 1
            return mid[k]
        for a, b, c in f:
            ab, bc, ca = m(a, b), m(b, c), m(c, a)
            nf += [(a, ab, ca), (b, bc, ab), (c, ca, bc), (ab, bc, ca)]
        f = nf
    return v, f


def rock(mb, rnd, cx, cy, cz, rx, ry, rz, cols, subdiv=1, floor=0.0, rough=0.16):
    """A displaced icosphere: squashed, faceted. Anything below `floor` is clamped and its all-under faces are dropped."""
    v, f = ico(subdiv)
    pts = []
    # displacement per vertex of the shared table: seams stay closed
    for p in v:
        k = 1 + rnd.uniform(-rough, rough)
        # flattened top: rock planes
        z = p[2] * k
        if z > 0.55:
            z = 0.55 + (z - 0.55) * 0.45
        pts.append((cx + p[0] * rx * k, cy + p[1] * ry * k, max(floor, cz + z * rz)))
    c = (cx, cy, cz)
    for a, b, d in f:
        q = (pts[a], pts[b], pts[d])
        if all(s[2] <= floor + 1e-6 for s in q):
            continue
        mb.face(q, rnd.choice(cols), away=c)


def tube(mb, rings, colf, n=6, cap0=False, cap1=True):
    """rings: (x, y, z, rx, rz) centres; each ring lies across the local direction (in the plane of X and the normal in YZ)."""
    vs = []
    for i, (x, y, z, rx, rz) in enumerate(rings):
        a = rings[max(0, i - 1)]
        b = rings[min(len(rings) - 1, i + 1)]
        dy, dz = b[1] - a[1], b[2] - a[2]
        l = math.hypot(dy, dz) or 1
        ny, nz = -dz / l, dy / l
        ring = []
        for k in range(n):
            t = 2 * math.pi * k / n + math.pi / n
            ring.append((x + rx * math.cos(t), y + ny * rz * math.sin(t), z + nz * rz * math.sin(t)))
        vs.append(ring)
    for i in range(len(rings) - 1):
        c = tuple((rings[i][j] + rings[i + 1][j]) / 2 for j in range(3))
        for k in range(n):
            q = (vs[i][k], vs[i][(k + 1) % n], vs[i + 1][(k + 1) % n], vs[i + 1][k])
            mb.face(q, colf(i, k), away=c)
    if cap0:
        c = (rings[1][0], rings[1][1], rings[1][2])
        mb.face(vs[0], colf(0, 0), away=c)
    if cap1:
        c = (rings[-2][0], rings[-2][1], rings[-2][2])
        mb.face(vs[-1], colf(len(rings) - 2, 0), away=c)


def lens(mb, rnd, cx, cy, z, r, h, cols, n=9, under="#3B5A35"):
    """A flat canopy disc: a soft cone over a low cone under; irregular rim."""
    rim = []
    for k in range(n):
        t = 2 * math.pi * k / n
        q = r * rnd.uniform(0.86, 1.08)
        rim.append((cx + q * math.cos(t), cy + q * math.sin(t), z + rnd.uniform(-0.12, 0.12)))
    top = (cx + rnd.uniform(-0.3, 0.3), cy + rnd.uniform(-0.3, 0.3), z + h)
    bot = (cx, cy, z - h * 0.35)
    for k in range(n):
        a, b = rim[k], rim[(k + 1) % n]
        mb.face((a, b, top), rnd.choice(cols), hint=(0, 0, 1))
        mb.face((a, b, bot), under, hint=(0, 0, -1))


# ---------------------------------------------------------------- parts
def kopje(mb):
    rnd = random.Random(1501)
    SX, SY = 0.875, 0.93  # brings the pile to the box's true size

    def rock_(cx, cy, cz, rx, ry, rz, cols, **kw):
        rock(mb, rnd, cx * SX, cy * SY, cz, rx * SX, ry * SY, rz, cols, **kw)
    # the footing: long, low slabs out to the edge of the box
    for y, rx, ry, rz, x in ((-13, 9.6, 8, 2.4, -0.4), (0, 10.2, 10, 2.9, 0.2), (13, 9.2, 8.2, 2.3, 0.4)):
        rock_(x, y, 0.5, rx, ry, rz, ROCK, rough=0.12)
    for y, x, r in ((-19, 3, 2.2), (19, -3, 2.3), (-16, -7, 2.2), (17, 6, 2.2), (6, 8.6, 1.6), (-7, -9, 1.6)):
        rock_(x, y, 0.6, r, r * 1.1, r * 0.8, ROCK_WARM)
    # the second tier
    for x, y, z, rx, ry, rz in ((-3.4, -10, 3.2, 4.4, 5.4, 2.0), (3.2, -3, 3.6, 4.2, 5.2, 2.2), (-3, 5, 3.6, 4.2, 5.2, 2.2), (3, 11, 3.0, 4.0, 4.6, 1.8)):
        rock_(x, y, z, rx, ry, rz, ROCK)
    # the crown, and the balancing rock on its small seat
    rock_(0.4, 1.2, 5.3, 2.8, 3.8, 1.4, ROCK_WARM)
    rock_(-0.6, -6.2, 5.0, 2.4, 2.9, 1.1, ROCK_WARM)
    rock_(0.8, 1.6, 6.5, 0.8, 0.9, 0.42, ROCK, subdiv=0)
    rock_(0.9, 1.7, 7.2, 1.5, 1.8, 0.82, ROCK_WARM, subdiv=0, rough=0.08)
    # bushes in the cracks
    for x, y, z, r in ((-6.2, -3, 2.8, 1.5), (6.2, 4.6, 2.5, 1.5), (-1, 13.8, 3.8, 1.2), (5.8, -11, 2.3, 1.2), (-6.4, 11, 2.2, 1.3)):
        rock_(x, y, z, r, r, r * 0.7, LEAF, subdiv=0, rough=0.2)


def acacia(mb):
    rnd = random.Random(2207)
    F.cyl(mb, 0, 0, 0, 3.6, 0.5, 0.3, 7, BARK, top=BARK_D, bottom=False)
    forks = [(-3.4, -2.2, 6.5), (3.8, -1.4, 6.7), (-1.6, 3.8, 6.8), (2.6, 3.0, 6.3), (0.3, -4.2, 6.4), (-4.8, 1.6, 6.3)]
    for x, y, z in forks:
        mid = (x * 0.45, y * 0.45, 4.9)
        F.beam(mb, (0, 0, 3.3), mid, 0.3, BARK)
        F.beam(mb, mid, (x, y, z), 0.2, BARK)
    # the flat crown: overlapping discs, each at its own height
    for (x, y, z, r, h) in ((0, 0, 7.15, 5.2, 1.3), (-3.6, -1.6, 6.8, 2.9, 0.95), (3.8, -0.8, 6.95, 2.7, 1.0), (-1.5, 3.3, 6.88, 3.0, 0.9), (2.0, 3.0, 6.72, 2.5, 0.85), (0.3, -3.5, 6.6, 3.0, 0.9)):
        lens(mb, rnd, x, y, z, r, h, LEAF)


def _legs(mb, xs, ys, knee, hip, r, col, n=5):
    for x in xs:
        for y, lean in ys:
            tube(mb, [(x, y + lean, 0.0, r * 0.75, r * 0.75), (x, y + lean, 0.12, r * 0.78, r * 0.78), (x, y + lean * 0.4, knee, r, r), (x, y, hip, r * 1.5, r * 1.6)],
                 lambda i, k: HOOF if i == 0 else col(i, k), n=n, cap0=False, cap1=False)


def giraffe(mb):
    rnd = random.Random(3301)
    spots = {}

    def skin(i, k, tag="b"):
        key = (tag, i, k)
        if key not in spots:
            spots[key] = PATCH if rnd.random() < 0.46 else SKIN
        return spots[key]
    _legs(mb, (-0.27, 0.27), ((-0.82, -0.1), (0.72, 0.06)), 1.25, 2.35, 0.1, lambda i, k: skin(i, k, "l" + str(rnd.randint(0, 1))))
    # body, sloping up to the shoulder
    tube(mb, [(0, -1.08, 2.36, 0.12, 0.14), (0, -0.92, 2.42, 0.36, 0.42), (0, -0.4, 2.5, 0.44, 0.52), (0, 0.25, 2.64, 0.46, 0.58), (0, 0.84, 2.8, 0.42, 0.56), (0, 1.08, 2.92, 0.2, 0.3)],
         lambda i, k: skin(i, k), n=7)
    # neck: from the shoulder up, forward
    tube(mb, [(0, 0.68, 2.78, 0.32, 0.36), (0, 0.9, 3.3, 0.24, 0.27), (0, 1.1, 3.85, 0.19, 0.2), (0, 1.28, 4.4, 0.15, 0.16), (0, 1.42, 4.92, 0.13, 0.13)],
         lambda i, k: skin(i, k, "n"), n=6)
    # mane
    F.b2(mb, -0.035, 0.035, 0.84, 0.98, 3.1, 3.6, PATCH)
    F.b2(mb, -0.035, 0.035, 1.07, 1.21, 3.72, 4.34, PATCH, skip=())
    # head, long, to the muzzle
    tube(mb, [(0, 1.32, 4.96, 0.11, 0.13), (0, 1.5, 5.0, 0.15, 0.17), (0, 1.74, 4.9, 0.12, 0.13), (0, 2.02, 4.78, 0.085, 0.09)],
         lambda i, k: SKIN if i < 2 else "#C99A12", n=6)
    # ears and ossicones
    for s in (-1, 1):
        F.beam(mb, (s * 0.09, 1.4, 5.15), (s * 0.34, 1.32, 5.22), 0.05, SKIN, h=0.1)
        F.beam(mb, (s * 0.07, 1.46, 5.12), (s * 0.09, 1.42, 5.36), 0.045, BARK)
        F.b2(mb, s * 0.09 - 0.04, s * 0.09 + 0.04, 1.38, 1.46, 5.36, 5.42, BARK_D)
        # the eye, a dark stud through the head's flank
        F.b2(mb, min(s * 0.12, s * 0.16), max(s * 0.12, s * 0.16), 1.56, 1.61, 4.99, 5.03, BARK_D)
    # tail
    F.beam(mb, (0, -1.0, 2.5), (0, -1.15, 1.45), 0.035, SKIN)
    F.b2(mb, -0.06, 0.06, -1.24, -1.08, 1.0, 1.46, BARK_D)


def zebra(mb):
    def striped(i, k):
        return Z_BLACK if i % 2 else Z_WHITE
    _legs(mb, (-0.17, 0.17), ((-0.68, -0.05), (0.6, 0.03)), 0.42, 0.86, 0.06, lambda i, k: Z_BLACK if i == 1 else Z_WHITE)
    rings = [(0, -0.92, 0.95, 0.08, 0.1)]
    for i in range(10):
        t = i / 9
        y = -0.82 + t * 1.56
        rings.append((0, y, 0.98 + 0.04 * t, 0.27 + 0.05 * math.sin(t * 3.14), 0.3 + 0.05 * math.sin(t * 3.14)))
    rings.append((0, 0.84, 1.03, 0.1, 0.12))
    tube(mb, rings, striped, n=7)
    tube(mb, [(0, 0.58, 1.1, 0.18, 0.2), (0, 0.72, 1.28, 0.14, 0.15), (0, 0.84, 1.42, 0.11, 0.12), (0, 0.94, 1.54, 0.09, 0.09)], striped, n=6)
    tube(mb, [(0, 0.88, 1.56, 0.08, 0.1), (0, 1.0, 1.56, 0.1, 0.12), (0, 1.16, 1.46, 0.075, 0.08), (0, 1.31, 1.38, 0.05, 0.055)],
         lambda i, k: Z_BLACK if i == 2 else Z_WHITE, n=6)
    # bristle mane
    F.b2(mb, -0.022, 0.022, 0.74, 0.97, 1.4, 1.7, Z_BLACK)
    for s in (-1, 1):
        F.beam(mb, (s * 0.06, 0.92, 1.63), (s * 0.11, 0.86, 1.7), 0.03, Z_WHITE, h=0.06)
    F.beam(mb, (0, -0.86, 1.1), (0, -1.08, 0.72), 0.03, Z_WHITE)
    F.b2(mb, -0.05, 0.05, -1.19, -1.05, 0.42, 0.74, Z_BLACK)


def fence(mb):
    rnd = random.Random(5400)
    L = 10.0
    # The plinth: a stepped trapezoid of field stones, from 3 m down to 0.6 m up. No end caps, no bottom.
    n = 8
    for i in range(n):
        y0, y1 = -L + 2 * L * i / n, -L + 2 * L * (i + 1) / n
        col = STONE[rnd.randint(0, 3)]
        col2 = STONE[rnd.randint(0, 3)]
        for s in (-1, 1):
            mb.face([(s * 0.8, y0, -3), (s * 0.8, y1, -3), (s * 0.8, y1, 0.1), (s * 0.8, y0, 0.1)], col, hint=(s, 0, 0))
            mb.face([(s * 0.8, y0, 0.1), (s * 0.8, y1, 0.1), (s * 0.5, y1, 0.6), (s * 0.5, y0, 0.6)], col2, hint=(s, 0, 0.5))
        mb.face([(-0.5, y0, 0.6), (0.5, y0, 0.6), (0.5, y1, 0.6), (-0.5, y1, 0.6)], col, hint=(0, 0, 1))
    # Posts every 4 m, weathered, one in three taller and capped.
    for i, y in enumerate((-8, -4, 0, 4, 8)):
        top = 2.4 if i % 2 == 0 else 2.28
        F.cyl(mb, 0, y, 0.55, top, 0.14, 0.11, 6, LOG, top=LOG_L, bottom=False)
    # Rails full length: their ends meet the next piece's, without caps. Different heights, off centre from the posts.
    for z, x, h in ((1.0, 0.115, 0.14), (1.55, 0.115, 0.14), (2.08, 0.115, 0.14)):
        F.b2(mb, x, x + 0.05, -L, L, z, z + h, LOG_L, skip=("+y", "-y"))
    # dry grass along the plinth
    for k in range(6):
        y = -9 + 3.6 * k + rnd.uniform(-0.6, 0.6)
        s = 1 if k % 2 else -1
        for j in range(3):
            # a three-sided spike rooted in the plinth's slope
            x = s * 0.5 + rnd.uniform(-0.05, 0.05)
            yy = y + rnd.uniform(-0.35, 0.35)
            tip = (x + rnd.uniform(-0.12, 0.12), yy + rnd.uniform(-0.2, 0.2), 0.95 + rnd.uniform(0, 0.3))
            c = HAY[rnd.randint(0, 3)]
            base = [(x - 0.1, yy - 0.07, 0.3), (x + 0.1, yy - 0.07, 0.3), (x, yy + 0.12, 0.3)]
            for m in range(3):
                mb.face([base[m], base[(m + 1) % 3], tip], c, away=(x, yy, 0.45))


def boulder(mb):
    rnd = random.Random(6100)
    rock(mb, rnd, 0, 0, 1.1, 1.75, 1.75, 2.3, ROCK, rough=0.1)
    rock(mb, rnd, 0.9, -0.7, 0.3, 0.75, 0.8, 0.8, ROCK_WARM, subdiv=0, floor=0.0)


def gate(mb):
    rnd = random.Random(4466)
    # Two pairs of logs at x = +-21.4, outside the 40 m lane and its fence (x = +-20.8 is the plinth's edge).
    for s in (-1, 1):
        for y in (-0.8, 0.8):
            F.cyl(mb, s * 21.8, y, 0, 8.3, 0.52, 0.42, 8, LOG, top=LOG_D, bottom=False)
        F.beam(mb, (s * 21.8, -0.8, 2.3), (s * 21.8, 0.8, 5.3), 0.15, LOG_D)
        F.beam(mb, (s * 21.85, 0.8, 2.5), (s * 21.85, -0.8, 5.5), 0.13, LOG_D)
        # stones heaped at the foot
        for k in range(3):
            rock(mb, rnd, s * 21.8 + rnd.uniform(-0.5, 0.5), -1.05 + 1.05 * k, 0.2, 0.9, 0.7, 0.8, ROCK_WARM, subdiv=0, floor=0.0)
    # The great beam, lashed; the board under it (the code writes on it); a low thatch roof over it all.
    rows = 8
    ang = [2 * math.pi * k / rows for k in range(rows)]
    ring = [(0.5 * math.cos(a), 8.02 + 0.5 * math.sin(a)) for a in ang]
    for k in range(rows):
        a, b = ring[k], ring[(k + 1) % rows]
        mb.face([(-23.0, a[0], a[1]), (23.0, a[0], a[1]), (23.0, b[0], b[1]), (-23.0, b[0], b[1])], LOG_L if k % 2 else LOG, away=(0, 0, 8.02))
    mb.face([(-23.0, r[0], r[1]) for r in ring], LOG_D, hint=(-1, 0, 0))
    mb.face([(23.0, r[0], r[1]) for r in ring], LOG_D, hint=(1, 0, 0))
    F.b2(mb, -9.5, 9.5, -0.22, 0.22, 5.9, 7.6, "#7A5A3C")
    F.b2(mb, -9.9, 9.9, -0.3, 0.3, 5.68, 5.9, LOG_D, skip=("+z",))
    F.b2(mb, -9.9, 9.9, -0.3, 0.3, 7.6, 7.72, LOG_D, skip=("-z",))
    for x in (-6.5, 6.5):
        F.beam(mb, (x, 0, 7.66), (x, 0, 8.05), 0.14, LOG_D)
    # thatch: two slopes meeting at the ridge, hanging past the beam, in tufted strips
    n = 12
    w = 46.0 / n
    for i in range(n):
        x0, x1 = -23.0 + i * w, -23.0 + (i + 1) * w
        c = HAY[rnd.randint(0, 2)]
        for s in (-1, 1):
            mb.face([(x0, s * 1.2, 8.75), (x1, s * 1.2, 8.75), (x1, 0, 11.0), (x0, 0, 11.0)], c, hint=(0, s, 0.5))
            mb.face([(x0, s * 1.2, 8.75), (x1, s * 1.2, 8.75), (x1, 0, 8.6), (x0, 0, 8.6)], THATCH_D, hint=(0, 0, -1))
    # a skull over the board: for those who didn't read it
    rock(mb, rnd, 0, -0.42, 8.6, 0.75, 0.32, 0.85, [BONE], subdiv=0, rough=0.03, floor=8.0)
    for s in (-1, 1):
        F.beam(mb, (s * 0.55, -0.42, 9.05), (s * 1.5, -0.42, 9.5), 0.14, BONE)
        F.beam(mb, (s * 1.5, -0.42, 9.5), (s * 1.75, -0.42, 10.0), 0.09, BONE)
        F.b2(mb, s * 0.32 - 0.13, s * 0.32 + 0.13, -0.8, -0.72, 8.66, 8.88, BARK_D)


def tussock(mb):
    rnd = random.Random(7711)
    for k in range(13):
        a = rnd.uniform(0, 6.28)
        r = rnd.uniform(0.15, 1.05)
        x, y = r * math.cos(a), r * math.sin(a)
        ang = rnd.uniform(0, 6.28)
        c = HAY[rnd.randint(0, 3)]
        w = 0.2
        ax, ay = x + w * math.cos(ang), y + w * math.sin(ang)
        bx, by = x + w * math.cos(ang + 2.1), y + w * math.sin(ang + 2.1)
        cx, cy = x + w * math.cos(ang + 4.2), y + w * math.sin(ang + 4.2)
        lean = rnd.uniform(0.2, 0.5)
        tip = (x + lean * math.cos(a), y + lean * math.sin(a), rnd.uniform(0.85, 1.3))
        away = (x, y, 0.2)
        mb.face([(ax, ay, 0), (bx, by, 0), tip], c, away=away)
        mb.face([(bx, by, 0), (cx, cy, 0), tip], c, away=away)
        mb.face([(cx, cy, 0), (ax, ay, 0), tip], c, away=away)
    # one tip out to the full box each way, so the fit does not stretch it
    for p in ((1.5, 0.0), (-1.5, 0.0), (0.0, 1.5), (0.0, -1.5)):
        b = (p[0] * 0.65, p[1] * 0.65)
        mb.face([(b[0] - 0.12, b[1] + 0.12, 0), (b[0] + 0.12, b[1] - 0.12, 0), (p[0], p[1], 0.48)], HAY[0], away=(0, 0, 0.3))


def bird(mb):
    tube(mb, [(0, -0.56, 0.16, 0.02, 0.02), (0, -0.3, 0.17, 0.08, 0.05), (0, 0.15, 0.19, 0.11, 0.08), (0, 0.42, 0.2, 0.05, 0.05), (0, 0.6, 0.18, 0.015, 0.015)],
         lambda i, k: BIRD, n=5)
    for s in (-1, 1):
        # A thin double-sided wing: raked, tips up.
        pts = [(s * 0.05, -0.05, 0.19), (s * 0.05, 0.28, 0.2), (s * 0.85, 0.32, 0.26), (s * 1.5, 0.08, 0.35), (s * 1.3, -0.2, 0.31), (s * 0.7, -0.3, 0.22)]
        low = [(p[0], p[1], p[2] - 0.05) for p in pts]
        mb.face(pts, BIRD_L, hint=(0, 0, 1))
        mb.face(low, BIRD, hint=(0, 0, -1))
        for k in range(len(pts)):
            j = (k + 1) % len(pts)
            mb.face([pts[k], pts[j], low[j], low[k]], BIRD, away=(s * 0.7, 0, 0.2))


# ---------------------------------------------------------------- the plain
HX, HY = 45.0, 225.0


def _ridge_noise(x, y):
    return (math.sin(x * 0.009 + 1.3) + math.sin(y * 0.0071 + 4.1) + 0.6 * math.sin((x + y) * 0.021 + 0.7) + 0.35 * math.sin((x - y) * 0.053 + 2.2))


def height(x, y):
    d = math.hypot(max(0.0, abs(x) - HX), max(0.0, abs(y) - HY))
    if d <= 45:
        return 0.0
    t = min(1.0, (d - 45) / 300)
    t = t * t * (3 - 2 * t)
    h = t * (1.8 + 1.5 * (_ridge_noise(x, y) + 2.3))
    # the far ridge, rising past 400 m out, its crest cut by the noise
    u = min(1.0, max(0.0, (d - 400) / 200))
    u = u * u * (3 - 2 * u)
    h += u * (25 + 11 * _ridge_noise(x * 2.3, y * 2.3))
    return max(0.0, min(60.0, h))


def _axis(half, hole, fine):
    """Lines from the hole's edge out, spreading; a few across the hole so the lands beyond its ends meet."""
    out = [hole]
    step = fine
    while out[-1] < half - 1:
        out.append(min(half, out[-1] + step))
        step *= 1.2
    across = [hole * k for k in (-0.5, 0, 0.5)]
    return [-v for v in reversed(out)] + across + out


def ground(mb):
    rnd = random.Random(1604)
    xs = _axis(700.0, HX, 14.0)
    ys = _axis(800.0, HY, 16.0)
    Z = {}
    for x in xs:
        for y in ys:
            Z[(x, y)] = height(x, y)
    for i in range(len(xs) - 1):
        for j in range(len(ys) - 1):
            x0, x1, y0, y1 = xs[i], xs[i + 1], ys[j], ys[j + 1]
            mx, my = (x0 + x1) / 2, (y0 + y1) / 2
            if abs(mx) < HX and abs(my) < HY:
                continue
            h = max(Z[(x0, y0)], Z[(x1, y0)], Z[(x1, y1)], Z[(x0, y1)])
            n = _ridge_noise(mx * 2.1, my * 2.1)
            if h > 15:
                col = RIDGE[rnd.randint(0, 2)]
            elif n > 1.5:
                col = HAY[1]
            elif n < -1.9:
                col = HAY[3]
            else:
                col = HAY[0] if rnd.random() < 0.72 else HAY[1]
            a, b, c, d = (x0, y0, Z[(x0, y0)]), (x1, y0, Z[(x1, y0)]), (x1, y1, Z[(x1, y1)]), (x0, y1, Z[(x0, y1)])
            if abs(a[2] - c[2]) < 1e-4 and abs(b[2] - d[2]) < 1e-4 and abs(a[2] - b[2]) < 1e-4:
                mb.face([a, b, c, d], col, hint=(0, 0, 1))
            else:
                mb.face([a, b, c], col, hint=(0, 0, 1))
                mb.face([a, c, d], col, hint=(0, 0, 1))

    def spot(lo, hi):
        for _ in range(200):
            x, y = rnd.uniform(-690, 690), rnd.uniform(-790, 790)
            d = math.hypot(max(0.0, abs(x) - HX), max(0.0, abs(y) - HY))
            if lo <= d <= hi:
                return x, y, height(x, y)
        return 300.0, 300.0, height(300.0, 300.0)
    # far trees: a trunk and two crowns, big enough to read through the haze
    for k in range(46):
        x, y, z = spot(70, 460)
        s = rnd.uniform(1.0, 1.8)
        F.cyl(mb, x, y, z, z + 5.6 * s, 0.7 * s, 0.4 * s, 3, BARK, bottom=False, rot=rnd.uniform(0, 3))
        r = 6.5 * s
        lens(mb, rnd, x, y, z + 7.2 * s + k * 0.003, r, 1.4 * s, LEAF, n=5, under="#2F4A2B")
    # termite mounds
    for k in range(26):
        x, y, z = spot(50, 330)
        s = rnd.uniform(1.2, 2.4)
        F.cyl(mb, x, y, z, z + 2.6 * s, 1.3 * s, 0.3 * s, 5, DIRT[k % 2], bottom=False, rot=k)
    # rock outcrops
    for k in range(9):
        x, y, z = spot(90, 400)
        s = rnd.uniform(5, 13)
        rock(mb, rnd, x, y, z - s * 0.2, s * 1.4, s, s * 0.6, ROCK, subdiv=0, floor=max(0.0, z - 0.3))


PARTS = [
    ("MineSavannaKopje", kopje, (20.0, 40.0, 8.0), 2600),
    ("MineSavannaAcacia", acacia, (12.5, 12.2, 8.5), 1100),
    ("MineSavannaGiraffe", giraffe, (0.9, 3.3, 5.4), 900),
    ("MineSavannaZebra", zebra, (0.62, 2.5, 1.7), 800),
    ("MineSavannaFence", fence, (1.6, 20.0, 5.4), 800),
    ("MineSavannaBoulder", boulder, (3.5, 3.45, 2.8), 200),
    ("MineSavannaGate", gate, (46.0, 3.44, 11.0), 1400),
    ("MineSavannaTussock", tussock, (3.0, 3.0, 1.26), 120),
    ("MineSavannaBird", bird, (3.0, 1.16, 0.24), 120),
    ("MineSavannaGround", ground, (1400.0, 1600.0, 60.0), 9000),
]


def main():
    A.new_scene()
    objs = []
    for key, fn, dims, _ in PARTS:
        mb = A.MB()
        fn(mb)
        ob = mb.build(key)
        raw, rc = F.fit(ob, dims)
        objs.append((key, ob, dims, raw, rc))
    x = 0.0
    for key, ob, dims, raw, rc in objs:
        x += dims[0] / 2
        ob.location = (x, 0, dims[2] / 2)
        x += dims[0] / 2 + 8
    A.finish(OUT_BLEND)
    F.export_all(objs)
    rep = []
    budget = {p[0]: p[3] for p in PARTS}
    for key, ob, dims, raw, rc in objs:
        tris, uv_ok = F.check_mesh(ob)
        dev = [round((raw[i] / dims[i] - 1) * 100, 1) for i in range(3)]
        rep.append({"key": key, "dims": list(dims), "raw": [round(v, 2) for v in raw], "dev_pct": dev, "tris": tris,
                    "tris_ok": tris <= budget[key], "uv_in_cells": uv_ok})
        print("PART", key, "raw", [round(v, 2) for v in raw], "dev%", dev, "tris", tris, "ok" if tris <= budget[key] else "OVER", "uv", uv_ok)
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"parts": rep, "snapped": {k: v for k, v in F._SNAP.items() if k != v}}, f, indent=1)
    print("SNAPPED", {k: v for k, v in F._SNAP.items() if k != v})


if __name__ == "__main__":
    main()
