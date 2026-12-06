# Golf Kulübü (BAYRAK KAPMACA): a golf hole on a sunny afternoon, the modelled scene of CaptureTheFlagMode's Map_Ctf_Golf
# whole-scene model CtfGolfMap.fbx, root ARENA_CtfGolf at the field's centre; Blender (x, y, z) is Unity (-x, z, -y): red's half is Blender +x
# the field: about 144 x 78 m inside a clipped hedge, the same under a half turn (point symmetric), so fair to both teams:
#   each base a raised green (the flag stands at its hole), greenside bunkers cut into its slope, a burn running S-shaped through the middle
#   (a ford anywhere, the stone bridge at the centre the dry way), humps before the burn's outer crossings, topiary hedges, a halfway hut and oaks as cover
# round it: the clubhouse and its pond, the giant ball on its tee, a grandstand behind each green, the cart path's loop, the course's woods and hills
# prefixes (PrototypeBuilder.SetupPrefixedObjects + PrototypeBuilder.CtfGolf.cs): SOLID_ drawn and collider, COL_ collider only, DECO_ look only, MK_ markers;
#   BRK_ loose things with a body (stake, bench, sign, sandbag, bucket, flagpin, bin: the builder gives each kind its collider, mass and sound);
#   name parts: _gloss_ water, _banner_ swaying, _spin_ turning, _cart_ riding the loop (MK_LOOP_), _bird_ flying, _balloon_ drifting, _terrain no shadow
# usage: blender -b --factory-startup -t 4 --python ArtSource/Maps/_build/CtfGolfMap.py
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from CtfLandKit import *

N_ = "CtfGolf"
OUT_FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas", "CtfGolfMap.fbx")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "CtfGolfMap.blend")
OUT_REPORT = os.path.join(HERE, "CtfGolfMap_report.json")

RECT, GRID, FAR = (102.0, 84.0), 6.0, 700.0
SUN_EL, SUN_AZ = math.radians(40.0), math.radians(18.0)     # the light travels toward +y and a little +x, and down (PrototypeBuilder.CtfGolf.cs: 40, 198)

ROUGH = ["4A8442", "4F8F45", "3F7A3A"]
OUT_ROUGH = ["4A8442", "4F8F45", "557A48"]
FAIR_L, FAIR_D = ["78B35E", "6FAE59"], ["5E9B4F", "5C9E4D"]
GREEN_A, GREEN_B, FRINGE = "C8D88A", "8FC35A", "6EAD4D"
SAND = ["E6D3A8", "EBDDBE", "E2CFA3"]
SAND_DK = "D9C79E"
PATH = ["D8D1BE", "D0CFC8"]
BANK = ["38853D", "4A8442"]
BEDC = ["8D8770", "B5A784", "8C7F6B"]
WATER_DEEP, WATER_PALE = "4F7FB0", "58A6B8"
HEDGE = ["38853D", "3F7A3A", "38853D"]
HEDGE_TOP = ["4F8F45", "5C9E4D"]
LEAF = [("2F4A2B", "3F7A3A", "5C9E4D"), ("3B5A35", "4A8442", "6FAE59"), ("266B33", "38853D", "5E9B4F"), ("35402F", "4E7343", "6B9E5C")]
POPLAR = ("2F4A2B", "3B5A35", "4E7343")
PINE = ("2F3A27", "2F4A2B", "3B5A35")
BARK, BARK_DK = "6E4330", "4B3524"
STONE = ["B5AD98", "9E9E98", "B6BDC4", "8E8D86"]
STONE_DK, STONE_LT = "7D746A", "D8D1BE"
WHITE, WHITE2, CREAM, CREAM_DK = "F2F2ED", "E6E6EA", "F4ECD8", "D8C68A"
ROOF, ROOF_LT, ROOF_DK = "9C4F32", "C46A45", "7A3E30"
WOOD, WOOD_LT, WOOD_DK = "8A4A24", "B07A45", "5E3419"
GLASS, IRON, RUBBER = "3B4F60", "2B2D33", "1C1C1E"
YEL, AWN_GREEN = "F5CC1A", "266B33"
TEAM = {1: dict(a="E63C32", b="A82A22", c="D62828"), -1: dict(a="2878F0", b="1C56AA", c="2A5FA8")}
FLOWERS = ["F2F2ED", "F5CC1A", "FF73B3"]
FOREST = ["3B5A35", "2F4A2B", "4E7343", "3F4D33"]
CROWD = ["E63C32", "2878F0", "F5CC1A", "F2F2ED", "FF73B3", "4AA58E", "F2801A", "9A7FD6"]

# ---------------------------------------------------------------- the field's plan (red's half; blue's is the same turned half round)

A_, B_ = 71.0, 39.0
OUT_N = 220

def outline_r(t):
    """The hedge's distance from the middle on a bearing: a rounded rectangle with a wobble, the same half a turn on."""
    c, s = abs(math.cos(t)), abs(math.sin(t))
    r = ((c / A_) ** 4 + (s / B_) ** 4) ** -0.25
    return r * (1.0 + 0.022 * math.cos(2 * t + 1.1) + 0.018 * math.cos(4 * t + 0.5) + 0.01 * math.cos(6 * t + 2.0))

def ring_pts(fn, n):
    return [(fn(2 * PI * i / n) * math.cos(2 * PI * i / n), fn(2 * PI * i / n) * math.sin(2 * PI * i / n)) for i in range(n)]

OUT_PTS = ring_pts(outline_r, OUT_N)
OUTLINE = Poly(OUT_PTS)
FAIRWAY = Poly(ring_pts(lambda t: outline_r(t) - (6.0 + 1.6 * math.cos(4 * t + 0.7) + 1.1 * math.cos(6 * t + 2.1)), 110))

BASE_RED = (54.0, -5.0)
GREENS = [BASE_RED, (-BASE_RED[0], -BASE_RED[1])]
GREEN_R, FRINGE_R, RING_R = 9.0, 10.1, 10.9
GREEN_H, GREEN_FLAT, GREEN_FOOT = 1.5, 11.6, 23.5
SPAWN_R, SPAWN_AT = 27.0, (168.0, 192.0, 144.0, 216.0, 120.0, 240.0)

_S = [(-36.0, 69.0), (-29.0, 50.0), (-24.0, 38.0), (-17.0, 26.0), (-7.0, 15.0), (-1.5, 7.0)]
STREAM_PTS = spline(_S + [(0.0, 0.0)] + [(-x, -y) for x, y in reversed(_S)], closed=False, sub=6)
STREAM = Line(STREAM_PTS)
BED, WATER = -0.62, -0.3
PONDS = [(-36.0, 70.0, 12.5), (36.0, -70.0, 12.5)]

MOUNDS = [(8.0, -29.0), (28.0, -27.0), (-8.0, 29.0), (-28.0, 27.0)]
MOUND_H, MOUND_R = 0.9, 7.5         # low and long: a hump to hop, not a launch

def at_green(deg, r, g=BASE_RED):
    return g[0] + r * math.cos(math.radians(deg)), g[1] + r * math.sin(math.radians(deg))

# x, y, radius, stretch along / across, turn (degrees)
_BUNKERS = [at_green(130.0, 16.6) + (3.1, 1.55, 0.85, 220.0), at_green(232.0, 16.6) + (3.1, 1.5, 0.85, 322.0),
            at_green(62.0, 15.6) + (2.7, 1.4, 0.9, 152.0), (8.0, 25.0, 3.3, 1.6, 0.9, 12.0)]
BUNKER_D, BUNKER_LIP = 0.36, 2.9        # shallow, with a long lip: a steeper one throws a fast car metres up

def _bunkers():
    out = []
    for k, (x, y, r, sx, sy, rot) in enumerate(_BUNKERS):
        p = blob_poly(x, y, r, random.Random(40 + k), n=18, sx=sx, sy=sy, rot=math.radians(rot), rough=0.16)
        out.append(Poly(p))
        out.append(Poly([(-px, -py) for px, py in p]))
    return out

BUNKER_POLYS = _bunkers()

BRIDGE_L, BRIDGE_W, BRIDGE_H = 19.2, 6.6, 1.5
PATH_PTS = spline([(44.2, -4.4), (34.0, -2.6), (22.0, -0.6), (12.0, 0.0), (0.0, 0.0), (-12.0, 0.0), (-22.0, 0.6), (-34.0, 2.6), (-44.2, 4.4)], closed=False, sub=6)
LOOP_PTS = resample(offset_closed(OUTLINE.pts, 12.5), 4.0)
LOOP_IN, LOOP_OUT = Poly(offset_closed(OUTLINE.pts, 11.0)), Poly(offset_closed(OUTLINE.pts, 14.0))

CLUB = (27.0, 73.0)         # the clubhouse (its front looks down -y, onto the field)
BALL = (-27.0, -71.0)       # the giant ball on its tee
STANDS = [(91.0, -5.0), (-91.0, 5.0)]
FAR_GREENS = [(-118.0, -50.0), (124.0, 44.0), (70.0, -118.0), (-74.0, 122.0)]
# flat ground: x, y, flat radius, foot radius, height
PADS = [(CLUB[0], CLUB[1], 21.0, 34.0, 1.2), (BALL[0], BALL[1], 7.0, 16.0, 0.9)]

# cover standing on the field, red's half: (kind, x, y, turn)
COVER = [("hedge", 18.0, 9.0, 60.0), ("hedge", 19.0, -9.0, -60.0), ("hut", 29.0, 30.5, 200.0), ("oak", 50.0, -30.0, 0.0), ("oak", 46.0, 31.0, 40.0),
         ("cart", 63.0, -24.0, 100.0), ("cart", 14.0, 34.0, -70.0), ("bed", 5.0, 13.5, 0.0), ("mower", 58.0, 24.0, 30.0)]
# other holes' fairways out on the course: x, y, radius, stretch along / across, turn
OTHER_FAIRWAYS = [(-74.0, 66.0, 13.0, 1.7, 0.75, 0.25), (80.0, -64.0, 13.0, 1.6, 0.8, 0.3), (92.0, 46.0, 9.0, 0.8, 1.7, 0.1), (-92.0, -48.0, 9.0, 0.8, 1.6, -0.1)]
# loose things a car knocks over, red's half: benches and arrow boards (x, y, turn)
BENCHES = [(37.5, 34.6, 185.0), (68.0, -13.0, 75.0)]
SIGNS = [(24.0, 3.2, 0.0), (12.5, -3.4, 0.0)]
SANDBAGS = [(13.0, 5.2, 80.0), (14.2, 7.6, 70.0), (13.2, -5.4, -80.0)]      # soft cover at the bridge's ends
BUCKETS = [(21.5, 25.5, 0.0), (23.2, 24.0, 30.0)]                           # range balls by the hut
PRACTICE = [(21.0, -17.0), (23.6, -15.4), (19.6, -19.8)]                    # short practice pins
BINS = [(35.0, 35.6)]

# ---------------------------------------------------------------- the land's height

def roll(x, y):
    return 0.5 * (fbm(x / 34.0, y / 34.0, 3) + fbm(-x / 34.0, -y / 34.0, 3))

def height(x, y):
    d = OUTLINE.sd(x, y)
    w = roll(x, y)
    if d < 0.0:
        z = w * (0.12 + 0.2 * sstep(2.0, 14.0, -d)) * sstep(10.0, 26.0, math.hypot(x, y))
    else:
        z = w * 0.12 + (w + 0.7) * 2.6 * sstep(6.0, 70.0, d) + fbm(x / 90.0, y / 90.0, 12) * 5.0 * sstep(60.0, 200.0, d) \
            + (fbm(x / 230.0, y / 230.0, 11) + 0.62) * 36.0 * sstep(130.0, 470.0, d)
    for gx, gy in GREENS:
        r = math.hypot(x - gx, y - gy)
        if r < GREEN_FOOT:
            k = 1.0 - sstep(GREEN_FLAT, GREEN_FOOT, r)
            z = z * (1.0 - k) + GREEN_H * k
    for mx, my in MOUNDS:
        r = math.hypot(x - mx, y - my)
        if r < MOUND_R:
            z += MOUND_H * (1.0 - sstep(0.6, MOUND_R, r))
    if d > 0.0:
        for px, py, r0, r1, zz in PADS:
            r = math.hypot(x - px, y - py)
            if r < r1:
                z += (zz - z) * (1.0 - sstep(r0, r1, r))
        for gx, gy in FAR_GREENS:
            r = math.hypot(x - gx, y - gy)
            if r < 24.0:
                z += (FAR_GREEN_Z[(gx, gy)] - z) * (1.0 - sstep(11.0, 24.0, r))
    s = STREAM.dist(x, y, reach=6.0)
    if s < 4.6 and z > BED:
        z += (BED - z) * (1.0 - sstep(1.5, 4.6, s))
    if d > 0.0:
        for px, py, pr in PONDS:
            r = math.hypot(x - px, y - py)
            if r < pr * 1.3:
                z += (-1.4 - z) * (1.0 - sstep(pr * 0.82, pr * 1.3, r))
    else:
        for poly in BUNKER_POLYS:
            sd = poly.sd(x, y, reach=0.5)
            if sd < 0.0:
                z -= BUNKER_D * sstep(0.0, BUNKER_LIP, -sd)
    return z

FAR_GREEN_Z = {}

def _far_green_heights():
    """Each far green lies level at the height the land has there without it."""
    saved = list(FAR_GREENS)
    del FAR_GREENS[:]
    zs = {g: height(g[0], g[1]) + 0.4 for g in saved}
    FAR_GREENS.extend(saved)
    FAR_GREEN_Z.update(zs)

_far_green_heights()

# ---------------------------------------------------------------- obstacles: each a collider prism and a footprint for the checks

FOOT = []
COLB = None

def solid(poly, z0, z1):
    poly = ccw([tuple(p[:2]) for p in poly])
    prism(COLB, poly, z0, z1, STONE[0], top=STONE[0])
    FOOT.append(Poly(poly))
    return poly

def sides():
    """(side, the half turn's matrix, the team's colours): red's half as planned, blue's turned half round."""
    return [(1, Matrix.Identity(4), TEAM[1]), (-1, Matrix.Rotation(PI, 4, "Z"), TEAM[-1])]

def turned(M, x, y, z=0.0, rot=0.0):
    """A part's own frame at a planned spot, in a half."""
    return M @ place(x, y, z, rot)

def world(M, x, y):
    v = M @ Vector((x, y, 0.0))
    return v.x, v.y

def lit(nrm, cols):
    d = Vector(nrm).normalized().dot(LIGHT)
    return cols[0] if d < 0.1 else cols[2] if d > 0.6 else cols[1]

# ---------------------------------------------------------------- the ground

STRIPE_W = 5.0
_SA = math.radians(62.0)
STRIPE_N = (-math.sin(_SA), math.cos(_SA))
STRIPE_T = (math.cos(_SA), math.sin(_SA))

def stripe(x, y):
    return int(math.floor((x * STRIPE_N[0] + y * STRIPE_N[1]) / STRIPE_W + 0.5)) & 1

def stripe_lines():
    out = []
    bx, by = A_ + 3.0, B_ + 2.0
    for k in range(-20, 20):
        s = (k + 0.5) * STRIPE_W
        px, py = STRIPE_N[0] * s, STRIPE_N[1] * s
        t0, t1 = -200.0, 200.0
        for p, dq, lim in ((px, STRIPE_T[0], bx), (py, STRIPE_T[1], by)):
            if abs(dq) < 1e-9:
                continue
            a, b = (-lim - p) / dq, (lim - p) / dq
            t0, t1 = max(t0, min(a, b)), min(t1, max(a, b))
        if t1 - t0 > 2.0:
            out.append([(px + STRIPE_T[0] * t0, py + STRIPE_T[1] * t0), (px + STRIPE_T[0] * t1, py + STRIPE_T[1] * t1)])
    return out

CHECK = 2.25

def green_lines():
    out = []
    for gx, gy in GREENS:
        for k in range(-4, 4):
            u = (k + 0.5) * CHECK
            h = math.sqrt(GREEN_R ** 2 - u * u) - 0.05
            out.append([(gx + u, gy - h), (gx + u, gy + h)])
            out.append([(gx - h, gy + u), (gx + h, gy + u)])
    return out

def build_land(root):
    regions = [Region(FAIRWAY, lambda x, y, r: (FAIR_L if stripe(x, y) else FAIR_D)[r < 0.5])]
    for k, (x, y, rad, sx, sy, rot) in enumerate(OTHER_FAIRWAYS):
        regions.append(Region(blob_poly(x, y, rad, random.Random(70 + k), n=22, sx=sx, sy=sy, rot=rot, rough=0.14), lambda x, y, r: FAIR_L[r < 0.5]))
    regions.append(Region(LOOP_OUT, lambda x, y, r: None if LOOP_IN.inside(x, y) else PATH[r < 0.4]))
    for px, py, pr in PONDS:
        regions.append(Region(circle(28, pr * 1.16, px, py), lambda x, y, r: SAND[int(r * 2.999)]))
    regions.append(Region(band(PATH_PTS, 1.9), lambda x, y, r: PATH[r < 0.4]))
    regions.append(Region(band(STREAM_PTS, 4.3), lambda x, y, r: BANK[r < 0.5]))
    regions.append(Region(band(STREAM_PTS, 3.2), lambda x, y, r: BEDC[int(r * 2.999)]))
    for side, (gx, gy) in zip((1, -1), GREENS):
        regions.append(Region(circle(44, RING_R, gx, gy), TEAM[side]["a"]))
        regions.append(Region(circle(44, FRINGE_R, gx, gy), FRINGE))
        regions.append(Region(circle(40, GREEN_R, gx, gy),
                              lambda x, y, r, gx=gx, gy=gy: GREEN_B if (int(math.floor((x - gx) / CHECK + 0.5)) + int(math.floor((y - gy) / CHECK + 0.5))) & 1 else GREEN_A))
    for poly in BUNKER_POLYS:
        regions.append(Region(poly, lambda x, y, r, poly=poly: SAND_DK if poly.dist(x, y) < 0.55 else SAND[int(r * 2.999)]))
    hw = BRIDGE_W / 2
    regions.append(Region([(-9.0, -hw), (-4.0, -hw), (-4.0, hw), (-9.0, hw)], None, drawn=False))
    regions.append(Region([(-4.0, -hw), (4.0, -hw), (4.0, hw), (-4.0, hw)], None))
    regions.append(Region([(4.0, -hw), (9.0, -hw), (9.0, hw), (4.0, hw)], None, drawn=False))
    lines = stripe_lines() + green_lines() + [LOOP_IN.pts + LOOP_IN.pts[:1]]
    for poly in BUNKER_POLYS:
        inner = offset_closed(poly.pts, -0.55)
        lines.append(inner + inner[:1])

    def colour_in(x, y, r, n):
        return ROUGH[int(r * 2.999)]

    def colour_out(x, y, r, n):
        return OUT_ROUGH[int(r * 2.999)]

    def colour_far(c, n, i, j):
        r = h2(i, j, 5)
        d = OUTLINE.dist(c.x, c.y)
        if d > 120.0 and (fbm(c.x / 90.0, c.y / 90.0, 31) > -0.1 or d > 300.0):
            return FOREST[int(r * 3.999)]
        return OUT_ROUGH[int(r * 2.999)]

    objs, count, tris = build_ground(root, N_, height, OUTLINE, regions, lines, RECT, GRID, colour_in, colour_out)
    far, n_far = build_far(root, N_, height, RECT, GRID, (FAR, FAR), colour_far, near=150.0)
    count["far"] = n_far
    return objs + [far], count

def build_water(root):
    """The burn and the ponds: one level sheet each, deep in the middle and pale in the shallows; the shader's flow and colours by water_data."""
    mb = MB()
    offs = (3.45, 1.9, -1.9, -3.45)
    rows = [offset_open(STREAM_PTS, o) for o in offs]
    def wet(p):
        return any(math.hypot(p[0] - px, p[1] - py) < pr * 0.96 for px, py, pr in PONDS)
    for i in range(len(STREAM_PTS) - 1):
        if wet(STREAM_PTS[i]) and wet(STREAM_PTS[i + 1]):
            continue
        for k in range(3):
            a0, a1, b0, b1 = rows[k][i], rows[k][i + 1], rows[k + 1][i], rows[k + 1][i + 1]
            mb.face([(a0[0], a0[1], WATER), (b0[0], b0[1], WATER), (b1[0], b1[1], WATER), (a1[0], a1[1], WATER)], WATER_DEEP if k == 1 else WATER_PALE, hint=UP)
    for px, py, pr in PONDS:
        z = WATER - 0.04
        inner, outer = circle(24, pr * 0.78, px, py), circle(24, pr * 1.1, px, py)
        for i in range(24):
            j = (i + 1) % 24
            mb.face([(px, py, z), (inner[i][0], inner[i][1], z), (inner[j][0], inner[j][1], z)], WATER_DEEP, hint=UP)
            mb.face([(inner[i][0], inner[i][1], z), (outer[i][0], outer[i][1], z), (outer[j][0], outer[j][1], z), (inner[j][0], inner[j][1], z)], WATER_PALE, hint=UP)
    # the burn runs from the clubhouse's pond to the other; the ponds lie still
    def flows(x, y):
        return min(sstep(pr * 0.9, pr * 0.9 + 8.0, math.hypot(x - px, y - py)) for px, py, pr in PONDS)
    return [water_data(mb.build("DECO_%s_gloss_water" % N_, parent=root), STREAM_PTS, flow=flows)]

# ---------------------------------------------------------------- the hedge round the field: kerb, clipped hedge, stone piers with ball tops, bunting, the teams' banners

def out_normal(i):
    a, b = OUT_PTS[i - 1], OUT_PTS[(i + 1) % OUT_N]
    l = math.hypot(b[0] - a[0], b[1] - a[1])
    return (b[1] - a[1]) / l, -(b[0] - a[0]) / l

def side_of(x):
    return 1 if x > 15.0 else -1 if x < -15.0 else 0

def build_hedge(root):
    mb = MB()
    rnd = random.Random(11)
    prof = [(-0.14, -0.5), (-0.14, 0.3), (0.1, 0.3), (0.1, 2.0), (0.42, 2.35), (1.3, 2.35), (1.62, 2.0), (1.62, 0.3), (1.86, 0.3), (1.86, -0.5)]
    wall = [(-0.14, -1.2), (-0.14, 1.75), (0.0, 1.95), (1.72, 1.95), (1.86, 1.75), (1.86, -1.2)]
    stony = [STREAM.dist(x, y, reach=9.0) < 5.2 for x, y in OUT_PTS]
    cache = {}

    def ring(i, as_wall):
        if (i, as_wall) not in cache:
            x, y = OUT_PTS[i]
            nx, ny = out_normal(i)
            z0 = 0.0 if as_wall else min(height(x, y), height(x + nx * 1.7, y + ny * 1.7))
            cache[(i, as_wall)] = [(x + nx * o, y + ny * o, z0 + h) for o, h in (wall if as_wall else prof)]
        return cache[(i, as_wall)]

    kinds = [stony[i] or stony[(i + 1) % OUT_N] for i in range(OUT_N)]
    for i in range(OUT_N):
        j = (i + 1) % OUT_N
        a, b = ring(i, kinds[i]), ring(j, kinds[i])
        along = (OUT_PTS[j][0] - OUT_PTS[i][0], OUT_PTS[j][1] - OUT_PTS[i][1], 0.0)
        if kinds[i] != kinds[i - 1]:
            # where hedge meets the culvert's wall: both ends closed
            mb.face(a, STONE[0] if kinds[i] else HEDGE[0], hint=(-along[0], -along[1], 0.0))
            mb.face(ring(i, kinds[i - 1]), STONE[0] if kinds[i - 1] else HEDGE[0], hint=along)
        mid = Vector(((a[0][0] + a[-1][0]) / 2, (a[0][1] + a[-1][1]) / 2, a[0][2] + 1.0))
        tone = HEDGE[(i // 3 + int(rnd.random() * 1.3)) % 3]
        for k in range(len(a) - 1):
            if kinds[i]:
                col = STONE[(i + k) % 2] if k != 2 else STONE_LT
            elif k in (0, 1, 7, 8):
                col = STONE[(i // 2) % 2]
            elif k == 4:
                col = HEDGE_TOP[(i // 2) % 2]
            elif k in (3, 5):
                col = "4A8442"
            else:
                col = tone
            mb.face([a[k], b[k], b[k + 1], a[k + 1]], col, away=mid)
    # the culverts: an iron grate where the burn runs under the wall
    for i in range(OUT_N):
        x, y = OUT_PTS[i]
        if STREAM.dist(x, y, reach=3.0) < 0.9 and STREAM.dist(*OUT_PTS[i - 1], reach=3.0) >= 0.9:
            nx, ny = out_normal(i)
            ang = math.degrees(math.atan2(ny, nx)) - 90.0
            Xf = X(mb, place(x - nx * 0.17, y - ny * 0.17, 0.0, ang))
            for k in range(-3, 4):
                box(Xf, k * 0.45 + 0.75 - 0.05, k * 0.45 + 0.75 + 0.05, -0.05, 0.05, -0.7, 0.75, IRON)
            box(Xf, -0.75, 2.25, -0.06, 0.06, 0.75, 0.95, STONE_LT)
    # piers, bunting between them, the teams' banners behind their greens
    piers = [i for i in range(0, OUT_N, 10) if not kinds[i] and not kinds[i - 1]]
    tops = {}
    banners = []
    for i in piers:
        x, y = OUT_PTS[i]
        nx, ny = out_normal(i)
        cx, cy = x + nx * 0.86, y + ny * 0.86
        z0 = height(x, y)
        Xf = X(mb, place(cx, cy, z0, math.degrees(math.atan2(ny, nx))))
        box(Xf, -0.62, 0.62, -0.62, 0.62, -0.5, 2.7, STONE[2], top=STONE_LT)
        box(Xf, -0.74, 0.74, -0.74, 0.74, 2.7, 2.88, STONE_LT)
        ball(Xf, (0.0, 0.0, 3.3), 0.44, [WHITE2, WHITE, WHITE], n=8, m=5)
        tops[i] = Vector((cx, cy, z0 + 2.92))
        if abs(y) < 31.0 and abs(x) > 40.0:
            banners.append((cx, cy, z0 + 2.88, side_of(x), math.atan2(ny, nx)))
    for a, b in zip(piers, piers[1:] + piers[:1]):
        if (b - a) % OUT_N != 10:
            continue
        pa, pb = tops[a], tops[b]
        side = side_of((pa.x + pb.x) / 2)
        cols = [TEAM[side]["a"], WHITE] if side else [YEL, WHITE]
        n = 12
        pts = [pa.lerp(pb, k / n) - Vector((0, 0, 0.55 * math.sin(PI * k / n))) for k in range(n + 1)]
        tube(mb, pts, 0.025, 3, IRON, caps=(False, False))
        for k in range(n):
            p, q = pts[k], pts[k + 1]
            m = (p + q) / 2
            mb.face([p, q, (m.x, m.y, m.z - 0.62)], cols[k % 2], hint=(-(q.y - p.y), q.x - p.x, 0))
            mb.face([p, q, (m.x, m.y, m.z - 0.62)], cols[k % 2], hint=((q.y - p.y), -(q.x - p.x), 0))
    objs = [mb.build("DECO_%s_hedge" % N_, parent=root)]
    for k, (cx, cy, z, side, ang) in enumerate(banners):
        t = TEAM[side]
        bm_ = MB()
        box(bm_, -0.07, 0.07, -0.07, 0.07, 0.0, 6.4, WHITE)
        ball(bm_, (0.0, 0.0, 6.5), 0.16, [YEL, YEL, YEL], n=6, m=4)
        # the cloth hangs along the local x, its tail cut in a swallow's fork
        for s, col in ((1, t["a"]), (-1, t["a"])):
            bm_.face([(0.07, 0.01 * s, 6.25), (1.25, 0.01 * s, 6.25), (1.25, 0.01 * s, 2.8), (0.66, 0.01 * s, 3.3), (0.07, 0.01 * s, 2.8)], col, hint=(0, s, 0))
            bm_.face([(0.07, 0.02 * s, 5.5), (1.25, 0.02 * s, 5.5), (1.25, 0.02 * s, 5.05), (0.07, 0.02 * s, 5.05)], WHITE, hint=(0, s, 0))
        ob = bm_.build("DECO_%s_banner_%02d" % (N_, k), loc=(cx, cy, z), parent=root)
        ob.rotation_euler = (0, 0, ang + PI / 2)
        objs.append(ob)
    return objs, len(piers), len(banners)

# ---------------------------------------------------------------- the stone bridge over the burn

def deck_z(x):
    return BRIDGE_H * math.cos(PI * x / BRIDGE_L) ** 2 if abs(x) < BRIDGE_L / 2 else 0.0

def arch_z(x):
    return WATER - 0.1 + 1.2 * math.sqrt(max(0.0, 1.0 - (x / 3.1) ** 2)) if abs(x) < 3.1 else None

def build_bridge(root):
    hw = BRIDGE_W / 2
    n = 24
    xs = [-BRIDGE_L / 2 + BRIDGE_L * i / n for i in range(n + 1)]
    xs = sorted(set(xs + [-3.1, 3.1, -2.2, 2.2, -1.1, 1.1]))
    top = [deck_z(x) if abs(x) < BRIDGE_L / 2 - 1e-6 else -0.08 for x in xs]
    mb, col_ = MB(), MB()
    for i in range(len(xs) - 1):
        x0, x1, z0, z1 = xs[i], xs[i + 1], top[i], top[i + 1]
        xm = (x0 + x1) / 2
        deck = PATH[0]
        mb.face([(x0, -hw, z0), (x1, -hw, z1), (x1, hw, z1), (x0, hw, z0)], deck, hint=UP)
        col_.face([(x0, -hw, z0), (x1, -hw, z1), (x1, hw, z1), (x0, hw, z0)], deck, hint=UP)
        a0, a1 = arch_z(x0), arch_z(x1)
        low0 = a0 if a0 is not None and a1 is not None else -1.1
        low1 = a1 if a0 is not None and a1 is not None else -1.1
        for s in (-1, 1):
            # the side, the parapet over it (0.5 thick, 0.6 over the deck), its coping
            y, yi = s * hw, s * (hw - 0.5)
            stone = STONE[0] if abs(xm) > 3.9 else STONE_LT
            mb.face([(x0, y, low0), (x1, y, low1), (x1, y, z1 + 0.6), (x0, y, z0 + 0.6)], stone, hint=(0, s, 0))
            mb.face([(x0, yi, z0), (x1, yi, z1), (x1, yi, z1 + 0.6), (x0, yi, z0 + 0.6)], STONE[1], hint=(0, -s, 0))
            mb.face([(x0, y, z0 + 0.6), (x1, y, z1 + 0.6), (x1, yi, z1 + 0.6), (x0, yi, z0 + 0.6)], STONE_LT, hint=UP)
            col_.face([(x0, y, -1.1), (x1, y, -1.1), (x1, y, z1 + 0.6), (x0, y, z0 + 0.6)], stone, hint=(0, s, 0))
            col_.face([(x0, yi, z0), (x1, yi, z1), (x1, yi, z1 + 0.6), (x0, yi, z0 + 0.6)], stone, hint=(0, -s, 0))
            col_.face([(x0, y, z0 + 0.6), (x1, y, z1 + 0.6), (x1, yi, z1 + 0.6), (x0, yi, z0 + 0.6)], stone, hint=UP)
        if a0 is not None and a1 is not None:
            mb.face([(x0, -hw, a0), (x1, -hw, a1), (x1, hw, a1), (x0, hw, a0)], STONE_DK, hint=DOWN)
    for s in (-1, 1):
        for e in (-1, 1):
            # the parapets' ends, and a pier with a ball at each corner
            x, y, yi = e * BRIDGE_L / 2, s * hw, s * (hw - 0.5)
            mb.face([(x, y, -0.5), (x, yi, -0.5), (x, yi, 0.6), (x, y, 0.6)], STONE[0], hint=(e, 0, 0))
            col_.face([(x, y, -0.5), (x, yi, -0.5), (x, yi, 0.6), (x, y, 0.6)], STONE[0], hint=(e, 0, 0))
            px, py = e * (BRIDGE_L / 2 + 0.1), s * (hw - 0.05)
            box(mb, px - 0.45, px + 0.45, py - 0.45, py + 0.45, -0.5, 1.25, STONE[2], top=STONE_LT)
            ball(mb, (px, py, 1.6), 0.36, [WHITE2, WHITE, WHITE], n=8, m=5)
            solid(rect_poly(px, py, 0.9, 0.9), -0.5, 1.9)
    FOOT.append(Poly([(-BRIDGE_L / 2, hw - 0.5), (BRIDGE_L / 2, hw - 0.5), (BRIDGE_L / 2, hw), (-BRIDGE_L / 2, hw)]))
    FOOT.append(Poly([(-BRIDGE_L / 2, -hw), (BRIDGE_L / 2, -hw), (BRIDGE_L / 2, -hw + 0.5), (-BRIDGE_L / 2, -hw + 0.5)]))
    return [mb.build("DECO_%s_bridge" % N_, parent=root), col_.build("COL_%s_bridge" % N_, parent=root)]

# ---------------------------------------------------------------- cover on the field: topiary hedges, the halfway huts, oaks with a bench round them, parked carts

def hip_roof(mb, x0, x1, y0, y1, z0, h, cols):
    """A hipped roof over a rectangle, the ridge along its longer side; cols (shade, mid, lit)."""
    w, d = x1 - x0, y1 - y0
    if w >= d:
        r0, r1 = (x0 + d / 2, (y0 + y1) / 2, z0 + h), (x1 - d / 2, (y0 + y1) / 2, z0 + h)
        faces = [[(x0, y0, z0), (x1, y0, z0), r1, r0], [(x1, y1, z0), (x0, y1, z0), r0, r1], [(x0, y1, z0), (x0, y0, z0), r0], [(x1, y0, z0), (x1, y1, z0), r1]]
    else:
        r0, r1 = ((x0 + x1) / 2, y0 + w / 2, z0 + h), ((x0 + x1) / 2, y1 - w / 2, z0 + h)
        faces = [[(x0, y1, z0), (x0, y0, z0), r0, r1], [(x1, y0, z0), (x1, y1, z0), r1, r0], [(x0, y0, z0), (x1, y0, z0), r0], [(x1, y1, z0), (x0, y1, z0), r1]]
    c = ((x0 + x1) / 2, (y0 + y1) / 2, z0)
    for k, f in enumerate(faces):
        mb.face(f, cols[(k + 1) % len(cols)], away=c)
    mb.face([(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)], cols[0], hint=DOWN)

def parasol(mb, x, y, z, r, h, col_a, col_b, table=True):
    box(mb, x - 0.04, x + 0.04, y - 0.04, y + 0.04, z, z + h + 0.25, WHITE)
    rim = [(x + r * math.cos(2 * PI * i / 8), y + r * math.sin(2 * PI * i / 8), z + h - r * 0.28) for i in range(8)]
    for i in range(8):
        mb.face([rim[i], rim[(i + 1) % 8], (x, y, z + h + 0.12)], col_a if i % 2 else col_b, hint=UP)
        mb.face([rim[i], rim[(i + 1) % 8], (x, y, z + h + 0.1)], col_a if i % 2 else col_b, hint=DOWN)
    if table:
        cylinder(mb, x, y, 0.62, z + 0.7, z + 0.78, 8, WHITE, top=WHITE, bottom=WHITE2)
        cylinder(mb, x, y, 0.09, z, z + 0.7, 5, IRON)

def wheel(mb, cx, cy, cz, r, w, n=8):
    a = [(cx - w / 2, cy + r * math.cos(2 * PI * i / n), cz + r * math.sin(2 * PI * i / n)) for i in range(n)]
    b = [(cx + w / 2, p[1], p[2]) for p in a]
    for i in range(n):
        j = (i + 1) % n
        mb.face([a[i], a[j], b[j], b[i]], RUBBER, away=(cx, cy, cz))
    mb.face(a, WHITE2, hint=(-1, 0, 0))
    mb.face(b, WHITE2, hint=(1, 0, 0))

def golf_cart(mb, canopy, body=WHITE):
    """A golf cart about its own middle on the ground, nose down -y."""
    for sx in (-0.62, 0.62):
        for sy in (-0.85, 0.85):
            wheel(mb, sx, sy, 0.27, 0.27, 0.2)
    box(mb, -0.6, 0.6, -1.25, 1.25, 0.26, 0.5, body)
    box(mb, -0.58, 0.58, -1.25, -0.7, 0.5, 0.86, body, top=WHITE2)
    box(mb, -0.56, 0.56, -0.25, 0.3, 0.5, 0.72, CREAM_DK)
    box(mb, -0.56, 0.56, 0.3, 0.42, 0.5, 1.2, CREAM_DK)
    box(mb, -0.58, 0.58, 0.42, 1.25, 0.5, 0.74, body)
    for sx, col in ((-0.26, WOOD), (0.26, AWN_GREEN)):
        box(mb, sx - 0.17, sx + 0.17, 0.78, 1.12, 0.74, 1.5, col)
        for k in range(3):
            box(mb, sx - 0.12 + k * 0.1, sx - 0.09 + k * 0.1, 0.9 + 0.05 * k, 0.93 + 0.05 * k, 1.5, 1.74 + 0.04 * k, IRON)
    for sx in (-0.56, 0.56):
        for sy in (-0.72, 0.45):
            box(mb, sx - 0.025, sx + 0.025, sy - 0.025, sy + 0.025, 0.5, 1.86, IRON)
    box(mb, -0.66, 0.66, -0.95, 0.75, 1.86, 1.95, canopy, top=canopy)
    box(mb, -0.25, -0.2, -0.72, -0.5, 0.86, 1.1, IRON)

def cover_hedge(mb, M, x, y, rot, t):
    Xf = X(mb, turned(M, x, y, height(x, y), rot))
    hl, hw_ = 4.1, 0.78
    box(Xf, -hl - 0.1, hl + 0.1, -hw_ - 0.14, hw_ + 0.14, -0.5, 0.3, STONE[1], top=STONE_LT)
    box(Xf, -hl, hl, -hw_, hw_, 0.3, 1.9, HEDGE[0])
    # the clipped top, bevelled
    for (y0, y1, z0, z1, col) in ((-hw_, -hw_ + 0.3, 1.9, 2.2, "4A8442"), (hw_ - 0.3, hw_, 2.2, 1.9, "4A8442")):
        Xf.face([(-hl, y0, z0), (hl, y0, z0), (hl, y1, z1), (-hl, y1, z1)], col, hint=(0, y0 + y1, 1))
    Xf.face([(-hl, -hw_ + 0.3, 2.2), (hl, -hw_ + 0.3, 2.2), (hl, hw_ - 0.3, 2.2), (-hl, hw_ - 0.3, 2.2)], HEDGE_TOP[0], hint=UP)
    rnd = random.Random(int(x * 7 + y * 13))
    for e in (-1, 1):
        box(Xf, e * (hl + 1.1) - 0.95, e * (hl + 1.1) + 0.95, -0.95, 0.95, -0.5, 0.42, STONE[1], top=STONE_LT)
        blob(Xf, (e * (hl + 1.1), 0.0, 1.62), 1.24, 1.24, 1.24, (HEDGE[0], "4A8442", HEDGE_TOP[1]), rnd, n=8, m=5, rough=0.04)
    cx, cy = world(M, x, y)
    solid(rect_poly(cx, cy, 2 * hl + 4.2, 2.3, rot + (180.0 if M[0][0] < 0 else 0.0)), -0.5, 3.2)

def cover_hut(mb, M, x, y, rot, t):
    """The halfway hut: a timber kiosk, its counter under a striped awning in the half's colour, a parasol and a table by it."""
    Xf = X(mb, turned(M, x, y, height(x, y), rot))
    w, d, hgt = 2.7, 2.1, 2.9
    box(Xf, -w - 0.15, w + 0.15, -d - 0.15, d + 0.15, -0.5, 0.22, STONE[1], top=STONE_LT)
    box(Xf, -w, w, -d, d, 0.22, hgt, CREAM)
    for sx in (-w, w):
        for sy in (-d, d):
            box(Xf, sx - 0.12, sx + 0.12, sy - 0.12, sy + 0.12, 0.22, hgt, WOOD_DK)
    box(Xf, -w - 0.02, w + 0.02, -d - 0.02, d + 0.02, hgt - 0.22, hgt, WOOD_DK)
    # the counter's opening on the front (-y), its shelf, the shutters to its sides
    box(Xf, -1.9, 1.9, -d - 0.05, -d + 0.02, 1.15, 2.35, GLASS)
    box(Xf, -2.1, 2.1, -d - 0.5, -d + 0.02, 1.02, 1.14, WOOD_LT, top=WOOD_LT)
    box(Xf, -0.5, 0.5, d - 0.02, d + 0.05, 0.22, 2.2, WOOD)
    hip_roof(Xf, -w - 0.55, w + 0.55, -d - 0.55, d + 0.55, hgt, 1.7, (ROOF_DK, ROOF, ROOF_LT, ROOF))
    ball(Xf, (0.0, 0.0, hgt + 1.95), 0.3, [WHITE2, WHITE, WHITE], n=8, m=5)
    # the awning: stripes in the half's colour and white, on two posts
    n = 8
    for k in range(n):
        x0, x1 = -2.6 + 5.2 * k / n, -2.6 + 5.2 * (k + 1) / n
        col = t["a"] if k % 2 == 0 else WHITE
        Xf.face([(x0, -d - 0.02, 2.75), (x1, -d - 0.02, 2.75), (x1, -d - 1.9, 2.2), (x0, -d - 1.9, 2.2)], col, hint=UP)
        Xf.face([(x0, -d - 0.02, 2.73), (x1, -d - 0.02, 2.73), (x1, -d - 1.9, 2.18), (x0, -d - 1.9, 2.18)], col, hint=DOWN)
        Xf.face([(x0, -d - 1.9, 2.2), (x1, -d - 1.9, 2.2), (x1, -d - 1.9, 1.95), ((x0 + x1) / 2, -d - 1.9, 1.86), (x0, -d - 1.9, 1.95)], col, hint=(0, -1, 0))
    for sx in (-2.5, 2.5):
        box(Xf, sx - 0.05, sx + 0.05, -d - 1.85, -d - 1.75, 0.0, 2.2, WHITE)
    for sx in (-w - 0.75, w + 0.75):
        box(Xf, sx - 0.45, sx + 0.45, -d - 0.6, -d + 0.3, -0.3, 0.55, WOOD, top=WOOD_DK)
        bush(Xf, sx, -d - 0.15, 0.5, 0.62, random.Random(int(sx * 10)), LEAF[1])
    parasol(Xf, w + 2.4, 0.4, 0.0, 1.5, 2.35, t["a"], WHITE)
    cx, cy = world(M, x, y)
    turn = rot + (180.0 if M[0][0] < 0 else 0.0)
    solid(rect_poly(cx, cy, 2 * w + 2.4, 2 * d + 1.2, turn), -0.5, 5.0)
    ca, sa = math.cos(math.radians(turn)), math.sin(math.radians(turn))
    solid(rect_poly(cx + ca * 0.0 - sa * (-d - 1.3), cy + sa * 0.0 + ca * (-d - 1.3), 5.4, 1.5, turn), -0.5, 3.0)
    solid(circle(8, 1.0, cx + ca * (w + 2.4) - sa * 0.4, cy + sa * (w + 2.4) + ca * 0.4), -0.5, 2.6)

def cover_oak(mb, M, x, y, rot, t):
    """A big oak, a bench round its trunk."""
    Xf = X(mb, turned(M, x, y, height(x, y), rot))
    rnd = random.Random(int(abs(x) * 3 + abs(y) * 5))
    trunk(Xf, 0.0, 0.0, -0.5, 4.6, 0.85, 0.55, BARK, n=7)
    for a, l in ((0.5, 3.4), (2.6, 3.0), (4.4, 3.2)):
        tube(Xf, [(0.0, 0.0, 3.6), (math.cos(a) * l * 0.5, math.sin(a) * l * 0.5, 5.6), (math.cos(a) * l, math.sin(a) * l, 7.0)], 0.2, 5, BARK, rs=[0.36, 0.26, 0.14])
    cols = LEAF[1]
    blob(Xf, (0.0, 0.0, 8.6), 4.6, 4.6, 3.3, cols, rnd, n=9, m=5, rough=0.14)
    for a, l in ((0.5, 3.6), (2.6, 3.3), (4.4, 3.5), (1.5, 2.4), (5.5, 2.8)):
        q = rnd.uniform(2.3, 3.0)
        blob(Xf, (math.cos(a) * l, math.sin(a) * l, rnd.uniform(6.6, 8.0)), q, q, q * 0.78, cols, rnd, n=7, m=4)
    lathe(Xf, [(1.25, 0.46), (1.95, 0.46), (1.95, 0.56), (1.25, 0.56)], 10, [WOOD_LT, WOOD, WOOD_LT])
    lathe(Xf, [(1.2, 0.56), (1.3, 1.05)], 10, [WOOD])
    for k in range(5):
        a = 2 * PI * k / 5 + 0.3
        box(Xf, 1.6 * math.cos(a) - 0.09, 1.6 * math.cos(a) + 0.09, 1.6 * math.sin(a) - 0.09, 1.6 * math.sin(a) + 0.09, -0.3, 0.46, WOOD_DK)
    cx, cy = world(M, x, y)
    solid(circle(10, 2.0, cx, cy), -0.5, 3.4)

def cover_cart(mb, M, x, y, rot, t):
    Xf = X(mb, turned(M, x, y, height(x, y), rot))
    golf_cart(Xf, t["a"])
    cx, cy = world(M, x, y)
    solid(rect_poly(cx, cy, 1.5, 2.7, rot + (180.0 if M[0][0] < 0 else 0.0)), -0.5, 2.1)

def cover_bed(mb, M, x, y, rot, t):
    """A round flower bed in a stone kerb, a clipped cone of box at its middle."""
    Xf = X(mb, turned(M, x, y, height(x, y), rot))
    rnd = random.Random(int(abs(x) * 11 + abs(y) * 3))
    lathe(Xf, [(2.5, -0.5), (2.5, 0.42), (2.15, 0.42), (2.15, 0.3)], 12, [STONE[0], STONE_LT, STONE[1]])
    cylinder(Xf, 0.0, 0.0, 2.15, 0.2, 0.32, 12, "5E4A36", top="5E4A36")
    lathe(Xf, [(1.15, 0.3), (1.0, 1.2), (0.55, 2.6), (0.05, 3.7)], 8, [HEDGE[0], "4A8442", HEDGE_TOP[1]])
    ball(Xf, (0.0, 0.0, 3.85), 0.3, [HEDGE[0], "4A8442", HEDGE_TOP[1]], n=6, m=4)
    for k in range(46):
        a, q = rnd.uniform(0, 2 * PI), rnd.uniform(1.3, 2.0)
        col = t["a"] if k % 3 else FLOWERS[k % 2]
        tuft(Xf, math.cos(a) * q, math.sin(a) * q, 0.3, 0.17, 0.34, "3F7A3A", rnd)
        tuft(Xf, math.cos(a) * q, math.sin(a) * q, 0.56, 0.14, 0.22, col, rnd, n=4)
    cx, cy = world(M, x, y)
    solid(circle(12, 2.5, cx, cy), -0.5, 3.0)

def cover_mower(mb, M, x, y, rot, t):
    """The greenkeeper's ride-on mower, left on the grass."""
    Xf = X(mb, turned(M, x, y, height(x, y), rot))
    for sx in (-0.72, 0.72):
        wheel(Xf, sx, 0.75, 0.42, 0.42, 0.3)
        wheel(Xf, sx * 0.9, -0.95, 0.27, 0.27, 0.22)
    box(Xf, -0.6, 0.6, -1.45, 0.2, 0.3, 0.95, t["a"], top=t["c"])
    box(Xf, -0.66, 0.66, 0.2, 1.3, 0.3, 0.7, t["b"])
    box(Xf, -0.36, 0.36, 0.35, 0.95, 0.7, 0.86, IRON)
    box(Xf, -0.36, 0.36, 0.95, 1.08, 0.7, 1.45, IRON)
    box(Xf, -0.04, 0.04, -0.1, 0.0, 0.95, 1.3, IRON)
    box(Xf, -0.22, 0.22, -0.16, -0.08, 1.24, 1.32, IRON)
    box(Xf, -1.05, 1.05, -2.25, -1.45, 0.08, 0.42, YEL, top="D9AD33")
    box(Xf, -0.5, 0.5, -1.5, -1.38, 0.5, 0.86, WHITE2)
    cx, cy = world(M, x, y)
    turn = rot + (180.0 if M[0][0] < 0 else 0.0)
    ca, sa = math.cos(math.radians(turn)), math.sin(math.radians(turn))
    solid(rect_poly(cx + sa * 0.45, cy - ca * 0.45, 2.2, 3.7, turn), -0.5, 1.6)

def build_cover(root):
    mb = MB()
    fn = dict(hedge=cover_hedge, hut=cover_hut, oak=cover_oak, cart=cover_cart, bed=cover_bed, mower=cover_mower)
    for side, M, t in sides():
        for kind, x, y, rot in COVER:
            fn[kind](mb, M, x, y, rot, t)
    return [mb.build("DECO_%s_cover" % N_, parent=root)]

# ---------------------------------------------------------------- small things on the field: the holes, rakes, flowers along the hedge, reeds along the burn

def build_small(root):
    mb = MB()
    rnd = random.Random(5)
    for side, (gx, gy) in zip((1, -1), GREENS):
        z = height(gx, gy)
        cylinder(mb, gx, gy, 0.34, z - 0.3, z + 0.012, 8, IRON, top=IRON)
        # tee markers in the team's colour beside each start
        for k, deg in enumerate(SPAWN_AT):
            for off in (-2.2, 2.2):
                sx, sy = at_green(deg + math.degrees(off / SPAWN_R), SPAWN_R - 2.6, (gx * side, gy * side))
                sx, sy = sx * side, sy * side
                ball(mb, (sx, sy, height(sx, sy) + 0.13), 0.17, [TEAM[side]["b"], TEAM[side]["a"], TEAM[side]["a"]], n=6, m=4)
    for k, poly in enumerate(BUNKER_POLYS):
        # a rake left in each bunker
        b = poly.bb
        cx, cy = (b[0] + b[2]) / 2, (b[1] + b[3]) / 2
        a = rnd.uniform(0, PI)
        z = height(cx, cy) + 0.05
        p0, p1 = (cx - math.cos(a) * 0.9, cy - math.sin(a) * 0.9, z), (cx + math.cos(a) * 0.9, cy + math.sin(a) * 0.9, z)
        beam(mb, p0, p1, 0.05, WOOD_LT)
        beam(mb, (p1[0] - math.sin(a) * 0.3, p1[1] + math.cos(a) * 0.3, z), (p1[0] + math.sin(a) * 0.3, p1[1] - math.cos(a) * 0.3, z), 0.06, IRON)
    # flowers at the hedge's foot: the half's colour, white and yellow between
    for i in range(0, OUT_N, 4):
        x, y = OUT_PTS[i]
        if STREAM.dist(x, y, reach=9.0) < 7.5:
            continue
        nx, ny = out_normal(i)
        side = side_of(x)
        for k in range(11):
            a, q = rnd.uniform(0, 2 * PI), rnd.uniform(0, 1) ** 0.5
            fx, fy = x - nx * 1.3 + math.cos(a) * q * 2.2 * ny - 0.0, y - ny * 1.3 - math.cos(a) * q * 2.2 * nx
            fx, fy = fx - nx * math.sin(a) * q * 0.75, fy - ny * math.sin(a) * q * 0.75
            col = (TEAM[side]["a"] if side else YEL) if k % 3 else FLOWERS[k % 2]
            fz = height(fx, fy)
            tuft(mb, fx, fy, fz, 0.16, 0.34, "3F7A3A", rnd)
            tuft(mb, fx, fy, fz + 0.26, 0.13, 0.2, col, rnd, n=4)
    # reeds where the burn's banks meet the water
    for (x, y, dx, dy) in path_points(STREAM_PTS, 1.7):
        for s in (-1, 1):
            if rnd.random() < 0.55 or (abs(x) < 6.0 and abs(y) < 9.0):
                continue
            o = rnd.uniform(3.05, 3.7)
            rx, ry = x - dy * o * s, y + dx * o * s
            if OUTLINE.dist(rx, ry) < 2.2 or min(math.hypot(rx - px, ry - py) - pr for px, py, pr in PONDS) < 3.0:
                continue
            for k in range(rnd.choice((2, 3, 4))):
                qx, qy = rx + rnd.uniform(-0.35, 0.35), ry + rnd.uniform(-0.35, 0.35)
                tuft(mb, qx, qy, height(qx, qy), 0.07, rnd.uniform(0.6, 1.15), rnd.choice(("6B9E5C", "4F7A44", "8A8A4A")), rnd)
    return [mb.build("DECO_%s_small" % N_, parent=root)]

# ---------------------------------------------------------------- round the field: the clubhouse, the giant ball, the grandstands, the far greens, the carts' loop

def build_clubhouse(root):
    mb = MB()
    cx, cy = CLUB
    z = height(cx, cy)
    Xf = X(mb, place(cx, cy, z, 0.0))
    # the terrace before it (toward -y), its low wall, steps down
    box(Xf, -19.0, 19.0, -13.0, -5.0, -1.5, 0.3, STONE_LT, top=PATH[0])
    for x0, x1 in ((-19.0, -3.0), (3.0, 19.0)):
        box(Xf, x0, x1, -13.0, -12.6, 0.3, 0.95, STONE[0], top=STONE_LT)
    for sx in (-19.0, 18.6):
        box(Xf, sx, sx + 0.4, -13.0, -5.0, 0.3, 0.95, STONE[0], top=STONE_LT)
    for k in range(3):
        box(Xf, -3.0, 3.0, -13.0 - 0.5 * (k + 1), -13.0 - 0.5 * k, -1.5, 0.3 - 0.2 * (k + 1), STONE[1], top=STONE_LT)
    for sx in (-19.0, -3.2, 3.2, 19.0):
        ball(Xf, (sx + (0.2 if sx < 0 else -0.2) * (abs(sx) > 4), -12.8, 1.3), 0.36, [WHITE2, WHITE, WHITE], n=8, m=5)
    # the hall, its wings
    def block(x0, x1, y0, y1, hgt, roof_h, cols):
        box(Xf, x0, x1, y0, y1, -1.5, 0.9, STONE[0])
        box(Xf, x0, x1, y0, y1, 0.9, hgt, CREAM)
        box(Xf, x0 - 0.06, x1 + 0.06, y0 - 0.06, y1 + 0.06, hgt - 0.3, hgt, WHITE)
        hip_roof(Xf, x0 - 0.8, x1 + 0.8, y0 - 0.8, y1 + 0.8, hgt, roof_h, cols)
    roofs = (ROOF_DK, ROOF, ROOF_LT, ROOF)
    block(-12.0, 12.0, -5.0, 5.0, 5.6, 3.8, roofs)
    block(-20.0, -12.0, -3.5, 4.5, 4.4, 3.0, roofs)
    block(12.0, 20.0, -3.5, 4.5, 4.4, 3.0, roofs)
    # windows and doors on the front: dark glass in white frames
    def window(x, y, w, z0, z1):
        box(Xf, x - w / 2 - 0.12, x + w / 2 + 0.12, y - 0.06, y, z0 - 0.12, z1 + 0.12, WHITE)
        box(Xf, x - w / 2, x + w / 2, y - 0.1, y, z0, z1, GLASS)
        box(Xf, x - 0.04, x + 0.04, y - 0.13, y, z0, z1, WHITE)
    for x in (-9.6, -6.4, 6.4, 9.6):
        window(x, -5.0, 1.5, 1.6, 4.4)
    for x in (-17.6, -14.4, 14.4, 17.6):
        window(x, -3.5, 1.3, 1.5, 3.4)
    # the veranda: white posts, a green awning
    for k in range(9):
        x = -12.0 + 3.0 * k
        if abs(x) < 2.9:
            continue
        box(Xf, x - 0.1, x + 0.1, -8.1, -7.9, 0.3, 3.5, WHITE)
    for k in range(16):
        x0, x1 = -12.4 + 24.8 * k / 16, -12.4 + 24.8 * (k + 1) / 16
        if x0 > -3.0 and x1 < 3.0:
            continue
        col = AWN_GREEN if k % 2 else WHITE
        Xf.face([(x0, -5.0, 4.5), (x1, -5.0, 4.5), (x1, -8.3, 3.5), (x0, -8.3, 3.5)], col, hint=UP)
        Xf.face([(x0, -5.0, 4.48), (x1, -5.0, 4.48), (x1, -8.3, 3.48), (x0, -8.3, 3.48)], col, hint=DOWN)
    # the clock tower at the middle of the front: a white face, two hands, a pyramid roof, a ball on top
    box(Xf, -2.6, 2.6, -6.6, -1.6, -1.5, 11.4, CREAM)
    box(Xf, -2.75, 2.75, -6.75, -1.45, 11.1, 11.4, WHITE)
    box(Xf, -2.68, 2.68, -6.68, -1.52, 0.9, 1.1, WHITE)
    box(Xf, -1.0, 1.0, -6.7, -6.6, 0.3, 3.3, WOOD_DK)
    box(Xf, -1.15, 1.15, -6.66, -6.6, 3.3, 3.5, WHITE)
    for (fx, fy, ang) in ((0.0, -6.6, -90.0), (-2.6, -4.1, 180.0), (2.6, -4.1, 0.0)):
        Xc = X(mb, place(cx, cy, z, 0.0) @ place(fx, fy, 8.9, ang) @ Matrix.Rotation(PI / 2, 4, "Y"))
        cylinder(Xc, 0.0, 0.0, 1.35, 0.0, 0.1, 12, WHITE, top=WHITE)
        cylinder(Xc, 0.0, 0.0, 1.5, 0.0, 0.05, 12, IRON, top=IRON)
        box(Xc, -0.06, 0.06, -0.06, 0.95, 0.1, 0.14, IRON)
        box(Xc, -0.06, 0.7, -0.06, 0.06, 0.1, 0.14, IRON)
    lathe(Xf, [(3.9, 11.4), (0.25, 15.2)], 4, [ROOF, ROOF_LT, ROOF_DK, ROOF], cx=0.0, cy=-4.1, a0=PI / 4)
    ball(Xf, (0.0, -4.1, 15.5), 0.5, [WHITE2, WHITE, WHITE], n=8, m=5)
    # a chimney on the hall, parasols on the terrace
    box(Xf, 6.6, 7.8, 0.6, 1.8, 7.0, 10.4, STONE[1], top=STONE_DK)
    smoke = mk("MK_SMOKE_club", (cx + 7.2, cy + 1.2, z + 10.6), parent=root)
    for k, sx in enumerate((-15.0, -9.5, 9.5, 15.0)):
        col = (TEAM[1]["a"], AWN_GREEN, AWN_GREEN, TEAM[-1]["a"])[k]
        parasol(Xf, sx, -9.6, 0.3, 1.7, 2.5, col, WHITE)
    # flag masts at the terrace's corners
    objs = [mb.build("DECO_%s_clubhouse" % N_, parent=root)]
    for k, sx in enumerate((-18.2, 18.2)):
        fm = MB()
        box(fm, -0.07, 0.07, -0.07, 0.07, 0.0, 9.0, WHITE)
        ball(fm, (0.0, 0.0, 9.1), 0.16, [YEL, YEL, YEL], n=6, m=4)
        col = AWN_GREEN if k == 0 else YEL
        for s in (1, -1):
            fm.face([(0.07, 0.01 * s, 8.9), (2.6, 0.01 * s, 8.5), (2.6, 0.01 * s, 7.3), (0.07, 0.01 * s, 7.1)], col, hint=(0, s, 0))
            fm.face([(0.07, 0.02 * s, 8.3), (2.6, 0.02 * s, 8.05), (2.6, 0.02 * s, 7.75), (0.07, 0.02 * s, 7.7)], WHITE, hint=(0, s, 0))
        ob = fm.build("DECO_%s_banner_club%d" % (N_, k), loc=(cx + sx, cy - 12.0, z + 0.3), parent=root)
        ob.rotation_euler = (0, 0, 0.4)
        objs.append(ob)
    return objs

def build_ball(root):
    """The giant golf ball on its tee: the ball turns slowly (its own object, pivot at its middle)."""
    bx, by = BALL
    z = height(bx, by)
    mb = MB()
    lathe(mb, [(2.6, z - 1.0), (2.6, z + 0.25), (1.7, z + 0.5), (0.75, z + 1.6), (0.7, z + 4.2), (1.5, z + 5.6), (2.3, z + 6.0), (2.3, z + 6.25)], 12,
          [STONE[0], STONE_LT, TEAM[1]["b"], TEAM[1]["a"], TEAM[1]["a"], TEAM[1]["c"], WHITE], cx=bx, cy=by, cap1=TEAM[1]["b"])
    objs = [mb.build("DECO_%s_tee" % N_, parent=root)]
    sb = MB()
    R = 5.2
    n, m = 14, 9
    prof = [(max(R * math.sin(PI * k / m), 0.05), -R * math.cos(PI * k / m)) for k in range(m + 1)]
    rings = [[(r * math.cos(2 * PI * (i + 0.5 * (k % 2)) / n), r * math.sin(2 * PI * (i + 0.5 * (k % 2)) / n), zz) for i in range(n)] for k, (r, zz) in enumerate(prof)]
    for k in range(m):
        for i in range(n):
            j = (i + 1) % n
            q = [rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]]
            sb.face(q, WHITE if (i + k) % 2 else WHITE2, away=(0, 0, 0))
    ob = sb.build("DECO_%s_spin_ball" % N_, loc=(bx, by, z + 6.1 + R), parent=root)
    objs.append(ob)
    return objs

def build_stands(root):
    """A grandstand behind each green: tiers of seats in the team's colour under a striped awning, a crowd on them."""
    mb = MB()
    rnd = random.Random(31)
    for side, (sx, sy) in zip((1, -1), STANDS):
        t = TEAM[side]
        z = height(sx - side * 6.0, sy) - 0.1
        # local: seats face -y, rows climb toward +y; red's stand looks down -x
        Xf = X(mb, place(sx, sy, z, -90.0 * side))
        hw = 13.0
        for k in range(6):
            y0, z1 = -5.0 + 1.5 * k, 0.5 + 0.62 * k
            box(Xf, -hw, hw, y0, y0 + 1.5, -1.5, z1, STONE[1] if k % 2 else STONE[0], top=STONE_LT)
            box(Xf, -hw + 0.3, hw - 0.3, y0 + 0.75, y0 + 1.3, z1, z1 + 0.34, t["a"] if k % 2 == 0 else WHITE, top=t["c"] if k % 2 == 0 else WHITE2)
            for q in range(int(hw * 2 / 0.75)):
                if rnd.random() < 0.42:
                    continue
                px = -hw + 0.6 + q * 0.75 + rnd.uniform(-0.1, 0.1)
                col = rnd.choice(CROWD) if rnd.random() < 0.45 else t["a"]
                box(Xf, px - 0.2, px + 0.2, y0 + 0.86, y0 + 1.16, z1 + 0.34, z1 + 0.9, col)
                box(Xf, px - 0.13, px + 0.13, y0 + 0.88, y0 + 1.14, z1 + 0.9, z1 + 1.16, rnd.choice(("F6C9A8", "C66A3D", "9A5A3C", "F0B8C0")))
        box(Xf, -hw - 0.3, hw + 0.3, 4.0, 4.4, -1.5, 7.2, CREAM, top=WHITE)
        for sxx in (-hw - 0.3, hw):
            box(Xf, sxx, sxx + 0.3, -5.0, 4.0, -1.5, 1.0, STONE[0])
        for px in (-hw + 0.2, -hw / 3, hw / 3, hw - 0.2):
            box(Xf, px - 0.1, px + 0.1, -4.6, -4.4, 0.0, 6.0, WHITE)
        n = 13
        for k in range(n):
            x0, x1 = -hw - 0.6 + (2 * hw + 1.2) * k / n, -hw - 0.6 + (2 * hw + 1.2) * (k + 1) / n
            col = t["a"] if k % 2 == 0 else WHITE
            Xf.face([(x0, 4.4, 7.3), (x1, 4.4, 7.3), (x1, -5.4, 6.0), (x0, -5.4, 6.0)], col, hint=UP)
            Xf.face([(x0, 4.4, 7.27), (x1, 4.4, 7.27), (x1, -5.4, 5.97), (x0, -5.4, 5.97)], col, hint=DOWN)
            Xf.face([(x0, -5.4, 6.0), (x1, -5.4, 6.0), (x1, -5.4, 5.6), ((x0 + x1) / 2, -5.4, 5.45), (x0, -5.4, 5.6)], col, hint=(0, -1, 0))
    return [mb.build("DECO_%s_stands" % N_, parent=root)]

def pin_flag(mb, x, y, z, col, a=0.0, h=2.6):
    box(mb, x - 0.03, x + 0.03, y - 0.03, y + 0.03, z, z + h, WHITE)
    ca, sa = math.cos(a), math.sin(a)
    for s in (1, -1):
        mb.face([(x, y, z + h), (x + ca * 0.95, y + sa * 0.95, z + h - 0.28), (x, y, z + h - 0.56)], col, hint=(-sa * s, ca * s, 0))

def build_course(root):
    """The far greens and their bunkers, the ponds' fountains' stones, plank bridges on the carts' loop, sprinklers, a row of parked carts by the clubhouse."""
    mb = MB()
    rnd = random.Random(8)
    marks = []
    for k, (gx, gy) in enumerate(FAR_GREENS):
        z = FAR_GREEN_Z[(gx, gy)]
        lathe(mb, [(9.6, z - 0.5), (9.6, z + 0.06), (8.2, z + 0.12), (0.05, z + 0.14)], 16, [FRINGE, FRINGE, GREEN_B], cx=gx, cy=gy)
        pin_flag(mb, gx + 1.5, gy - 1.0, z + 0.12, (YEL, TEAM[1]["a"], WHITE, TEAM[-1]["a"])[k], a=k * 1.3, h=3.0)
        for a in (0.8 + k, 3.6 + k):
            p = blob_poly(gx + math.cos(a) * 14.0, gy + math.sin(a) * 14.0, 3.4, rnd, n=12, sx=1.5, sy=0.9, rot=a + PI / 2)
            zz = max(height(q[0], q[1]) for q in p) + 0.1
            mb.face([(q[0], q[1], zz) for q in p], SAND[0], hint=UP)
            prism(mb, p, zz - 1.6, zz, SAND_DK)
    for k, (px, py, pr) in enumerate(PONDS):
        marks.append(mk("MK_FOUNTAIN_%d" % k, (px, py, WATER), parent=root))
        cylinder(mb, px, py, 0.7, -1.4, WATER + 0.25, 8, STONE[0], top=STONE_DK)
        for q in range(9):
            a = rnd.uniform(0, 2 * PI)
            rock(mb, px + math.cos(a) * pr * 1.12, py + math.sin(a) * pr * 1.12, WATER + 0.05, rnd.uniform(0.6, 1.3), rnd, (STONE_DK, STONE[1], STONE[0]))
    # plank bridges where the loop crosses the burn
    for (x, y, dx, dy) in path_points(LOOP_PTS, 1.0, closed=True):
        if STREAM.dist(x, y, reach=7.0) < 5.4:
            Xf = X(mb, place(x, y, 0.16, math.degrees(math.atan2(dy, dx))))
            box(Xf, -0.5, 0.5, -1.7, 1.7, -0.14, 0.0, WOOD_LT if int(x * 3 + y) % 2 else WOOD, top=WOOD_LT)
            if int(abs(x * 2 + y * 2)) % 3 == 0:
                for s in (-1.6, 1.6):
                    box(Xf, -0.08, 0.08, s - 0.08, s + 0.08, -1.0, 0.9, WOOD_DK)
    for k, (sx, sy) in enumerate(((-84.0, 62.0), (86.0, -60.0), (60.0, 66.0), (-58.0, -64.0))):
        z = height(sx, sy)
        cylinder(mb, sx, sy, 0.12, z - 0.2, z + 0.35, 6, IRON, top=YEL)
        marks.append(mk("MK_SPRINKLER_%d" % k, (sx, sy, z + 0.4), parent=root))
    # carts waiting by the clubhouse
    for k in range(5):
        x, y = CLUB[0] - 26.0 - 2.4 * k, CLUB[1] - 9.0 - 0.5 * k
        golf_cart(X(mb, place(x, y, height(x, y), 12.0)), (TEAM[1]["a"], WHITE, AWN_GREEN, WHITE, TEAM[-1]["a"])[k])
    return [mb.build("DECO_%s_course" % N_, parent=root)], marks

def build_movers(root):
    """Things that move, each its own object about its own pivot: carts riding the loop, birds, far balloons."""
    objs = []
    marks = []
    for k, (x, y) in enumerate(resample(offset_closed(OUTLINE.pts, 12.5), 7.5)):
        marks.append(mk("MK_LOOP_%03d" % k, (x, y, max(height(x, y), 0.16) + 0.02), parent=root))
    for k in range(4):
        mb = MB()
        golf_cart(mb, (TEAM[1]["a"], WHITE, TEAM[-1]["a"], AWN_GREEN)[k])
        x, y = LOOP_PTS[k * len(LOOP_PTS) // 4]
        objs.append(mb.build("DECO_%s_cart_%d" % (N_, k), loc=(x, y, height(x, y) + 0.02), parent=root))
    for k in range(6):
        mb = MB()
        # a bird about its own middle, head down -y: two wings and a body
        for s in (-1, 1):
            mb.face([(0.0, -0.25, 0.0), (s * 0.95, 0.05, 0.16), (s * 0.5, 0.28, 0.05), (0.0, 0.2, 0.0)], WHITE if k % 2 else WHITE2, hint=UP)
            mb.face([(0.0, -0.25, -0.01), (s * 0.95, 0.05, 0.15), (s * 0.5, 0.28, 0.04), (0.0, 0.2, -0.01)], WHITE2, hint=DOWN)
        mb.face([(0.0, -0.5, 0.0), (0.08, 0.3, 0.02), (-0.08, 0.3, 0.02)], IRON, hint=UP)
        objs.append(mb.build("DECO_%s_bird_%d" % (N_, k), loc=(20.0 * k - 50.0, 30.0 * (k % 2) - 10.0, 24.0 + 2.0 * k), parent=root))
    cols = [(TEAM[1]["a"], WHITE), (YEL, "F2801A"), (TEAM[-1]["a"], WHITE), ("4AA58E", WHITE)]
    for k in range(4):
        mb = MB()
        a, b = cols[k]
        R = 9.0
        prof = [(1.6, -9.5), (4.6, -5.5), (8.0, -1.0), (R, 3.0), (7.6, 7.2), (4.2, 9.6), (0.2, 10.4)]
        n = 12
        rings = [[(r * math.cos(2 * PI * i / n), r * math.sin(2 * PI * i / n), zz) for i in range(n)] for r, zz in prof]
        for q in range(len(rings) - 1):
            for i in range(n):
                j = (i + 1) % n
                mb.face([rings[q][i], rings[q][j], rings[q + 1][j], rings[q + 1][i]], a if (i + (q // 2 if k % 2 else 0)) % 2 else b, away=(0, 0, 0))
        box(mb, -1.0, 1.0, -1.0, 1.0, -14.2, -12.6, WOOD, top=WOOD_DK)
        for sx in (-0.9, 0.9):
            for sy in (-0.9, 0.9):
                beam(mb, (sx, sy, -12.6), (sx * 1.5, sy * 1.5, -9.4), 0.07, IRON)
        ang = 0.9 + k * 1.7
        objs.append(mb.build("DECO_%s_balloon_%d" % (N_, k), loc=(math.cos(ang) * 300.0, math.sin(ang) * 300.0, 95.0 + 18.0 * k), parent=root))
    return objs, marks

# ---------------------------------------------------------------- the course's trees

def tree_room(x, y, room=0.0):
    d = OUTLINE.sd(x, y)
    if d < 3.6 + room or abs(d - 12.5) < 3.2 + room:
        return False
    if STREAM.dist(x, y, reach=12.0) < 6.5 + room:
        return False
    if any(math.hypot(x - px, y - py) < pr * 1.3 + 2.5 + room for px, py, pr in PONDS):
        return False
    if abs(x - CLUB[0]) < 26.0 + room and CLUB[1] - 40.0 < y < CLUB[1] + 10.0 + room:
        return False
    if math.hypot(x - BALL[0], y - BALL[1]) < 13.0 + room:
        return False
    if any(abs(x - sx) < 13.0 + room and abs(y - sy) < 18.0 + room for sx, sy in STANDS):
        return False
    if any(math.hypot(x - gx, y - gy) < 19.0 + room for gx, gy in FAR_GREENS):
        return False
    return True

def build_trees(root):
    rnd = random.Random(17)
    near, far = MB(), MB()
    n_near = n_far = 0
    spots = []
    def free(x, y, gap):
        return all((x - sx) ** 2 + (y - sy) ** 2 > gap * gap for sx, sy in spots)
    # poplars in a row behind the hedge
    row = resample(offset_closed(OUTLINE.pts, 6.4), 8.6)
    for k, (x, y) in enumerate(row):
        # in groups along the north side only: the sun is in the south, and a row there would shade the field
        if y < 18.0 or k % 8 > 4 or not tree_room(x, y, -1.0):
            continue
        poplar(near, x, y, height(x, y), rnd.uniform(9.5, 12.5), rnd, POPLAR, BARK_DK)
        spots.append((x, y))
        n_near += 1
    tries = 0
    while n_near < 150 and tries < 6000:
        tries += 1
        a, d = rnd.uniform(0, 2 * PI), rnd.uniform(16.0, 95.0)
        r = outline_r(a) + d
        x, y = r * math.cos(a), r * math.sin(a)
        if not tree_room(x, y, 1.0) or not free(x, y, 6.5):
            continue
        # woods in clumps, the fairways between them left open
        if fbm(x / 30.0, y / 30.0, 44) < -0.02 and d > 22.0:
            continue
        z = height(x, y)
        kind = rnd.random()
        if kind < 0.68:
            tree_round(near, x, y, z, rnd.uniform(7.0, 12.5), rnd, LEAF[rnd.randrange(4)], BARK)
        elif kind < 0.85:
            poplar(near, x, y, z, rnd.uniform(10.0, 14.0), rnd, POPLAR, BARK_DK)
        else:
            pine(near, x, y, z, rnd.uniform(8.0, 13.0), rnd, PINE, BARK_DK)
        spots.append((x, y))
        n_near += 1
    tries = 0
    while n_far < 230 and tries < 9000:
        tries += 1
        a, d = rnd.uniform(0, 2 * PI), rnd.uniform(95.0, 520.0) ** 1.0
        r = outline_r(a) + d
        x, y = r * math.cos(a), r * math.sin(a)
        if not tree_room(x, y, 2.0) or not free(x, y, 9.0):
            continue
        if fbm(x / 90.0, y / 90.0, 31) < -0.2 and d < 300.0:
            continue
        z = height(x, y)
        s = 1.0 + d / 260.0
        if rnd.random() < 0.7:
            tree_round(far, x, y, z, rnd.uniform(9.0, 14.0) * s, rnd, LEAF[rnd.randrange(4)], BARK)
        else:
            pine(far, x, y, z, rnd.uniform(10.0, 15.0) * s, rnd, PINE, BARK_DK)
        spots.append((x, y))
        n_far += 1
    # bushes at the woods' feet and along the loop
    for k in range(120):
        a, d = rnd.uniform(0, 2 * PI), rnd.uniform(4.0, 60.0)
        r = outline_r(a) + d
        x, y = r * math.cos(a), r * math.sin(a)
        if tree_room(x, y, -1.5):
            bush(near, x, y, height(x, y), rnd.uniform(0.7, 1.5), rnd, LEAF[rnd.randrange(4)])
    return [near.build("DECO_%s_trees" % N_, parent=root), far.build("DECO_%s_trees_far" % N_, parent=root)], n_near, n_far

# ---------------------------------------------------------------- loose things (BRK_: a body each, knocked about by the cars)

def build_loose(root):
    objs = []
    n = dict(stake=0, bench=0, sign=0, sandbag=0, bucket=0, flagpin=0, bin=0)
    def put(kind, mb, x, y, turn=0.0):
        n[kind] += 1
        ob = mb.build("BRK_%s_%02d" % (kind, n[kind]), loc=(x, y, height(x, y) + 0.03), parent=root)
        ob.rotation_euler = (0, 0, math.radians(turn))
        objs.append(ob)
    # hazard stakes along the burn: the bank on red's side red, blue's side blue
    k = 0
    for (x, y, dx, dy) in path_points(STREAM_PTS, 11.0):
        for s in (-1, 1):
            px, py = x - dy * 5.3 * s, y + dx * 5.3 * s
            if OUTLINE.sd(px, py) > -3.0 or (abs(px) < 12.5 and abs(py) < 6.0) or any(f.sd(px, py, reach=2.0) < 1.5 for f in FOOT):
                continue
            if slope_deg(height, px, py, e=1.3) > 5.0:
                continue        # a stake stands on level ground only: on a hump's side it would tip by itself
            east = (px - x) > 0
            t = TEAM[1 if east else -1]
            mb = MB()
            box(mb, -0.05, 0.05, -0.05, 0.05, 0.0, 0.7, WHITE)
            box(mb, -0.055, 0.055, -0.055, 0.055, 0.7, 0.95, t["a"])
            put("stake", mb, px, py)
    for side, M, t in sides():
        for (x, y, turn) in BENCHES:
            wx, wy = world(M, x, y)
            mb = MB()
            box(mb, -0.95, 0.95, -0.24, 0.24, 0.42, 0.5, WOOD_LT, top=WOOD_LT)
            box(mb, -0.95, 0.95, 0.2, 0.27, 0.5, 0.95, WOOD_LT)
            for sx in (-0.8, 0.8):
                box(mb, sx - 0.05, sx + 0.05, -0.2, 0.26, 0.0, 0.42, IRON)
            put("bench", mb, wx, wy, turn + (180.0 if side < 0 else 0.0))
        for (x, y, turn) in SIGNS:
            wx, wy = world(M, x, y)
            mb = MB()
            box(mb, -0.05, 0.05, -0.05, 0.05, 0.0, 1.35, WOOD_DK)
            # a blank arrow board: it points the way home, to the half's green
            for sgn in (1, -1):
                mb.face([(-0.55, 0.06 * sgn, 0.95), (0.3, 0.06 * sgn, 0.95), (0.6, 0.06 * sgn, 1.15), (0.3, 0.06 * sgn, 1.35), (-0.55, 0.06 * sgn, 1.35)], t["a"], hint=(0, sgn, 0))
            put("sign", mb, wx, wy, turn + (180.0 if side < 0 else 0.0))
        for (x, y, turn) in SANDBAGS:
            wx, wy = world(M, x, y)
            mb = MB()
            for k, (ox, zz) in enumerate(((-0.42, 0.0), (0.42, 0.0), (0.0, 0.3))):
                box(mb, ox - 0.4, ox + 0.4, -0.26, 0.26, zz, zz + 0.3, SAND[k % 2], top=SAND[1])
            put("sandbag", mb, wx, wy, turn + (180.0 if side < 0 else 0.0))
        for (x, y, turn) in BUCKETS:
            wx, wy = world(M, x, y)
            mb = MB()
            lathe(mb, [(0.26, 0.0), (0.34, 0.46)], 8, [t["a"]], cap0=t["b"])
            cylinder(mb, 0.0, 0.0, 0.32, 0.4, 0.44, 8, WHITE, top=WHITE)
            for k in range(5):
                a = 2 * PI * k / 5
                ball(mb, (0.16 * math.cos(a), 0.16 * math.sin(a), 0.5), 0.1, [WHITE2, WHITE, WHITE], n=5, m=3)
            ball(mb, (0.0, 0.0, 0.62), 0.1, [WHITE2, WHITE, WHITE], n=5, m=3)
            put("bucket", mb, wx, wy, turn)
        for (x, y) in PRACTICE:
            wx, wy = world(M, x, y)
            mb = MB()
            box(mb, -0.03, 0.03, -0.03, 0.03, 0.0, 1.5, WHITE)
            cylinder(mb, 0.0, 0.0, 0.16, 0.0, 0.05, 6, IRON, top=IRON)
            for sgn in (1, -1):
                mb.face([(0.03, 0.005 * sgn, 1.5), (0.55, 0.005 * sgn, 1.34), (0.03, 0.005 * sgn, 1.18)], t["a"], hint=(0, sgn, 0))
            put("flagpin", mb, wx, wy, 40.0 * (x % 3))
        for (x, y) in BINS:
            wx, wy = world(M, x, y)
            mb = MB()
            lathe(mb, [(0.24, 0.0), (0.3, 0.8)], 8, [AWN_GREEN], cap0=IRON)
            cylinder(mb, 0.0, 0.0, 0.32, 0.8, 0.88, 8, IRON, top=IRON)
            put("bin", mb, wx, wy)
    # none on a green, at a start, in the burn's water or inside something solid
    starts = [(at_green(d, SPAWN_R)[0] * sd, at_green(d, SPAWN_R)[1] * sd) for sd in (1, -1) for d in SPAWN_AT]
    for ob in objs:
        x, y = ob.location.x, ob.location.y
        assert OUTLINE.sd(x, y) < -1.5, ob.name + " at the hedge"
        assert min(math.hypot(x - gx, y - gy) for gx, gy in GREENS) > RING_R + 1.0, ob.name + " on a green"
        assert min(math.hypot(x - sx, y - sy) for sx, sy in starts) > 3.5, ob.name + " at a start"
        assert all(f.sd(x, y, reach=2.0) > 0.4 for f in FOOT), ob.name + " inside something solid"
        assert STREAM.dist(x, y, reach=6.0) > 3.6, ob.name + " in the burn"
        assert ob.name.split("_")[1] in ("bench", "sandbag") or slope_deg(height, x, y, e=1.3) < 7.0, ob.name + " on a slope: %.1f" % slope_deg(height, x, y, e=1.3)
    return objs, n

# ---------------------------------------------------------------- markers, checks, export

def build_markers(root):
    out = {}
    for side, team in ((1, "RED"), (-1, "BLUE")):
        gx, gy = BASE_RED[0] * side, BASE_RED[1] * side
        marker("MK_BASE_%s" % team, gx, gy, height(gx, gy), root, dx=-side, dy=0.0)
        spawns = []
        for k, deg in enumerate(SPAWN_AT):
            x, y = at_green(deg, SPAWN_R)
            x, y = x * side, y * side
            dx, dy = math.cos(math.radians(deg)) * side, math.sin(math.radians(deg)) * side
            marker("MK_SPAWN_%s_%d" % (team, k + 1), x, y, height(x, y), root, dx=dx, dy=dy)
            spawns.append((x, y))
        out[team] = spawns
    return out

def checks(spawns):
    """The plan's own checks: slopes, the starts' room, every start and both bases joined over open ground."""
    cell = 2.0
    def blocked(x, y, room):
        return OUTLINE.sd(x, y) > -room or any(f.sd(x, y, reach=room + 0.5) < room for f in FOOT)
    open_cells = set()
    steep = worst = n = 0
    nx, ny = int(A_ * 2 / cell) + 4, int(B_ * 2 / cell) + 4
    for j in range(-ny // 2, ny // 2 + 1):
        for i in range(-nx // 2, nx // 2 + 1):
            x, y = i * cell, j * cell
            if blocked(x, y, 1.3):
                continue
            n += 1
            s = slope_deg(height, x, y)
            worst = max(worst, s)
            if s > 21.0:
                steep += 1
            else:
                open_cells.add((i, j))
    def cell_of(p):
        return (int(round(p[0] / cell)), int(round(p[1] / cell)))
    seen = flood(open_cells, cell_of(GREENS[0]))
    room = {}
    for team, pts in spawns.items():
        for k, (x, y) in enumerate(pts):
            d = min([-OUTLINE.sd(x, y)] + [f.sd(x, y, reach=12.0) for f in FOOT] + [STREAM.dist(x, y, reach=12.0) - 3.2])
            room["%s_%d" % (team, k + 1)] = round(d, 2)
            assert cell_of((x, y)) in seen, "start %s %d is cut off" % (team, k + 1)
    assert cell_of(GREENS[1]) in seen, "the bases are not joined"
    apart = min(math.hypot(a[0] - b[0], a[1] - b[1]) for pts in spawns.values() for i, a in enumerate(pts) for b in pts[i + 1:])
    assert min(room.values()) > 4.0, "a start is crowded: %s" % room
    assert apart >= 6.0, "starts %.1f m apart" % apart
    return dict(cells=n, steep_cells=steep, worst_slope=round(worst, 1), reachable=len(seen), open=len(open_cells), cut_off=len(open_cells) - len(seen),
                spawn_room=room, spawns_apart=round(apart, 2))

def main():
    global COLB
    L.new_scene()
    root = mk("ARENA_%s" % N_, (0, 0, 0), display="PLAIN_AXES", size=3.0)
    mk("MK_ARENA_CENTER", (0, 0, 0), parent=root)
    COLB = MB()
    objs = []
    land, count = build_land(root)
    objs += land
    objs += build_water(root)
    objs.append(build_containment(root, N_, OUTLINE.pts, RECT, col=ROUGH[0]))
    o, n_piers, n_banners = build_hedge(root)
    objs += o
    objs += build_bridge(root)
    objs += build_cover(root)
    objs += build_small(root)
    objs += build_clubhouse(root)
    objs += build_ball(root)
    objs += build_stands(root)
    o, marks = build_course(root)
    objs += o
    o, loop = build_movers(root)
    objs += o
    o, n_near, n_far = build_trees(root)
    objs += o
    o, loose = build_loose(root)
    objs += o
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
    rep.update(fbx=OUT_FBX, tris_total=total, per_object=per, ground=count, piers=n_piers, banners=n_banners, loose=loose, trees=n_near, trees_far=n_far,
               field=dict(x=[round(min(xs), 1), round(max(xs), 1)], y=[round(min(ys), 1), round(max(ys), 1)], area=round(OUTLINE.area())),
               bases=dict(red=[BASE_RED[0], BASE_RED[1], round(height(*BASE_RED), 2)], blue=[-BASE_RED[0], -BASE_RED[1], round(height(-BASE_RED[0], -BASE_RED[1]), 2)]),
               sun=dict(elevation=math.degrees(SUN_EL), azimuth=math.degrees(SUN_AZ)),
               objects=[x.name for x in objs], markers=[o.name for o in bpy.data.objects if o.name.startswith("MK_")])
    json.dump(rep, open(OUT_REPORT, "w"), indent=1)
    print("TRIS", total, "GROUND", count, "TREES", n_near, n_far, "PIERS", n_piers, "BANNERS", n_banners)
    print("CHECKS", {k: v for k, v in rep.items() if k in ("cells", "steep_cells", "worst_slope", "reachable", "open", "cut_off", "spawn_room", "spawns_apart")})
    print("REPORT", OUT_REPORT)

main()
