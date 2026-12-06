# Orman Kampı (BAYRAK KAPMACA): a pine camp cut in two by a river gully, the modelled scene of CaptureTheFlagMode's Map_Ctf_Forest
# whole-scene model CtfForestMap.fbx, root ARENA_CtfForest at the field's centre; Blender (x, y, z) is Unity (-x, z, -y): red's half is Blender +x
# the field: about 144 x 78 m inside a palisade of pointed logs, the same under a half turn (point symmetric), so fair to both teams:
#   each base a camp on a low knoll (tents, a lookout tower, a campfire), the river in its rock gully (3 m down) winding through the middle from the falls to the cave,
#   three log bridges over it (the wide one with its gate at the centre, a narrow one before each rock), four slips down to the gravel bed (cars drive under the bridges),
#   rock outcrops, a fallen giant, log piles and tall pines (only their trunks stop a car) as cover, dirt tracks from the camps to the bridges
# round it: the falls' crag and the cave's, pine woods with golden larches, hills, the snowy range behind the falls
# prefixes (PrototypeBuilder.SetupPrefixedObjects + PrototypeBuilder.CtfForest.cs): SOLID_ drawn and collider, COL_ collider only, DECO_ look only, MK_ markers;
#   BRK_ loose things with a body (crate, barrel, log, chair, fence, lantern: the builder gives each kind its collider, mass and sound);
#   name parts: _gloss_ water, _glow_ lit, _banner_ swaying, _log_ drifting down the river (MK_RIVER_), _bird_ flying, _terrain no shadow
# usage: blender -b --factory-startup -t 4 --python ArtSource/Maps/_build/CtfForestMap.py
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import CtfLandKit
from CtfLandKit import *

N_ = "CtfForest"
OUT_FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas", "CtfForestMap.fbx")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "CtfForestMap.blend")
OUT_REPORT = os.path.join(HERE, "CtfForestMap_report.json")

RECT, GRID, FAR = (102.0, 84.0), 6.0, 700.0
SUN_EL, SUN_AZ = math.radians(38.0), math.radians(205.0)    # the light travels toward -y and a little -x, onto the falls (PrototypeBuilder.CtfForest.cs: 38, 25)
CtfLandKit.LIGHT = Vector((0.3, 0.62, 0.72)).normalized()
LIGHT = CtfLandKit.LIGHT

FLOOR = ["4F7A44", "4E7343", "557A48"]
OUT_FLOOR = ["3B5A35", "4E7343", "3F4D33"]
GLADE = ["5E9B4F", "5C9E4D", "557A48"]
NEEDLE = ["7A5A3C", "735233", "6E5640"]
TRACK = ["B5A784", "B5AD98"]
CAMP = ["8D8770", "8C7F6B"]
ROCK = ("5A5F66", "7C828A", "9AA0A8")
ROCK_LT, ROCK_DK = "A6ADB8", "4A4F57"
WALL = ["62666C", "7C828A", "8B8F93"]
GRAVEL = ["B5AD98", "9E9C94", "B5AD98"]
BEDC = ["6F6A5C", "575246"]
WATER_DEEP, WATER_PALE = "4F7FB0", "58A6B8"
FOAM = ["F2F2ED", "BFEAFA"]
MOSS = ["4E7343", "557A48", "5E6B3C"]
PINES_C = [("2F3A27", "2F4A2B", "3B5A35"), ("35402F", "3B5A35", "4E7343"), ("2F4A2B", "266B33", "38853D")]
GOLD_C = ("C9661A", "D9A441", "E8C547")
FERN = ["3F7A3A", "38853D", "4A8442"]
BARK, BARK_DK, BARK_LT = "6E4330", "4B3524", "7A5A3C"
WOOD, WOOD_LT, WOOD_DK, GRAIN = "8A4A24", "B07A45", "5E3419", "C48D55"
DECK = ["8A4A24", "9A5A3C", "7A5A3C"]
CANVAS = ["F4ECD8", "D8C68A", "C8B88C"]
ROPE, IRON, DARK = "C8B88C", "2B2D33", "1F1D1C"
GLOW_A, GLOW_B, FLAME = "FFE27A", "FFD933", "FF8A1F"
YEL, WHITE = "F5CC1A", "F2F2ED"
TEAM = {1: dict(a="E63C32", b="A82A22", c="D62828"), -1: dict(a="2878F0", b="1C56AA", c="2A5FA8")}
FLOWERS = ["F2F2ED", "F5CC1A", "9A7FD6"]
CAPS = ["F2801A", "F5CC1A", "F4ECD8"]
FOREST = ["3B5A35", "2F4A2B", "4E7343", "3F4D33"]
SNOW = ["F2F2ED", "E6E6EA"]

# ---------------------------------------------------------------- the field's plan (red's half; blue's is the same turned half round)

A_, B_ = 71.0, 39.0
OUT_N = 220

def outline_r(t):
    """The palisade's distance from the middle on a bearing: a rounded rectangle with a wobble, the same half a turn on."""
    c, s = abs(math.cos(t)), abs(math.sin(t))
    r = ((c / A_) ** 4 + (s / B_) ** 4) ** -0.25
    return r * (1.0 + 0.02 * math.cos(2 * t - 0.7) + 0.016 * math.cos(4 * t + 1.9) + 0.01 * math.cos(6 * t + 0.4))

def ring_pts(fn, n):
    return [(fn(2 * PI * i / n) * math.cos(2 * PI * i / n), fn(2 * PI * i / n) * math.sin(2 * PI * i / n)) for i in range(n)]

OUT_PTS = ring_pts(outline_r, OUT_N)
OUTLINE = Poly(OUT_PTS)

# the river: from the falls (-y) to the cave (+y), a slow wave about the y axis
RIV_A, RIV_L = 4.5, 52.0

def river_x(y):
    return RIV_A * math.sin(PI * y / RIV_L)

def river_tan(y):
    dx = RIV_A * PI / RIV_L * math.cos(PI * y / RIV_L)
    l = math.hypot(dx, 1.0)
    return dx / l, 1.0 / l

RIVER_PTS = [(river_x(-50.0 + 2.0 * i), -50.0 + 2.0 * i) for i in range(51)]
RIVER = Line(RIVER_PTS)
# the gully across the river's line: channel, shelf, the wall's foot and lip (distances), and their heights
CHAN_S, SHELF_S, FOOT_S, LIP = 1.8, 3.0, 4.7, 5.6
BED, SHELF, WATER = -3.35, -3.0, -3.1
FACE = 29.6                                 # the rocks close the gully from here out, at both ends
# slips down to the bed: (bank: 1 red's, -1 blue's; y), flat this far either way along the river, reaching this far from it
SLIPS = [(1, 14.5), (1, -14.5), (-1, 14.5), (-1, -14.5)]
SLIP_HALF, SLIP_BLEND, SLIP_END = 3.6, 3.0, 16.5
# bridges: (y, half width, wide)
BRIDGES = [(0.0, 5.5, True), (26.0, 2.9, False), (-26.0, 2.9, False)]
DECK_HALF, DECK_Z = 7.4, 0.14

BASE_RED = (55.0, 3.0)
BASES = [BASE_RED, (-BASE_RED[0], -BASE_RED[1])]
RING_R, PAD_R = 7.2, 6.3
KNOLL_H, KNOLL_FLAT, KNOLL_FOOT = 1.0, 9.5, 21.0
SPAWN_R, SPAWN_AT = 17.0, (167.0, 193.0, 141.0, 219.0, 115.0, 245.0)

def at_base(deg, r, g=BASE_RED):
    return g[0] + r * math.cos(math.radians(deg)), g[1] + r * math.sin(math.radians(deg))

def frame(y0):
    """A bridge's or slip's own axes at the river: (origin, across toward red's bank, along the flow)."""
    tx, ty = river_tan(y0)
    return (river_x(y0), y0), (ty, -tx), (tx, ty)

def local(y0, x, y):
    o, ex, ey = frame(y0)
    return (x - o[0]) * ex[0] + (y - o[1]) * ex[1], (x - o[0]) * ey[0] + (y - o[1]) * ey[1]

def frame_matrix(y0):
    o, ex, ey = frame(y0)
    return place(o[0], o[1], 0.0, math.degrees(math.atan2(ex[1], ex[0])))

def on_deck(x, y):
    for y0, hw, wide in BRIDGES:
        u, v = local(y0, x, y)
        if abs(u) < DECK_HALF and abs(v) < hw:
            return True
    return False

# dirt tracks, red's half: the camp to the gate, and a branch to each narrow bridge
TRACKS = [[(47.5, 3.0), (38.0, 4.0), (30.0, 8.0), (21.0, 6.5), (13.0, 0.5), (7.1, -1.9)],
          [(40.0, 6.0), (32.0, 15.0), (22.0, 23.0), (11.9, 26.0)],
          [(40.0, 0.5), (31.0, -10.0), (18.0, -21.0), (2.9, -26.0)]]
TRACK_PTS = [spline(t, closed=False, sub=6) for t in TRACKS]
TRACK_LINES = [Line(t) for t in TRACK_PTS] + [Line([(-x, -y) for x, y in t]) for t in TRACK_PTS]

# cover standing on the field, red's half: (kind, x, y, turn)
COVER = [("outcrop", 25.0, -3.5, 0.0), ("giant", 26.5, 13.4, 150.0), ("boulders", 27.0, -24.0, 0.0), ("pile", 40.0, -16.0, 80.0),
         ("tipi", 64.0, 18.5, 205.0), ("tent", 59.5, -22.0, 110.0), ("tent", 66.0, -18.5, 150.0), ("tower", 66.2, -7.5, 0.0), ("fire", 65.2, 9.2, 0.0),
         ("shed", 50.0, 32.2, 180.0), ("rack", 18.5, 34.0, 172.0)]
FIRE = COVER[8][1:3]
# the rocks at the gully's ends: their own frame is (across, out from the field); red's half holds the cave (+y)
MASSIF_AT = (river_x(30.0), FACE)
MASSIF_POLY = [(-5.9, 0.0), (5.9, 0.0), (10.0, 0.9), (15.0, 3.6), (16.5, 9.0), (15.0, 16.0), (-15.0, 16.0), (-16.5, 9.0), (-15.0, 3.6), (-10.0, 0.9)]

# loose things a car knocks about, red's half: (x, y, turn)
CRATES = [(11.5, 5.2, 12.0), (12.9, 6.5, 40.0), (22.0, -9.0, 75.0)]
BARRELS = [(10.6, -5.2, 0.0), (11.9, -6.4, 0.0), (60.5, -13.5, 0.0)]
SEATS = [(150.0, 2.3), (215.0, 2.4), (285.0, 2.3)]            # log rounds round the campfire: (bearing, distance)
CHAIRS = [(60.8, 14.6, 250.0), (59.2, 16.8, 290.0)]
FENCES = [(34.0, 19.5, 140.0), (19.5, -16.2, 25.0), (45.0, -24.5, 10.0)]
LANTERNS = [(13.6, 22.2), (5.6, -22.2)]

# ---------------------------------------------------------------- the land's height

def roll(x, y):
    return 0.5 * (fbm(x / 30.0, y / 30.0, 3) + fbm(-x / 30.0, -y / 30.0, 3))

def gully_k(y):
    return 1.0 - sstep(38.0, 43.0, abs(y))

def height(x, y):
    d = OUTLINE.sd(x, y)
    w = roll(x, y)
    s = RIVER.dist(x, y, reach=24.0)
    if d < 0.0:
        z = w * 0.34 * sstep(7.0, 17.0, s)
    else:
        z = w * 0.34 * sstep(7.0, 17.0, s) + (w + 0.75) * 3.2 * sstep(8.0, 70.0, d) + fbm(x / 90.0, y / 90.0, 12) * 6.0 * sstep(60.0, 200.0, d) \
            + (fbm(x / 230.0, y / 230.0, 11) + 0.62) * 34.0 * sstep(130.0, 470.0, d)
        # the hill the river falls from and the range behind it (-y), the rock hill over the cave (+y)
        z += 9.0 * sstep(4.0, 34.0, -y - 38.0) * math.exp(-(x / 120.0) ** 2)
        z += (fbm(x / 140.0, y / 140.0, 21) + 0.9) * 75.0 * sstep(140.0, 420.0, -y - 20.0)
        z += 6.0 * sstep(2.0, 26.0, y - 38.0) * math.exp(-((x - 4.0) / 45.0) ** 2)
    for gx, gy in BASES:
        r = math.hypot(x - gx, y - gy)
        if r < KNOLL_FOOT:
            k = 1.0 - sstep(KNOLL_FLAT, KNOLL_FOOT, r)
            z = z * (1.0 - k) + KNOLL_H * k
    g = gully_k(y)
    if s < SLIP_END + 0.5 and g > 0.0:
        if s < LIP:
            if s > FOOT_S:
                zg = SHELF + (z - SHELF) * (s - FOOT_S) / (LIP - FOOT_S)
            elif s > SHELF_S:
                zg = SHELF
            else:
                zg = SHELF + (BED - SHELF) * (1.0 - sstep(CHAN_S, SHELF_S, s))
            z += (zg - z) * g
        if s > FOOT_S - 0.05:
            east = x > river_x(y)
            for side, ty in SLIPS:
                if (side > 0) != east:
                    continue
                k = 1.0 - sstep(SLIP_HALF, SLIP_HALF + SLIP_BLEND, abs(y - ty))
                if k > 0.0:
                    zs = SHELF * (1.0 - min(1.0, max(0.0, (s - FOOT_S) / (SLIP_END - FOOT_S))))
                    if zs < z:
                        z += (zs - z) * k
    return z

def drive_height(x, y):
    return DECK_Z if on_deck(x, y) else height(x, y)

# ---------------------------------------------------------------- obstacles: each a collider prism and a footprint for the checks

FOOT = []
COLB = None
GLOW = None

def solid(poly, z0, z1, foot=True):
    poly = ccw([tuple(p[:2]) for p in poly])
    prism(COLB, poly, z0, z1, ROCK[1], top=ROCK[1])
    # sheets inside the wide ones, facing down: a hollow collider reads as open ground to the bots' map (a capsule inside a mesh touches nothing),
    # with these a car's capsule standing anywhere inside meets one
    if abs(sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(poly, poly[1:] + poly[:1]))) * 0.5 > 6.0:
        for z in (-2.2, -0.6, 1.1, 2.4):
            if z0 + 0.05 < z < z1 - 0.05:
                COLB.face([(x, y, z) for x, y in poly], ROCK[1], hint=DOWN)
    if foot:
        FOOT.append(Poly(poly))
    return poly

def sides():
    """(side, the half turn's matrix, the team's colours): red's half as planned, blue's turned half round."""
    return [(1, Matrix.Identity(4), TEAM[1]), (-1, Matrix.Rotation(PI, 4, "Z"), TEAM[-1])]

def turned(M, x, y, z=0.0, rot=0.0):
    return M @ place(x, y, z, rot)

def world(M, x, y):
    v = M @ Vector((x, y, 0.0))
    return v.x, v.y

def wpoly(M, pts):
    return [world(M, x, y) for x, y in pts]

def side_of(x):
    return 1 if x > 15.0 else -1 if x < -15.0 else 0

def tone(nrm, cols, lo=0.12, hi=0.6):
    d = Vector(nrm).normalized().dot(LIGHT)
    return cols[0] if d < lo else cols[2] if d > hi else cols[1]

MASSIFS = [Poly(wpoly(M @ place(MASSIF_AT[0], MASSIF_AT[1], 0.0), MASSIF_POLY)) for side, M, t in sides()]

def in_massif(x, y, room=0.0):
    return any(m.sd(x, y, reach=room + 1.0) < room for m in MASSIFS)

def crag(mb, cx, cy, z0, r, h, rnd, n=8, sx=1.0, sy=1.0, rot=0.0, taper=0.68, top=None, cols=ROCK):
    """A faceted rock: rings narrowing upward, each facet toned by how it meets the light, a mossy top; returns its foot's outline."""
    levels = [(1.0, 0.0), (0.97, 0.42), (0.9, 0.8), (taper, 1.0)]
    a0 = rnd.uniform(0, 2 * PI)
    f = [rnd.uniform(0.8, 1.15) for _ in range(n)]
    ca, sa = math.cos(rot), math.sin(rot)
    rings = []
    for q, (k, t) in enumerate(levels):
        ring = []
        for i in range(n):
            a = a0 + 2 * PI * i / n + 0.1 * q
            rr = r * k * f[i] * (1.0 + rnd.uniform(-0.05, 0.05))
            px, py = rr * math.cos(a) * sx, rr * math.sin(a) * sy
            zz = z0 + h * t * (1.0 + (rnd.uniform(-0.08, 0.08) if q else 0.0))
            ring.append(Vector((cx + ca * px - sa * py, cy + sa * px + ca * py, zz)))
        rings.append(ring)
    mid = Vector((cx, cy, z0 + h * 0.5))

    def tri(a, b, c, col=None):
        nrm = (b - a).cross(c - a)
        if nrm.length < 1e-9:
            return
        if nrm.dot((a + b + c) / 3 - mid) < 0:
            nrm = -nrm
        mb.face([a, b, c], col or tone(nrm, cols), hint=tuple(nrm))

    for q in range(len(rings) - 1):
        r0, r1 = rings[q], rings[q + 1]
        for i in range(n):
            j = (i + 1) % n
            tri(r0[i], r0[j], r1[j])
            tri(r0[i], r1[j], r1[i])
    peak = sum(rings[-1], Vector()) / n + Vector((0, 0, h * 0.04))
    mossy = rnd.random() < 0.62
    for i in range(n):
        cap = top[i % len(top)] if top else ((MOSS[0] if i % 4 else MOSS[1]) if mossy else (ROCK_LT if i % 3 else cols[2]))
        tri(rings[-1][i], rings[-1][(i + 1) % n], peak, cap)
    return [(p.x, p.y) for p in rings[0]]

# ---------------------------------------------------------------- the ground

def slip_poly(side, ty):
    o, ex, ey = frame(ty)
    out = []
    u0, u1, vr = FOOT_S - 0.6, SLIP_END + 0.4, SLIP_HALF + 1.4
    for k in range(20):
        a = 2 * PI * k / 20
        c, sn = math.cos(a), math.sin(a)
        u = (u0 + u1) / 2 + (u1 - u0) / 2 * math.copysign(abs(c) ** 0.45, c)
        v = vr * math.copysign(abs(sn) ** 0.45, sn)
        out.append((o[0] + ex[0] * u * side + ey[0] * v, o[1] + ex[1] * u * side + ey[1] * v))
    return out

SLIP_POLYS = [Poly(slip_poly(side, ty)) for side, ty in SLIPS]
PINES = []          # the field's pines: (x, y, height), both halves

def plan_pines():
    """Tall pines on the field, red's half then the same turned round: clear of the tracks, the starts and their way out, the camps, the river and the cover."""
    rnd = random.Random(23)
    starts = [at_base(d, SPAWN_R) for d in SPAWN_AT]
    lanes = [(s, at_base(d, SPAWN_R + 15.0)) for s, d in zip(starts, SPAWN_AT)]
    loose = loose_spots()
    cover = [(x, y, dict(outcrop=8.5, giant=7.5, boulders=6.5, pile=5.5, tipi=5.5, tent=4.5, tower=5.0, fire=5.5, shed=5.5, rack=4.5)[k]) for k, x, y, r in COVER]
    red = []
    tries = 0
    while len(red) < 15 and tries < 20000:
        tries += 1
        x, y = rnd.uniform(9.0, 69.0), rnd.uniform(-37.0, 37.0)
        if OUTLINE.sd(x, y) > -3.2 or RIVER.dist(x, y, reach=12.0) < 9.5 or in_massif(x, y, 3.0) or in_massif(-x, -y, 3.0):
            continue
        if any(p.sd(x, y, reach=4.0) < 2.5 for p in SLIP_POLYS) or min(l.dist(x, y, reach=5.0) for l in TRACK_LINES) < 3.6:
            continue
        if math.hypot(x - BASE_RED[0], y - BASE_RED[1]) < 13.0 or any(seg_dist(x, y, a, b) < 4.6 for a, b in lanes):
            continue
        if any(math.hypot(x - cx, y - cy) < cr for cx, cy, cr in cover) or any(math.hypot(x - px, y - py) < 8.0 for px, py, ph in red):
            continue
        if any(math.hypot(x - lx, y - ly) < 3.6 for lx, ly in loose):
            continue
        # none between a bridge's end and the open ground before it
        if any(abs(local(y0, x, y)[1]) < hw + 2.0 and abs(local(y0, x, y)[0]) < 20.0 for y0, hw, wide in BRIDGES):
            continue
        red.append((x, y, rnd.uniform(13.0, 17.5)))
    PINES.extend(red + [(-x, -y, h) for x, y, h in red])

def build_land(root):
    plan_pines()
    regions = []
    for k, (gx, gy) in enumerate(BASES):
        p = blob_poly(BASE_RED[0] + 1.5, BASE_RED[1], 17.5, random.Random(60), n=26, sx=0.92, sy=1.08, rough=0.1)
        regions.append(Region(p if k == 0 else [(-x, -y) for x, y in p], lambda x, y, r: CAMP[r < 0.5]))
    for k, (x, y, h) in enumerate(PINES):
        half = len(PINES) // 2
        rx, ry = (x, y) if k < half else (-x, -y)
        p = blob_poly(rx, ry, 2.7, random.Random(100 + k % half), n=9, rough=0.2)
        regions.append(Region(p if k < half else [(-px, -py) for px, py in p], lambda x, y, r: NEEDLE[int(r * 2.999)]))
    for t in TRACK_PTS:
        b = band(t, 1.75)
        regions.append(Region(b, lambda x, y, r: TRACK[r < 0.45]))
        regions.append(Region([(-x, -y) for x, y in b], lambda x, y, r: TRACK[r < 0.45]))
    for side, (gx, gy) in zip((1, -1), BASES):
        regions.append(Region(circle(40, RING_R, gx, gy), TEAM[side]["a"]))
        regions.append(Region(circle(36, PAD_R, gx, gy), lambda x, y, r: TRACK[r < 0.45]))
        regions.append(Region(circle(24, 2.3, gx, gy), TEAM[side]["b"]))
        regions.append(Region(circle(20, 1.5, gx, gy), TEAM[side]["a"]))
    regions.append(Region(band(RIVER_PTS, LIP + 0.75), lambda x, y, r: ROCK[1 + (r < 0.5)] if r < 0.62 else MOSS[2]))
    regions.append(Region(band(RIVER_PTS, LIP), lambda x, y, r: WALL[int(r * 2.999)]))
    regions.append(Region(band(RIVER_PTS, FOOT_S), lambda x, y, r: GRAVEL[int(r * 2.999)]))
    regions.append(Region(band(RIVER_PTS, SHELF_S), lambda x, y, r: BEDC[r < 0.4]))
    regions.append(Region(band(RIVER_PTS, CHAN_S), lambda x, y, r: BEDC[1]))
    for poly in SLIP_POLYS:
        regions.append(Region(poly, lambda x, y, r: (None if RIVER.dist(x, y, reach=20.0) < FOOT_S else CAMP[r < 0.5])))

    def colour_in(x, y, r, n):
        return FLOOR[int(r * 2.999)]

    def colour_out(x, y, r, n):
        return OUT_FLOOR[int(r * 2.999)]

    def colour_far(c, n, i, j):
        r = h2(i, j, 5)
        if c.z > 84.0:
            return SNOW[r < 0.4]
        if c.z > 58.0 or n.z < 0.78:
            return ROCK[int(r * 2.999)]
        return FOREST[int(r * 3.999)]

    objs, count, tris = build_ground(root, N_, height, OUTLINE, regions, [], RECT, GRID, colour_in, colour_out)
    far, n_far = build_far(root, N_, height, RECT, GRID, (FAR, FAR), colour_far, near=150.0)
    count["far"] = n_far
    return objs + [far], count

def build_water(root):
    """The river: one level sheet between the rocks, deep in the middle and pale in the shallows, foam where the falls land."""
    mb = MB()
    pts = [(river_x(-FACE - 0.6 + (2 * FACE + 1.2) * i / 40), -FACE - 0.6 + (2 * FACE + 1.2) * i / 40) for i in range(41)]
    offs = (2.75, 1.3, -1.3, -2.75)
    rows = [offset_open(pts, o) for o in offs]
    for i in range(len(pts) - 1):
        for k in range(3):
            a0, a1, b0, b1 = rows[k][i], rows[k][i + 1], rows[k + 1][i], rows[k + 1][i + 1]
            mb.face([(a0[0], a0[1], WATER), (b0[0], b0[1], WATER), (b1[0], b1[1], WATER), (a1[0], a1[1], WATER)], WATER_DEEP if k == 1 else WATER_PALE, hint=UP)
    # it runs from the falls (-y) to the cave; foam where the falls land
    fx, fy = -MASSIF_AT[0], -MASSIF_AT[1] + 1.9
    return [water_data(mb.build("DECO_%s_gloss_water" % N_, parent=root), pts, foam=lambda x, y: 1.0 - sstep(2.5, 8.5, math.hypot(x - fx, y - fy)))]

# ---------------------------------------------------------------- the rocks at the gully's ends: the falls (-y, blue's half) and the cave (+y, red's half)

def build_massifs(root):
    mb, fall = MB(), MB()
    marks = []
    for side, M, t in sides():
        Mm = M @ place(MASSIF_AT[0], MASSIF_AT[1], 0.0)
        Xm = X(mb, Mm)
        turn = PI if side < 0 else 0.0
        rnd = random.Random(31 + side)
        falls = side < 0

        def rockat(lx, ly, z0, r, h, **kw):
            wx, wy = world(Mm, lx, ly)
            return crag(mb, wx, wy, z0, r, h, rnd, rot=turn, **kw)

        for lx, ly, r, h in ((-10.5, 5.0, 5.6, 10.0), (10.5, 5.0, 5.6, 12.0), (-13.0, 11.0, 5.2, 8.0), (13.0, 11.0, 5.2, 9.0),
                             (-6.0, 11.5, 6.0, 15.6), (6.0, 11.5, 6.0, 17.0), (0.0, 16.5, 6.2, 13.6)):
            rockat(lx, ly, -0.8, r, h, n=9)
            if h < 14.0:
                wx, wy = world(Mm, lx + rnd.uniform(-1.0, 1.0), ly + rnd.uniform(-0.6, 1.2))
                pine(mb, wx, wy, h - 1.1, rnd.uniform(4.5, 6.5), rnd, PINES_C[rnd.randrange(3)], BARK_DK)
        for lx, r, h in ((-6.6, 3.0, 14.4), (6.6, 3.0, 15.6)):
            rockat(lx, 2.3, -3.7, r, h, n=7, taper=0.62)
        # scree at the wings' feet
        for k in range(16):
            lx, ly = rnd.uniform(-17.0, 17.0), rnd.uniform(-1.6, 2.6)
            wx, wy = world(Mm, lx, ly)
            if abs(lx) < 8.5 or OUTLINE.sd(wx, wy) > -0.5 or in_massif(wx, wy, 0.2):
                continue
            rock(mb, wx, wy, height(wx, wy), rnd.uniform(0.4, 1.0), rnd, ROCK)
        if falls:
            # the ledge the river runs over, its channel between the crags, the sheet of falling water and the foam where it lands
            rockat(0.0, 4.6, -3.7, 4.7, 12.2, n=9, taper=0.86, top=[ROCK[0], ROCK_DK])
            Xw = X(fall, Mm)
            top_z = 8.72
            Xw.face([(-2.3, 0.4, top_z), (2.3, 0.4, top_z), (2.3, 10.5, top_z), (-2.3, 10.5, top_z)], WATER_PALE, hint=UP)
            rows = []
            for i in range(9):
                q = i / 8.0
                rows.append((0.4 - 2.1 * q ** 0.7, top_z + (WATER - top_z) * q ** 1.6))
            # the rock lip it leaves, the sheet in streaks of foam, wider as it falls
            def corbel(x0, x1, zt, drop, col, top):
                # a block of the cliff jutting out under the water: a short brow, then back into the face
                yf, yk, yb, zk, zb = -0.25, 1.25, 6.0, zt - 0.45, zt - drop
                Xm.face([(x0, yf, zt), (x1, yf, zt), (x1, yb, zt), (x0, yb, zt)], top, hint=UP)
                Xm.face([(x0, yf, zk), (x1, yf, zk), (x1, yf, zt), (x0, yf, zt)], col, hint=(0, -1, 0))
                Xm.face([(x0, yk, zb), (x1, yk, zb), (x1, yf, zk), (x0, yf, zk)], col, hint=(0, -1, -0.4))
                for xx, sx in ((x0, -1), (x1, 1)):
                    Xm.face([(xx, yf, zk), (xx, yf, zt), (xx, yb, zt), (xx, yb, zk)], col, hint=(sx, 0, 0))
                    Xm.face([(xx, yf, zk), (xx, yb, zk), (xx, yk, zb)], col, hint=(sx, 0, 0))
            corbel(-3.3, -2.3, top_z + 0.85, 3.6, ROCK[1], ROCK[2])
            corbel(2.3, 3.1, top_z + 0.5, 2.8, ROCK[1], ROCK[2])
            corbel(-2.3, 2.3, top_z - 0.12, 1.9, ROCK[0], ROCK[0])
            xs = (-2.3, -1.9, -1.2, -0.95, -0.2, 0.15, 0.9, 1.5, 1.75, 2.3)
            streak = (FOAM[0], FOAM[1], WATER_PALE, FOAM[0], FOAM[1], FOAM[0], WATER_PALE, FOAM[1], FOAM[0])
            for i in range(8):
                (y0, z0), (y1, z1) = rows[i], rows[i + 1]
                w0, w1 = 1.0 + 0.16 * (i / 8.0) ** 1.5, 1.0 + 0.16 * ((i + 1) / 8.0) ** 1.5
                for j in range(9):
                    col = FOAM[0] if i == 7 or (i == 6 and j % 2 == 0) or (i == 0 and j % 3 == 1) else streak[j]
                    Xw.face([(xs[j] * w0, y0, z0), (xs[j + 1] * w0, y0, z0), (xs[j + 1] * w1, y1, z1), (xs[j] * w1, y1, z1)], col, hint=(0, -1, 0.4))
            for r0, r1, col, dz in ((0.0, 2.6, FOAM[0], 0.035), (2.6, 3.7, FOAM[1], 0.02)):
                ring0 = [(r0 * 1.15 * math.cos(2 * PI * k / 12), -1.9 + r0 * 0.62 * math.sin(2 * PI * k / 12), WATER + dz) for k in range(12)]
                ring1 = [(r1 * 1.15 * math.cos(2 * PI * k / 12), -1.9 + r1 * 0.62 * math.sin(2 * PI * k / 12), WATER + dz) for k in range(12)]
                for k in range(12):
                    j = (k + 1) % 12
                    Xw.face([ring0[k], ring0[j], ring1[j], ring1[k]] if r0 > 0 else [(0.0, -1.9, WATER + dz), ring1[k], ring1[j]], col, hint=UP)
            wx, wy = world(Mm, 0.0, -1.4)
            marks.append(mk("MK_FALLS", (wx, wy, WATER + 0.4), parent=root))
            wx, wy = world(Mm, 0.0, 0.2)
            marks.append(mk("MK_FALLS_TOP", (wx, wy, top_z), parent=root))
        else:
            # the cave: a dark mouth the river runs into, an arch of pale stones around it, a crag for its lintel
            rockat(0.0, 4.9, 3.6, 5.6, 7.0, n=9, taper=0.6)
            top = 3.75
            Xm.face([(-3.9, 2.4, -3.7), (3.9, 2.4, -3.7), (3.9, 2.4, top), (-3.9, 2.4, top)], DARK, hint=(0, -1, 0))
            for s in (-1, 1):
                Xm.face([(s * 3.9, -0.3, -3.7), (s * 3.9, 2.4, -3.7), (s * 3.9, 2.4, top), (s * 3.9, -0.3, top)], ROCK_DK, hint=(-s, 0, 0))
            Xm.face([(-3.9, -0.3, top), (3.9, -0.3, top), (3.9, 2.4, top), (-3.9, 2.4, top)], DARK, hint=DOWN)
            arch = [(-3.9, 1.7), (-3.2, 2.75), (-1.9, 3.35), (-0.6, 3.6), (0.6, 3.6), (1.9, 3.35), (3.2, 2.75), (3.9, 1.7)]
            # the wall between the arch and the lintel
            for s in (-1, 1):
                pts = [(s * x, z) for x, z in arch[4:]]
                for (x0, z0), (x1, z1) in zip(pts, pts[1:]):
                    Xm.face([(x0, -0.3, z0), (x1, -0.3, z1), (x1, -0.3, top + 0.1), (x0, -0.3, top + 0.1)], ROCK_DK, hint=(0, -1, 0))
            # its stones: each a block between the arch and a line further out, standing a little proud of the wall
            def stone(inner, outer, col, proud):
                y0, y1 = -0.3 - proud, 0.25
                f = [(x, y0, z) for x, z in inner + outer[::-1]]
                k = [(x, y1, z) for x, z in inner + outer[::-1]]
                Xm.face(f, col, hint=(0, -1, 0))
                n = len(f)
                cx, cz = sum(q[0] for q in f) / n, sum(q[2] for q in f) / n
                for i in range(n):
                    j = (i + 1) % n
                    mx, mz = (f[i][0] + f[j][0]) * 0.5 - cx, (f[i][2] + f[j][2]) * 0.5 - cz
                    Xm.face([f[i], f[j], k[j], k[i]], col, hint=(mx, 0, mz))
            cx, cz = 0.0, 0.2
            for i in range(len(arch) - 1):
                (x0, z0), (x1, z1) = arch[i], arch[i + 1]
                g = 0.03
                x0, z0, x1, z1 = x0 + (x1 - x0) * g, z0 + (z1 - z0) * g, x1 - (x1 - x0) * g, z1 - (z1 - z0) * g
                out = []
                for x, z in ((x0, z0), (x1, z1)):
                    d = math.hypot(x - cx, z - cz)
                    w = 0.78 + 0.22 * rnd.random() + (0.22 if i == 3 else 0.0)
                    out.append((x + (x - cx) / d * w, z + (z - cz) / d * w))
                stone([(x0, z0), (x1, z1)], out, (ROCK[2], ROCK[1])[i % 2], 0.24 + 0.1 * rnd.random() + (0.1 if i == 3 else 0.0))
            for s in (-1, 1):
                z = -3.7
                for k, hgt in enumerate((1.5, 1.2, 1.35, 1.3)):
                    w = 0.85 + 0.25 * rnd.random()
                    stone([(s * 3.9, z + 0.03), (s * 3.9, z + hgt - 0.03)], [(s * (3.9 + w), z + 0.03), (s * (3.9 + w), z + hgt - 0.03)],
                          (ROCK[1], ROCK[2])[(k + (s > 0)) % 2], 0.2 + 0.12 * rnd.random())
                    z += hgt
            wx, wy = world(Mm, 0.0, -0.6)
            marks.append(mk("MK_CAVE", (wx, wy, WATER + 0.5), parent=root))
        solid(wpoly(Mm, MASSIF_POLY), -4.2, 14.0)
    return [mb.build("DECO_%s_rocks" % N_, parent=root), fall.build("DECO_%s_falls" % N_, parent=root)], marks

# ---------------------------------------------------------------- the log bridges

def lantern(Xf, Xg, x, y, z, s=1.0):
    """A hanging lamp: its top at z."""
    box(Xf, x - 0.13 * s, x + 0.13 * s, y - 0.13 * s, y + 0.13 * s, z - 0.06 * s, z, IRON)
    box(Xg, x - 0.1 * s, x + 0.1 * s, y - 0.1 * s, y + 0.1 * s, z - 0.36 * s, z - 0.06 * s, GLOW_A)
    box(Xf, x - 0.12 * s, x + 0.12 * s, y - 0.12 * s, y + 0.12 * s, z - 0.41 * s, z - 0.36 * s, IRON)

def pennants(Xf, p0, p1, cols, n=7, drop=0.5, size=0.55):
    """A sagging line of small flags between two points (in the part's own space)."""
    p0, p1 = Vector(p0), Vector(p1)
    pts = [p0.lerp(p1, k / n) - Vector((0, 0, drop * math.sin(PI * k / n))) for k in range(n + 1)]
    tube(Xf, pts, 0.02, 3, IRON, caps=(False, False))
    for k in range(n):
        p, q = pts[k], pts[k + 1]
        m = (p + q) / 2
        for sgn in (1, -1):
            Xf.face([p, q, (m.x, m.y, m.z - size)], cols[k % len(cols)], hint=(-(q.y - p.y) * sgn, (q.x - p.x) * sgn, 0))

def build_bridges(root):
    mb = MB()
    for y0, hw, wide in BRIDGES:
        M = frame_matrix(y0)
        Xf, Xg, Xc = X(mb, M), X(GLOW, M), X(COLB, M)
        L_ = DECK_HALF
        # the deck: logs laid across, side by side
        u, k = -L_, 0
        while u < L_ - 1e-6:
            u1 = min(u + 0.42, L_)
            col, lit_ = DECK[k % 3], DECK[(k + 1) % 3]
            zt, zv = DECK_Z, DECK_Z - 0.07
            Xf.face([(u, -hw, zv), (u + 0.09, -hw, zt), (u + 0.09, hw, zt), (u, hw, zv)], col, hint=UP)
            Xf.face([(u + 0.09, -hw, zt), (u1 - 0.09, -hw, zt), (u1 - 0.09, hw, zt), (u + 0.09, hw, zt)], lit_ if k % 5 else WOOD_LT, hint=UP)
            Xf.face([(u1 - 0.09, -hw, zt), (u1, -hw, zv), (u1, hw, zv), (u1 - 0.09, hw, zt)], col, hint=UP)
            for s in (-1, 1):
                Xf.face([(u, s * hw, -0.28), (u1, s * hw, -0.28), (u1, s * hw, zv), (u1 - 0.09, s * hw, zt), (u + 0.09, s * hw, zt), (u, s * hw, zv)], GRAIN if k % 2 else WOOD_LT, hint=(0, s, 0))
            u, k = u1, k + 1
        Xf.face([(-L_, -hw, -0.28), (L_, -hw, -0.28), (L_, hw, -0.28), (-L_, hw, -0.28)], WOOD_DK, hint=DOWN)
        for e in (-1, 1):
            Xf.face([(e * L_, -hw, -0.28), (e * L_, hw, -0.28), (e * L_, hw, DECK_Z - 0.07), (e * L_, -hw, DECK_Z - 0.07)], WOOD_DK, hint=(e, 0, 0))
        for e in (-1, 1):
            Xf.face([(e * L_, -hw, DECK_Z - 0.07), (e * L_, hw, DECK_Z - 0.07), (e * (L_ + 1.5), hw + 0.3, -0.14), (e * (L_ + 1.5), -hw - 0.3, -0.14)], TRACK[0], hint=(e * 0.2, 0, 1))
        # the collider: the deck with a wedge onto each bank
        box(Xc, -L_, L_, -hw, hw, -0.34, DECK_Z, WOOD)
        for e in (-1, 1):
            Xc.face([(e * L_, -hw, DECK_Z), (e * L_, hw, DECK_Z), (e * (L_ + 1.3), hw, -0.12), (e * (L_ + 1.3), -hw, -0.12)], WOOD, hint=(e * 0.2, 0, 1))
        # stringers under the deck, trestles standing on the shelves
        rows = [-(hw - 0.9), hw - 0.9] + ([0.0] if wide else [])
        for v in rows:
            tube(Xf, [(-L_ + 0.4, v, -0.58), (L_ - 0.4, v, -0.58)], 0.3, 6, BARK, caps=(True, True))
        for e in (-1, 1):
            pu = e * 3.75
            for v in rows:
                trunk(Xf, pu, v, SHELF - 0.3, -0.5, 0.3, 0.25, BARK_DK, n=6)
            beam(Xf, (pu, -(hw - 0.5), -1.25), (pu, hw - 0.5, -1.25), 0.22, WOOD_DK)
            beam(Xf, (pu, -(hw - 0.9), -2.8), (pu, hw - 0.9, -1.4), 0.16, WOOD)
            beam(Xf, (pu, hw - 0.9, -2.8), (pu, -(hw - 0.9), -1.4), 0.16, WOOD)
            box(Xc, pu - 0.32, pu + 0.32, -(hw - 0.5), hw - 0.5, SHELF - 0.4, -0.3, WOOD)
        # rails: posts, a top log, a rope under it
        o, ex, ey = frame(y0)
        for s in (-1, 1):
            v = s * (hw - 0.2)
            n = 7
            for i in range(n):
                pu = -6.3 + 12.6 * i / (n - 1)
                trunk(Xf, pu, v, DECK_Z - 0.3, 1.32, 0.12, 0.1, BARK, n=5)
                Xf.face([(pu - 0.1, v - 0.1, 1.32), (pu + 0.1, v - 0.1, 1.32), (pu + 0.1, v + 0.1, 1.32), (pu - 0.1, v + 0.1, 1.32)], GRAIN, hint=UP)
            tube(Xf, [(-6.5, v, 1.16), (6.5, v, 1.16)], 0.095, 5, WOOD_LT, caps=(True, True))
            tube(Xf, [(-6.3 + 12.6 * i / 12, v, 0.72 - 0.1 * (i % 2)) for i in range(13)], 0.035, 3, ROPE, caps=(False, False))
            c0, c1 = hw - 0.4, hw
            box(Xc, -6.9, 6.9, min(s * c0, s * c1), max(s * c0, s * c1), DECK_Z - 0.2, 1.36, WOOD)
            FOOT.append(Poly([(o[0] + ex[0] * a + ey[0] * b * s, o[1] + ex[1] * a + ey[1] * b * s) for a, b in ((-6.9, c0), (6.9, c0), (6.9, c1), (-6.9, c1))]))
        # the ends: the wide bridge's gates in the teams' colours (red's bank is +u), a lamp post at each narrow end
        for e in (-1, 1):
            t = TEAM[e]
            pu = e * 6.75
            if wide:
                for s in (-1, 1):
                    trunk(Xf, pu, s * (hw - 0.2), -0.3, 4.5, 0.24, 0.19, BARK_DK, n=6)
                    Xf.face([(pu + 0.19 * math.cos(2 * PI * q / 6), s * (hw - 0.2) + 0.19 * math.sin(2 * PI * q / 6), 4.5) for q in range(6)], GRAIN, hint=UP)
                    box(Xf, pu - 0.27, pu + 0.27, s * (hw - 0.2) - 0.27, s * (hw - 0.2) + 0.27, 2.0, 2.5, t["a"])
                tube(Xf, [(pu, -(hw + 0.5), 4.1), (pu, hw + 0.5, 4.1)], 0.16, 6, BARK, caps=(True, True))
                pennants(Xf, (pu, -(hw - 0.5), 3.9), (pu, hw - 0.5, 3.9), [t["a"], CANVAS[0]], n=9, drop=0.35, size=0.75)
                for s in (-1, 1):
                    beam(Xf, (pu, s * 2.2, 3.95), (pu, s * 2.2, 3.5), 0.03, IRON)
                    lantern(Xf, Xg, pu, s * 2.2, 3.5, 1.2)
            else:
                for s in (-1, 1):
                    trunk(Xf, pu, s * (hw - 0.2), -0.3, 2.6, 0.17, 0.14, BARK_DK, n=6)
                    box(Xf, pu - 0.2, pu + 0.2, s * (hw - 0.2) - 0.2, s * (hw - 0.2) + 0.2, 1.6, 1.95, t["a"])
                    beam(Xf, (pu, s * (hw - 0.2), 2.5), (pu - e * 0.5, s * (hw - 0.2), 2.5), 0.06, IRON)
                    lantern(Xf, Xg, pu - e * 0.5, s * (hw - 0.2), 2.47)
    return [mb.build("DECO_%s_bridges" % N_, parent=root)]

# ---------------------------------------------------------------- the palisade: pointed logs, rails, tall posts with the teams' banners and lamps

def out_normal(i):
    a, b = OUT_PTS[i - 1], OUT_PTS[(i + 1) % OUT_N]
    l = math.hypot(b[0] - a[0], b[1] - a[1])
    return (b[1] - a[1]) / l, -(b[0] - a[0]) / l

def build_palisade(root):
    mb = MB()
    rnd = random.Random(11)
    n_st = 0
    for i, (x, y) in enumerate(resample(offset_closed(OUT_PTS, 0.42), 0.76)):
        if in_massif(x, y, -0.9):
            continue
        z0 = height(x, y)
        h = 3.05 + 0.6 * rnd.random()
        a0 = rnd.uniform(0, PI)
        col = (BARK, BARK_LT, BARK_DK, BARK)[int(rnd.random() * 3.999)]
        base = [(x + 0.39 * math.cos(a0 + 2 * PI * k / 5), y + 0.39 * math.sin(a0 + 2 * PI * k / 5), z0 - 0.8) for k in range(5)]
        top = [(p[0], p[1], z0 + h - 0.55) for p in base]
        for k in range(5):
            j = (k + 1) % 5
            mb.face([base[k], base[j], top[j], top[k]], col, away=(x, y, z0 + 1.0))
            mb.face([top[k], top[j], (x, y, z0 + h)], GRAIN if (k + i) % 3 == 0 else WOOD_LT, away=(x, y, z0 + h - 0.6))
        n_st += 1
    # the rails binding it on the field's side
    def rails(run):
        if len(run) > 1:
            for zz in (1.15, 2.35):
                tube(mb, [(p[0], p[1], p[2] + zz) for p in run], 0.1, 4, WOOD_DK, caps=(True, True))
    run = []
    line = resample(offset_closed(OUT_PTS, -0.02), 2.4)
    for x, y in line + line[:1]:
        if in_massif(x, y, -0.6):
            rails(run)
            run = []
        else:
            run.append((x, y, height(x, y)))
    rails(run)
    # tall posts: a lamp on each, a banner on those of a team's half, flags strung between neighbours
    posts = [i for i in range(5, OUT_N, 11) if not in_massif(OUT_PTS[i][0], OUT_PTS[i][1], 2.0)]
    tops = {}
    banners = []
    for i in posts:
        x, y = OUT_PTS[i]
        nx, ny = out_normal(i)
        cx, cy = x + nx * 0.46, y + ny * 0.46
        z0 = height(x, y)
        trunk(mb, cx, cy, z0 - 0.8, z0 + 5.3, 0.5, 0.42, BARK_DK, n=7)
        cone = [(cx + 0.42 * math.cos(2 * PI * k / 7), cy + 0.42 * math.sin(2 * PI * k / 7), z0 + 5.3) for k in range(7)]
        for k in range(7):
            mb.face([cone[k], cone[(k + 1) % 7], (cx, cy, z0 + 6.0)], GRAIN if k % 2 else WOOD_LT, away=(cx, cy, z0 + 5.0))
        side = side_of(x)
        cylinder(mb, cx, cy, 0.52, z0 + 3.9, z0 + 4.35, 7, TEAM[side]["a"] if side else YEL, a0=0.0)
        tops[i] = Vector((cx - nx * 0.5, cy - ny * 0.5, z0 + 4.9))
        if side and abs(x) > 30.0:
            banners.append((cx, cy, z0 + 5.0, side, math.atan2(-ny, -nx)))
        else:
            beam(mb, (cx, cy, z0 + 3.4), (cx - nx * 1.25, cy - ny * 1.25, z0 + 3.4), 0.09, IRON)
            lantern(mb, GLOW, cx - nx * 1.15, cy - ny * 1.15, z0 + 3.36, 1.25)
    for a, b in zip(posts, posts[1:] + posts[:1]):
        sa, sb = side_of(OUT_PTS[a][0]), side_of(OUT_PTS[b][0])
        if (b - a) % OUT_N != 11 or sa != sb or not sa:
            continue
        pennants(mb, tops[a], tops[b], [TEAM[sa]["a"], CANVAS[0]], n=14, drop=1.0, size=0.7)
    objs = [mb.build("DECO_%s_palisade" % N_, parent=root)]
    for k, (cx, cy, z, side, ang) in enumerate(banners):
        t = TEAM[side]
        bm_ = MB()
        # a cloth on a yard out over the field (local +x): it hangs along the local y, its tail cut in a swallow's fork
        beam(bm_, (0.75, -0.75, 0.0), (0.75, 0.75, 0.0), 0.08, WOOD_DK)
        beam(bm_, (0.0, 0.0, 0.0), (0.8, 0.0, 0.0), 0.08, IRON)
        for s in (1, -1):
            x0 = 0.75 + 0.045 * s
            bm_.face([(x0, -0.65, -0.04), (x0, 0.65, -0.04), (x0, 0.65, -2.7), (x0, 0.0, -2.2), (x0, -0.65, -2.7)], t["a"], hint=(s, 0, 0))
            bm_.face([(x0 + 0.01 * s, -0.65, -0.55), (x0 + 0.01 * s, 0.65, -0.55), (x0 + 0.01 * s, 0.65, -0.95), (x0 + 0.01 * s, -0.65, -0.95)], CANVAS[0], hint=(s, 0, 0))
        ob = bm_.build("DECO_%s_banner_%02d" % (N_, k), loc=(cx, cy, z), parent=root)
        ob.rotation_euler = (0, 0, ang)
        objs.append(ob)
    return objs, n_st, len(posts), len(banners)

# ---------------------------------------------------------------- cover on the field and the camps

def wrect(M, x, y, w, d, rot):
    return wpoly(turned(M, x, y, 0.0, rot), rect_poly(0.0, 0.0, w, d))

def hz(M, x, y):
    return height(*world(M, x, y))

def lying_log(Xf, p0, p1, r, n=6, col=BARK, grain=GRAIN):
    """A log between two points, its ends cut: pale wood with a paler heart."""
    tube(Xf, [p0, p1], r, n, col, caps=(False, False))
    d = (Vector(p1) - Vector(p0)).normalized()
    ref = Vector((0, 0, 1)) if abs(d.z) < 0.9 else Vector((1, 0, 0))
    u = d.cross(ref).normalized()
    v = d.cross(u).normalized()
    for p, sgn in ((Vector(p0), -1), (Vector(p1), 1)):
        Xf.face([p + (u * math.cos(2 * PI * k / n) + v * math.sin(2 * PI * k / n)) * r for k in range(n)], grain, hint=tuple(d * sgn))
        Xf.face([p + d * sgn * 0.012 + (u * math.cos(2 * PI * k / n) + v * math.sin(2 * PI * k / n)) * r * 0.45 for k in range(n)], WOOD_LT, hint=tuple(d * sgn))

def mushroom(Xf, x, y, z, s, col):
    cylinder(Xf, x, y, 0.05 * s, z - 0.05, z + 0.17 * s, 5, CANVAS[0])
    lathe(Xf, [(0.17 * s, z + 0.15 * s), (0.11 * s, z + 0.25 * s), (0.02 * s, z + 0.29 * s)], 6, [col, col], cx=x, cy=y, cap0=CANVAS[1])

def cover_outcrop(mb, M, x, y, rot, t):
    turn = PI if t is TEAM[-1] else 0.0
    rnd = random.Random(41)
    for lx, ly, r, h, sy in ((0.0, 0.0, 3.7, 4.8, 1.3), (-2.0, 4.6, 2.7, 3.3, 1.0), (1.6, -4.9, 2.9, 3.8, 1.0), (3.2, 2.6, 1.9, 2.2, 1.0)):
        wx, wy = world(M, x + lx, y + ly)
        solid(crag(mb, wx, wy, height(wx, wy) - 0.6, r, h + 0.6, rnd, n=8, sy=sy, rot=turn), -0.6, h)
    for k in range(7):
        a, d = rnd.uniform(0, 2 * PI), rnd.uniform(5.4, 7.2)
        wx, wy = world(M, x + d * math.cos(a) * 0.8, y + d * math.sin(a))
        rock(mb, wx, wy, height(wx, wy), rnd.uniform(0.35, 0.8), rnd, ROCK)

def cover_boulders(mb, M, x, y, rot, t):
    turn = PI if t is TEAM[-1] else 0.0
    rnd = random.Random(43)
    for lx, ly, r, h in ((0.0, 0.0, 3.0, 3.0), (3.5, 1.7, 2.0, 2.0), (-2.7, -2.3, 1.8, 1.6)):
        wx, wy = world(M, x + lx, y + ly)
        solid(crag(mb, wx, wy, height(wx, wy) - 0.5, r, h + 0.5, rnd, n=7, taper=0.6, rot=turn), -0.5, h)

def cover_giant(mb, M, x, y, rot, t):
    """A fallen giant: a hollow trunk lying on the moss."""
    z = hz(M, x, y)
    Xf = X(mb, turned(M, x, y, z, rot))
    R = 1.08
    n = 9
    xs = [-4.7, -2.4, 0.0, 2.5, 4.7]
    rs = [R * 1.08, R, R * 0.97, R * 0.9, R * 0.84]
    rings = [[(xs[k], rs[k] * math.cos(2 * PI * i / n), 0.86 + rs[k] * math.sin(2 * PI * i / n)) for i in range(n)] for k in range(5)]
    for k in range(4):
        for i in range(n):
            j = (i + 1) % n
            up = math.sin(2 * PI * (i + 0.5) / n)
            col = MOSS[(i + k) % 3] if up > 0.75 and (k + i) % 4 else (BARK if (i + k) % 3 else BARK_DK)
            Xf.face([rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]], col, away=((xs[k] + xs[k + 1]) / 2, 0.0, 0.86))
    for k, sgn in ((0, -1), (4, 1)):
        Xf.face(rings[k], GRAIN, hint=(sgn, 0, 0))
        Xf.face([(xs[k] + 0.015 * sgn, p[1] * 0.62, 0.86 + (p[2] - 0.86) * 0.62) for p in rings[k]], DARK, hint=(sgn, 0, 0))
    for bx, ang, ln in ((-2.6, 0.9, 1.5), (1.4, 2.2, 1.2), (3.2, 1.3, 0.9)):
        p0 = (bx, R * 0.8 * math.cos(ang), 0.86 + R * 0.8 * math.sin(ang))
        p1 = (bx + 0.3, (R + ln) * math.cos(ang), 0.86 + (R + ln) * math.sin(ang))
        tube(Xf, [p0, p1], 0.16, 5, BARK_DK, caps=(False, True))
    for bx, by in ((-3.2, -1.25), (-0.5, 1.3), (2.2, -1.2), (3.9, 1.15)):
        for q in range(3):
            mushroom(Xf, bx + 0.25 * q, by + 0.1 * (q % 2), 0.0, 0.8 + 0.3 * q, CAPS[q % 3])
    solid(wrect(M, x, y, 9.4, 2.1, rot), -0.4, 1.95)

def cover_pile(mb, M, x, y, rot, t):
    """Felled logs stacked between stakes."""
    z = hz(M, x, y)
    Xf = X(mb, turned(M, x, y, z, rot))
    r = 0.37
    for row, ys in enumerate(((-1.11, -0.37, 0.37, 1.11), (-0.74, 0.0, 0.74), (-0.37, 0.37))):
        for k, yy in enumerate(ys):
            off = 0.12 * ((k + row) % 3 - 1)
            lying_log(Xf, (-2.6 + off, yy, r + row * 0.64), (2.6 + off, yy, r + row * 0.64), r, col=(BARK, BARK_DK, BARK_LT)[(k + row) % 3])
    for sx in (-1.7, 1.7):
        for sy in (-1.56, 1.56):
            beam(Xf, (sx, sy, -0.3), (sx, sy, 1.75), 0.14, WOOD_DK)
    solid(wrect(M, x, y, 5.5, 3.3, rot), -0.3, 1.95)

def cover_tent(mb, M, x, y, rot, t):
    """A ridge tent, its door down the local +x; a stripe and a pennant in the team's colour."""
    z = hz(M, x, y)
    Xf = X(mb, turned(M, x, y, z, rot))
    hl, hw, h = 1.9, 1.6, 2.25
    for s in (-1, 1):
        Xf.face([(-hl, s * hw, -0.05), (hl, s * hw, -0.05), (hl, 0.0, h), (-hl, 0.0, h)], CANVAS[0] if s > 0 else CANVAS[1], hint=(0, s, 0.7))
        y0, y1 = s * (hw * (1 - 0.35 / h) + 0.02), s * (hw * (1 - 0.77 / h) + 0.02)
        Xf.face([(-hl, y0, 0.32), (hl, y0, 0.32), (hl, y1, 0.74), (-hl, y1, 0.74)], t["a"], hint=(0, s, 0.7))
    Xf.face([(-hl, -hw, -0.05), (-hl, hw, -0.05), (-hl, 0.0, h)], CANVAS[2], hint=(-1, 0, 0))
    Xf.face([(hl, -hw, -0.05), (hl, hw, -0.05), (hl, 0.0, h)], CANVAS[2], hint=(1, 0, 0))
    Xf.face([(hl + 0.015, -0.62, -0.05), (hl + 0.015, 0.62, -0.05), (hl + 0.015, 0.0, 1.62)], DARK, hint=(1, 0, 0))
    beam(Xf, (-hl - 0.35, 0.0, h), (hl + 0.35, 0.0, h), 0.09, WOOD_DK)
    for e in (-1, 1):
        beam(Xf, (e * (hl + 0.05), 0.0, -0.1), (e * (hl + 0.05), 0.0, h + (0.55 if e > 0 else 0.0)), 0.08, WOOD_DK)
        for s in (-1, 1):
            beam(Xf, (e * hl, s * hw * 0.5, h * 0.5), (e * (hl + 0.9), s * (hw + 0.7), 0.0), 0.025, ROPE)
    for sgn in (1, -1):
        Xf.face([(hl + 0.09, 0.02 * sgn, h + 0.52), (hl + 0.09, 0.02 * sgn, h + 0.07), (hl + 0.9, 0.02 * sgn, h + 0.3)], t["a"], hint=(0, sgn, 0))
    solid(wrect(M, x, y, hl * 2, hw * 2 - 0.5, rot), -0.2, 1.7)

def cover_tipi(mb, M, x, y, rot, t):
    """The camp's big tent: a cone of canvas on crossed poles, bands in the team's colour, its door down the local +x."""
    z = hz(M, x, y)
    Xf = X(mb, turned(M, x, y, z, rot))
    R, H = 2.6, 4.6
    rr = lambda zz: R * (1.0 - zz / (H + 0.35))
    lathe(Xf, [(rr(-0.1), -0.1), (rr(0.55), 0.55), (rr(1.15), 1.15), (rr(3.3), 3.3), (rr(3.6), 3.6), (rr(H), H)], 8, [CANVAS[0], t["a"], CANVAS[0], t["a"], CANVAS[1]])
    c = math.cos(PI / 8)
    Xf.face([(rr(-0.1) * c + 0.03, -0.7, -0.1), (rr(-0.1) * c + 0.03, 0.7, -0.1), (rr(1.9) * c + 0.03, 0.0, 1.9)], DARK, hint=(1, 0, 0.5))
    for k in range(5):
        a = 0.5 + 2 * PI * k / 5
        beam(Xf, (rr(H - 0.5) * math.cos(a), rr(H - 0.5) * math.sin(a), H - 0.5), (-0.55 * math.cos(a), -0.55 * math.sin(a), H + 1.0), 0.06, WOOD_DK)
    for k in range(8):
        a = 2 * PI * (k + 0.5) / 8
        if k in (0, 7):
            continue
        beam(Xf, (rr(0.9) * math.cos(a), rr(0.9) * math.sin(a), 0.9), ((R + 0.9) * math.cos(a), (R + 0.9) * math.sin(a), -0.05), 0.025, ROPE)
    solid(wpoly(turned(M, x, y, 0.0, rot), circle(8, R - 0.15, a0=PI / 8)), -0.2, 2.6)

def cover_tower(mb, M, x, y, rot, t):
    """The camp's lookout: four legs, a railed deck hung with the team's cloth, a roof in its colour, a pennant."""
    z = hz(M, x, y)
    Mt = turned(M, x, y, z, rot)
    Xf = X(mb, Mt)
    for sx in (-1, 1):
        for sy in (-1, 1):
            beam(Xf, (sx * 1.6, sy * 1.6, -0.5), (sx * 1.25, sy * 1.25, 5.7), 0.3, BARK)
            beam(Xf, (sx * 1.25, sy * 1.25, 5.9), (sx * 1.25, sy * 1.25, 7.95), 0.15, WOOD_DK)
    for s in (-1, 1):
        beam(Xf, (-1.55, s * 1.58, 0.5), (1.3, s * 1.3, 4.9), 0.12, WOOD)
        beam(Xf, (1.55, s * 1.58, 0.5), (-1.3, s * 1.3, 4.9), 0.12, WOOD)
        beam(Xf, (s * 1.58, -1.55, 0.5), (s * 1.3, 1.3, 4.9), 0.12, WOOD)
        beam(Xf, (s * 1.58, 1.55, 0.5), (s * 1.3, -1.3, 4.9), 0.12, WOOD)
    box(Xf, -1.9, 1.9, -1.9, 1.9, 5.7, 5.92, WOOD, top=WOOD_LT)
    for s in (-1, 1):
        box(Xf, -1.9, 1.9, s * 1.84 - 0.06, s * 1.84 + 0.06, 6.85, 6.97, WOOD_DK)
        box(Xf, s * 1.84 - 0.06, s * 1.84 + 0.06, -1.9, 1.9, 6.85, 6.97, WOOD_DK)
        for q in range(4):
            a0, a1 = -1.84 + 0.92 * q, -1.84 + 0.92 * (q + 1)
            col = t["a"] if q % 2 == 0 else CANVAS[0]
            for sgn in (1, -1):
                o = 1.86 + 0.012 * sgn
                Xf.face([(a0, s * o, 5.95), (a1, s * o, 5.95), (a1, s * o, 6.85), (a0, s * o, 6.85)], col, hint=(0, s * sgn, 0))
                Xf.face([(s * o, a0, 5.95), (s * o, a1, 5.95), (s * o, a1, 6.85), (s * o, a0, 6.85)], col, hint=(s * sgn, 0, 0))
    lathe(Xf, [(2.75, 7.75), (0.14, 10.0)], 4, [t["a"]], cap0=WOOD_DK, a0=PI / 4)
    lathe(Xf, [(2.9, 7.66), (2.75, 7.75)], 4, [t["b"]], a0=PI / 4)
    beam(Xf, (0.0, 0.0, 9.9), (0.0, 0.0, 11.9), 0.07, WOOD_DK)
    for sgn in (1, -1):
        Xf.face([(0.04, 0.012 * sgn, 11.85), (0.04, 0.012 * sgn, 11.0), (1.35, 0.012 * sgn, 11.42)], t["a"], hint=(0, sgn, 0))
    for s in (-0.3, 0.3):
        beam(Xf, (2.25, s, -0.2), (1.95, s, 5.95), 0.07, WOOD_DK)
    for q in range(11):
        f = (q + 0.5) / 11.5
        beam(Xf, (2.25 - 0.3 * f, -0.3, -0.2 + 6.15 * f), (2.25 - 0.3 * f, 0.3, -0.2 + 6.15 * f), 0.05, WOOD)
    lantern(Xf, X(GLOW, Mt), 0.0, 0.0, 7.7, 1.5)
    solid(wrect(M, x, y, 3.6, 3.6, rot), -0.5, 9.0)

def cover_fire(mb, M, x, y, rot, t):
    """The campfire: a ring of stones, crossed logs, the flames (lit); smoke and sparks in the scene (MK_FIRE_, MK_SMOKE_)."""
    z = hz(M, x, y)
    wx, wy = world(M, x, y)
    rnd = random.Random(47)
    for k in range(9):
        a = 2 * PI * k / 9
        rock(mb, wx + 0.95 * math.cos(a), wy + 0.95 * math.sin(a), z, rnd.uniform(0.26, 0.36), rnd, ROCK)
    Xf = X(mb, turned(M, x, y, z, 0.0))
    for k in range(3):
        a = PI * k / 3 + 0.3
        lying_log(Xf, (-0.7 * math.cos(a), -0.7 * math.sin(a), 0.12), (0.7 * math.cos(a), 0.7 * math.sin(a), 0.34), 0.11, n=5, col=BARK_DK)
    for k, (ox, oy, hh, col) in enumerate(((0.0, 0.0, 1.25, FLAME), (0.22, 0.1, 0.85, GLOW_B), (-0.2, 0.14, 0.95, GLOW_B), (0.02, -0.24, 0.75, FLAME), (0.0, 0.02, 0.7, GLOW_A))):
        tuft(GLOW, wx + ox, wy + oy, z + 0.2, 0.3 - 0.03 * k, hh, col, rnd, n=4)
    solid(circle(8, 1.05, wx, wy), -0.3, 0.6)
    name = "RED" if t is TEAM[1] else "BLUE"
    return [mk("MK_FIRE_%s" % name, (wx, wy, z + 0.5)), mk("MK_SMOKE_%s" % name, (wx, wy, z + 1.4))]

def cover_shed(mb, M, x, y, rot, t):
    """The wood store against the palisade: a lean-to roof over split logs."""
    z = hz(M, x, y)
    Xf = X(mb, turned(M, x, y, z, rot))
    for sx in (-1.9, 1.9):
        beam(Xf, (sx, -0.95, -0.3), (sx, -0.95, 2.1), 0.16, WOOD_DK)
        beam(Xf, (sx, 0.95, -0.3), (sx, 0.95, 2.9), 0.16, WOOD_DK)
    for q in range(8):
        x0, x1 = -2.3 + 0.575 * q, -2.3 + 0.575 * (q + 1)
        col = (WOOD, WOOD_DK, BARK_LT)[q % 3] if q not in (2, 6) else MOSS[0]
        Xf.face([(x0, -1.45, 1.95), (x1, -1.45, 1.95), (x1, 1.3, 3.05), (x0, 1.3, 3.05)], col, hint=(0, -0.4, 1))
        Xf.face([(x0, -1.45, 1.9), (x1, -1.45, 1.9), (x1, 1.3, 3.0), (x0, 1.3, 3.0)], WOOD_DK, hint=(0, 0.4, -1))
    for row in range(5):
        for k in range(9):
            xx = -1.62 + 0.36 * k + (0.18 if row % 2 else 0.0)
            if xx > 1.66:
                continue
            lying_log(Xf, (xx, -0.75, 0.18 + 0.31 * row), (xx, 0.7, 0.18 + 0.31 * row), 0.17, n=5, col=(BARK, BARK_DK, BARK_LT)[(k + row) % 3])
    solid(wrect(M, x, y, 4.2, 2.3, rot), -0.3, 2.4)

def cover_rack(mb, M, x, y, rot, t):
    """Canoes keel up on a rack: one in the team's colour."""
    z = hz(M, x, y)
    Xf = X(mb, turned(M, x, y, z, rot))
    for sx in (-1.5, 1.5):
        beam(Xf, (sx, -1.25, -0.2), (sx, -1.25, 1.0), 0.12, WOOD_DK)
        beam(Xf, (sx, 1.25, -0.2), (sx, 1.25, 1.0), 0.12, WOOD_DK)
        beam(Xf, (sx, -1.45, 0.92), (sx, 1.45, 0.92), 0.1, WOOD)
    for cy, col, dk in ((-0.62, t["a"], t["b"]), (0.62, WOOD_LT, WOOD)):
        n = 8
        st = []
        for k in range(n + 1):
            q = -1.0 + 2.0 * k / n
            w = 0.46 * max(0.0, 1.0 - q * q) ** 0.6
            st.append((q * 2.45, w, 0.97 + 0.08 * q * q, 1.42 - 0.07 * q * q))
        for k in range(n):
            (x0, w0, g0, k0), (x1, w1, g1, k1) = st[k], st[k + 1]
            for s in (-1, 1):
                pts = [(x0, cy + s * w0, g0), (x1, cy + s * w1, g1), (x1, cy, k1), (x0, cy, k0)]
                if k == 0:
                    pts = pts[1:]
                elif k == n - 1:
                    pts = [pts[0], pts[2], pts[3]]
                Xf.face(pts, col if s > 0 else dk, hint=(0, s, 0.6))
    solid(wrect(M, x, y, 5.0, 2.9, rot), -0.2, 1.5)

def build_cover(root):
    mb = MB()
    kinds = dict(outcrop=cover_outcrop, giant=cover_giant, boulders=cover_boulders, pile=cover_pile, tent=cover_tent, tipi=cover_tipi, tower=cover_tower,
                 fire=cover_fire, shed=cover_shed, rack=cover_rack)
    marks = []
    for side, M, t in sides():
        for kind, x, y, rot in COVER:
            for m in kinds[kind](mb, M, x, y, rot, t) or []:
                m.parent = root
                marks.append(m)
    return [mb.build("DECO_%s_cover" % N_, parent=root)], marks

def field_pine(mb, x, y, z, h, rnd):
    """A tall pine: its crown starts over a car's roof, only the trunk stops a car."""
    r0 = 0.44
    trunk(mb, x, y, z - 0.5, z + 0.7, r0 * 1.5, r0, BARK_DK, n=7)
    trunk(mb, x, y, z + 0.7, z + h * 0.8, r0, r0 * 0.25, BARK, n=7)
    cols = PINES_C[rnd.randrange(3)]
    a0 = rnd.uniform(0, PI)
    n = 8
    for q in range(4):
        zb = z + h * (0.36 + 0.15 * q)
        zt = z + h * (0.64 + 0.12 * q) if q < 3 else z + h
        r = h * (0.2 - 0.036 * q) * rnd.uniform(0.94, 1.06)
        ring = [Vector((x + r * math.cos(a0 + q * 0.4 + 2 * PI * i / n), y + r * math.sin(a0 + q * 0.4 + 2 * PI * i / n), zb + rnd.uniform(-0.025, 0.025) * h)) for i in range(n)]
        tip = Vector((x, y, zt))
        for i in range(n):
            a, b = ring[i], ring[(i + 1) % n]
            nrm = (b - a).cross(tip - a)
            if nrm.z < 0:
                nrm = -nrm
            mb.face([a, b, tip], tone(nrm, cols, 0.22, 0.66), hint=tuple(nrm))
        mid = sum(ring, Vector()) / n
        for i in range(n):
            mb.face([ring[i], ring[(i + 1) % n], mid], cols[0], hint=DOWN)

def build_pines(root):
    mb = MB()
    half = len(PINES) // 2
    for k, (x, y, h) in enumerate(PINES):
        field_pine(mb, x, y, height(x, y), h, random.Random(200 + k % half))
        solid(circle(6, 0.52, x, y), -0.5, 6.0)
    return [mb.build("DECO_%s_pines" % N_, parent=root)]

# ---------------------------------------------------------------- small things: stones on the gully's lips, reeds on the shelves, ferns, mushrooms, flowers, the bases' stone rings

def clear_spot(x, y, room=0.0):
    """Open forest floor: not the river, a track, a base or something solid."""
    if OUTLINE.sd(x, y) > -1.5 - room or RIVER.dist(x, y, reach=10.0) < LIP + 0.9 + room or in_massif(x, y, 0.5 + room):
        return False
    if any(p.sd(x, y, reach=3.0) < 0.6 + room for p in SLIP_POLYS) or min(l.dist(x, y, reach=4.0) for l in TRACK_LINES) < 2.2 + room:
        return False
    if any(math.hypot(x - gx, y - gy) < RING_R + 1.6 + room for gx, gy in BASES) or on_deck(x, y):
        return False
    return all(f.sd(x, y, reach=2.0) > 0.5 + room for f in FOOT)

def build_small(root):
    mb = MB()
    rnd = random.Random(19)
    # stones along the lips, reeds at the walls' feet
    for (x, y, dx, dy) in path_points([p for p in RIVER_PTS if abs(p[1]) < FACE], 1.9):
        for s in (-1, 1):
            if rnd.random() < 0.5:
                d = LIP + rnd.uniform(0.5, 1.5)
                px, py = x - dy * d * s, y + dx * d * s
                if not any(p.sd(px, py, reach=3.0) < 0.5 for p in SLIP_POLYS) and not any(abs(local(b[0], px, py)[1]) < b[1] + 1.2 for b in BRIDGES):
                    rock(mb, px, py, height(px, py), rnd.uniform(0.28, 0.62), rnd, ROCK)
            if rnd.random() < 0.6:
                d = FOOT_S - rnd.uniform(0.15, 0.5)
                px, py = x - dy * d * s, y + dx * d * s
                if not any(p.sd(px, py, reach=3.0) < 0.8 for p in SLIP_POLYS):
                    for q in range(3):
                        tuft(mb, px + rnd.uniform(-0.3, 0.3), py + rnd.uniform(-0.3, 0.3), SHELF, 0.07, rnd.uniform(0.7, 1.2), FERN[q], rnd)
    # ferns and flowers on the forest floor, mushrooms under the pines
    n = 0
    while n < 300:
        x, y = rnd.uniform(-A_, A_), rnd.uniform(-B_, B_)
        if not clear_spot(x, y):
            continue
        n += 1
        z = height(x, y)
        if n % 5 == 0:
            for q in range(4):
                fx, fy = x + rnd.uniform(-0.5, 0.5), y + rnd.uniform(-0.5, 0.5)
                fz = height(fx, fy)
                tuft(mb, fx, fy, fz, 0.05, 0.26, FERN[2], rnd)
                lathe(mb, [(0.015, fz + 0.2), (0.11, fz + 0.27), (0.015, fz + 0.31)], 5, [FLOWERS[n // 5 % 3], FLOWERS[n // 5 % 3]], cx=fx, cy=fy)
        else:
            for q in range(rnd.choice((3, 4, 5))):
                a = rnd.uniform(0, 2 * PI)
                tuft(mb, x + 0.28 * math.cos(a), y + 0.28 * math.sin(a), z, 0.2, rnd.uniform(0.4, 0.75), FERN[q % 3], rnd)
    for k, (x, y, h) in enumerate(PINES):
        if k % 2:
            continue
        for q in range(3):
            a = rnd.uniform(0, 2 * PI)
            mx, my = x + 1.25 * math.cos(a), y + 1.25 * math.sin(a)
            mushroom(mb, mx, my, height(mx, my), rnd.uniform(0.9, 1.5), CAPS[q % 3])
    # each base: flat stones round the ring
    for gx, gy in BASES:
        for k in range(18):
            a = 2 * PI * k / 18
            px, py = gx + (RING_R + 0.55) * math.cos(a), gy + (RING_R + 0.55) * math.sin(a)
            blob(mb, (px, py, height(px, py) + 0.02), 0.42, 0.34, 0.13, ROCK, rnd, n=6, m=3, rough=0.25)
    return [mb.build("DECO_%s_small" % N_, parent=root)]

# ---------------------------------------------------------------- things that move: logs drifting down the river, birds

def build_movers(root):
    objs, marks = [], []
    pts = []
    y = -FACE + 0.4
    while y < FACE + 3.4:
        pts.append((river_x(y), y, WATER - 0.03))
        y += 4.0
    # into the cave, back under the ground, up behind the falls
    pts += [(river_x(FACE + 5.0), FACE + 5.0, -9.5)]
    pts += [(0.0, yy, -9.5) for yy in (20.0, 0.0, -20.0)]
    pts += [(river_x(-FACE - 5.0), -FACE - 5.0, -9.5), (river_x(-FACE - 3.0), -FACE - 3.0, WATER - 0.03)]
    for k, p in enumerate(pts):
        marks.append(mk("MK_RIVER_%03d" % k, p, parent=root))
    for k in range(6):
        mb = MB()
        ln = 2.6 + 0.4 * (k % 3)
        lying_log(mb, (0.0, -ln / 2, 0.0), (0.0, ln / 2, 0.0), 0.3, n=6, col=(BARK, BARK_DK)[k % 2])
        tube(mb, [(0.0, 0.3, 0.2), (0.35, 0.5, 0.55)], 0.07, 4, BARK_DK, caps=(False, True))
        objs.append(mb.build("DECO_%s_log_%d" % (N_, k), loc=pts[(k * 2) % 12], parent=root))
    for k in range(6):
        mb = MB()
        # a bird about its own middle, head down -y: two wings and a body
        for s in (-1, 1):
            mb.face([(0.0, -0.3, 0.0), (s * 1.15, 0.05, 0.2), (s * 0.6, 0.34, 0.06), (0.0, 0.25, 0.0)], IRON if k % 2 else ROCK_DK, hint=UP)
            mb.face([(0.0, -0.3, -0.01), (s * 1.15, 0.05, 0.19), (s * 0.6, 0.34, 0.05), (0.0, 0.25, -0.01)], ROCK_DK, hint=DOWN)
        mb.face([(0.0, -0.6, 0.0), (0.1, 0.36, 0.02), (-0.1, 0.36, 0.02)], DARK, hint=UP)
        objs.append(mb.build("DECO_%s_bird_%d" % (N_, k), loc=(20.0 * k - 50.0, 30.0 * (k % 2) - 10.0, 26.0 + 2.0 * k), parent=root))
    return objs, marks

# ---------------------------------------------------------------- the woods outside

def build_trees(root):
    rnd = random.Random(17)
    near, far = MB(), MB()
    n_near = n_far = 0
    spots = []
    def free(x, y, gap):
        return all((x - sx) ** 2 + (y - sy) ** 2 > gap * gap for sx, sy in spots)
    def one(mb, x, y, hh):
        z = height(x, y)
        if rnd.random() < 0.08:
            pine(mb, x, y, z, hh * 0.92, rnd, GOLD_C, BARK_DK, tiers=3)
        else:
            pine(mb, x, y, z, hh, rnd, PINES_C[rnd.randrange(3)], BARK_DK, tiers=rnd.choice((3, 4)))
    tries = 0
    while n_near < 300 and tries < 12000:
        tries += 1
        a, d = rnd.uniform(0, 2 * PI), 3.6 + 92.0 * rnd.random() ** 1.5
        r = outline_r(a) + d
        x, y = r * math.cos(a), r * math.sin(a)
        if in_massif(x, y, 2.5) or not free(x, y, 4.6 + d * 0.03):
            continue
        one(near, x, y, rnd.uniform(10.0, 16.5))
        spots.append((x, y))
        n_near += 1
    tries = 0
    while n_far < 280 and tries < 12000:
        tries += 1
        a, d = rnd.uniform(0, 2 * PI), rnd.uniform(95.0, 500.0)
        r = outline_r(a) + d
        x, y = r * math.cos(a), r * math.sin(a)
        if not free(x, y, 9.0) or height(x, y) > 56.0:
            continue
        one(far, x, y, rnd.uniform(12.0, 18.0) * (1.0 + d / 250.0))
        spots.append((x, y))
        n_far += 1
    for k in range(110):
        a, d = rnd.uniform(0, 2 * PI), rnd.uniform(2.0, 40.0)
        r = outline_r(a) + d
        x, y = r * math.cos(a), r * math.sin(a)
        if not in_massif(x, y, 1.5):
            bush(near, x, y, height(x, y), rnd.uniform(0.7, 1.4), rnd, PINES_C[1])
    return [near.build("DECO_%s_trees" % N_, parent=root), far.build("DECO_%s_trees_far" % N_, parent=root)], n_near, n_far

# ---------------------------------------------------------------- loose things (BRK_: a body each, knocked about by the cars)

def loose_spots():
    """Red's half."""
    out = [(x, y) for x, y, r in CRATES + BARRELS + CHAIRS + FENCES] + list(LANTERNS)
    out += [(FIRE[0] + d * math.cos(math.radians(a)), FIRE[1] + d * math.sin(math.radians(a))) for a, d in SEATS]
    return out

def build_loose(root):
    objs = []
    n = dict(crate=0, barrel=0, log=0, chair=0, fence=0, lantern=0)
    def put(kind, mb, x, y, turn=0.0):
        n[kind] += 1
        ob = mb.build("BRK_%s_%02d" % (kind, n[kind]), loc=(x, y, height(x, y) + 0.03), parent=root)
        ob.rotation_euler = (0, 0, math.radians(turn))
        objs.append(ob)
    for side, M, t in sides():
        back = 180.0 if side < 0 else 0.0
        for (x, y, turn) in CRATES:
            mb = MB()
            box(mb, -0.45, 0.45, -0.45, 0.45, 0.0, 0.9, WOOD_LT, top=GRAIN)
            for zz in (0.08, 0.72):
                box(mb, -0.47, 0.47, -0.47, 0.47, zz, zz + 0.1, WOOD, skip=("+z", "-z"))
            box(mb, -0.47, -0.37, -0.47, 0.47, 0.18, 0.72, WOOD, skip=("+z", "-z"))
            box(mb, 0.37, 0.47, -0.47, 0.47, 0.18, 0.72, WOOD, skip=("+z", "-z"))
            put("crate", mb, *world(M, x, y), turn + back)
        for (x, y, turn) in BARRELS:
            mb = MB()
            lathe(mb, [(0.3, 0.0), (0.38, 0.3), (0.38, 0.65), (0.3, 0.95)], 8, [WOOD, WOOD_LT, WOOD], cap0=WOOD_DK, cap1=WOOD_DK)
            for zz in (0.2, 0.7):
                lathe(mb, [(0.375, zz), (0.385, zz + 0.07)], 8, [IRON])
            lathe(mb, [(0.345, 0.44), (0.345, 0.52)], 8, [t["a"]])
            put("barrel", mb, *world(M, x, y))
        for (a, d) in SEATS:
            mb = MB()
            cylinder(mb, 0.0, 0.0, 0.36, 0.0, 0.46, 8, BARK, top=GRAIN, bottom=WOOD_DK)
            cylinder(mb, 0.0, 0.0, 0.16, 0.46, 0.465, 6, WOOD_LT, top=WOOD_LT)
            put("log", mb, *world(M, FIRE[0] + d * math.cos(math.radians(a)), FIRE[1] + d * math.sin(math.radians(a))))
        for (x, y, turn) in CHAIRS:
            mb = MB()
            # a folding camp chair: canvas in the team's colour on crossed legs, its back to the local -y
            for sx in (-0.26, 0.26):
                beam(mb, (sx, -0.26, 0.0), (sx, 0.24, 0.46), 0.04, WOOD_DK)
                beam(mb, (sx, 0.24, 0.0), (sx, -0.3, 0.92), 0.04, WOOD_DK)
            box(mb, -0.27, 0.27, -0.24, 0.24, 0.44, 0.47, t["a"])
            box(mb, -0.27, 0.27, -0.31, -0.28, 0.6, 0.92, t["a"])
            put("chair", mb, *world(M, x, y), turn + back)
        for (x, y, turn) in FENCES:
            mb = MB()
            # a hurdle: three stakes on feet, four woven rails
            for sx in (-1.1, 0.0, 1.1):
                box(mb, sx - 0.045, sx + 0.045, -0.045, 0.045, 0.0, 1.12, BARK_DK)
            for sx in (-1.1, 1.1):
                box(mb, sx - 0.05, sx + 0.05, -0.36, 0.36, 0.0, 0.07, WOOD_DK)
            for q in range(4):
                o = 0.055 * (1 if q % 2 else -1)
                box(mb, -1.2, 1.2, o - 0.025, o + 0.025, 0.22 + 0.24 * q, 0.31 + 0.24 * q, (WOOD_LT, BARK_LT)[q % 2])
            put("fence", mb, *world(M, x, y), turn + back)
        for (x, y) in LANTERNS:
            mb = MB()
            # a camp lamp on a short post
            box(mb, -0.16, 0.16, -0.16, 0.16, 0.0, 0.06, IRON)
            box(mb, -0.04, 0.04, -0.04, 0.04, 0.06, 1.15, WOOD_DK)
            box(mb, -0.13, 0.13, -0.13, 0.13, 1.15, 1.19, IRON)
            box(mb, -0.1, 0.1, -0.1, 0.1, 1.19, 1.47, GLOW_A)
            lathe(mb, [(0.17, 1.47), (0.03, 1.6)], 4, [IRON], a0=PI / 4)
            put("lantern", mb, *world(M, x, y))
    # none on a base, at a start, in the gully, on a slope or inside something solid
    starts = [(at_base(d, SPAWN_R)[0] * sd, at_base(d, SPAWN_R)[1] * sd) for sd in (1, -1) for d in SPAWN_AT]
    for ob in objs:
        x, y = ob.location.x, ob.location.y
        assert OUTLINE.sd(x, y) < -1.5, ob.name + " at the palisade"
        assert min(math.hypot(x - gx, y - gy) for gx, gy in BASES) > RING_R + 2.0, ob.name + " on a base"
        assert min(math.hypot(x - sx, y - sy) for sx, sy in starts) > 3.5, ob.name + " at a start"
        assert all(f.sd(x, y, reach=2.0) > 0.45 for f in FOOT), ob.name + " inside something solid"
        assert RIVER.dist(x, y, reach=8.0) > LIP + 1.0 and not on_deck(x, y), ob.name + " in the gully"
        assert all(p.sd(x, y, reach=3.0) > 0.3 for p in SLIP_POLYS), ob.name + " on a slip"
        assert slope_deg(height, x, y, e=1.3) < 7.0, ob.name + " on a slope: %.1f" % slope_deg(height, x, y, e=1.3)
    return objs, n

# ---------------------------------------------------------------- markers, checks, export

def build_markers(root):
    out = {}
    for side, team in ((1, "RED"), (-1, "BLUE")):
        gx, gy = BASE_RED[0] * side, BASE_RED[1] * side
        marker("MK_BASE_%s" % team, gx, gy, height(gx, gy), root, dx=-side, dy=0.0)
        spawns = []
        for k, deg in enumerate(SPAWN_AT):
            x, y = at_base(deg, SPAWN_R)
            x, y = x * side, y * side
            dx, dy = math.cos(math.radians(deg)) * side, math.sin(math.radians(deg)) * side
            marker("MK_SPAWN_%s_%d" % (team, k + 1), x, y, height(x, y), root, dx=dx, dy=dy)
            spawns.append((x, y))
        out[team] = spawns
    return out

def checks(spawns):
    """The plan's own checks: slopes, the starts' room, every start, both bases and the river's bed joined over ground a car drives (decks count, walls do not)."""
    cell = 2.0
    def blocked(x, y, room):
        return OUTLINE.sd(x, y) > -room or any(f.sd(x, y, reach=room + 0.5) < room for f in FOOT)
    zs = {}
    steep = worst = n = 0
    nx, ny = int(A_ * 2 / cell) + 4, int(B_ * 2 / cell) + 4
    for j in range(-ny // 2, ny // 2 + 1):
        for i in range(-nx // 2, nx // 2 + 1):
            x, y = i * cell, j * cell
            if blocked(x, y, 1.3):
                continue
            n += 1
            s = 0.0 if on_deck(x, y) else slope_deg(height, x, y)
            if s > 21.0:
                steep += 1
            else:
                worst = max(worst, s)
                zs[(i, j)] = drive_height(x, y)
    def cell_of(p):
        return (int(round(p[0] / cell)), int(round(p[1] / cell)))
    start = cell_of(BASES[0])
    seen, todo = {start}, [start]
    while todo:
        cx, cy = todo.pop()
        for q in ((cx + 1, cy), (cx - 1, cy), (cx, cy + 1), (cx, cy - 1)):
            if q in zs and q not in seen and abs(zs[q] - zs[(cx, cy)]) <= 1.0:
                seen.add(q)
                todo.append(q)
    room = {}
    for team, pts in spawns.items():
        for k, (x, y) in enumerate(pts):
            d = min([-OUTLINE.sd(x, y)] + [f.sd(x, y, reach=12.0) for f in FOOT] + [RIVER.dist(x, y, reach=12.0) - LIP])
            room["%s_%d" % (team, k + 1)] = round(d, 2)
            assert cell_of((x, y)) in seen, "start %s %d is cut off" % (team, k + 1)
    assert cell_of(BASES[1]) in seen, "the bases are not joined"
    bed = [c for c in zs if zs[c] < -2.5]
    bed_cut = [c for c in bed if c not in seen]
    decks = sum(1 for c in seen if on_deck(c[0] * cell, c[1] * cell))
    apart = min(math.hypot(a[0] - b[0], a[1] - b[1]) for pts in spawns.values() for i, a in enumerate(pts) for b in pts[i + 1:])
    assert min(room.values()) > 4.0, "a start is crowded: %s" % room
    assert apart >= 6.0, "starts %.1f m apart" % apart
    assert decks >= 12, "the bridges are not joined: %d cells" % decks
    return dict(cells=n, steep_cells=steep, worst_open_slope=round(worst, 1), reachable=len(seen), open=len(zs), cut_off=len(zs) - len(seen),
                bed_cells=len(bed), bed_cut_off=len(bed_cut), deck_cells=decks, spawn_room=room, spawns_apart=round(apart, 2))

def main():
    global COLB, GLOW
    L.new_scene()
    root = mk("ARENA_%s" % N_, (0, 0, 0), display="PLAIN_AXES", size=3.0)
    mk("MK_ARENA_CENTER", (0, 0, 0), parent=root)
    COLB, GLOW = MB(), MB()
    objs = []
    land, count = build_land(root)
    objs += land
    objs += build_water(root)
    objs.append(build_containment(root, N_, OUTLINE.pts, RECT, col=FLOOR[0]))
    o, marks = build_massifs(root)
    objs += o
    objs += build_bridges(root)
    o, n_stakes, n_posts, n_banners = build_palisade(root)
    objs += o
    o, m2 = build_cover(root)
    objs += o
    objs += build_pines(root)
    objs += build_small(root)
    o, river = build_movers(root)
    objs += o
    o, n_near, n_far = build_trees(root)
    objs += o
    o, loose = build_loose(root)
    objs += o
    objs.append(GLOW.build("DECO_%s_glow_lights" % N_, parent=root))
    objs.append(COLB.build("COL_%s_cover" % N_, parent=root))
    spawns = build_markers(root)
    assert not L._P["new"], "palette untouched"
    rep = checks(spawns)

    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND, compress=False)
    per, total = L.stats()
    export_fbx(OUT_FBX)
    print("EXPORTED", OUT_FBX, os.path.getsize(OUT_FBX))
    xs, ys = [p[0] for p in OUT_PTS], [p[1] for p in OUT_PTS]
    rep.update(fbx=OUT_FBX, tris_total=total, per_object=per, ground=count, stakes=n_stakes, posts=n_posts, banners=n_banners, loose=loose, pines=len(PINES),
               trees=n_near, trees_far=n_far,
               field=dict(x=[round(min(xs), 1), round(max(xs), 1)], y=[round(min(ys), 1), round(max(ys), 1)], area=round(OUTLINE.area())),
               bases=dict(red=[BASE_RED[0], BASE_RED[1], round(height(*BASE_RED), 2)], blue=[-BASE_RED[0], -BASE_RED[1], round(height(-BASE_RED[0], -BASE_RED[1]), 2)]),
               sun=dict(elevation=math.degrees(SUN_EL), azimuth=math.degrees(SUN_AZ)),
               objects=[x.name for x in objs], markers=[o.name for o in bpy.data.objects if o.name.startswith("MK_")])
    json.dump(rep, open(OUT_REPORT, "w"), indent=1)
    print("TRIS", total, "GROUND", count, "TREES", n_near, n_far, "PINES", len(PINES), "STAKES", n_stakes, "POSTS", n_posts, "BANNERS", n_banners, "LOOSE", loose)
    print("CHECKS", {k: v for k, v in rep.items() if k in ("cells", "steep_cells", "worst_open_slope", "reachable", "open", "cut_off", "bed_cells", "bed_cut_off", "deck_cells", "spawn_room", "spawns_apart")})
    print("REPORT", OUT_REPORT)

main()
