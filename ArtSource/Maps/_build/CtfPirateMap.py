# Korsan Koyu (CAPTURE THE FLAG): a pirate cove at golden hour, the modelled scene of CaptureTheFlagMode's Map_Ctf_Pirate
# whole-scene model CtfPirateMap.fbx, root ARENA_CtfPirateMap at the field's centre; Blender (x, y, z) is Unity (-x, z, -y): red's half (Unity -X) is Blender +x
# play floor: an organic 140 x 76 m cove walled by its own cliffs, open to the sea over a reef in the south; a shallow lagoon (hub deep) between
#   a beach at each end, the island of the skull rock in the middle (a tunnel through its jaws, treasure inside) and a sand bar on each long side,
#   each bar joined to both beaches by a plank bridge; the two bases are beached ships at the ends, the flag on the main deck, two gangplanks up to it
# everything a car can touch is mirrored in x (red and blue get the same field); the scenery beyond the rim is free
# prefixes (PrototypeBuilder.SetupPrefixedObjects + PrototypeBuilder.CtfPirate.cs): SOLID_ seen and solid (ground, hulls, decks, planks), COL_ collider only,
#   DECO_ look only, WATER_ the sea's sheet (vertex red: nearness to a shore, blue: share of the swell), BRK_ loose props, MK_ markers;
#   name parts: _glow_ emissive, _gloss_ gold, _terrain no shadow, _ground / _terrain the sand and _cliff / _rock the bare rock (CarParty/Map Ground),
#   _sway_ things rocking on their foot or on the water, _wave_ pennants, _gull_ birds
# usage: blender -b --factory-startup -t 4 --python ArtSource/Maps/_build/CtfPirateMap.py
import sys, os, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from CtfMarsPirateKit import *

N_ = "CtfPirateMap"
OUT_FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas", N_ + ".fbx")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", N_ + ".blend")
OUT_REPORT = os.path.join(BASE, "ArtSource", "Maps", "_build", N_ + "_report.json")

HX, HY = 70.0, 38.0                # half the field
BED, WATER_Z = -0.5, -0.08         # the lagoon's bed and its surface
DECK_Z = 4.5                       # the ships' main decks: more than the mode's 3 m of capture height over the sand beside the hull
SHIP_X, DECK_Y = 61.5, 12.5        # the ships' middles, half the main deck's length
FORE_Z, AFT_Z, BULWARK = DECK_Z + 1.8, DECK_Z + 2.6, 1.1
PLANK_X0, PLANK_X1, PLANK_Y, PLANK_HW, PLANK_Z0 = 37.0, SHIP_X - 7.0, 7.5, 3.5, -0.12
BR_Y, BR_HW = 27.5, 2.9
BR_TOP = [(12.5, -0.1), (17.0, 1.0), (24.5, 0.84), (32.0, 1.0), (36.5, -0.1)]      # a bridge's deck along x
TUN_HW, TUN_H, SKULL_X = 4.2, 5.9, 12.0                                           # the tunnel through the skull, the faces' |x|
SUN_EL, SUN_AZ = math.radians(21.0), math.radians(-13.0)                           # the light travels toward +y, a little -x (PrototypeBuilder.CtfPirate.cs: 21, 167)

SAND = ["E6D3A8", "E2CFA3", "EBDDBE", "D9C79E"]
SAND_WET, BED_COL = ["D9C79E", "C8B88C"], ["C8B88C", "B5A784"]
ROCKS = ["8C7F6B", "8D8478", "7D746A", "B5AD98", "6F6A5C", "B5A784"]
ROCK_DK = ["575246", "5B5146", "6F6A5C"]
GRASS = ["6EAD4D", "579940", "78B35E", "4F8F45"]
JUNGLE = ["38853D", "3F7A3A", "4F8F45", "266B33"]
BONE = ["EAE6DC", "D8D1BE", "F0ECE0", "D9D9D3"]
BONE_DK = ["B5AD98", "C8B88C", "8C7F6B"]
SOCKET = "1F1D1C"
WOOD = ["735233", "6B4A2E", "7A5A3C", "5E4A38"]
WOOD_DK, WOOD_XDK, WOOD_LT = "4B3524", "382B20", "C48D55"
DECK = ["B07A45", "C48D55", "9A5A3C"]
STRAKE = ["4B3524", "5E4A38", "6B4A2E", "735233", "6B4A2E"]
ROPE, ROPE_DK = "C8B88C", "8E7F4C"
IRON, IRON_DK = "3A3C41", "2B2B2B"
GOLD = ["F2C230", "FFD933", "E8C547", "D9A441"]
SAIL, SAIL_DK = "F0ECE0", "D8D1BE"
TRUNK = ["8A6A2E", "7D6A2C", "8E7F4C"]
LEAF, LEAF_DK = ["579940", "6EAD4D", "4F8F45", "38853D"], "2F4A2B"
THATCH = ["C8B88C", "B8A56A", "A38D3E", "8E7F4C"]
FALLS = ["BFEAFA", "A9C9E8", "D2FCFF", "8CBFE6"]
FOAM = "F2F2ED"
RED, RED_LT, RED_DK, BLUE, BLUE_LT, BLUE_DK = "D62828", "E63C32", "A82A22", "2878F0", "4D99FF", "1F47B8"
WARM, WARM2, EMBER, EMBER2 = "FFE9A8", "FFE27A", "FF8A1F", "FF591A"

def team(x):
    """Red's half is +x."""
    return (RED, RED_LT, RED_DK) if x > 0 else (BLUE, BLUE_LT, BLUE_DK)

def lerp(a, b, t):
    return a + (b - a) * t

def table(rows, v):
    """Linear reading of rows [(key, a, b, ...)] at v, held at the ends."""
    if v <= rows[0][0]:
        return rows[0][1:]
    for r0, r1 in zip(rows, rows[1:]):
        if v <= r1[0]:
            t = (v - r0[0]) / (r1[0] - r0[0])
            return tuple(lerp(a, b, t) for a, b in zip(r0[1:], r1[1:]))
    return rows[-1][1:]

def two_sided(m, pts, col, back=None, n=None):
    """A sheet seen from both sides (a sail, a flag, a frond): the second face a hair behind the first."""
    P = [Vector(p) for p in pts]
    nn = Vector(n) if n is not None else (P[1] - P[0]).cross(P[2] - P[0])
    nn.normalize()
    m.face(P, col, hint=tuple(nn))
    m.face([p - nn * 0.025 for p in P], back or col, hint=tuple(-nn))

# ---------------------------------------------------------------- the field's outline; sand, lagoon and what stands on them (mirrored in x)

def outline_half():
    raw, m, e = [], 480, 4.2
    for i in range(m + 1):
        t = -PI / 2 + PI * i / m
        c, s = math.cos(t), math.sin(t)
        w = 1.0 - 0.008 * (1 + math.cos(6 * t + 1.9)) - 0.006 * (1 + math.cos(13 * t + 0.4))
        raw.append((HX * abs(c) ** (2 / e) * w, HY * math.copysign(abs(s) ** (2 / e), s) * w))
    raw[0], raw[-1] = (0.0, raw[0][1]), (0.0, raw[-1][1])
    return resample(raw, 2.0)

HALF = outline_half()
OUTLINE = HALF + [(-x, y) for x, y in reversed(HALF[1:-1])]     # counter-clockwise from the south point
OUT_N = normals_closed(OUTLINE)

def outline_sd(x, y):
    return poly_sd(x, y, OUTLINE)

def beach_x(y):
    return 32.0 + 5.5 * (y / HY) ** 2 + 1.3 * math.sin(y * 0.21 + 0.6) + 0.8 * math.sin(y * 0.47 + 2.0)

def sand_d(x, y):
    """Metres out into the water from the nearest sand (negative on it): the beaches at both ends, the skull's island, the two bars."""
    ax = abs(x)
    island = (math.hypot(x / 21.0, y / 14.5) - 1.0) * 14.5
    bar = (math.hypot(x / 16.0, (abs(y) - 29.0) / 6.5) - 1.0) * 6.5
    return min(island, bar, beach_x(y) - ax) + 1.1 * (vnoise(ax / 6.0, y / 6.0, 5) - 0.5)

def ground(x, y):
    """Sand and lagoon bed: the height the ground mesh has."""
    d = sand_d(x, y)
    if d > 0.0:
        return BED * sstep(0.0, 3.6, d)
    ax = abs(x)
    z = 0.0
    isl = (1.0 - math.hypot(x / 21.0, y / 14.5)) * 14.5
    if isl > 0.0:
        z = max(z, 1.1 * sstep(0.5, 8.5, isl))
    bch = ax - beach_x(y)
    if bch > 0.0:
        z = max(z, 0.3 * sstep(2.0, 16.0, bch) + 0.07 * fbm(ax / 9.0, y / 9.0, 7) * sstep(3.0, 9.0, bch))
    return z

# a ship in its own space: x across (the field on -x), y along (the bow at +y); the hull's half-width at the deck by station
ST = [(-19.5, 4.5), (-16.0, 6.1), (-12.5, 6.9), (-11.0, 7.0), (-4.0, 7.0), (0.0, 7.0), (4.0, 7.0), (11.0, 7.0), (12.5, 6.9), (17.0, 5.3), (21.0, 3.0), (24.5, 0.35)]
PROFILE = [(-0.9, 0.62), (0.6, 0.78), (1.6, 0.88), (2.6, 0.95), (3.6, 0.985), (DECK_Z, 1.0)]        # a section: height, share of the deck's half-width

def hull_hw(y):
    return table(ST, y)[0] if ST[0][0] <= y <= ST[-1][0] else 0.0

def hull_poly(f=1.0, trim=0.0):
    right = [(hull_hw(y) * f, min(max(y, ST[0][0] + trim), ST[-1][0] - trim)) for y, _ in ST]
    return right + [(-x, y) for x, y in reversed(right)]

def in_hull(x, y, grow=0.0):
    return ST[0][0] - grow <= y <= ST[-1][0] + grow and abs(abs(x) - SHIP_X) < hull_hw(min(max(y, ST[0][0]), ST[-1][0])) + grow

def deck_at(x, y, inset=0.35):
    return abs(y) < DECK_Y - (inset - 0.35) and abs(abs(x) - SHIP_X) < hull_hw(y) - inset

def plank_z(ax):
    return lerp(PLANK_Z0, DECK_Z, (ax - PLANK_X0) / (PLANK_X1 - PLANK_X0))

def on_plank(x, y, inset=0.0):
    return PLANK_X0 <= abs(x) <= PLANK_X1 + 0.4 and abs(abs(y) - PLANK_Y) <= PLANK_HW - inset

def bridge_z(ax):
    return table(BR_TOP, ax)[0]

def on_bridge(x, y, inset=0.0):
    return BR_TOP[0][0] <= abs(x) <= BR_TOP[-1][0] and abs(abs(y) - BR_Y) <= BR_HW - inset

def height(x, y):
    """What a car stands on."""
    if deck_at(x, y):
        return DECK_Z
    if on_plank(x, y):
        return max(min(plank_z(abs(x)), DECK_Z), ground(x, y))
    if on_bridge(x, y):
        return max(bridge_z(abs(x)), ground(x, y))
    return ground(x, y)

def holes():
    """No ground under the hulls, the gangplanks and the bridges (the bots' grid reads the one floor it finds): outlines, for x > 0.
    A hull's is its deck's outline, where a wall stands (build_ship), and takes the two gangplanks' with it."""
    right = hull_poly()[:len(ST)]
    left = [(-x, y) for x, y in reversed(right)]
    px, hw = PLANK_X0 + 3.0 - SHIP_X, PLANK_HW - 0.25
    hull = list(right)
    for i, (x, y) in enumerate(left):
        hull.append((x, y))
        if i + 1 < len(left):
            for e in (1, -1):
                if y > e * PLANK_Y + hw and left[i + 1][1] <= e * PLANK_Y + hw:
                    hull.extend([(-7.0, e * PLANK_Y + hw), (px, e * PLANK_Y + hw), (px, e * PLANK_Y - hw), (-7.0, e * PLANK_Y - hw)])
    hull = [q for k, q in enumerate(hull) if not (q[0] == -7.0 and any(abs(q[1] - (e * PLANK_Y + t * hw)) < 0.3 and abs(q[1] - (e * PLANK_Y + t * hw)) > 1e-6 for e in (1, -1) for t in (1, -1)))]
    out = [[(SHIP_X + x, y) for x, y in hull]]
    for e in (1, -1):
        out.append(rect_poly((BR_TOP[0][0] + BR_TOP[-1][0]) / 2, e * BR_Y, BR_TOP[-1][0] - BR_TOP[0][0] - 2.6, 2 * BR_HW - 0.5))
    return out

def edge_points(P, step):
    """A closed outline with points every `step` or so along each edge, its corners kept."""
    out = []
    for i, a in enumerate(P):
        b = P[(i + 1) % len(P)]
        n = max(1, int(round(math.hypot(b[0] - a[0], b[1] - a[1]) / step)))
        out.extend((a[0] + (b[0] - a[0]) * k / n, a[1] + (b[1] - a[1]) * k / n) for k in range(n))
    return out

# ---------------------------------------------------------------- obstacles: a collider prism each, and a footprint the checks read

FOOT = []
COLB = None

def obstacle(poly, z0, z1, mirror=False):
    for sx in ((1, -1) if mirror else (1,)):
        q = ccw([(sx * p[0], p[1]) for p in poly])
        prism(COLB, q, z0, z1, IRON, top=IRON, bottom=IRON)
        FOOT.append(q)

def foot_dist(x, y):
    best = 99.0
    for q in FOOT:
        if in_poly(x, y, q):
            return 0.0
        best = min(best, poly_dist(x, y, q))
    return best

def built_dist(x, y):
    """Metres to the nearest hull, gangplank or bridge (0 on one)."""
    if in_hull(x, y) or on_plank(x, y) or on_bridge(x, y):
        return 0.0
    ax = abs(x)
    best = poly_dist(ax, y, [(SHIP_X + px, py) for px, py in hull_poly()])
    for e in (1, -1):
        best = min(best, poly_dist(ax, y, rect_poly((PLANK_X0 + PLANK_X1) / 2, e * PLANK_Y, PLANK_X1 - PLANK_X0, 2 * PLANK_HW)),
                   poly_dist(ax, y, rect_poly((BR_TOP[0][0] + BR_TOP[-1][0]) / 2, e * BR_Y, BR_TOP[-1][0] - BR_TOP[0][0], 2 * BR_HW)))
    return best

# ---------------------------------------------------------------- the ground inside the outline: one triangulation, open under the hulls, planks and bridges

def build_ground(root):
    P, E, bins = Pts(), [], Bins(6.0)
    out_idx = [P.add(x, y, ground(x, y)) for x, y in OUTLINE]
    bins.add(OUTLINE, closed=True)
    loops = [out_idx]
    for sx in (1, -1):
        for hole in holes():
            pts = edge_points(ccw([(sx * x, y) for x, y in hole]), 1.6)
            idx, e = P.line([(x, y, ground(x, y)) for x, y in pts], closed=True)
            E.extend(e)
            bins.add(pts, closed=True)
            loops.append(idx)
    rnd = random.Random(53)
    step = 2.1
    for j in range(int(2 * HY / step) + 1):
        for i in range(int(HX / step) + 1):
            x, y = step * (i + 0.5 + rnd.uniform(-0.3, 0.3)), -HY + step * (j + 0.5 + rnd.uniform(-0.3, 0.3))
            if outline_sd(x, y) > -1.1 or bins.dist(x, y) < 0.8:
                continue
            for sx in (1, -1):
                P.add(sx * x, y, ground(x, y))
    verts, orig, tris, regs = cdt(P.p, E, loops)
    zs = [P.p[o][2] if o is not None else ground(v[0], v[1]) for v, o in zip(verts, orig)]
    mb = MB()
    n_tri = 0
    for f, reg in zip(tris, regs):
        if reg != {0}:
            continue
        tri = [Vector((verts[i][0], verts[i][1], zs[i])) for i in f]
        nrm = (tri[1] - tri[0]).cross(tri[2] - tri[0])
        if nrm.length < 1e-9:
            continue
        c = (tri[0] + tri[1] + tri[2]) / 3
        if mb.face(tri, ground_colour(c.x, c.y, c.z), hint=UP):
            n_tri += 1
    return mb.build("SOLID_%s_ground" % N_, parent=root), n_tri

def ground_colour(x, y, z):
    ki, kj = int(abs(x) * 2.7), int(y * 2.7) + 500
    r = h2(ki, kj, 3)
    if z < -0.2:
        return BED_COL[1] if z < -0.4 or r < 0.3 else BED_COL[0]
    if z < 0.03:
        return SAND_WET[1] if z < -0.07 or r < 0.25 else SAND_WET[0]
    v = fbm(abs(x) / 13.0, y / 13.0, 11) + 0.5 * (r - 0.5)
    if abs(x) < 13.0 and abs(y) < TUN_HW + 0.6:
        return SAND[3] if r < 0.7 else SAND_WET[1]          # the tunnel's trodden floor
    return SAND[2] if v > 0.38 else SAND[0] if v > 0.0 else SAND[1] if v > -0.4 else SAND[3]

# ---------------------------------------------------------------- the cove's wall off the outline, the land and the sea bed beyond

def land(x, y):
    """1 where the cove is walled by land (the north side and round both ends), 0 along the reef that parts the lagoon from the sea in the south."""
    return sstep(-37.0, -23.0, y + 1.3 * max(0.0, abs(x) - 30.0))

def rim(x, y):
    hi = 10.5 + 3.0 * fbm(x / 34.0, y / 34.0, 21) + 2.2 * sstep(50.0, 66.0, abs(x))
    lo = 1.3 + 1.5 * vnoise(x / 4.0, y / 4.0, 17)
    return lerp(lo, hi, land(x, y))

# the wall's layers: how far out, how far up (0 the field's edge, 1 the rim)
CLIFF_LV = [(0.0, 0.0), (0.3, 0.14), (0.5, 0.3), (1.4, 0.335), (1.65, 0.5), (1.9, 0.66), (2.9, 0.695), (3.15, 0.84), (3.45, 0.955), (5.0, 1.0)]
CLIFF_COL = [("6F6A5C", "7D746A"), ("7D746A", "8D8478"), ("8C7F6B", "B5A784"), ("8D8478", "8C7F6B"), ("B5AD98", "B5A784"), ("8C7F6B", "7D746A"), ("8D8478", "B5AD98"),
             ("B5A784", "8C7F6B"), ("8C7F6B", "8D8478")]
RIM_RING = []
CLIFF_RINGS = []

def build_cliff(root):
    mb = MB()
    n = len(OUTLINE)
    rings = []
    last = len(CLIFF_LV) - 1
    for k, (off, f) in enumerate(CLIFF_LV):
        ring = []
        for i, (x, y) in enumerate(OUTLINE):
            lean = 0.7 + 0.85 * vnoise(x / 9.0, y / 9.0, 3)
            o = off * lean * (0.85 + 0.3 * vnoise(x / 5.0, y / 5.0, 10 + k))
            z0 = min(ground(x, y), WATER_Z) - 0.25
            top = rim(x, y)
            ff = f if k in (0, last) else f + 0.035 * (vnoise(x / 6.0, y / 6.0, 30 + k) - 0.5)
            ring.append((x + OUT_N[i][0] * o, y + OUT_N[i][1] * o, z0 + (top - z0) * ff))
        rings.append(ring)
    RIM_RING[:] = rings[-1]
    CLIFF_RINGS[:] = rings
    for k in range(last):
        for i in range(n):
            j = (i + 1) % n
            q = [rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]]
            cx, cy, cz = sum(p[0] for p in q) / 4, sum(p[1] for p in q) / 4, sum(p[2] for p in q) / 4
            m = land(cx, cy)
            tone = vnoise(cx / 13.0, cy / 13.0, 40 + k)
            col = CLIFF_COL[k][0 if tone < 0.55 else 1]
            if h2(i, k, 5) < 0.07:
                col = CLIFF_COL[(k + 1) % len(CLIFF_COL)][0]
            flat = k in (2, 5, 8)
            if m < 0.35:
                col = ROCK_DK[(i // 3 + k) % 3] if not flat else ROCKS[(i // 4) % 3]         # the reef: dark wet rock
            elif flat and (k == 8 or vnoise(cx / 7.0, cy / 7.0, 60 + k) > 0.45):
                col = GRASS[(i // 5 + k) % len(GRASS)]                                        # grass on the ledges and the rim
            elif cz < 0.5:
                col = ROCK_DK[(i // 4) % 2]                                                   # the wet foot
            tris = ((q[0], q[1], q[2]), (q[0], q[2], q[3])) if (i + k) % 2 else ((q[0], q[1], q[3]), (q[1], q[2], q[3]))
            for t in tris:
                mb.face(t, col, hint=(OUT_N[i][0] * -1.0, OUT_N[i][1] * -1.0, 0.6))
    return mb.build("DECO_%s_cliff" % N_, parent=root)

HILLS = [
    # x, y, sigma, height: the island's hills behind the cove, the headlands' backs, islets far out to sea
    (-60.0, 240.0, 120.0, 85.0), (170.0, 170.0, 90.0, 60.0), (-230.0, 90.0, 100.0, 55.0), (260.0, -40.0, 80.0, 38.0), (-250.0, -90.0, 80.0, 34.0), (40.0, 420.0, 150.0, 60.0),
]
ISLETS = [(-150.0, -330.0, 34.0, 26.0), (210.0, -420.0, 46.0, 34.0), (60.0, -560.0, 60.0, 30.0), (-330.0, -520.0, 50.0, 40.0)]
SEA_BED = -5.0

def far(x, y):
    """The land beyond the rim: jungle rising to hills in the north and behind both ends; in the south the reef falls to the sea's bed."""
    d = max(0.0, outline_sd(x, y))
    m = land(x, y)
    top = rim(x, y)
    zl = top - 2.5 * sstep(20.0, 90.0, d) + 1.2 * fbm(x / 26.0, y / 26.0, 8) * sstep(8.0, 40.0, d) + 9.0 * fbm(x / 120.0, y / 120.0, 14) * sstep(60.0, 300.0, d)
    for mx, my, s, h in HILLS:
        zl += h * math.exp(-((x - mx) ** 2 + (y - my) ** 2) / (2 * s * s)) * sstep(45.0, 190.0, d)
    zs = lerp(top, SEA_BED, sstep(5.2, 12.0, d))
    z = lerp(zs, zl, m)
    for mx, my, s, h in ISLETS:
        z += (h - SEA_BED) * math.exp(-((x - mx) ** 2 + (y - my) ** 2) / (2 * s * s)) * (1.0 - m)
    return z

def build_far_land(root):
    rnd = random.Random(77)
    pts = [(-760.0, -760.0), (760.0, -760.0), (760.0, 760.0), (-760.0, 760.0)]
    zs = [far(x, y) for x, y in pts]
    ring0 = len(pts)
    pts += [(p[0], p[1]) for p in RIM_RING]
    zs += [p[2] for p in RIM_RING]
    rim_poly = [(p[0], p[1]) for p in RIM_RING]
    for s, lo, hi in ((4.5, 0.0, 112.0), (10.0, 112.0, 200.0), (22.0, 200.0, 360.0), (50.0, 360.0, 750.0)):
        m = int(hi / s)
        for j in range(-m, m + 1):
            for i in range(-m, m + 1):
                x, y = s * (i + rnd.uniform(-0.32, 0.32)), s * (j + rnd.uniform(-0.32, 0.32))
                metric = max(abs(x), abs(y) + 32.0)
                if not (lo <= metric < hi) or max(abs(x), abs(y)) > 740.0:
                    continue
                if metric < 100.0 and (in_poly(x, y, rim_poly) or poly_dist(x, y, rim_poly) < 2.6):
                    continue
                pts.append((x, y))
                zs.append(far(x, y))
    verts, orig, tris, regs = cdt(pts, [], [[0, 1, 2, 3], list(range(ring0, ring0 + len(RIM_RING)))])
    mb = MB()
    n_tri = 0
    for f, reg in zip(tris, regs):
        if 0 not in reg or 1 in reg:
            continue
        tri = [Vector((verts[i][0], verts[i][1], zs[orig[i]] if orig[i] is not None else far(verts[i][0], verts[i][1]))) for i in f]
        if max(p.z for p in tri) < WATER_Z - 1.2 and max(abs(tri[0].x), abs(tri[0].y)) > 110.0:
            continue                                    # the open sea's bed is never seen
        nrm = (tri[1] - tri[0]).cross(tri[2] - tri[0])
        if nrm.length < 1e-9:
            continue
        nrm.normalize()
        c = (tri[0] + tri[1] + tri[2]) / 3
        r = h2(int(c.x * 3.1) + 5000, int(c.y * 3.1) + 5000, 2)
        if c.z < WATER_Z + 0.05:
            col = BED_COL[1] if c.z > -2.0 else "8C7F6B"
        elif c.z < 0.9 and abs(nrm.z) > 0.8:
            col = SAND[int(r * 3.99)]
        elif abs(nrm.z) < 0.8:
            col = ROCKS[(int((c.z + 0.8 * vnoise(c.x / 7.0, c.y / 7.0, 4) + 40.0) / 1.1) * 3 + 1) % len(ROCKS)]
        else:
            v = fbm(c.x / 38.0, c.y / 38.0, 19) + 0.3 * (r - 0.5)
            col = GRASS[2] if v > 0.45 else GRASS[0] if v > 0.15 else GRASS[1] if v > -0.15 else JUNGLE[2] if v > -0.45 else JUNGLE[0]
        if mb.face(tri, col, hint=UP):
            n_tri += 1
    return mb.build("DECO_%s_terrain" % N_, parent=root), n_tri

def build_walls(root):
    """What keeps the cars in: a wall standing on the outline, a lid over the land outside."""
    mb = MB()
    lo, top, ex, ey = -6.0, 22.0, HX + 8.0, HY + 8.0
    n = len(OUTLINE)
    for i in range(n):
        a, b = OUTLINE[i], OUTLINE[(i + 1) % n]
        mb.face([(a[0], a[1], lo), (b[0], b[1], lo), (b[0], b[1], top), (a[0], a[1], top)], IRON, away=((a[0] + b[0]) * 0.6, (a[1] + b[1]) * 0.6, 5.0))
    pts = [(-ex, -ey), (ex, -ey), (ex, ey), (-ex, ey)] + OUTLINE
    verts, _, tris, regs = cdt(pts, [], [[0, 1, 2, 3], list(range(4, 4 + n))])
    for f, reg in zip(tris, regs):
        if 0 in reg and 1 not in reg:
            mb.face([(verts[i][0], verts[i][1], top) for i in f], IRON, hint=DOWN)
    return mb.build("COL_%s_wall" % N_, parent=root)

def build_water(root):
    """The lagoon and the sea: one sheet at the water's height. Vertex colour red: nearness to a shore (foam), blue: share of the swell (little in the lagoon)."""
    rnd = random.Random(31)
    pts = [(-760.0, -760.0), (760.0, -760.0), (760.0, 760.0), (-760.0, 760.0)]
    for s, lo, hi in ((3.2, 0.0, 86.0), (9.0, 86.0, 180.0), (24.0, 180.0, 400.0), (70.0, 400.0, 750.0)):
        m = int(hi / s)
        for j in range(-m, m + 1):
            for i in range(-m, m + 1):
                x, y = s * (i + rnd.uniform(-0.3, 0.3)), s * (j + rnd.uniform(-0.3, 0.3))
                metric = max(abs(x), abs(y) + 30.0)
                if lo <= metric < hi and max(abs(x), abs(y)) < 745.0:
                    pts.append((x, y))
    verts, _, tris, _ = cdt(pts, [], [[0, 1, 2, 3]])
    def under(x, y):
        """The ground's height under the sheet (the cliff's own strip counts as wet: the sheet runs in under the rock)."""
        d = outline_sd(x, y)
        return ground(x, y) if d < 0.0 else -1.0 if d < 6.0 else far(x, y)
    low = [under(x, y) for x, y in verts]
    def tint(i):
        x, y = verts[i]
        d = outline_sd(x, y)
        if d < 0.0:
            shore = max(1.0 - max(sand_d(x, y), 0.0) / 2.4, 1.0 - (-d) / 1.4, 1.0 - built_dist(x, y) / 1.2)
            swell = 0.06
        else:
            shore = 1.0 - (WATER_Z - low[i]) / 0.9
            swell = min(1.0, 0.06 + max(d - 6.0, 0.0) / 60.0) * (1.0 - sstep(240.0, 380.0, d))
        return (min(max(shore, 0.0), 1.0), 0.0, swell, 1.0)
    keep = [f for f in tris if min(low[i] for i in f) < WATER_Z + 0.25]
    used = sorted({i for f in keep for i in f})
    new = {o: k for k, o in enumerate(used)}
    me = bpy.data.meshes.new("WATER_%s_sea" % N_)
    me.from_pydata([(verts[i][0], verts[i][1], WATER_Z) for i in used], [], [tuple(new[i] for i in f) for f in keep])
    me.update()
    layer = me.color_attributes.new(name="Col", type="BYTE_COLOR", domain="CORNER")
    tints = {}
    for poly in me.polygons:
        if poly.normal.z < 0:
            raise RuntimeError("the water's faces look down")
        for li in poly.loop_indices:
            vi = me.loops[li].vertex_index
            if vi not in tints:
                tints[vi] = tint(used[vi])
            layer.data[li].color_srgb = tints[vi]
    mat = bpy.data.materials.new("M_Water")
    mat.use_nodes = True
    bsdf = next(nd for nd in mat.node_tree.nodes if nd.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = (0.1, 0.52, 0.56, 1.0)
    bsdf.inputs["Roughness"].default_value = 0.12
    me.materials.append(mat)
    ob = bpy.data.objects.new("WATER_%s_sea" % N_, me)
    bpy.context.scene.collection.objects.link(ob)
    ob.parent = root
    return ob, len(keep)

# ---------------------------------------------------------------- plants

def palm(mb, M, h, rnd, lean=1.0, fronds=7, nuts=True):
    """A coconut palm about its foot: a curved trunk, drooping fronds seen from both sides, a few nuts."""
    m = X(mb, M)
    bend = rnd.uniform(0.7, 1.5) * lean
    pts = [(bend * (i / 5) ** 2 * 1.6, 0.0, -0.3 + (h + 0.3) * i / 5) for i in range(6)]
    tube(m, pts, 0.3, 6, TRUNK[0], caps=(False, True), rs=[0.33 - 0.15 * i / 5 for i in range(6)], cols=TRUNK)
    top = Vector(pts[-1])
    for k in range(fronds):
        a = 2 * PI * (k + rnd.uniform(-0.2, 0.2)) / fronds
        reach, droop = rnd.uniform(2.6, 3.5), rnd.uniform(0.9, 1.5)
        d, side = Vector((math.cos(a), math.sin(a), 0.0)), Vector((-math.sin(a), math.cos(a), 0.0))
        spine = [top + d * (reach * u) + Vector((0, 0, 0.8 * math.sin(u * 2.2) - droop * u * u * 1.3)) for u in (0.0, 0.3, 0.65, 1.0)]
        w = (0.14, 0.62, 0.5, 0.04)
        for i in range(3):
            a0, a1 = spine[i], spine[i + 1]
            two_sided(m, [a0 - side * w[i], a0 + side * w[i], a1 + side * w[i + 1], a1 - side * w[i + 1]], LEAF[(k + i) % len(LEAF)], LEAF_DK, n=UP)
    for k in range(3 if nuts else 0):
        a = 2.1 * k + 0.4
        ball(m, (top.x + 0.27 * math.cos(a), top.y + 0.27 * math.sin(a), top.z - 0.28), 0.17, [WOOD_DK, WOOD[1]], n=5, m=3)

def bush(mb, x, y, z, r, rnd, cols=None):
    cols = cols or JUNGLE
    for k in range(rnd.randrange(2, 4)):
        a = rnd.uniform(0, 2 * PI)
        o = r * 0.5 * (k > 0)
        ball(mb, (x + o * math.cos(a), y + o * math.sin(a), z + r * 0.35 * rnd.uniform(0.6, 1.1)), r * rnd.uniform(0.6, 1.0),
             [cols[rnd.randrange(len(cols))], cols[rnd.randrange(len(cols))], GRASS[rnd.randrange(len(GRASS))]], n=6, m=4, squash=0.75)

# ---------------------------------------------------------------- the ships: the bases

def strips(m, y0, w0, y1, w1, z, n, cols, k0=0):
    """Deck planks between two stations: n strips across, running fore and aft."""
    for k in range(n):
        t0, t1 = -1.0 + 2.0 * k / n, -1.0 + 2.0 * (k + 1) / n
        m.face([(t0 * w0, y0, z), (t1 * w0, y0, z), (t1 * w1, y1, z), (t0 * w1, y1, z)], cols[(k + k0) % len(cols)], hint=UP)

def mast(d, y, z0, h, col, col_dk, yard=(12.0, 8.6)):
    """A mast on the ship's middle line with a crow's nest, yards, a striped course and topsail filled from astern; returns its top."""
    lathe(d, [(0.42, z0 - 0.2), (0.36, z0 + h * 0.55), (0.2, z0 + h)], 8, [WOOD[1], WOOD[0]], cy=y, cap1=WOOD_DK)
    zn = z0 + h * 0.6
    lathe(d, [(0.5, zn), (1.0, zn + 0.12), (1.08, zn + 0.85)], 8, [WOOD_DK, WOOD[2]], cy=y, cap0=WOOD_DK)
    lathe(d, [(1.0, zn + 0.17), (1.0, zn + 0.85)], 8, [WOOD[3]], cy=y, inward=True)
    lathe(d, [(0.36, zn + 0.14), (1.0, zn + 0.17)], 8, [DECK[2]], cy=y, inward=True)
    z1, z2, z3, z4 = z0 + h * 0.2, z0 + h * 0.56, zn + 1.25, z0 + h * 0.93
    for zz, ln in ((z1, yard[0]), (z2, yard[1]), (z3, yard[1] * 0.86), (z4, yard[1] * 0.6)):
        beam(d, (-ln / 2, y + 0.42, zz), (ln / 2, y + 0.42, zz), 0.3 if zz < z3 else 0.22, WOOD_DK)
    def sheet(za, wa, zb, wb, belly, nu, nv):
        def at(u, v):
            return ((u - 0.5) * lerp(wa, wb, v), y + 0.6 + belly * math.sin(PI * u) * math.sin(PI * (0.12 + 0.76 * v)), lerp(za, zb, v))
        for i in range(nu):
            for j in range(nv):
                q = [at(i / nu, (j + 1) / nv), at((i + 1) / nu, (j + 1) / nv), at((i + 1) / nu, j / nv), at(i / nu, j / nv)]
                two_sided(d, q, col if i % 2 == 0 else SAIL, col_dk if i % 2 == 0 else SAIL_DK, n=(0, 1, 0.1))
    sheet(z2 - 0.2, yard[1] - 0.6, z1 + 0.25, yard[0] - 0.6, 1.25, 6, 4)
    sheet(z4 - 0.15, yard[1] * 0.6 - 0.4, z3 + 0.2, yard[1] * 0.86 - 0.5, 0.8, 4, 3)
    return (0.0, y, z0 + h)

def cannon(d, x, y, z, out):
    """A deck gun on its carriage, the muzzle toward `out` along x."""
    box(d, x - 0.75, x + 0.75, y - 0.5, y + 0.5, z + 0.12, z + 0.5, WOOD[3], top=WOOD_DK)
    for wx in (-0.5, 0.5):
        for wy in (-0.56, 0.56):
            box(d, x + wx - 0.2, x + wx + 0.2, y + wy - 0.06, y + wy + 0.06, z, z + 0.4, WOOD_XDK)
    g = X(d.mb, hframe(d.M, x, y, z + 0.72, "Y"))
    s = 1.0 if out > 0 else -1.0
    lathe(g, [(0.25, -0.85 * s), (0.27, -0.6 * s), (0.2, 0.75 * s), (0.25, 0.78 * s), (0.25, 0.92 * s)][::int(s)], 8, [IRON_DK, IRON, IRON_DK, IRON],
          cap0=IRON_DK, cap1="18181A")

def build_ship(sx, solid, deco, glow, root, extra):
    """One base: a beached ship side on to the field, the flag's deck between two castles. Mirrored for blue, so both bows point north."""
    S = Matrix.Scale(-1.0, 4, (1, 0, 0)) if sx < 0 else Matrix.Identity(4)
    M = S @ place(SHIP_X, 0.0, 0.0)
    s, d, g, cb = X(solid, M), X(deco, M), X(glow, M), X(COLB, M)
    col, col_lt, col_dk = team(sx)
    n = len(ST)
    def floor_of(ya, yb):
        ym = (ya + yb) / 2
        return AFT_Z if ym < -DECK_Y else FORE_Z if ym > DECK_Y else DECK_Z
    gaps = ((-11.0, -4.0), (4.0, 11.0))
    for i in range(n - 1):
        (y0, w0), (y1, w1) = ST[i], ST[i + 1]
        fl = floor_of(y0, y1)
        top = fl + (BULWARK if fl == DECK_Z else 0.95)
        for side in (1, -1):
            for k in range(len(PROFILE) - 1):
                (z0, f0), (z1, f1) = PROFILE[k], PROFILE[k + 1]
                s.face([(side * w0 * f0, y0, z0), (side * w1 * f0, y1, z0), (side * w1 * f1, y1, z1), (side * w0 * f1, y0, z1)], STRAKE[k], hint=(side, 0, 0))
            if fl > DECK_Z:
                s.face([(side * w0, y0, DECK_Z), (side * w1, y1, DECK_Z), (side * w1, y1, fl), (side * w0, y0, fl)], WOOD[2] if i % 2 else WOOD[0], hint=(side, 0, 0))
            if side < 0 and (y0, y1) in gaps:
                continue
            o0, o1, i0, i1 = w0 * 1.02, w1 * 1.02, max(w0 - 0.35, 0.02), max(w1 - 0.35, 0.02)
            s.face([(side * w0, y0, fl), (side * w1, y1, fl), (side * o1, y1, top), (side * o0, y0, top)], col if (i % 2 == 0 or fl > DECK_Z) else col_lt, hint=(side, 0, 0))
            s.face([(side * i0, y0, fl), (side * i1, y1, fl), (side * i1, y1, top), (side * i0, y0, top)], WOOD[1], hint=(-side, 0, 0))
            s.face([(side * i0, y0, top), (side * i1, y1, top), (side * o1, y1, top), (side * o0, y0, top)], WOOD_LT, hint=UP)
            if fl == DECK_Z:
                # nothing leaves the deck over the rail
                cb.face([(side * (w0 - 0.2), y0, DECK_Z + 0.9), (side * (w1 - 0.2), y1, DECK_Z + 0.9), (side * (w1 - 0.2), y1, DECK_Z + 5.0), (side * (w0 - 0.2), y0, DECK_Z + 5.0)],
                        IRON, hint=(-side, 0, 0))
        # the decks' planks
        if fl == DECK_Z:
            strips(s, y0, w0 - 0.35, y1, w1 - 0.35, DECK_Z, 19, DECK)
        else:
            strips(s, y0, max(w0 - 0.35, 0.02), y1, max(w1 - 0.35, 0.02), fl, 11, [DECK[2], DECK[0]])
    # nothing gets under the hull's flare: a wall down from the deck's outline (the ground ends there, holes()), and inside it sand banked up against the planks
    for i in range(n - 1):
        (y0, w0), (y1, w1) = ST[i], ST[i + 1]
        for side in (1, -1):
            cb.face([(side * w0, y0, -1.2), (side * w1, y1, -1.2), (side * w1, y1, DECK_Z - 0.04), (side * w0, y0, DECK_Z - 0.04)], IRON, hint=(side, 0, 0))
        m = max(1, int(round((y1 - y0) / 1.5)))
        for j in range(m):
            for side in (1, -1):
                rows = []
                for t in (j / m, (j + 1) / m):
                    yy, w = lerp(y0, y1, t), lerp(w0, w1, t)
                    bank = sstep(ST[0][0], ST[0][0] + 3.5, yy) * sstep(ST[-1][0] - 2.0, ST[-1][0] - 8.0, yy) * (0.75 + 0.5 * vnoise(yy / 3.1, side * 2.0, 19))
                    row = []
                    for f, up in ((1.07, -0.1), (0.985, 0.04), (0.9, 0.04 + 0.5 * bank), (0.78, 0.04 + 1.15 * bank), (0.6, 0.04 + 1.15 * bank)):
                        gx = SHIP_X + side * w * f
                        row.append((side * w * f, yy, ground(gx, yy) + up, gx))
                    rows.append(row)
                for k in range(4):
                    a, b, c, e4 = rows[0][k], rows[1][k], rows[1][k + 1], rows[0][k + 1]
                    cx, cy, cz = (a[3] + c[3]) / 2, (a[1] + c[1]) / 2, (a[2] + b[2] + c[2] + e4[2]) / 4
                    d.face([a[:3], b[:3], c[:3]], ground_colour(cx, cy, max(cz, 0.1)), hint=UP)
                    d.face([a[:3], c[:3], e4[:3]], ground_colour(cx + 0.4, cy + 0.4, max(cz, 0.1)), hint=UP)
    for yy, w, out in ((ST[0][0], ST[0][1], -1), (ST[-1][0], ST[-1][1], 1)):
        cb.face([(-w, yy, -1.2), (w, yy, -1.2), (w, yy, DECK_Z - 0.04), (-w, yy, DECK_Z - 0.04)], IRON, hint=(0, out, 0))
    # a pale wale under the deck's line, gun ports with their lids up
    for i in range(n - 1):
        (y0, w0), (y1, w1) = ST[i], ST[i + 1]
        for side in (1, -1):
            if side < 0 and (y0, y1) in gaps:
                continue
            d.face([(side * (w0 * 0.9925 + 0.05), y0, DECK_Z - 0.48), (side * (w1 * 0.9925 + 0.05), y1, DECK_Z - 0.48), (side * (w1 * 0.9975 + 0.05), y1, DECK_Z - 0.16),
                    (side * (w0 * 0.9975 + 0.05), y0, DECK_Z - 0.16)], WOOD_LT, hint=(side, 0, 0))
    for side, ys in ((1, (-9.0, -4.5, 0.0, 4.5, 9.0)), (-1, (-1.6, 1.6))):
        for py in ys:
            xo = side * (7.0 * 0.966 + 0.05)
            d.face([(xo, py - 0.5, 2.75), (xo, py + 0.5, 2.75), (xo + side * 0.03, py + 0.5, 3.6), (xo + side * 0.03, py - 0.5, 3.6)], SOCKET, hint=(side, 0, 0))
            box(d, xo, xo + side * 0.5, py - 0.56, py + 0.56, 3.62, 3.72, col_dk, top=col)
            g2 = X(d.mb, hframe(d.M, xo - side * 0.2, py, 3.15, "Y"))
            lathe(g2, [(0.17, -0.1), (0.15, 0.62), (0.19, 0.64), (0.19, 0.74)] if side > 0 else [(0.19, -0.74), (0.19, -0.64), (0.15, -0.62), (0.17, 0.1)], 6, [IRON, IRON_DK, IRON],
                  cap0=IRON_DK, cap1=IRON_DK)
    # the open ends of the rail at the gangplanks
    for ya, yb in gaps:
        for yy, out in ((ya, 1), (yb, -1)):
            s.face([(-7.14, yy, DECK_Z), (-6.65, yy, DECK_Z), (-6.65, yy, DECK_Z + BULWARK), (-7.14, yy, DECK_Z + BULWARK)], WOOD_LT, hint=(0, out, 0))
            box(d, -7.2, -6.6, yy - out * 0.02 - 0.22, yy - out * 0.02 + 0.22, DECK_Z, DECK_Z + BULWARK + 0.5, WOOD_DK, top=WOOD_LT)
    # the castles' walls on the main deck, the transom
    for yy, fl, out in ((DECK_Y, FORE_Z, -1), (-DECK_Y, AFT_Z, 1)):
        w = hull_hw(yy)
        for k in range(8):
            t0, t1 = -1.0 + k / 4, -1.0 + (k + 1) / 4
            s.face([(t0 * w, yy, DECK_Z), (t1 * w, yy, DECK_Z), (t1 * w, yy, fl + 0.95), (t0 * w, yy, fl + 0.95)], WOOD[(k * 2 + 1) % 3], hint=(0, out, 0))
        s.face([(-w, yy, fl), (w, yy, fl), (w, yy, fl + 0.95), (-w, yy, fl + 0.95)], WOOD[1], hint=(0, -out, 0))
        box(d, -w, w, yy - 0.2, yy + 0.2, fl + 0.95, fl + 1.1, WOOD_LT)
        cb.face([(-7.0, yy + out * 0.25, DECK_Z + 1.5), (7.0, yy + out * 0.25, DECK_Z + 1.5), (7.0, yy + out * 0.25, DECK_Z + 8.0), (-7.0, yy + out * 0.25, DECK_Z + 8.0)], IRON, hint=(0, out, 0))
        # a door and two lit windows; lanterns on the wall
        fy = yy + out * 0.04
        d.face([(-0.7, fy, DECK_Z), (0.7, fy, DECK_Z), (0.7, fy, DECK_Z + 1.75), (-0.7, fy, DECK_Z + 1.75)], WOOD_XDK, hint=(0, out, 0))
        for wx in (-3.6, 3.6):
            box(d, wx - 0.75, wx + 0.75, yy - 0.04, yy + out * 0.1, DECK_Z + 0.65, DECK_Z + 1.65, WOOD_DK)
            g.face([(wx - 0.6, fy + out * 0.08, DECK_Z + 0.78), (wx + 0.6, fy + out * 0.08, DECK_Z + 0.78), (wx + 0.6, fy + out * 0.08, DECK_Z + 1.52), (wx - 0.6, fy + out * 0.08, DECK_Z + 1.52)],
                   WARM2, hint=(0, out, 0))
            box(d, wx - 0.04, wx + 0.04, yy, yy + out * 0.12, DECK_Z + 0.78, DECK_Z + 1.52, WOOD_DK)
        for wx in (-1.7, 1.7):
            box(g, wx - 0.14, wx + 0.14, yy + out * 0.18, yy + out * 0.46, fl - 0.2 if fl < AFT_Z else DECK_Z + 2.0, (fl - 0.2 if fl < AFT_Z else DECK_Z + 2.0) + 0.36, WARM)
            box(d, wx - 0.17, wx + 0.17, yy, yy + out * 0.5, (fl - 0.2 if fl < AFT_Z else DECK_Z + 2.0) + 0.36, (fl - 0.2 if fl < AFT_Z else DECK_Z + 2.0) + 0.44, IRON)
        # steps up to the castle, for the look (the wall above stops the cars)
        for k in range(5):
            zs = DECK_Z + (fl - DECK_Z) * (k + 1) / 5
            box(d, 4.9, 6.3, yy + out * (0.05 + 0.34 * (4 - k)), yy + out * (0.05 + 0.34 * (5 - k)), DECK_Z, zs, WOOD[2], top=DECK[1])
        q = [tuple((M @ Vector((px, py, 0.0)))[:2]) for px, py in rect_poly(5.6, yy + out * 0.95, 1.6, 1.9)]
        prism(COLB, ccw(q), DECK_Z, DECK_Z + 2.4, IRON, top=IRON)
    y0, w0 = ST[0]
    for k in range(len(PROFILE) - 1):
        (z0, f0), (z1, f1) = PROFILE[k], PROFILE[k + 1]
        s.face([(-w0 * f0, y0, z0), (w0 * f0, y0, z0), (w0 * f1, y0, z1), (-w0 * f1, y0, z1)], STRAKE[k], hint=(0, -1, 0))
    s.face([(-w0, y0, DECK_Z), (w0, y0, DECK_Z), (w0, y0, AFT_Z), (-w0, y0, AFT_Z)], WOOD[0], hint=(0, -1, 0))
    s.face([(-w0, y0, AFT_Z), (w0, y0, AFT_Z), (w0 * 1.02, y0, AFT_Z + 0.95), (-w0 * 1.02, y0, AFT_Z + 0.95)], col, hint=(0, -1, 0))
    s.face([(-w0 + 0.3, y0 + 0.3, AFT_Z), (w0 - 0.3, y0 + 0.3, AFT_Z), (w0 - 0.3, y0 + 0.3, AFT_Z + 0.95), (-w0 + 0.3, y0 + 0.3, AFT_Z + 0.95)], WOOD[1], hint=(0, 1, 0))
    s.face([(-w0, y0, AFT_Z + 0.95), (w0, y0, AFT_Z + 0.95), (w0 - 0.3, y0 + 0.3, AFT_Z + 0.95), (-w0 + 0.3, y0 + 0.3, AFT_Z + 0.95)], WOOD_LT, hint=UP)
    for wx in (-2.9, 0.0, 2.9):
        box(d, wx - 1.05, wx + 1.05, y0 - 0.12, y0 + 0.02, DECK_Z + 0.75, DECK_Z + 2.05, WOOD_DK)
        g.face([(wx - 0.9, y0 - 0.14, DECK_Z + 0.9), (wx + 0.9, y0 - 0.14, DECK_Z + 0.9), (wx + 0.9, y0 - 0.14, DECK_Z + 1.9), (wx - 0.9, y0 - 0.14, DECK_Z + 1.9)], WARM2, hint=(0, -1, 0))
        box(d, wx - 0.05, wx + 0.05, y0 - 0.17, y0, DECK_Z + 0.9, DECK_Z + 1.9, WOOD_DK)
    # stem and bowsprit, rudder
    yb = ST[-1][0]
    box(d, -0.36, 0.36, yb - 0.3, yb + 0.45, -0.9, FORE_Z + 1.7, WOOD_DK)
    tube(d, [(0.0, yb - 2.5, FORE_Z + 0.9), (0.0, yb + 3.0, FORE_Z + 2.6), (0.0, yb + 7.5, FORE_Z + 4.1)], 0.26, 6, WOOD[1], rs=[0.3, 0.24, 0.13])
    box(d, -0.2, 0.2, y0 - 0.9, y0, -0.9, DECK_Z - 0.2, WOOD_DK)

    # the flag's place: a grating in a ring of the team's colour
    zz = DECK_Z + 0.03
    for k in range(24):
        a0, a1 = 2 * PI * k / 24, 2 * PI * (k + 1) / 24
        d.face([(3.25 * math.cos(a0), 3.25 * math.sin(a0), zz), (3.25 * math.cos(a1), 3.25 * math.sin(a1), zz), (3.95 * math.cos(a1), 3.95 * math.sin(a1), zz),
                (3.95 * math.cos(a0), 3.95 * math.sin(a0), zz)], col if k % 2 else col_lt, hint=UP)
    d.face([(1.5 * math.cos(2 * PI * k / 8 + PI / 8), 1.5 * math.sin(2 * PI * k / 8 + PI / 8), zz) for k in range(8)], WOOD_LT, hint=UP)
    d.face([(1.25 * math.cos(2 * PI * k / 8 + PI / 8), 1.25 * math.sin(2 * PI * k / 8 + PI / 8), zz + 0.02) for k in range(8)], WOOD_XDK, hint=UP)
    for k in range(-2, 3):
        d.face([(k * 0.42 - 0.07, -1.05, zz + 0.04), (k * 0.42 + 0.07, -1.05, zz + 0.04), (k * 0.42 + 0.07, 1.05, zz + 0.04), (k * 0.42 - 0.07, 1.05, zz + 0.04)], WOOD[2], hint=UP)

    # masts on the castles, sails in the team's colour, pennants (their own objects), rigging
    tops = [mast(d, 15.6, FORE_Z, 16.5, col, col_dk), mast(d, -15.6, AFT_Z, 14.5, col, col_dk, yard=(10.6, 7.6))]
    for (tx, ty, tz), z0, h in ((tops[0], FORE_Z, 16.5), (tops[1], AFT_Z, 14.5)):
        zn = z0 + h * 0.6
        for side in (1, -1):
            for dy in (-1.8, 1.6):
                w = hull_hw(ty + dy)
                beam(d, (side * 0.9, ty, zn + 0.5), (side * (w - 0.1), ty + dy, floor_of(ty, ty) + 0.9), 0.07, WOOD[3], caps=(False, False))
        extra["pennants"].append((tuple(M @ Vector((tx, ty, tz - 0.1))), col, col_dk))
    beam(d, (0.0, 15.6, FORE_Z + 16.2), (0.0, -15.6, AFT_Z + 14.2), 0.06, WOOD[3], caps=(False, False))
    beam(d, (0.0, yb + 7.3, FORE_Z + 4.05), (0.0, 15.6, FORE_Z + 15.6), 0.06, WOOD[3], caps=(False, False))
    two_sided(d, [(0.0, yb + 6.6, FORE_Z + 4.3), (0.0, 16.6, FORE_Z + 14.0), (0.0, 17.2, FORE_Z + 3.2)], SAIL, SAIL_DK, n=(1, 0, 0))
    # the stern lantern, guns on the sea side, a few things on the castles
    box(d, -0.09, 0.09, y0 + 0.05, y0 + 0.23, AFT_Z + 0.95, AFT_Z + 2.3, IRON)
    box(g, -0.17, 0.17, y0 - 0.03, y0 + 0.31, AFT_Z + 2.3, AFT_Z + 2.75, WARM2)
    box(d, -0.22, 0.22, y0 - 0.08, y0 + 0.36, AFT_Z + 2.75, AFT_Z + 2.84, IRON, top=IRON_DK)
    extra["lamps"].append(("ship_red" if sx > 0 else "ship_blue", tuple(M @ Vector((0.0, y0 + 1.5, AFT_Z + 2.6)))))
    for cy in (-8.0, 8.0):
        cannon(d, 5.35, cy, DECK_Z, 1)
        q = [tuple((M @ Vector((px, py, 0.0)))[:2]) for px, py in rect_poly(5.45, cy, 2.2, 1.3)]
        prism(COLB, ccw(q), DECK_Z, DECK_Z + 1.3, IRON, top=IRON)
    lathe(d, [(0.4, AFT_Z), (0.47, AFT_Z + 0.5), (0.4, AFT_Z + 1.0)], 8, [WOOD[1], WOOD[0]], cx=-3.4, cy=-17.2, cap1=WOOD_DK)
    lathe(d, [(0.4, FORE_Z), (0.47, FORE_Z + 0.5), (0.4, FORE_Z + 1.0)], 8, [WOOD[0], WOOD[2]], cx=2.6, cy=13.9, cap1=WOOD_DK)
    box(d, -3.0, -1.9, 13.4, 14.5, FORE_Z, FORE_Z + 0.95, WOOD[2], top=DECK[1])

def build_plank(sx, e, solid, deco):
    """A gangplank from the sand up to a gap in the rail: boards on a closed timber ramp, rope rails that hold."""
    S = Matrix.Scale(-1.0, 4, (1, 0, 0)) if sx < 0 else Matrix.Identity(4)
    s, d, cb = X(solid, S), X(deco, S), X(COLB, S)
    y0, y1 = e * PLANK_Y - PLANK_HW, e * PLANK_Y + PLANK_HW
    n = 22
    for k in range(n):
        xa, xb = lerp(PLANK_X0, PLANK_X1, k / n), lerp(PLANK_X0, PLANK_X1, (k + 1) / n)
        s.face([(xa, y0, plank_z(xa)), (xb, y0, plank_z(xb)), (xb, y1, plank_z(xb)), (xa, y1, plank_z(xa))], DECK[(k * 2 + (k // 3)) % 3], hint=UP)
    s.face([(PLANK_X1, y0, DECK_Z), (PLANK_X1 + 0.4, y0, DECK_Z), (PLANK_X1 + 0.4, y1, DECK_Z), (PLANK_X1, y1, DECK_Z)], DECK[1], hint=UP)
    for yy, out in ((y0, -1), (y1, 1)):
        m = 6
        for k in range(m):
            xa, xb = lerp(PLANK_X0, PLANK_X1 + 0.4, k / m), lerp(PLANK_X0, PLANK_X1 + 0.4, (k + 1) / m)
            s.face([(xa, yy, -0.6), (xb, yy, -0.6), (xb, yy, min(plank_z(xb), DECK_Z)), (xa, yy, min(plank_z(xa), DECK_Z))], WOOD[(k + (out > 0)) % 2 * 2 + 1], hint=(0, out, 0))
        posts = [lerp(PLANK_X0 + 1.4, PLANK_X1 - 0.5, k / 5) for k in range(6)]
        for k, xk in enumerate(posts):
            zt = plank_z(xk) + 1.1
            box(d, xk - 0.13, xk + 0.13, yy - 0.13 + out * 0.1, yy + 0.13 + out * 0.1, -0.4, zt, WOOD_DK, top=WOOD_LT)
            if k:
                xp, zp = posts[k - 1], plank_z(posts[k - 1]) + 1.0
                mid = ((xp + xk) / 2, yy + out * 0.1, (zp + zt - 0.1) / 2 - 0.16)
                beam(d, (xp, yy + out * 0.1, zp), mid, 0.07, ROPE, caps=(False, False))
                beam(d, mid, (xk, yy + out * 0.1, zt - 0.1), 0.07, ROPE, caps=(False, False))
        xa, xb = PLANK_X0 + 1.2, PLANK_X1
        for face_out in (-out, out):
            yf = yy + face_out * 0.03
            cb.face([(xa, yf, plank_z(xa) - 0.2), (xb, yf, DECK_Z - 0.2), (xb, yf, DECK_Z + 1.4), (xa, yf, plank_z(xa) + 1.4)], IRON, hint=(0, face_out, 0))

def build_bridge(sx, e, solid, deco):
    """A plank bridge on piles from a beach out to a sand bar, humped a little, with rope rails."""
    S = Matrix.Scale(-1.0, 4, (1, 0, 0)) if sx < 0 else Matrix.Identity(4)
    s, d, cb = X(solid, S), X(deco, S), X(COLB, S)
    y0, y1 = e * BR_Y - BR_HW, e * BR_Y + BR_HW
    k = 0
    for (xa, za), (xb, zb) in zip(BR_TOP, BR_TOP[1:]):
        m = max(1, int(round((xb - xa) / 0.75)))
        for i in range(m):
            u0, u1 = i / m, (i + 1) / m
            p0, p1, q0, q1 = lerp(xa, xb, u0), lerp(xa, xb, u1), lerp(za, zb, u0), lerp(za, zb, u1)
            s.face([(p0, y0, q0), (p1, y0, q1), (p1, y1, q1), (p0, y1, q0)], DECK[(k * 2 + k // 4) % 3], hint=UP)
            k += 1
        for yy, out in ((y0, -1), (y1, 1)):
            s.face([(xa, yy, BED - 0.5), (xb, yy, BED - 0.5), (xb, yy, zb), (xa, yy, za)], WOOD[3] if (xa + (out > 0)) % 2 < 1 else WOOD[1], hint=(0, out, 0))
            for face_out in (-out, out):
                yf = yy + face_out * 0.03
                cb.face([(xa, yf, za - 0.1), (xb, yf, zb - 0.1), (xb, yf, zb + 1.15), (xa, yf, za + 1.15)], IRON, hint=(0, face_out, 0))
    for yy, out in ((y0, -1), (y1, 1)):
        xs = [BR_TOP[0][0] + 0.5] + [x for x, _ in BR_TOP[1:-1]] + [(BR_TOP[1][0] + BR_TOP[2][0]) / 2, (BR_TOP[2][0] + BR_TOP[3][0]) / 2, BR_TOP[-1][0] - 0.5]
        xs.sort()
        for i, xk in enumerate(xs):
            zt = bridge_z(xk) + 1.05
            lathe(d, [(0.2, BED - 0.5), (0.18, zt - 0.1), (0.2, zt)], 6, [WOOD_DK, WOOD[3]], cx=xk, cy=yy + out * 0.16, cap1=WOOD_LT)
            if i:
                xp, zp = xs[i - 1], bridge_z(xs[i - 1]) + 0.95
                mid = ((xp + xk) / 2, yy + out * 0.16, (zp + zt - 0.1) / 2 - 0.2)
                beam(d, (xp, yy + out * 0.16, zp), mid, 0.07, ROPE, caps=(False, False))
                beam(d, mid, (xk, yy + out * 0.16, zt - 0.1), 0.07, ROPE, caps=(False, False))

# ---------------------------------------------------------------- the skull rock: the island's two-faced landmark, a tunnel through its jaws

SKULL_SEC = [(0.0, 10.5, 13.2), (6.0, 10.3, 13.0), (9.5, 9.6, 12.3), (11.2, 8.7, 11.5), (SKULL_X, 8.0, 10.8)]     # |x|: half-width, height

def skull_ring(x, k, n=18, jit=0.4):
    W, H = table(SKULL_SEC, abs(x))
    pts = []
    for i in range(n + 1):
        a = PI * i / n
        c, s = math.cos(a), math.sin(a)
        y = -W * math.copysign(abs(c) ** 0.77, c) * (1.0 + 0.1 * math.sin(2 * a) ** 2)
        z = H * s ** 0.77
        if 0 < i < n:
            y += jit * (h2(i, k, 1) - 0.5) * 2
            z += jit * (h2(i, k, 2) - 0.5) * 1.4
        else:
            z = -0.6
        pts.append((x, y, z))
    return pts

def arch_ring(x, k, n=18, jit=0.0):
    pts = []
    for i in range(n + 1):
        a = PI * i / n
        c, s = math.cos(a), math.sin(a)
        y, z = -TUN_HW * math.copysign(abs(c) ** 0.6, c), TUN_H * s ** 0.6
        if 0 < i < n and jit:
            y += jit * (h2(i, k, 3) - 0.5) * 2
            z += jit * (h2(i, k, 4) - 0.5) * 2
        if i in (0, n):
            z = -0.6
        pts.append((x, y, z))
    return pts

def build_skull(mb, rk, glow, gl, extra):
    """rk: the rock itself (shell, tunnel, faces, teeth, sockets, brows), an object of its own; mb: what stands on and in it."""
    n = 18
    xs = [-SKULL_X, -11.2, -9.5, -6.0, -2.0, 2.0, 6.0, 9.5, 11.2, SKULL_X]
    rings = [skull_ring(x, k, n, 0.12 if abs(x) == SKULL_X else 0.42) for k, x in enumerate(xs)]
    for k in range(len(xs) - 1):
        r0, r1 = rings[k], rings[k + 1]
        for i in range(n):
            q = [r0[i], r0[i + 1], r1[i + 1], r1[i]]
            zc = sum(p[2] for p in q) / 4
            r = h2(i, k, 7)
            if zc > 10.6 and vnoise(q[0][0] / 4.0 + 3.0, q[0][1] / 4.0, 8) > 0.42:
                col = GRASS[0] if r > 0.4 else GRASS[1]
            elif zc < 1.6:
                col = BONE_DK[(i + k) % 2 * 2]
            else:
                col = BONE[0] if r > 0.55 else BONE[1] if r > 0.2 else BONE[3]
                if i in (4, n - 5) and r < 0.75:
                    col = BONE_DK[0]                                    # the temples' shadowed band
            rk.face(q, col, away=((xs[k] + xs[k + 1]) / 2, 0.0, 3.0))
    # the tunnel's wall
    xi = [-SKULL_X, -7.0, -2.5, 2.5, 7.0, SKULL_X]
    arcs = [arch_ring(x, k, n, 0.0 if abs(x) == SKULL_X else 0.22) for k, x in enumerate(xi)]
    for k in range(len(xi) - 1):
        a0, a1 = arcs[k], arcs[k + 1]
        for i in range(n):
            q = [a0[i], a0[i + 1], a1[i + 1], a1[i]]
            ym, zm = sum(p[1] for p in q) / 4, sum(p[2] for p in q) / 4
            rk.face(q, ROCKS[(i * 2 + k) % 3] if h2(i, k, 9) > 0.3 else ROCK_DK[2], hint=(0.0, -ym, 2.2 - zm))
    for sgn in (1, -1):
        face, arch = rings[-1 if sgn > 0 else 0], arcs[-1 if sgn > 0 else 0]
        xf = sgn * SKULL_X
        for i in range(n):
            r = h2(i, 40 + sgn, 5)
            col = BONE[2] if r > 0.6 else BONE[0] if r > 0.25 else BONE[1]
            if i < 2 or i > n - 3:
                col = BONE[1] if r > 0.5 else BONE_DK[1]
            rk.face([face[i], face[i + 1], arch[i + 1], arch[i]], col, hint=(sgn, 0, 0))
        # the upper teeth round the mouth
        for i in range(4, n - 3):
            p = Vector(arch[i])
            tang = (Vector(arch[i + 1]) - Vector(arch[i - 1])).normalized()
            inw = Vector((0.0, -p.y, 2.4 - p.z)).normalized()
            hw = 0.42
            base = [p - tang * hw + Vector((sgn * -0.25, 0, 0)), p + tang * hw + Vector((sgn * -0.25, 0, 0)), p + tang * hw + Vector((sgn * 0.5, 0, 0)), p - tang * hw + Vector((sgn * 0.5, 0, 0))]
            tip = p + inw * (1.35 if i % 2 else 1.0) + Vector((sgn * 0.12, 0, 0))
            cc = BONE[2] if i % 2 else BONE[0]
            out = p - inw * 2.0
            for j in range(4):
                rk.face([base[j], base[(j + 1) % 4], tip], cc, away=tuple(p + inw * 0.4 + Vector((sgn * 0.1, 0, 0))))
        # eye sockets with embers deep in them, brows, the nose
        xe = xf + sgn * 0.05
        for ey in (-3.5, 3.5):
            turn = 0.35 if ey > 0 else -0.35
            pts = []
            for j in range(9):
                a = 2 * PI * j / 9
                u, v = 1.55 * math.cos(a), 1.3 * math.sin(a) * (1.0 if math.sin(a) < 0 else 0.86)
                pts.append((xe, ey + u * math.cos(turn) - v * math.sin(turn), 8.05 + u * math.sin(turn) + v * math.cos(turn)))
            rk.face(pts, SOCKET, hint=(sgn, 0, 0))
            glow.face([(xe + sgn * 0.03, ey + 0.62 * math.cos(2 * PI * j / 6), 7.95 + 0.55 * math.sin(2 * PI * j / 6)) for j in range(6)], EMBER, hint=(sgn, 0, 0))
            glow.face([(xe + sgn * 0.05, ey + 0.3 * math.cos(2 * PI * j / 6), 7.95 + 0.27 * math.sin(2 * PI * j / 6)) for j in range(6)], WARM2, hint=(sgn, 0, 0))
            inner, outer = (xf + sgn * 0.3, ey - math.copysign(1.9, ey), 9.25), (xf + sgn * 0.2, ey + math.copysign(1.9, ey), 10.0)
            beam(rk, inner, outer, 0.95, BONE[0], tw=0.75)
            beam(rk, (xf + sgn * 0.2, ey + math.copysign(2.1, ey), 6.9), (xf + sgn * 0.25, ey - math.copysign(0.4, ey), 6.25), 0.8, BONE[1], tw=0.6)
        for ny in (-1, 1):
            rk.face([(xe, ny * 0.1, 7.45), (xe, ny * 0.82, 6.3), (xe, ny * 0.16, 6.38)], SOCKET, hint=(sgn, 0, 0))
        # torches either side of the mouth
        for ty in (-5.7, 5.7):
            tx = xf + sgn * 1.3
            tz = ground(tx, ty)
            lathe(mb, [(0.16, tz - 0.3), (0.13, tz + 2.3), (0.3, tz + 2.6)], 6, [WOOD_DK, IRON], cx=tx, cy=ty, cap1=IRON_DK)
            lathe(glow, [(0.24, tz + 2.62), (0.2, tz + 2.95), (0.03, tz + 3.5)], 6, [EMBER, WARM2], cx=tx, cy=ty)
            obstacle(circle(6, 0.34, tx, ty), tz - 0.5, tz + 2.6)
    # what holds: the two halves either side of the tunnel, and the roof over it
    for e in (1, -1):
        side = [(-SKULL_X - 0.3, e * TUN_HW), (SKULL_X + 0.3, e * TUN_HW)] + [(x, e * table(SKULL_SEC, abs(x))[0]) for x in (SKULL_X + 0.3, 11.2, 9.5, 6.0, 0.0, -6.0, -9.5, -11.2, -SKULL_X - 0.3)]
        obstacle(side, -1.0, 14.0)
    prism(COLB, rect_poly(0.0, 0.0, 2 * SKULL_X + 0.6, 2 * TUN_HW), TUN_H + 0.2, 14.0, IRON, top=IRON, bottom=IRON)
    # green on the crown
    rnd = random.Random(9)
    for bx, by, br in ((-3.0, 2.5, 1.5), (2.2, -3.4, 1.3), (5.5, 4.6, 1.1), (-6.4, -2.2, 1.2), (0.5, 6.4, 1.0)):
        bush(mb, bx, by, table(SKULL_SEC, abs(bx))[1] * (1.0 - (by / 11.0) ** 2) ** 0.5 - 0.5, br, rnd)
    # the hoard along the tunnel's walls: heaps of gold, chests, a lantern overhead
    fz = ground(0.0, 0.0)
    for e in (1, -1):
        for hx, hr in ((-2.7, 1.5), (0.3, 1.9), (3.0, 1.4)):
            ball(gl, (hx, e * 4.15, fz + 0.1), hr, GOLD, n=8, m=4, squash=0.62)
        for cx, turn in ((-1.4, 18.0), (2.0, -25.0)):
            m = X(mb, place(cx, e * 3.15, fz - 0.05, turn if e > 0 else 180.0 - turn))
            box(m, -0.55, 0.55, -0.36, 0.36, 0.0, 0.5, WOOD[0], top=WOOD_DK)
            box(m, -0.58, 0.58, -0.39, 0.39, 0.5, 0.62, WOOD[3], top=WOOD_DK)
            for bx in (-0.4, 0.4):
                box(m, bx - 0.05, bx + 0.05, -0.4, 0.4, 0.0, 0.64, GOLD[3])
            box(m, -0.07, 0.07, -0.43, -0.36, 0.3, 0.5, GOLD[0])
        for j in range(5):
            ball(glow, (-3.4 + 1.7 * j, e * (3.3 + 0.25 * (j % 2)), fz + 0.75 + 0.3 * ((j * 3) % 2)), 0.13, [("22E6FF", "E61A1A", "4CF26A", "B859FF", "FFD933")[j]], n=5, m=3)
        obstacle(rect_poly(0.0, e * 3.6, 9.4, 1.5), fz - 1.0, fz + 2.6)
    beam(mb, (0.0, 0.0, TUN_H - 0.05), (0.0, 0.0, TUN_H - 1.0), 0.06, IRON)
    box(glow, -0.2, 0.2, -0.2, 0.2, TUN_H - 1.5, TUN_H - 1.0, WARM)
    box(mb, -0.26, 0.26, -0.26, 0.26, TUN_H - 1.0, TUN_H - 0.92, IRON, top=IRON_DK)
    extra["lamps"].append(("tunnel", (0.0, 0.0, TUN_H - 1.9)))

# ---------------------------------------------------------------- what stands on the sand and in the lagoon

PALMS = [
    # x, y, height: for x > 0; mirrored for blue (each its own object, rocking on its foot)
    (16.3, 7.9, 6.0), (16.0, -8.3, 5.4), (8.3, 11.9, 5.2),
    (6.0, 31.6, 6.2), (9.5, 32.3, 5.0), (6.2, -31.8, 5.6), (10.0, -32.0, 6.0),
    (43.5, 33.0, 6.5), (50.5, 31.0, 5.6), (38.5, 33.2, 5.0), (58.0, 29.5, 5.2), (44.0, -33.0, 6.0), (51.0, -30.5, 6.4), (37.5, -32.4, 5.2),
]
SPAWNS = [(47.5, 16.0), (47.5, -16.0), (47.5, 23.5), (47.5, -23.5), (41.0, 19.5), (41.0, -19.5)]     # for x > 0; mirrored for blue

def rowboat(m, oars=True):
    """An open boat about its middle, the bow at +y."""
    sec = [(-2.3, 0.55), (-1.2, 0.8), (0.0, 0.86), (1.2, 0.7), (2.25, 0.06)]
    def ring(y, w, inset=0.0):
        return [(-w + inset, y, 0.62), (-(w - inset) * 0.8, y, 0.24 + inset), (0.0, y, inset * 1.2), ((w - inset) * 0.8, y, 0.24 + inset), (w - inset, y, 0.62)]
    for (y0, w0), (y1, w1) in zip(sec, sec[1:]):
        a, b = ring(y0, w0), ring(y1, w1)
        ai, bi = ring(y0, w0, 0.07), ring(y1, w1, 0.07)
        for i in range(4):
            m.face([a[i], a[i + 1], b[i + 1], b[i]], WOOD[1] if i in (0, 3) else WOOD[3], away=(0.0, (y0 + y1) / 2, 0.9))
            m.face([ai[i], ai[i + 1], bi[i + 1], bi[i]], DECK[0] if i in (1, 2) else DECK[2], hint=UP)
        m.face([a[0], ai[0], bi[0], b[0]], WOOD_LT, hint=UP)
        m.face([a[4], ai[4], bi[4], b[4]], WOOD_LT, hint=UP)
    t = ring(*sec[0])
    m.face(t, WOOD[0], hint=(0, -1, 0))
    for y in (-1.0, 0.5):
        box(m, -0.74, 0.74, y - 0.14, y + 0.14, 0.4, 0.46, DECK[1])
    if oars:
        for s in (1, -1):
            beam(m, (s * 0.2, -1.4, 0.5), (s * 0.5, 1.5, 0.66), 0.07, WOOD_LT)
            box(m, s * 0.5 - 0.1, s * 0.5 + 0.1, 1.45, 2.0, 0.64, 0.68, WOOD_LT)

def build_dressing(root, deco, rk, glow, extra):
    objs = []
    for sx in (1, -1):
        S = Matrix.Scale(-1.0, 4, (1, 0, 0)) if sx < 0 else Matrix.Identity(4)
        d, g, dr = X(deco, S), X(glow, S), X(rk, S)
        col, col_lt, col_dk = team(sx)
        # rocks standing in the lagoon between beach and island
        for k, (x, y, r, h) in enumerate(((26.0, 13.2, 2.7, 3.4), (27.2, -12.4, 2.4, 2.8))):
            foot = strata_rock(dr, x, y, BED - 0.4, r, h + 0.4, random.Random(60 + k), ROCKS, GRASS[k], n=9, levels=4, taper=0.42, rough=0.27)
            obstacle([(sx * px, py) for px, py in foot], BED - 1.0, h)
            for j in range(3):
                a = 2.1 * j + k
                rock(dr, x + (r + 0.9) * math.cos(a), y + (r + 0.9) * math.sin(a), BED + 0.1, 0.55 - 0.1 * j, random.Random(70 + j + 4 * k), ROCKS, ROCK_DK)
        # boats drawn up on the beach
        for k, (x, y, turn) in enumerate(((34.6, 16.4, 62.0), (35.6, -16.2, 118.0))):
            Mb = place(x, y, ground(x, y) - 0.06, turn) @ Matrix.Rotation(math.radians(7.0), 4, "Y")
            rowboat(X(deco, S @ Mb))
            obstacle([(sx * (Mb @ Vector((px, py, 0.0))).x, (Mb @ Vector((px, py, 0.0))).y) for px, py in ((-0.8, -2.3), (0.8, -2.3), (0.75, 1.3), (0.0, 2.3), (-0.75, 1.3))], -0.6, 0.85)
        # a lookout by the stern: four legs, a floor under thatch, a lamp, the team's pennant
        tx, ty = 57.0, -27.6
        tz = ground(tx, ty)
        for i in range(4):
            a = PI / 4 + PI / 2 * i
            beam(d, (tx + 1.5 * math.cos(a), ty + 1.5 * math.sin(a), tz - 0.4), (tx + 1.0 * math.cos(a), ty + 1.0 * math.sin(a), tz + 7.9), 0.24, WOOD[3])
            b = a + PI / 2
            for zz in (2.4, 4.6):
                f = 1.5 - 0.5 * (zz + 0.4) / 8.3
                beam(d, (tx + f * math.cos(a), ty + f * math.sin(a), tz + zz), (tx + f * math.cos(b), ty + f * math.sin(b), tz + zz + 0.0), 0.13, WOOD[1], caps=(False, False))
            beam(d, (tx + 1.45 * math.cos(a), ty + 1.45 * math.sin(a), tz + 0.3), (tx + 1.2 * math.cos(b), ty + 1.2 * math.sin(b), tz + 4.6), 0.1, WOOD[0], caps=(False, False))
        box(d, tx - 1.55, tx + 1.55, ty - 1.55, ty + 1.55, tz + 5.9, tz + 6.1, WOOD[2], top=DECK[1])
        for i in range(4):
            a = PI / 4 + PI / 2 * i
            b = a + PI / 2
            beam(d, (tx + 2.1 * math.cos(a), ty + 2.1 * math.sin(a), tz + 6.95), (tx + 2.1 * math.cos(b), ty + 2.1 * math.sin(b), tz + 6.95), 0.1, WOOD_LT, caps=(False, False))
        lathe(d, [(2.5, tz + 7.7), (1.5, tz + 8.6), (0.5, tz + 9.6), (0.05, tz + 10.2)], 8, THATCH, cx=tx, cy=ty)
        lathe(d, [(0.05, tz + 7.95), (2.5, tz + 7.7)], 8, [THATCH[3]], cx=tx, cy=ty)
        box(g, tx - 0.17, tx + 0.17, ty - 0.17, ty + 0.17, tz + 7.0, tz + 7.4, WARM)
        box(d, tx - 0.03, tx + 0.03, ty - 0.03, ty + 0.03, tz + 7.4, tz + 7.9, IRON)
        obstacle(rect_poly(sx * tx, ty, 3.3, 3.3), tz - 0.6, tz + 7.0)
        extra["pennants"].append(((sx * tx, ty, tz + 11.6), col, col_dk))
        beam(deco, (sx * tx, ty, tz + 10.0), (sx * tx, ty, tz + 11.7), 0.08, WOOD_DK)
        # the anchor laid out on the sand between the gangplanks, its chain to the hull
        ax_, ay_ = 49.2, 1.2
        az = ground(ax_, ay_)
        beam(d, (ax_ - 1.3, ay_ - 0.5, az + 0.12), (ax_ + 1.2, ay_ + 0.4, az + 0.3), 0.2, IRON)
        beam(d, (ax_ - 1.4, ay_ - 1.5, az + 0.1), (ax_ - 1.25, ay_ + 0.5, az + 0.16), 0.2, IRON)
        beam(d, (ax_ + 1.0, ay_ - 0.25, az + 0.3), (ax_ + 1.3, ay_ + 1.0, az + 0.34), 0.14, WOOD[3])
        beam(d, (ax_ + 1.2, ay_ + 0.4, az + 0.3), (SHIP_X - 6.35, ay_ + 1.4, 2.6), 0.09, IRON_DK, caps=(False, False))
    # the bars: a fire ring on the south one, a drying rack on the north one (on the field's middle line)
    fz = ground(0.0, -31.2)
    for i in range(7):
        a = 2 * PI * i / 7
        rock(rk, 0.75 * math.cos(a), -31.2 + 0.75 * math.sin(a), fz + 0.1, 0.24, random.Random(90 + i), ROCKS, ROCK_DK, n=5)
    for i in range(3):
        a = 2.1 * i
        beam(deco, (0.5 * math.cos(a), -31.2 + 0.5 * math.sin(a), fz + 0.08), (-0.35 * math.cos(a), -31.2 - 0.35 * math.sin(a), fz + 0.5), 0.14, WOOD_XDK)
    lathe(glow, [(0.3, fz + 0.2), (0.2, fz + 0.7), (0.02, fz + 1.25)], 6, [EMBER2, EMBER], cy=-31.2)
    obstacle(circle(8, 1.0, 0.0, -31.2), fz - 0.6, fz + 0.7)
    rz = ground(0.0, 33.4)
    for px in (-1.3, 1.3):
        beam(deco, (px - 0.25, 33.1, rz - 0.3), (px, 33.4, rz + 2.1), 0.1, WOOD[3])
        beam(deco, (px + 0.25, 33.7, rz - 0.3), (px, 33.4, rz + 2.1), 0.1, WOOD[3])
    beam(deco, (-1.5, 33.4, rz + 2.05), (1.5, 33.4, rz + 2.05), 0.08, WOOD_LT)
    for i in range(6):
        fx = -1.05 + 0.42 * i
        two_sided(deco, [(fx - 0.11, 33.4, rz + 2.0), (fx + 0.11, 33.4, rz + 2.0), (fx + 0.05, 33.4, rz + 1.35), (fx - 0.05, 33.4, rz + 1.35)], ("8FB4D9", "A9C9E8", "6F8496")[i % 3], n=(0, -1, 0))
    obstacle(rect_poly(0.0, 33.4, 3.2, 0.9), rz - 0.6, rz + 2.1)
    # the palms on the sand
    k = 0
    for sx in (1, -1):
        for x, y, h in PALMS:
            k += 1
            mb = MB()
            rnd = random.Random(int(x * 7 + y * 13) + 500)
            turn = rnd.uniform(0.0, 360.0)
            palm(mb, (Matrix.Scale(-1.0, 4, (1, 0, 0)) if sx < 0 else Matrix.Identity(4)) @ Matrix.Rotation(math.radians(turn), 4, "Z"), h, rnd)
            z = ground(x, y)
            objs.append(mb.build("DECO_%s_sway_palm_%02d" % (N_, k), loc=(sx * x, y, z), parent=root))
            obstacle(circle(6, 0.42, sx * x, y), z - 0.6, z + 4.0)
    # the pennants: each its own object, hinged where it is tied
    for k, (at, col, col_dk) in enumerate(extra["pennants"]):
        mb = MB()
        two_sided(mb, [(0.0, 0.0, 0.0), (0.0, 0.0, -0.85), (0.0, 2.5, -0.5)], col, col_dk, n=(1, 0, 0))
        objs.append(mb.build("DECO_%s_wave_pennant_%02d" % (N_, k + 1), loc=at, parent=root))
    return objs

PROPS = [
    # kind, x, y, turn: for x > 0; mirrored for blue
    ("barrel", 52.5, -1.7, 10.0), ("barrel", 52.6, 1.0, 40.0), ("crate", 51.0, 2.4, 15.0), ("keg", 51.2, -0.3, 0.0), ("ball", 50.0, -2.4, 0.0),
    ("crate", 41.0, 31.0, 20.0), ("barrel", 42.4, 32.0, 0.0), ("buoy", 41.5, -31.2, 0.0), ("keg", 42.8, -32.0, 30.0),
    ("chest", 14.6, 7.6, 25.0), ("keg", 15.2, 9.4, 0.0), ("barrel", 14.5, -7.5, 0.0), ("crate", 15.5, -5.8, 35.0),
    ("crate", 3.2, 31.2, 12.0), ("basket", 1.9, 32.2, 0.0), ("keg", 3.0, -31.6, 0.0), ("ball", 2.0, -30.2, 0.0),
    ("buoy", 24.5, 3.5, 0.0), ("buoy", 28.5, -5.5, 0.0),
]

def prop_mesh(kind, k):
    """A loose prop about its own foot (origin on the ground, middle of its base)."""
    mb = MB()
    if kind == "barrel":
        lathe(mb, [(0.36, 0.0), (0.4, 0.14), (0.41, 0.2), (0.45, 0.5), (0.45, 0.56), (0.41, 0.86), (0.4, 0.92), (0.36, 1.05)], 10,
              [WOOD[0], IRON, WOOD[2], IRON, WOOD[2], IRON, WOOD[0]], cap0=WOOD_DK, cap1=WOOD[3])
    elif kind == "keg":
        lathe(mb, [(0.24, 0.0), (0.29, 0.12), (0.3, 0.17), (0.32, 0.34), (0.3, 0.51), (0.29, 0.56), (0.24, 0.68)], 8, [DECK[2], IRON, DECK[0], DECK[0], IRON, DECK[2]],
              cap0=WOOD_DK, cap1=DECK[1])
        box(mb, -0.05, 0.05, -0.05, 0.05, 0.68, 0.76, WOOD_DK)
    elif kind == "crate":
        s = 0.95
        box(mb, -s / 2, s / 2, -s / 2, s / 2, 0.0, s, DECK[0] if k % 2 else DECK[2], top=DECK[1])
        for sx in (-1, 1):
            for sy in (-1, 1):
                box(mb, sx * (s / 2 + 0.02), sx * (s / 2 - 0.1), sy * (s / 2 + 0.02), sy * (s / 2 - 0.1), 0.0, s + 0.02, WOOD_DK)
        box(mb, -s / 2 - 0.02, s / 2 + 0.02, -0.06, 0.06, 0.0, s + 0.02, WOOD[3])
    elif kind == "chest":
        box(mb, -0.52, 0.52, -0.34, 0.34, 0.0, 0.46, WOOD[0], top=WOOD_DK)
        box(mb, -0.55, 0.55, -0.37, 0.37, 0.46, 0.6, WOOD[3])
        box(mb, -0.5, 0.5, -0.3, 0.3, 0.6, 0.7, WOOD[3], top=WOOD[0])
        for bx in (-0.38, 0.38):
            box(mb, bx - 0.05, bx + 0.05, -0.38, 0.38, 0.0, 0.72, GOLD[3], top=GOLD[0])
        box(mb, -0.08, 0.08, -0.41, -0.34, 0.28, 0.5, GOLD[0])
    elif kind == "ball":
        ball(mb, (0.0, 0.0, 0.3), 0.3, [IRON_DK, IRON, "47494F"], n=7, m=5)
    elif kind == "buoy":
        lathe(mb, [(0.14, 0.0), (0.42, 0.22), (0.46, 0.45), (0.34, 0.75), (0.12, 1.0), (0.1, 1.28)], 8, ["F2801A", SAIL, "F2801A", IRON, IRON], cap0=IRON, cap1=IRON_DK)
        box(mb, -0.14, 0.14, -0.14, 0.14, 1.28, 1.36, WARM2)
    elif kind == "basket":
        lathe(mb, [(0.3, 0.0), (0.4, 0.22), (0.42, 0.5)], 8, [THATCH[2], THATCH[1]], cap0=THATCH[3])
        lathe(mb, [(0.3, 0.06), (0.36, 0.44), (0.42, 0.5)], 8, [THATCH[3], THATCH[0]], inward=True, cap0="6F8496")
    return mb

def build_props(root):
    objs, spots, count = [], [], {}
    for sx in (1, -1):
        for k, (kind, x, y, turn) in enumerate(PROPS):
            count[kind] = count.get(kind, 0) + 1
            ob = prop_mesh(kind, k).build("BRK_%s_%02d" % (kind, count[kind]), loc=(sx * x, y, height(x, y) + 0.03), parent=root)
            ob.rotation_euler = (0.0, 0.0, math.radians(turn if sx > 0 else 180.0 - turn))
            objs.append(ob)
            spots.append((sx * x, y))
    return objs, spots

# ---------------------------------------------------------------- beyond the rim: the waterfall, the jungle, huts and towers, ships at anchor

def hut(mb, glow, M, rnd):
    """A hut on stilts under thatch, a lit window, a ladder."""
    m, g = X(mb, M), X(glow, M)
    for sx in (-1.4, 1.4):
        for sy in (-1.2, 1.2):
            beam(m, (sx * 1.1, sy * 1.1, -1.5), (sx, sy, 1.8), 0.18, WOOD[3])
    box(m, -1.8, 1.8, -1.6, 1.6, 1.8, 1.98, WOOD[2], top=DECK[1])
    box(m, -1.5, 1.5, -1.3, 1.3, 1.98, 3.7, WOOD[0] if rnd.random() < 0.5 else WOOD[1])
    g.face([(-0.5, -1.33, 2.6), (0.4, -1.33, 2.6), (0.4, -1.33, 3.3), (-0.5, -1.33, 3.3)], WARM2, hint=(0, -1, 0))
    m.face([(0.75, -1.33, 1.98), (1.35, -1.33, 1.98), (1.35, -1.33, 3.3), (0.75, -1.33, 3.3)], WOOD_XDK, hint=(0, -1, 0))
    lathe(m, [(2.5, 3.55), (1.5, 4.5), (0.3, 5.5), (0.04, 5.9)], 4, THATCH, a0=PI / 4)
    lathe(m, [(0.04, 3.7), (2.5, 3.55)], 4, [THATCH[3]], a0=PI / 4)
    for s in (-0.25, 0.25):
        beam(m, (1.05 + s, -1.75, -1.4), (1.05 + s, -1.62, 1.98), 0.07, WOOD_LT)
    for k in range(6):
        beam(m, (0.8, -1.73 + 0.02 * k, -1.0 + 0.5 * k), (1.3, -1.73 + 0.02 * k, -1.0 + 0.5 * k), 0.06, WOOD_LT, caps=(False, False))

def tower(mb, glow, x, y, z, h, r, ruined=False):
    """A watchtower of pale stone on a headland: a fire in its crown."""
    lathe(mb, [(r * 1.12, z - 2.0), (r, z + h * 0.25), (r * 0.9, z + h), (r * 1.08, z + h + 0.4), (r * 1.08, z + h + 1.1)], 10, ["B5AD98", "D8D1BE", "8C7F6B", "B5AD98"], cx=x, cy=y)
    lathe(mb, [(r * 0.85, z + h + 0.5), (r * 1.08, z + h + 1.1)][::-1][::-1], 10, ["8C7F6B"], cx=x, cy=y, inward=True, cap0="6F6A5C")
    for i in range(0 if ruined else 5):
        a = 2 * PI * i / 5
        box(mb, x + r * math.cos(a) - 0.35, x + r * math.cos(a) + 0.35, y + r * math.sin(a) - 0.35, y + r * math.sin(a) + 0.35, z + h + 1.1, z + h + 1.8, "D8D1BE")
    for i in range(3):
        a = 2.1 * i + 0.5
        mb.face([(x + r * 0.97 * math.cos(a - 0.12), y + r * 0.97 * math.sin(a - 0.12), z + h * 0.55), (x + r * 0.97 * math.cos(a + 0.12), y + r * 0.97 * math.sin(a + 0.12), z + h * 0.55),
                 (x + r * 0.95 * math.cos(a + 0.12), y + r * 0.95 * math.sin(a + 0.12), z + h * 0.55 + 1.1), (x + r * 0.95 * math.cos(a - 0.12), y + r * 0.95 * math.sin(a - 0.12), z + h * 0.55 + 1.1)],
                SOCKET, away=(x, y, z + h * 0.55))
    if not ruined:
        lathe(glow, [(0.7, z + h + 0.6), (0.5, z + h + 1.5), (0.05, z + h + 2.6)], 6, [EMBER2, EMBER], cx=x, cy=y)

def far_ship(mb, M, dark):
    """A ship at anchor, seen from far: hull, castles, two masts under sail."""
    m = X(mb, M)
    for i in range(len(ST) - 1):
        (y0, w0), (y1, w1) = ST[i], ST[i + 1]
        ym = (y0 + y1) / 2
        top = AFT_Z + 0.9 if ym < -DECK_Y else FORE_Z + 0.9 if ym > DECK_Y else DECK_Z + BULWARK
        for side in (1, -1):
            for k in range(len(PROFILE) - 1):
                (z0, f0), (z1, f1) = PROFILE[k], PROFILE[k + 1]
                m.face([(side * w0 * f0, y0, z0), (side * w1 * f0, y1, z0), (side * w1 * f1, y1, z1), (side * w0 * f1, y0, z1)], STRAKE[k], hint=(side, 0, 0))
            m.face([(side * w0, y0, DECK_Z), (side * w1, y1, DECK_Z), (side * w1, y1, top), (side * w0, y0, top)], dark if i % 2 else WOOD[2], hint=(side, 0, 0))
        m.face([(-w0, y0, top), (w0, y0, top), (w1, y1, top), (-w1, y1, top)], DECK[2], hint=UP)
    y0, w0 = ST[0]
    m.face([(-w0 * 0.8, y0, -0.9), (w0 * 0.8, y0, -0.9), (w0, y0, AFT_Z + 0.9), (-w0, y0, AFT_Z + 0.9)], WOOD[0], hint=(0, -1, 0))
    mast(m, 15.6, FORE_Z, 16.5, dark, WOOD_XDK)
    mast(m, -15.6, AFT_Z, 14.5, dark, WOOD_XDK, yard=(10.6, 7.6))
    tube(m, [(0.0, 22.0, FORE_Z + 0.9), (0.0, 27.5, FORE_Z + 2.6), (0.0, 32.0, FORE_Z + 4.1)], 0.26, 6, WOOD[1], rs=[0.3, 0.24, 0.13])
    two_sided(m, [(0.0, 31.1, FORE_Z + 4.3), (0.0, 16.6, FORE_Z + 14.0), (0.0, 17.2, FORE_Z + 3.2)], SAIL, SAIL_DK, n=(1, 0, 0))

def build_scenery(root, rk, glow):
    objs = []
    rnd = random.Random(2024)
    far_mb = MB()
    n = len(OUTLINE)
    # the waterfall down the north wall into the lagoon, the stream that feeds it: its own object, for the falls' shader
    falls_mb = MB()
    cols_i = sorted((i for i in range(n) if abs(OUTLINE[i][0]) < 3.3 and OUTLINE[i][1] > 0), key=lambda i: OUTLINE[i][0])
    rows = []
    for k in range(len(CLIFF_RINGS)):
        rows.append([Vector(CLIFF_RINGS[k][i]) + Vector((-OUT_N[i][0] * 0.32, -OUT_N[i][1] * 0.32, 0.14)) for i in cols_i])
    for k in range(len(rows) - 1):
        for j in range(len(cols_i) - 1):
            a, b, c, d = rows[k][j], rows[k][j + 1], rows[k + 1][j + 1], rows[k + 1][j]
            mid = (a + c) / 2
            for u in range(3):
                p0, p1, p2, p3 = a.lerp(b, u / 3), a.lerp(b, (u + 1) / 3), d.lerp(c, (u + 1) / 3), d.lerp(c, u / 3)
                falls_mb.face([p0, p1, p2, p3], FALLS[(3 * j + u) * 3 % len(FALLS) if h2(3 * j + u, k // 3, 6) > 0.12 else 2], hint=(0, -1, 0.5))
    lip = rows[-1]
    xl, xr, yl = lip[0].x, lip[-1].x, lip[0].y
    prev = (xl, xr, yl, lip[0].z)
    for k in range(1, 13):
        y = yl + 4.0 * k
        cx = 5.0 * math.sin(k * 0.55)
        w = (xr - xl) / 2 * (1.0 - 0.045 * k)
        cur = (cx - w, cx + w, y, far(cx, y) + 0.22)
        falls_mb.face([(prev[0], prev[2], prev[3]), (prev[1], prev[2], prev[3]), (cur[1], cur[2], cur[3]), (cur[0], cur[2], cur[3])], FALLS[1] if k % 2 else FALLS[3], hint=UP)
        prev = cur
    foot = rows[0]
    fy = min(p.y for p in foot) - 0.3
    falls_mb.face([(3.9 * math.cos(2 * PI * i / 9) * (1.0 + 0.2 * (i % 2)), fy - 1.2 + 2.3 * math.sin(2 * PI * i / 9) * (1.0 + 0.2 * (i % 2)), WATER_Z + 0.05) for i in range(9)], FOAM, hint=UP)
    falls_mb.face([(2.2 * math.cos(2 * PI * i / 7), fy - 0.6 + 1.3 * math.sin(2 * PI * i / 7), WATER_Z + 0.09) for i in range(7)], FALLS[2], hint=UP)
    objs.append(falls_mb.build("DECO_%s_falls" % N_, parent=root))
    mk("MK_MIST_01", (0.0, fy - 0.4, 0.6), parent=root)

    # rocks strewn on the reef, stacks off it
    for i in range(0, n, 2):
        x, y = OUTLINE[i]
        if land(x, y) > 0.3:
            continue
        o = rnd.uniform(0.8, 5.5)
        rock(rk, x + OUT_N[i][0] * o, y + OUT_N[i][1] * o, rim(x, y) * rnd.uniform(0.35, 0.8), rnd.uniform(0.7, 1.7), rnd, ROCK_DK, ROCK_DK, n=7, tall=rnd.uniform(0.9, 1.7))
    for x, y, r, h in ((-47.0, -57.0, 5.0, 10.0), (43.0, -64.0, 4.0, 7.5), (16.0, -112.0, 7.0, 13.0), (-88.0, -150.0, 9.0, 16.0), (120.0, -190.0, 11.0, 20.0), (-12.0, -72.0, 2.6, 4.2)):
        strata_rock(rk, x, y, SEA_BED, r, h - SEA_BED, rnd, ROCKS, GRASS[rnd.randrange(3)], n=9, levels=max(4, int(h / 2.2)), taper=0.6, rough=0.2)
    # the jungle on the land: palms along the rim, round trees and brush behind
    palms = trees = brush = 0
    for _ in range(2600):
        x, y = rnd.uniform(-190.0, 190.0), rnd.uniform(-150.0, 170.0)
        d = outline_sd(x, y)
        if d < 6.5 or land(x, y) < 0.92 or abs(x) < 9.0 and y > 0 and d < 60.0:
            continue
        z = far(x, y)
        if z < 1.5 or abs(far(x + 1.5, y) - z) + abs(far(x, y + 1.5) - z) > 1.9:
            continue
        near = d < 45.0
        pick = rnd.random()
        if near and pick < 0.34 and palms < 110:
            palm(far_mb, place(x, y, z, rnd.uniform(0, 360)), rnd.uniform(4.6, 7.4), rnd, fronds=6, nuts=False)
            palms += 1
        elif pick < (0.7 if near else 0.45) and trees < 330:
            h, r = rnd.uniform(1.8, 4.2), rnd.uniform(1.7, 3.4) * (1.0 if near else 1.5)
            if near:
                lathe(far_mb, [(0.24, z - 0.3), (0.16, z + h)], 5, [WOOD[3]], cx=x, cy=y)
            cols = [JUNGLE[rnd.randrange(4)], JUNGLE[rnd.randrange(4)], GRASS[rnd.randrange(4)]]
            ball(far_mb, (x, y, z + h + r * 0.45), r, cols, n=6, m=4, squash=0.8)
            if rnd.random() < 0.5:
                ball(far_mb, (x + r * 0.7, y + r * 0.3, z + h + r * 0.1), r * 0.7, cols[::-1], n=6, m=4, squash=0.8)
            trees += 1
        elif d < 26.0 and brush < 110:
            ball(far_mb, (x, y, z + 0.3), rnd.uniform(0.7, 1.3), [JUNGLE[rnd.randrange(4)], GRASS[rnd.randrange(4)]], n=5, m=3, squash=0.75)
            brush += 1
    # huts over the cove, towers on the headlands
    for x, y, turn in ((-24.0, 49.5, 12.0), (27.0, 51.0, -18.0), (-47.0, 46.5, 40.0), (53.0, 44.0, -35.0), (76.5, 14.0, -80.0), (-77.0, -6.0, 95.0)):
        hut(far_mb, glow, place(x, y, far(x, y) + 0.9, turn), rnd)
    tower(far_mb, glow, 84.0, -38.0, far(84.0, -38.0), 15.0, 3.3)
    tower(far_mb, glow, -83.0, -42.0, far(-83.0, -42.0), 8.5, 3.0, ruined=True)
    objs.append(far_mb.build("DECO_%s_far" % N_, parent=root))
    # ships at anchor and a boat on the swell (each rocks on the water); gulls
    for k, (x, y, turn, dark) in enumerate(((-64.0, -150.0, 62.0, "3A3836"), (112.0, -250.0, -118.0, "5A1618"))):
        mb = MB()
        far_ship(mb, Matrix.Rotation(math.radians(turn), 4, "Z") @ Matrix.Translation((0, 0, -1.6)), dark)
        objs.append(mb.build("DECO_%s_sway_ship_%02d" % (N_, k + 1), loc=(x, y, WATER_Z), parent=root))
    for k, (x, y, turn) in enumerate(((19.0, -49.0, 40.0), (-26.0, -52.0, -70.0))):
        mb = MB()
        rowboat(X(mb, Matrix.Rotation(math.radians(turn), 4, "Z") @ Matrix.Translation((0, 0, -0.2))))
        objs.append(mb.build("DECO_%s_sway_boat_%02d" % (N_, k + 1), loc=(x, y, WATER_Z), parent=root))
    for k in range(7):
        mb = MB()
        box(mb, -0.09, 0.09, -0.3, 0.3, -0.07, 0.07, SAIL)
        for s in (1, -1):
            two_sided(mb, [(s * 0.08, 0.16, 0.02), (s * 0.08, -0.14, 0.02), (s * 0.62, -0.1, 0.17), (s * 0.6, 0.12, 0.17)], SAIL, "C9CCCF", n=UP)
            two_sided(mb, [(s * 0.6, 0.12, 0.17), (s * 0.62, -0.1, 0.17), (s * 1.12, -0.16, 0.05)], "C9CCCF", "9A9EA2", n=UP)
        box(mb, -0.04, 0.04, 0.3, 0.42, -0.03, 0.03, "F2C230")
        objs.append(mb.build("DECO_%s_gull_%02d" % (N_, k + 1), loc=(6.0 * math.cos(k * 0.9), 6.0 * math.sin(k * 0.9), 19.0 + 1.3 * (k % 3)), parent=root))
    return objs, palms, trees

# ---------------------------------------------------------------- checks and the build

def drive_check():
    """A coarse copy of the bots' grid over the heights: every start and both decks in one piece."""
    c = 2.5
    nx, ny = int(2 * HX / c), int(2 * HY / c)
    hs, open_ = {}, set()
    for j in range(ny):
        for i in range(nx):
            x, y = -HX + c * (i + 0.5), -HY + c * (j + 0.5)
            ax = abs(x)
            if outline_sd(x, y) > -1.3 or foot_dist(x, y) < 1.3:
                continue
            lane = abs(abs(y) - PLANK_Y) <= PLANK_HW - 1.1
            if lane and PLANK_X0 <= ax <= SHIP_X:
                h = max(min(plank_z(ax), DECK_Z), ground(x, y))
            elif deck_at(x, y, 1.4):
                h = DECK_Z
            elif on_bridge(x, y, 1.1):
                h = max(bridge_z(ax), ground(x, y))
            elif in_hull(x, y, 1.3) or (PLANK_X0 + 5.0 < ax <= SHIP_X and abs(abs(y) - PLANK_Y) <= PLANK_HW + 1.1) \
                    or (BR_TOP[0][0] + 3.0 < ax < BR_TOP[-1][0] - 3.0 and abs(abs(y) - BR_Y) <= BR_HW + 1.1):
                continue
            else:
                h = ground(x, y)
            open_.add((i, j))
            hs[(i, j)] = h
    def cell(x, y):
        return int((x + HX) / c), int((y + HY) / c)
    start = cell(*SPAWNS[0])
    seen, todo = {start}, [start]
    while todo:
        i, j = todo.pop()
        for di in (-1, 0, 1):
            for dj in (-1, 0, 1):
                q = (i + di, j + dj)
                if q in open_ and q not in seen and abs(hs[q] - hs[(i, j)]) <= 1.1:
                    seen.add(q)
                    todo.append(q)
    goals = [(sx * x, y) for sx in (1, -1) for x, y in SPAWNS + [(SHIP_X, 0.0), (0.0, 0.0), (0.0, 29.0), (0.0, -29.0)]]
    lost = [g for g in goals if cell(*g) not in seen]
    return len(open_), len(open_ - seen), lost

def foot_mirror(sx):
    """The middles of one half's obstacles, x counted away from the middle of the field."""
    out = []
    for q in FOOT:
        cx, cy = sum(p[0] for p in q) / len(q), sum(p[1] for p in q) / len(q)
        if abs(cx) > 1e-6 and (cx > 0) == (sx > 0):
            out.append((round(abs(cx), 2), round(cy, 2)))
    return out

def main():
    global COLB
    L.new_scene()
    root = mk("ARENA_%s" % N_, (0, 0, 0), display="PLAIN_AXES", size=3.0)
    mk("MK_ARENA_CENTER", (0, 0, 0), parent=root)
    COLB = MB()
    extra = dict(pennants=[], lamps=[])
    objs = []
    ground_ob, n_ground = build_ground(root)
    objs.append(ground_ob)
    objs.append(build_cliff(root))
    land_ob, n_land = build_far_land(root)
    objs.append(land_ob)
    objs.append(build_walls(root))
    water_ob, n_water = build_water(root)
    solid, deco, glow, gl = MB(), MB(), MB(), MB()
    for sx in (1, -1):
        build_ship(sx, solid, deco, glow, root, extra)
        for e in (1, -1):
            build_plank(sx, e, solid, deco)
            build_bridge(sx, e, solid, deco)
    rk = MB()      # the bare rock in sight of the field, its own object: PrototypeBuilder.CtfPirate.cs draws _rock (and _cliff) as rock
    build_skull(deco, rk, glow, gl, extra)
    objs += build_dressing(root, deco, rk, glow, extra)
    o, palms, trees = build_scenery(root, rk, glow)
    objs += o
    o, prop_spots = build_props(root)
    objs += o
    objs.append(solid.build("SOLID_%s_decks" % N_, parent=root))
    objs.append(deco.build("DECO_%s_base" % N_, parent=root))
    objs.append(rk.build("DECO_%s_rock" % N_, parent=root))
    objs.append(glow.build("DECO_%s_glow_lights" % N_, parent=root))
    objs.append(gl.build("DECO_%s_gloss_gold" % N_, parent=root))
    objs.append(COLB.build("COL_%s_obstacles" % N_, parent=root))
    assert not L._P["new"], "palette untouched"

    # the markers: the flags' places on the decks, the starts on the beaches facing the field, lamps and mist
    for name, sx in (("RED", 1), ("BLUE", -1)):
        mk("MK_%s_BASE" % name, (sx * SHIP_X, 0.0, DECK_Z), parent=root)
        for k, (x, y) in enumerate(SPAWNS):
            spawn_marker("MK_%s_SPAWN_%02d" % (name, k + 1), sx * x, y, ground(x, y), (-sx, 0.0), root)
    for name, at in extra["lamps"]:
        mk("MK_LAMP_%s" % name, at, parent=root)
    mk("MK_GULLS", (0.0, -6.0, 0.0), parent=root)

    room = min(min(foot_dist(x, y), built_dist(x, y)) for x, y in SPAWNS)
    apart = min(math.hypot(a[0] - b[0], a[1] - b[1]) for i, a in enumerate(SPAWNS) for b in SPAWNS[i + 1:])
    edge = min(-outline_sd(x, y) for x, y in SPAWNS)
    dry = min(-sand_d(x, y) for x, y in SPAWNS)
    assert room > 3.0 and apart >= 6.0 and edge > 3.0 and dry > 2.0, "starts: %.1f m to an obstacle, %.1f m apart, %.1f m to the wall, %.1f m to the water" % (room, apart, edge, dry)
    starts = [(sx * x, y) for sx in (1, -1) for x, y in SPAWNS]
    prop_room = min(min(math.hypot(px - x, py - y) for x, y in starts) for px, py in prop_spots)
    bad = [(px, py) for px, py in prop_spots if math.hypot(abs(px) - SHIP_X, py) < 8.7 or foot_dist(px, py) < 0.65 or built_dist(px, py) < 0.7 or outline_sd(px, py) > -1.5]
    assert prop_room > 3.0 and not bad, "a loose prop on a start, a deck or in something solid: %s" % bad
    n_open, cut_off, lost = drive_check()
    assert not lost, "no way to %s" % lost
    red, blue = sorted(foot_mirror(1)), sorted(foot_mirror(-1))
    assert len(red) == len(blue) and all(abs(a[0] - b[0]) + abs(a[1] - b[1]) < 0.01 for a, b in zip(red, blue)), "the obstacles are not mirrored"

    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND, compress=False)
    per, total = L.stats()
    export_fbx(OUT_FBX)
    print("EXPORTED", OUT_FBX, os.path.getsize(OUT_FBX))
    rep = dict(fbx=OUT_FBX, tris_total=total, per_object=per, ground_tris=n_ground, land_tris=n_land, water_tris=n_water, palms=palms + 2 * len(PALMS), trees=trees,
               obstacles=len(FOOT), loose_props=len(prop_spots),
               field=dict(half=[HX, HY], bed=BED, water=WATER_Z, deck=DECK_Z, ships=[[SHIP_X, 0.0], [-SHIP_X, 0.0]], gangplanks=dict(foot=PLANK_X0, top=PLANK_X1, side=PLANK_Y, half_width=PLANK_HW),
                          bridges=dict(side=BR_Y, half_width=BR_HW, top=BR_TOP), tunnel=dict(half_width=TUN_HW, height=TUN_H, faces=SKULL_X)),
               starts=dict(each_side=len(SPAWNS), clearance=round(room, 2), apart=round(apart, 2), to_wall=round(edge, 2)),
               drive=dict(open_cells=n_open, cut_off=cut_off, unreachable_goals=len(lost)),
               objects=[x.name for x in objs] + [water_ob.name], markers=[o.name for o in bpy.data.objects if o.name.startswith("MK_")])
    json.dump(rep, open(OUT_REPORT, "w"), indent=1)
    print("TRIS", total, "GROUND", n_ground, "LAND", n_land, "WATER", n_water, "PALMS", palms, "TREES", trees, "OBSTACLES", len(FOOT), "PROPS", len(prop_spots),
          "START ROOM %.1f" % room, "OPEN", n_open, "CUT OFF", cut_off)
    print("REPORT", OUT_REPORT)

main()
