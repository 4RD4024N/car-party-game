# -*- coding: utf-8 -*-
# SumoMarket.py - SUMO "Yuzen Pazar" (Thai floating market, bright morning): the whole map as one prefixed model.
# Retheme of Map_Sumo_06_islands: the four islets are moored market barges (same centres, radius, spawns, rmax), the
# bridges between them are arched wooden canal bridges, the open lagoon in the middle is the canal the long-tail boat
# laps every 30 s. Water sits 0.8 m under the decks (the splash is seen before the mode's elimination 3 m down).
#
# Run:  blender -b --factory-startup --python ArtSource/Maps/_build/SumoMarket.py
#       env SM_RENDER=1 also renders previews (ArtSource/Renders/sumomarket_*.png, 512 x 384, Cycles 16 spp)
# Out:  Assets/_Game/Art/Arenas/SumoMarket.fbx, ArtSource/Maps/SumoMarket.blend, ArtSource/Maps/_build/sumomarket_report.json
#
# Hierarchy (Blender; Unity sees x -> -x, y -> -z):
#   ARENA_06_market (root, origin = arena centre at deck height)
#     MK_ARENA_CENTER
#     BARGE_<k> (k = E N W S; heave pivot)       ROAD_SumoMarketBarge_<k>_deck / _mat, SOLID_SumoMarketBarge_<k>_rim,
#                                                SOLID_SumoMarketParasol_<k>_<i>_stand, DECO_SumoMarketBarge_<k>_hull / _paint,
#                                                PARASOL_<k>_<i> (spin pivot) -> DECO canopy, LANTERN_* (sway pivots),
#                                                MK_SPAWN_<n>
#     BRIDGE_<a>_<b> (tilt pivot)                ROAD_SumoMarketBridge_<a>_<b>, SOLID_..._posts, DECO_..._under/_rope, LANTERN_*
#     BOAT (lap pivot, at its mooring)           SOLID_SumoMarketBoat_hull, DECO_SumoMarketBoat_*, PROP (spin pivot), MK_BOAT_BOW
#     BRK_crate_<n>                              SumoMarketCrate breakables (fruit crates)
#     WATER_SumoMarket_water                     the canal water plane
#     DECO_SumoMarketStilts_*, DECO_SumoMarket_env_*   backdrop: stilt houses, shore, temple, trees, moored boats, clouds
import bpy, math, os, sys, json, random
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Arenas", "_build"))
import build_bomb_factory as F  # noqa: E402  (snaps every colour to an existing palette cell; the palette never changes)
import crowd_lib as CL  # noqa: E402  (the shared spectator)
A = F.A

OUT_FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas", "SumoMarket.fbx")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "SumoMarket.blend")
OUT_REPORT = os.path.join(HERE, "sumomarket_report.json")
OUT_REN = os.path.join(BASE, "ArtSource", "Renders")

UP = (0, 0, 1)
DN = (0, 0, -1)

# ------------------------------------------------------------------ layout (exactly the islands arena's)
RIS = 11.0
DEL = math.asin(3.5 / RIS)
OLD_RIS = 8.0
SPAN = 30.0 - 2 * OLD_RIS * math.cos(math.asin(3.5 / OLD_RIS))   # 15.61 m
D = SPAN + 2 * RIS * math.cos(DEL)                                   # centre to centre of neighbours
RC = D / math.sqrt(2)                                                # 25.79 m
C = {"E": (RC, 0.0), "N": (0.0, RC), "W": (-RC, 0.0), "S": (0.0, -RC)}
PAIRS = [("E", "N"), ("N", "W"), ("W", "S"), ("S", "E")]
RMAX = RC + RIS
WATER_Z = -0.8
RIM_W, RIM_H = 0.6, 0.08
BOAT_R = 13.0          # the boat's lap radius round the lagoon (hull side 0.19 m off the barge rims)

# ------------------------------------------------------------------ palette (real cells)
WOOD = ["#B07A45", "#C48D55", "#B07A45", "#997040"]
WOOD_D = "#6E4330"
WOOD_DD = "#4B3524"
WOOD_K = "#38261A"
RED = "#A82A22"
RED_L = "#C8403A"
TEAL = "#4AA58E"
YEL = "#E8C547"
GOLD = "#D9B226"
WHITE = "#F2F2ED"
RATTAN = ["#DBB85C", "#B89966"]
BAMBOO = ["#C8B88C", "#B8A56A"]
TERRA = "#C46A45"
LEAF = ["#4A8442", "#3A7A3A", "#5C9E4D", "#6FAE59"]
WATER = "#4AA58E"
ROPE = "#8A6A38"
SKIN = ["#FADBBD", "#C46A45", "#C48D55"]
STRAW = "#DBB85C"
FRUIT = {"mango": ["#FFCC33", "#F5CC1A", "#E0B030"], "dragon": ["#F2268C", "#F0B8C0", "#F2268C"],
         "rambutan": ["#CC1F1A", "#E63326", "#A82A22"], "lime": ["#8FC35A", "#6FAE59", "#C8D88A"]}
CANOPY = {"E": ("#E63326", "#FAD940"), "N": ("#2A5FA8", "#F2F2ED"), "W": ("#3E8A48", "#FAD940"), "S": ("#F28C26", "#F2F2ED")}
PHASE = {"E": 0, "N": 1, "W": 2, "S": 3}


_U = [0]


def uniq():
    """A distinct hair of height for stacked decor blobs (no two share a plane)."""
    _U[0] += 1
    return 0.0031 * (_U[0] % 997)


def P3(p, z):
    return (p[0], p[1], z)


def dd(a, phi):
    return (a - phi + math.pi) % (2 * math.pi) - math.pi


def barge_dirs(k):
    out = []
    for a, b in PAIRS:
        if a == k:
            out.append(math.atan2(C[b][1] - C[a][1], C[b][0] - C[a][0]))
        elif b == k:
            out.append(math.atan2(C[a][1] - C[b][1], C[a][0] - C[b][0]))
    return out


def barge_angles(dirs, n=64):
    ang = [2 * math.pi * i / n for i in range(n)]
    for ph in dirs:
        for s in (-1, 1):
            ang.append((ph + s * DEL) % (2 * math.pi))
    ang.sort()
    out = []
    for a in ang:
        if not out or a - out[-1] > 1e-6:
            out.append(a)
    if len(out) > 1 and out[-1] - out[0] > 2 * math.pi - 1e-6:
        out.pop()
    return out


def in_arc(a, dirs):
    return any(abs(dd(a, ph)) <= DEL + 1e-6 for ph in dirs)


def circ(r, a):
    return (r * math.cos(a), r * math.sin(a))


def oct_ball(mb, cx, cy, cz, r, col, col2=None, n=6, squash=1.0):
    """A low-poly fruit: a bicone with a waist ring (no bottom face: it sits on something)."""
    zt = cz + r * squash
    zb = cz - r * squash * 0.8
    ring = [(cx + r * math.cos(2 * math.pi * i / n + 0.3), cy + r * math.sin(2 * math.pi * i / n + 0.3)) for i in range(n)]
    ring2 = [(cx + r * 0.62 * math.cos(2 * math.pi * i / n + 0.3), cy + r * 0.62 * math.sin(2 * math.pi * i / n + 0.3)) for i in range(n)]
    for i in range(n):
        j = (i + 1) % n
        mb.face([P3(ring[i], cz), P3(ring[j], cz), P3(ring2[j], cz + r * squash * 0.7), P3(ring2[i], cz + r * squash * 0.7)], col,
                away=(cx, cy, cz))
        mb.face([P3(ring2[i], cz + r * squash * 0.7), P3(ring2[j], cz + r * squash * 0.7), (cx, cy, zt)], col2 or col, away=(cx, cy, cz))
        mb.face([P3(ring[j], cz), P3(ring[i], cz), (cx, cy, zb)], col, away=(cx, cy, cz))


def lantern_mesh(mb, h=0.55, r=0.17, body="#E63326"):
    """Hanging paper lantern, hook at the origin, hanging down -z."""
    F.b2(mb, -0.012, 0.012, -0.012, 0.012, -0.16, 0.0, ROPE, skip=("-z",))
    F.cyl(mb, 0, 0, -0.2, -0.16, 0.07, 0.07, 6, GOLD, bottom=False)
    prof = [(0.07, -0.2), (r * 0.8, -0.24), (r, -0.33), (r, -0.42), (r * 0.8, -0.5), (0.07, -0.53)]
    # revolve (r, z) going down: outward normals
    for k in range(len(prof) - 1):
        a, b = prof[k], prof[k + 1]
        for i in range(8):
            t0, t1 = 2 * math.pi * i / 8, 2 * math.pi * (i + 1) / 8
            pts = [(a[0] * math.cos(t0), a[0] * math.sin(t0), a[1]), (a[0] * math.cos(t1), a[0] * math.sin(t1), a[1]),
                   (b[0] * math.cos(t1), b[0] * math.sin(t1), b[1]), (b[0] * math.cos(t0), b[0] * math.sin(t0), b[1])]
            tm = (t0 + t1) / 2
            mb.face(pts, body if k in (1, 2, 3) else "#9E2E24", hint=(math.cos(tm), math.sin(tm), 0))
    F.cyl(mb, 0, 0, -0.57, -0.53, 0.07, 0.07, 6, GOLD, top=None)
    F.cyl(mb, 0, 0, -h, -0.575, 0.05, 0.0, 5, GOLD)


def person(mb, x, y, z, shirt, skin, hat=True, sitting=True, face_ang=0.0):
    """A boat vendor (the shared spectator, crowd_lib): sitting on the boat's floor facing face_ang (radians), in
    an ngob - the wide conical straw hat - with its underside a hair below its rim."""
    look = dict(shirt=shirt, skin=skin, pants="#1E2E52", hair="1c1c1e", shoes="2a2a2e", hat=None, scarf=None)
    _, top = CL.spectator(mb, x, y, z, rnd=random.Random(int(abs(x) * 97 + abs(y) * 13)), look_at=(x + math.cos(face_ang), y + math.sin(face_ang)),
                          pose=("stand" if sitting else "wave"), lod=1, look=look, sit=sitting, height=1.62)
    if hat:
        hx, hy, hz = top[0], top[1], top[2] - 0.07
        F.cyl(mb, hx, hy, hz, hz + 0.22, 0.4, 0.0, 10, STRAW, bottom=False)
        ring = [(hx + 0.4 * math.cos(2 * math.pi * i / 10), hy + 0.4 * math.sin(2 * math.pi * i / 10), hz - 0.001) for i in range(10)]
        mb.face(ring, "#B89966", hint=DN)


# ================================================================== the barge (SumoMarketBarge)
def barge_deck(mb, k, al, dirs):
    P = [circ(RIS, a) for a in al]
    out = math.atan2(C[k][1], C[k][0])
    ux, uy = math.cos(out), math.sin(out)
    vx, vy = -uy, ux
    Q = [(p[0] * ux + p[1] * uy, p[0] * vx + p[1] * vy) for p in P]
    # Broader boards reduce the busy striping while keeping the deck recognizably timber.
    w = 1.0
    n0 = int(math.floor(-RIS / w)) - 1
    for i in range(n0, -n0 + 1):
        u0, u1 = i * w, (i + 1) * w
        band = A.clip_poly(Q, 0, u0, True)
        if len(band) >= 3:
            band = A.clip_poly(band, 0, u1, False)
        if len(band) < 3:
            continue
        # staggered plank joints along the band
        L = 5.5
        off = (i % 3) * (L / 3.0)
        v = -RIS - L + off
        j = 0
        while v < RIS:
            piece = A.clip_poly(band, 1, v, True)
            if len(piece) >= 3:
                piece = A.clip_poly(piece, 1, v + L, False)
            if len(piece) >= 3:
                pts = [(a * ux + b * vx, a * uy + b * vy, 0.0) for a, b in piece]
                mb.face(pts, WOOD[(i * 3 + j) % 4], hint=UP)
            v += L
            j += 1
    # where a bridge lands the rim is open: the deck runs on out to the hull's edge
    n = len(al)
    for i in range(n):
        a0, a1 = al[i], al[(i + 1) % n]
        if in_arc(a0, dirs) and in_arc(a1, dirs):
            mb.face([P3(circ(RIS, a0), 0), P3(circ(RIS + RIM_W, a0), 0), P3(circ(RIS + RIM_W, a1), 0), P3(circ(RIS, a1), 0)],
                    WOOD_D, hint=UP)


def barge_mat(mb):
    """The rattan market mat in the middle: a low woven dome (0.3 m), as the islands' hump."""
    zr = lambda r: 0.3 * (1 - (r / 4.0) ** 2)
    radii = [0.0, 1.0, 1.9, 2.7, 3.4, 4.0]
    ND = 24
    for j in range(len(radii) - 1):
        ra, rb = radii[j], radii[j + 1]
        for i in range(ND):
            a, b = 2 * math.pi * i / ND, 2 * math.pi * (i + 1) / ND
            col = RATTAN[(i + j) % 2] if j < 4 else "#8E7F4C"
            pb = [(rb * math.cos(b), rb * math.sin(b), zr(rb)), (rb * math.cos(a), rb * math.sin(a), zr(rb))]
            if ra == 0:
                mb.face([(0, 0, zr(0)), pb[1], pb[0]], col, hint=UP)
            else:
                pa = [(ra * math.cos(a), ra * math.sin(a), zr(ra)), (ra * math.cos(b), ra * math.sin(b), zr(ra))]
                mb.face([pa[0], pb[1], pb[0], pa[1]], col, hint=UP)


def barge_rim(mb, al, dirs):
    """The gunwale lip (0.08 m, 0.6 m wide), painted red and yellow by the metre; open where the bridges land."""
    n = len(al)
    cnt = 0
    for i in range(n):
        a0, a1 = al[i], al[(i + 1) % n]
        if in_arc(a0, dirs) and in_arc(a1, dirs):
            continue
        ln = RIS * abs(dd(a1, a0))
        m = max(1, int(round(ln / 1.0)))
        for s in range(m):
            t0 = a0 + dd(a1, a0) * s / m
            t1 = a0 + dd(a1, a0) * (s + 1) / m
            col = RED_L if cnt % 2 == 0 else YEL
            cnt += 1
            p0, p1 = circ(RIS, t0), circ(RIS, t1)
            q0, q1 = circ(RIS + RIM_W, t0), circ(RIS + RIM_W, t1)
            tm = (t0 + t1) / 2
            mb.face([P3(p0, 0), P3(p1, 0), P3(q1, RIM_H), P3(q0, RIM_H)], col, hint=UP)
            mb.face([P3(q0, 0), P3(q1, 0), P3(q1, RIM_H), P3(q0, RIM_H)], col, hint=(math.cos(tm), math.sin(tm), 0))


def barge_hull(mb, al, k):
    rings = [(RIS + RIM_W, 0.0), (RIS + RIM_W, -0.3), (RIS + 0.5, -0.55), (RIS + 0.25, -0.88), (RIS - 0.6, -1.4), (RIS - 2.5, -1.9)]
    cols = [WOOD_D, TEAL, RED, WOOD_DD, WOOD_K]
    R = [[(math.cos(a) * r, math.sin(a) * r, z) for a in al] for r, z in rings]
    n = len(al)
    for s in range(len(R) - 1):
        for i in range(n):
            j = (i + 1) % n
            am = (al[i] + dd(al[j], al[i]) / 2)
            mb.face([R[s][i], R[s][j], R[s + 1][j], R[s + 1][i]], cols[s], hint=(math.cos(am), math.sin(am), 0.2))
    mb.face(R[-1], WOOD_K, hint=DN)
    # tyre fenders hanging on the hull, every 30 deg (not where a bridge lands)
    dirs = barge_dirs(k)
    for f in range(12):
        a = 2 * math.pi * f / 12 + 0.13
        if in_arc(a, dirs) or any(abs(dd(a, ph)) < DEL + 0.12 for ph in dirs):
            continue
        ca, sa = math.cos(a), math.sin(a)
        tx, ty = -sa, ca
        r0, r1 = RIS + RIM_W + 0.005, RIS + RIM_W + 0.2
        zc, rr = -0.38, 0.24
        ring = [(tx * rr * math.cos(2 * math.pi * i / 8), ty * rr * math.cos(2 * math.pi * i / 8), zc + rr * math.sin(2 * math.pi * i / 8)) for i in range(8)]
        for i in range(8):
            j = (i + 1) % 8
            pa = [(ca * r0 + ring[i][0], sa * r0 + ring[i][1], ring[i][2]), (ca * r0 + ring[j][0], sa * r0 + ring[j][1], ring[j][2]),
                  (ca * r1 + ring[j][0], sa * r1 + ring[j][1], ring[j][2]), (ca * r1 + ring[i][0], sa * r1 + ring[i][1], ring[i][2])]
            mb.face(pa, "#1A1A1C", away=(ca * (r0 + r1) / 2, sa * (r0 + r1) / 2, zc))
        mb.face([(ca * r1 + p[0], sa * r1 + p[1], p[2]) for p in ring], "#2E2C2A", hint=(ca, sa, 0))
        # its rope up over the lip
        F.beam(mb, (ca * (r1 - 0.06), sa * (r1 - 0.06), zc + rr), (ca * (RIS + RIM_W + 0.03), sa * (RIS + RIM_W + 0.03), -0.02), 0.03, ROPE)


def barge_paint(mb, al, dirs, k):
    """Deck paint (+0.015): a dashed teal and white ring round the mat, a lotus at four points between."""
    for i in range(48):
        if i % 2:
            continue
        a0, a1 = 2 * math.pi * i / 48, 2 * math.pi * (i + 1) / 48
        q = [circ(5.0, a0), circ(5.0, a1), circ(5.35, a1), circ(5.35, a0)]
        mb.face([P3(p, 0.015) for p in q], TEAL if (i // 2) % 2 == 0 else WHITE, hint=UP)
    for i in range(64):
        if i % 2:
            continue
        a0, a1 = 2 * math.pi * i / 64, 2 * math.pi * (i + 1) / 64
        if in_arc(a0, dirs) or in_arc(a1, dirs):
            continue
        q = [circ(RIS - 0.75, a0), circ(RIS - 0.75, a1), circ(RIS - 0.45, a1), circ(RIS - 0.45, a0)]
        mb.face([P3(p, 0.015) for p in q], WHITE, hint=UP)
    out = math.atan2(C[k][1], C[k][0])
    for f in range(4):
        a = out + math.pi / 4 + f * math.pi / 2
        cx, cy = circ(6.6, a)
        for pet in range(8):
            t0 = 2 * math.pi * pet / 8 + a
            tip = (cx + 0.75 * math.cos(t0), cy + 0.75 * math.sin(t0), 0.03)
            l = (cx + 0.32 * math.cos(t0 - 0.38), cy + 0.32 * math.sin(t0 - 0.38), 0.03)
            r = (cx + 0.32 * math.cos(t0 + 0.38), cy + 0.32 * math.sin(t0 + 0.38), 0.03)
            mb.face([(cx, cy, 0.03), l, tip, r], "#F0B8C0" if pet % 2 else "#F2268C", hint=UP)
        ring = [(cx + 0.2 * math.cos(2 * math.pi * i / 6), cy + 0.2 * math.sin(2 * math.pi * i / 6), 0.045) for i in range(6)]
        mb.face(ring, YEL, hint=UP)


def parasol_spots(k):
    out = math.atan2(C[k][1], C[k][0])
    return [circ(8.3, out + s * math.radians(38)) for s in (-1, 1)]


def parasol_stand(mb, x, y):
    """Its weighted planter tub and bamboo pole (the collider): pole top at 2.75."""
    F.cyl(mb, x, y, 0.0, 0.5, 0.42, 0.52, 10, TERRA, top="#5C452E", bottom=False)
    F.cyl(mb, x, y, 0.5, 0.56, 0.52, 0.55, 10, "#9C4F32", top="#5C452E", bottom=False)
    for i in range(5):   # a few leafy sprigs in it
        a = 2 * math.pi * i / 5
        bx, by = x + 0.3 * math.cos(a), y + 0.3 * math.sin(a)
        F.cyl(mb, bx, by, 0.561, 0.95, 0.14, 0.0, 4, LEAF[i % 4], rot=a, bottom=False)
    zs = [0.56, 1.1, 1.65, 2.2, 2.75]
    for s in range(len(zs) - 1):
        F.cyl(mb, x, y, zs[s], zs[s + 1] - 0.03, 0.07, 0.07, 6, BAMBOO[s % 2], bottom=False, top=None)
        F.cyl(mb, x, y, zs[s + 1] - 0.03, zs[s + 1], 0.085, 0.085, 6, "#8E7F4C", bottom=False)


def parasol_canopy(mb, k):
    """3 m across, 8 panels, scalloped valance, finial; pivot at the pole top (z 0 here)."""
    c1, c2 = CANOPY[k]
    n = 8
    R, zr, za = 1.5, -0.22, 0.32
    rim = [(R * math.cos(2 * math.pi * i / n), R * math.sin(2 * math.pi * i / n)) for i in range(n)]
    mid = [(0.75 * math.cos(2 * math.pi * (i + 0.5) / n), 0.75 * math.sin(2 * math.pi * (i + 0.5) / n)) for i in range(n)]
    for i in range(n):
        j = (i + 1) % n
        col = c1 if i % 2 == 0 else c2
        mb.face([(0, 0, za), P3(rim[i], zr), P3(rim[j], zr)], col, hint=UP)
        # underside 3 cm lower, darker
        mb.face([(0, 0, za - 0.03), P3(rim[i], zr - 0.03), P3(rim[j], zr - 0.03)], F.shade(col, 0.7), hint=DN)
        # the rim between the two skins
        mb.face([P3(rim[i], zr), P3(rim[j], zr), P3(rim[j], zr - 0.03), P3(rim[i], zr - 0.03)], col,
                hint=(math.cos(2 * math.pi * (i + 0.5) / n), math.sin(2 * math.pi * (i + 0.5) / n), 0))
        # valance flap: a scallop hanging off the panel's edge, 5 mm out
        a0, a1 = rim[i], rim[j]
        nx, ny = math.cos(2 * math.pi * (i + 0.5) / n), math.sin(2 * math.pi * (i + 0.5) / n)
        o = 0.005
        q = [(a0[0] + nx * o, a0[1] + ny * o, zr - 0.03), (a1[0] + nx * o, a1[1] + ny * o, zr - 0.03),
             ((a0[0] + a1[0]) / 2 + nx * o, (a0[1] + a1[1]) / 2 + ny * o, zr - 0.24)]
        mb.face(q, c2 if i % 2 == 0 else c1, hint=(nx, ny, 0))
        qb = [(p[0] - nx * 0.009, p[1] - ny * 0.009, p[2]) for p in q]
        mb.face(qb, F.shade(c2 if i % 2 == 0 else c1, 0.75), hint=(-nx, -ny, 0))
        # rib under the panel seam
        F.beam(mb, (rim[i][0] * 0.06, rim[i][1] * 0.06, -0.05), (rim[i][0] * 0.95, rim[i][1] * 0.95, zr - 0.05), 0.03, "#5E4A36")
    F.cyl(mb, 0, 0, za - 0.01, za + 0.12, 0.06, 0.04, 6, GOLD, bottom=False)
    F.cyl(mb, 0, 0, za + 0.12, za + 0.3, 0.07, 0.0, 6, GOLD, bottom=False)
    F.cyl(mb, 0, 0, -0.08, 0.04, 0.09, 0.09, 6, "#8E7F4C")   # hub on the pole top


# ================================================================== the bridge
XR = D / 2 - RIS * math.cos(DEL)          # 7.81: rim at the bridge's edges (to the arc ends)
XN = XR + 1.45                             # nose tip, on the deck
HW = 3.5


def bridge_top(x):
    ax = abs(x)
    if ax >= XR:
        return 0.14 + (0.045 - 0.14) * (ax - XR) / (XN - XR)
    return 0.14 + 0.62 * (1 - (x / XR) ** 2)


def bridge_bot(x):
    return max(0.035, bridge_top(x) - 0.3)


def bridge_stations():
    xs = [-XN, -XR]
    n = 18
    for i in range(1, n):
        xs.append(-XR + 2 * XR * i / n)
    xs += [XR, XN]
    return xs


def T(ang, x, y, z):
    ca, sa = math.cos(ang), math.sin(ang)
    return (ca * x - sa * y, sa * x + ca * y, z)


def bridge_deck(mb, ang):
    xs = bridge_stations()
    for i in range(len(xs) - 1):
        a, b = xs[i], xs[i + 1]
        ta, tb, ba, bb = bridge_top(a), bridge_top(b), bridge_bot(a), bridge_bot(b)
        col = WOOD[i % 4] if abs(a) < XR - 0.01 or abs(b) < XR - 0.01 else WOOD_D
        mb.face([T(ang, a, -HW, ta), T(ang, b, -HW, tb), T(ang, b, HW, tb), T(ang, a, HW, ta)], col, hint=UP)
        mb.face([T(ang, a, -HW, ba), T(ang, b, -HW, bb), T(ang, b, HW, bb), T(ang, a, HW, ba)], WOOD_K, hint=DN)
        for s in (-1, 1):
            nrm = T(ang, 0, s, 0)
            mb.face([T(ang, a, s * HW, ba), T(ang, b, s * HW, bb), T(ang, b, s * HW, tb), T(ang, a, s * HW, ta)],
                    RED if (abs(a) < XR - 0.01 or abs(b) < XR - 0.01) else WOOD_D, hint=nrm)
    for x, s in ((-XN, -1), (XN, 1)):
        mb.face([T(ang, x, -HW, bridge_bot(x)), T(ang, x, HW, bridge_bot(x)), T(ang, x, HW, bridge_top(x)), T(ang, x, -HW, bridge_top(x))],
                WOOD_D, hint=T(ang, s, 0, 0))


def bridge_under(mb, ang):
    """Two curved beams under the arch and cross-ties: no top faces (they meet the deck's underside)."""
    xs = [x for x in bridge_stations() if abs(x) <= XR - 0.6]
    for y in (-2.4, 2.4):
        for i in range(len(xs) - 1):
            a, b = xs[i], xs[i + 1]
            za, zb = bridge_bot(a), bridge_bot(b)
            h = 0.32
            pts = [(a, y - 0.18), (b, y - 0.18), (b, y + 0.18), (a, y + 0.18)]
            # sides and bottom only
            for (p, q) in ((pts[0], pts[1]), (pts[2], pts[3])):
                zp = za if p[0] == a else zb
                zq = za if q[0] == a else zb
                mb.face([T(ang, p[0], p[1], zp - h), T(ang, q[0], q[1], zq - h), T(ang, q[0], q[1], zq - 0.004), T(ang, p[0], p[1], zp - 0.004)],
                        WOOD_DD, hint=T(ang, 0, 1 if p[1] > y else -1, 0))
            mb.face([T(ang, a, y - 0.18, za - h), T(ang, b, y - 0.18, zb - h), T(ang, b, y + 0.18, zb - h), T(ang, a, y + 0.18, za - h)],
                    WOOD_K, hint=DN)
        for x, zz in ((xs[0], bridge_bot(xs[0])), (xs[-1], bridge_bot(xs[-1]))):
            sx = -1 if x < 0 else 1
            mb.face([T(ang, x, y - 0.18, zz - 0.32), T(ang, x, y + 0.18, zz - 0.32), T(ang, x, y + 0.18, zz - 0.004), T(ang, x, y - 0.18, zz - 0.004)],
                    WOOD_DD, hint=T(ang, sx, 0, 0))
    # decorative carved fascia boards on both faces: red with a gold rail, 1 cm proud of the sides
    for s in (-1, 1):
        for i in range(len(xs) - 1):
            a, b = xs[i], xs[i + 1]
            y = s * (HW + 0.01)
            ta, tb = bridge_top(a) - 0.06, bridge_top(b) - 0.06
            mb.face([T(ang, a, y, ta - 0.07), T(ang, b, y, tb - 0.07), T(ang, b, y, tb), T(ang, a, y, ta)], GOLD, hint=T(ang, 0, s, 0))


POST_X = XR + 0.55
POST_Y = HW + 0.3
POST_H = 3.9


def bridge_posts(mb, ang):
    for sx in (-1, 1):
        for sy in (-1, 1):
            x, y = sx * POST_X, sy * POST_Y
            c = [T(ang, x + dx, y + dy, 0)[:2] for dx, dy in ((-0.13, -0.13), (0.13, -0.13), (0.13, 0.13), (-0.13, 0.13))]
            F.pprism(mb, c, -0.05, 0.35, WHITE, bottom=False)
            c2 = [T(ang, x + dx, y + dy, 0)[:2] for dx, dy in ((-0.1, -0.1), (0.1, -0.1), (0.1, 0.1), (-0.1, 0.1))]
            F.pprism(mb, c2, 0.35, POST_H, RED, bottom=False)
            c3 = [T(ang, x + dx, y + dy, 0)[:2] for dx, dy in ((-0.14, -0.14), (0.14, -0.14), (0.14, 0.14), (-0.14, 0.14))]
            F.pprism(mb, c3, POST_H, POST_H + 0.1, GOLD, bottom=False)
            cx, cy, _ = T(ang, x, y, 0)
            F.cyl(mb, cx, cy, POST_H + 0.1, POST_H + 0.55, 0.12, 0.0, 4, GOLD, rot=ang + math.pi / 4, bottom=False)


def rope_pts(sy):
    pts = []
    n = 8
    for i in range(n + 1):
        x = -POST_X + 2 * POST_X * i / n
        t = x / POST_X
        z = POST_H - 0.25 - 0.55 * (1 - t * t)
        pts.append((x, sy * POST_Y, z))
    return pts


def bridge_rope(mb, ang):
    for sy in (-1, 1):
        pts = rope_pts(sy)
        for i in range(len(pts) - 1):
            F.beam(mb, T(ang, *pts[i]), T(ang, *pts[i + 1]), 0.035, ROPE)
        # little triangular pennants between the lanterns
        for i in range(len(pts) - 1):
            a, b = pts[i], pts[i + 1]
            m = ((a[0] + b[0]) / 2, a[1], (a[2] + b[2]) / 2 - 0.04)
            col = ["#E63326", "#FAD940", "#2A5FA8", "#3E8A48"][i % 4]
            q = [T(ang, a[0] * 0.75 + b[0] * 0.25, a[1], m[2] + 0.02), T(ang, a[0] * 0.25 + b[0] * 0.75, a[1], m[2] + 0.02), T(ang, m[0], a[1], m[2] - 0.32)]
            mb.face(q, col, hint=T(ang, 0, 1, 0))
            mb.face([T(ang, p[0], p[1], p[2]) for p in [(a[0] * 0.75 + b[0] * 0.25, a[1] - 0.006, m[2] + 0.02),
                                                         (m[0], a[1] - 0.006, m[2] - 0.32), (a[0] * 0.25 + b[0] * 0.75, a[1] - 0.006, m[2] + 0.02)]],
                    col, hint=T(ang, 0, -1, 0))


# ================================================================== the long-tail boat (SumoMarketBoat)
BOAT_ST = [(-4.6, 0.75, -0.55, 0.42), (-4.0, 0.92, -0.85, 0.40), (-2.5, 1.0, -1.0, 0.38), (0.0, 1.0, -1.05, 0.36),
           (2.5, 0.92, -0.95, 0.40), (3.8, 0.62, -0.6, 0.56), (4.6, 0.26, -0.05, 0.98), (5.0, 0.06, 0.55, 1.5)]


def boat_section(hw, zb, zt):
    zm = zb + (zt - zb) * 0.45
    return [(-hw, zt), (-hw * 0.93, zm), (-hw * 0.45, zb), (hw * 0.45, zb), (hw * 0.93, zm), (hw, zt)]


def boat_hull(mb, st=BOAT_ST, paint=("#2A5FA8", YEL)):
    rings = []
    for x, hw, zb, zt in st:
        rings.append([(x, y, z) for y, z in boat_section(hw, zb, zt)])
    cols_side = [paint[0], WOOD_DD, WOOD_K, WOOD_DD, paint[0]]
    for k in range(len(rings) - 1):
        r0, r1 = rings[k], rings[k + 1]
        xm = (st[k][0] + st[k + 1][0]) / 2
        zc = (st[k][2] + st[k][3]) / 2
        for e in range(6):
            f = (e + 1) % 6
            q = [r0[e], r0[f], r1[f], r1[e]]
            if e == 5:   # the deck between the gunwales
                mb.face(q, WOOD[k % 4] if k < len(rings) - 3 else WOOD_D, hint=UP)
            else:
                mb.face(q, cols_side[e], away=(xm, 0, zc))
    mb.face(rings[0], WOOD_D, hint=(-1, 0, 0))
    mb.face(rings[-1], paint[1], hint=(1, 0, 0))


def boat_gunwales(mb, st=BOAT_ST, col=RED, col2=YEL):
    """Rails along both sides, 1 cm above the deck edge (no shared plane), and a yellow sheer stripe 1 cm proud."""
    for s in (-1, 1):
        for k in range(len(st) - 2):
            a, b = st[k], st[k + 1]
            F.beam(mb, (a[0], s * (a[1] - 0.06), a[3] + 0.09), (b[0], s * (b[1] - 0.06), b[3] + 0.09), 0.1, col if k % 2 == 0 else col2, h=0.15)
        for k in range(len(st) - 1):
            a, b = st[k], st[k + 1]
            za, zb_ = a[3] - 0.08, b[3] - 0.08
            ya, yb = s * (a[1] + 0.012), s * (b[1] + 0.012)
            mb.face([(a[0], ya, za - 0.08), (b[0], yb, zb_ - 0.08), (b[0], yb, zb_), (a[0], ya, za)], col2, hint=(0, s, 0))


def boat_details(mb):
    st = BOAT_ST
    def deck(x):
        for k in range(len(st) - 1):
            if st[k][0] <= x <= st[k + 1][0]:
                t = (x - st[k][0]) / (st[k + 1][0] - st[k][0])
                return st[k][3] + (st[k + 1][3] - st[k][3]) * t
        return st[0][3]
    # prow garland: coloured cloth ribbons wound round the tip and a flower bunch
    for i, col in enumerate(["#E63326", "#FAD940", "#F28C26", "#3E8A48", "#F0B8C0"]):
        x = 4.62 + i * 0.075
        hw = 0.28 - i * 0.045
        z = 0.98 + i * 0.1
        F.b2(mb, x, x + 0.06, -hw - 0.02, hw + 0.02, z - 0.06, z + 0.08, col)
    oct_ball(mb, 4.9, 0.0, 1.62, 0.12, "#F2F2ED", "#FAD940")
    # baskets of fruit along the middle, bunches of bananas and watermelons
    spots = [(-1.6, -0.45, "mango"), (-1.6, 0.45, "dragon"), (-0.6, 0.0, "lime"), (0.5, -0.45, "rambutan"), (0.5, 0.45, "mango"),
             (1.5, 0.0, "dragon"), (2.4, -0.4, "lime"), (2.4, 0.4, "rambutan")]
    for x, y, kind in spots:
        z0 = deck(x) + 0.01
        F.cyl(mb, x, y, z0, z0 + 0.26, 0.3, 0.36, 8, RATTAN[0], top="#8E7F4C", bottom=False)
        F.cyl(mb, x, y, z0 + 0.26, z0 + 0.3, 0.36, 0.37, 8, RATTAN[1], top="#8E7F4C", bottom=False)
        cols = FRUIT[kind]
        for i in range(6):
            a = 2 * math.pi * i / 6
            oct_ball(mb, x + 0.2 * math.cos(a), y + 0.2 * math.sin(a), z0 + 0.36, 0.1, cols[i % 3])
        oct_ball(mb, x, y, z0 + 0.44, 0.11, cols[0], cols[1])
    for x, y in ((-2.6, -0.4), (-2.6, 0.38), (3.2, 0.0)):
        z0 = deck(x) + 0.01
        oct_ball(mb, x, y, z0 + 0.2, 0.24, "#1A8C40", "#38853D", n=8, squash=0.85)
    for x, y in ((1.0, -0.62), (-0.1, 0.62)):   # banana bunches
        z0 = deck(x) + 0.01
        for i in range(5):
            F.b2(mb, x - 0.2 + i * 0.09, x - 0.13 + i * 0.09, y - 0.1, y + 0.1, z0, z0 + 0.12 + 0.03 * (i % 2), "#FAD940", top="#E8C547", skip=("-z",))
    # the shade canopy over the vendor amidships: 4 bamboo posts, a striped cloth roof (two skins 2 cm apart)
    x0, x1, yw = -3.5, -1.3, 0.85
    for x in (x0 + 0.05, x1 - 0.05):
        for y in (-yw, yw):
            F.cyl(mb, x, y, deck(x) + 0.01, 1.95, 0.035, 0.035, 5, BAMBOO[0], bottom=False)
    for i in range(6):
        a = x0 + (x1 - x0) * i / 6
        b = x0 + (x1 - x0) * (i + 1) / 6
        col = "#E63326" if i % 2 == 0 else WHITE
        for s in (-1, 1):
            q = [(a, 0, 2.12), (b, 0, 2.12), (b, s * (yw + 0.15), 1.93), (a, s * (yw + 0.15), 1.93)]
            mb.face(q, col, hint=(0, s * 0.2, 1))
            mb.face([(p[0], p[1], p[2] - 0.02) for p in q], F.shade(col, 0.7), hint=(0, -s * 0.2, -1))
    # vendor amidships under the canopy, driver at the stern on the tiller
    person(mb, -2.4, 0.15, deck(-2.4) + 0.01, "#E63326", SKIN[0], face_ang=math.pi / 2 + 0.3)
    person(mb, -4.15, 0.0, deck(-4.15) + 0.01, "#3A66C8", SKIN[1], face_ang=0.0)
    # long-tail engine on its swivel post at the stern
    F.cyl(mb, -4.45, 0.0, 0.42, 0.62, 0.09, 0.09, 6, "#3A3C41", bottom=False)
    F.b2(mb, -4.75, -4.2, -0.22, 0.22, 0.62, 1.0, "#8F979F", top="#B6BDC4", skip=("-z",))
    F.b2(mb, -4.65, -4.3, -0.16, 0.16, 1.0, 1.18, "#CC1F1A", top="#F23333", skip=("-z",))
    F.beam(mb, (-4.2, 0.0, 0.85), (-3.3, 0.0, 1.0), 0.05, "#2A2A2E")   # tiller
    F.beam(mb, (-4.75, 0.0, 0.72), (-7.55, 0.0, -0.78), 0.09, "#5A5F66")  # the long tail shaft


def boat_prop(mb, axis):
    """Two blades about the pivot, square to the shaft."""
    ax = Vector(axis).normalized()
    ref = Vector((0, 0, 1)) if abs(ax.z) < 0.9 else Vector((1, 0, 0))
    u = ax.cross(ref).normalized()
    v = ax.cross(u).normalized()
    F.cyl(mb, 0, 0, -0.06, 0.06, 0.06, 0.06, 6, "#5A5F66")
    for s in (-1, 1):
        root = u * (0.05 * s)
        tip = u * (0.42 * s)
        w = v * 0.1
        p = [root - w, tip - w * 0.6, tip + w * 0.6, root + w]
        pts = [tuple(q + ax * 0.01) for q in p]
        pts2 = [tuple(q - ax * 0.01) for q in p]
        mb.face(pts, "#C9CDD2", hint=tuple(ax))
        mb.face(pts2, "#8E949B", hint=tuple(-ax))


# ================================================================== crates (SumoMarketCrate, 1.2 x 1.2 x 1)
def crate_mesh(mb, kind):
    h = 0.82
    o = 0.6
    F.b2(mb, -o + 0.05, o - 0.05, -o + 0.05, o - 0.05, 0.0, h, WOOD_DD, top=WOOD_K, skip=("-z",))  # the dark inside box
    for s, (ax) in ((1, "x"), (-1, "x"), (1, "y"), (-1, "y")):
        for k, (z0, z1) in enumerate(((0.04, 0.24), (0.31, 0.51), (0.58, 0.78))):
            col = WOOD[(k + (1 if ax == "x" else 0)) % 4]
            if ax == "x":
                x0, x1 = (o - 0.04, o) if s > 0 else (-o, -o + 0.04)
                F.b2(mb, x0, x1, -o + 0.08, o - 0.08, z0, z1, col, skip=("+y", "-y", "-x" if s > 0 else "+x"))
            else:
                y0, y1 = (o - 0.04, o) if s > 0 else (-o, -o + 0.04)
                F.b2(mb, -o + 0.08, o - 0.08, y0, y1, z0, z1, col, skip=("+x", "-x", "-y" if s > 0 else "+y"))
    for sx in (-1, 1):
        for sy in (-1, 1):
            x0, x1 = (o - 0.08, o + 0.01) if sx > 0 else (-o - 0.01, -o + 0.08)
            y0, y1 = (o - 0.08, o + 0.01) if sy > 0 else (-o - 0.01, -o + 0.08)
            F.b2(mb, x0, x1, y0, y1, 0.0, h + 0.04, WOOD_D, skip=("-z",))
    # a painted market tag on two faces (1 cm proud of the slats, no back face)
    for s in (1, -1):
        x = s * (o + 0.012)
        q = [(x, -0.25, 0.36), (x, 0.25, 0.36), (x, 0.25, 0.68), (x, -0.25, 0.68)]
        mb.face(q, YEL, hint=(s, 0, 0))
        q2 = [(x + s * 0.004, -0.12, 0.44), (x + s * 0.004, 0.12, 0.44), (x + s * 0.004, 0.12, 0.6), (x + s * 0.004, -0.12, 0.6)]
        mb.face(q2, FRUIT[kind][0] if kind != "mango" else "#E63326", hint=(s, 0, 0))
    cols = FRUIT[kind]
    r = 0.15
    k = 0
    for i in range(3):
        for j in range(3):
            x, y = (i - 1) * 0.34, (j - 1) * 0.34
            oct_ball(mb, x, y, h + r * 0.8 + 0.001, r, cols[k % 3], cols[(k + 1) % 3])
            k += 1
    for x, y in ((-0.17, -0.17), (0.17, 0.17), (0.17, -0.17), (-0.17, 0.17)):
        oct_ball(mb, x, y, h + 0.33, 0.14, cols[(k) % 3], cols[0])
        k += 1


# ================================================================== backdrop: stilt houses (SumoMarketStilts)
def thai_roof(mb, cx, cy, ang, L, W, z0, h, col, trim):
    """Steep gable along local x with flared eaves and chofa horns at the gable tips."""
    hl, hw = L / 2, W / 2
    ridge = z0 + h
    P = lambda x, y, z: T(ang, x, y, z)
    off = (cx, cy)
    def Q(x, y, z):
        p = P(x, y, z)
        return (p[0] + off[0], p[1] + off[1], p[2])
    for s in (-1, 1):
        # flared: lower kick then steep slope
        mb.face([Q(-hl, s * hw, z0), Q(hl, s * hw, z0), Q(hl, s * hw * 0.78, z0 + h * 0.18), Q(-hl, s * hw * 0.78, z0 + h * 0.18)], col,
                hint=P(0, s, 2.5))
        mb.face([Q(-hl, s * hw * 0.78, z0 + h * 0.18), Q(hl, s * hw * 0.78, z0 + h * 0.18), Q(hl, 0, ridge), Q(-hl, 0, ridge)], col,
                hint=P(0, s, 0.6))
        # underside 5 cm lower, the same kinked profile
        mb.face([Q(-hl, s * hw, z0 - 0.05), Q(hl, s * hw, z0 - 0.05), Q(hl, s * hw * 0.78, z0 + h * 0.18 - 0.05), Q(-hl, s * hw * 0.78, z0 + h * 0.18 - 0.05)],
                WOOD_D, hint=P(0, -s, -2.5))
        mb.face([Q(-hl, s * hw * 0.78, z0 + h * 0.18 - 0.05), Q(hl, s * hw * 0.78, z0 + h * 0.18 - 0.05), Q(hl, 0, ridge - 0.05), Q(-hl, 0, ridge - 0.05)],
                WOOD_D, hint=P(0, -s, -0.6))
    for sx in (-1, 1):
        x = sx * hl
        ys = [-hw, -hw * 0.78, 0.0, hw * 0.78, hw]
        zo = [z0, z0 + h * 0.18, ridge, z0 + h * 0.18, z0]
        zi = [z - 0.05 for z in zo]
        for i in range(4):
            mb.face([Q(x, ys[i], zi[i]), Q(x, ys[i + 1], zi[i + 1]), Q(x, ys[i + 1], zo[i + 1]), Q(x, ys[i], zo[i])], trim, hint=P(sx, 0, 0))
        # bargeboard + chofa horn at the top
        F.beam(mb, Q(x + sx * 0.03, 0, ridge + 0.05), Q(x + sx * 0.03, -hw, z0 - 0.02), 0.12, trim)
        F.beam(mb, Q(x + sx * 0.03, 0, ridge + 0.05), Q(x + sx * 0.03, hw, z0 - 0.02), 0.1, trim, h=0.13)
        F.beam(mb, Q(x + sx * 0.03, 0, ridge), Q(x + sx * 0.35, 0, ridge + 0.75), 0.1, trim)


def stilt_house(mb, rnd, cx, cy, ang, big=False):
    L, W = (7.0, 5.2) if big else (5.6, 4.4)
    zf = 1.2
    walls = rnd.choice(["#9E7A4C", "#8A6A2E", "#F3E3A0", "#9DB08A", "#8CBFE6", "#A06A3A"])
    roof = rnd.choice(["#A6402F", "#9E402E", "#B5553C", "#8F4230"])
    def Q(x, y, z):
        p = T(ang, x, y, z)
        return (p[0] + cx, p[1] + cy, p[2])
    def box(x0, x1, y0, y1, z0, z1, col, top=None, skip=()):
        pts = [Q(x0, y0, 0)[:2], Q(x1, y0, 0)[:2], Q(x1, y1, 0)[:2], Q(x0, y1, 0)[:2]]
        F.pprism(mb, pts, z0, z1, col, top=top, bottom="-z" not in skip)
    # stilts
    for i in range(4):
        for j in range(3):
            x = -L / 2 + 0.3 + (L - 0.6) * i / 3
            y = -W / 2 - 0.9 + 0.3 + (W + 1.8 - 0.6) * j / 2
            box(x - 0.12, x + 0.12, y - 0.12, y + 0.12, WATER_Z - 1.5, zf - 0.005, WOOD_K, skip=("-z",))
    # platform with a front porch (toward the market, local -y)
    box(-L / 2, L / 2, -W / 2 - 0.9, W / 2 + 0.9, zf, zf + 0.22, WOOD_D, top=WOOD[1])
    # walls (set back), windows and door 2 cm proud on the front
    box(-L / 2 + 0.3, L / 2 - 0.3, -W / 2 + 0.3, W / 2 - 0.3, zf + 0.22, zf + 2.6, walls, skip=("-z",))
    yf = -W / 2 + 0.3 - 0.02
    for x in (-L / 4 - 0.3, L / 4 + 0.3):
        q = [Q(x - 0.5, yf, zf + 1.1), Q(x + 0.5, yf, zf + 1.1), Q(x + 0.5, yf, zf + 2.0), Q(x - 0.5, yf, zf + 2.0)]
        mb.face(q, "#3B4F60", hint=T(ang, 0, -1, 0))
        for sx in (-1, 1):   # open shutters
            q = [Q(x + sx * 0.52, yf - 0.01, zf + 1.1), Q(x + sx * 0.98, yf - 0.01, zf + 1.1), Q(x + sx * 0.98, yf - 0.01, zf + 2.0), Q(x + sx * 0.52, yf - 0.01, zf + 2.0)]
            mb.face(q, TEAL if walls not in ("#9DB08A",) else RED, hint=T(ang, 0, -1, 0))
    q = [Q(-0.45, yf, zf + 0.23), Q(0.45, yf, zf + 0.23), Q(0.45, yf, zf + 2.1), Q(-0.45, yf, zf + 2.1)]
    mb.face(q, WOOD_K, hint=T(ang, 0, -1, 0))
    # porch rail
    yr = -W / 2 - 0.8
    for i in range(7):
        x = -L / 2 + 0.15 + (L - 0.3) * i / 6
        box(x - 0.05, x + 0.05, yr - 0.05, yr + 0.05, zf + 0.22, zf + 1.05, WOOD_D, skip=("-z",))
    F.beam(mb, Q(-L / 2 + 0.15, yr, zf + 1.1), Q(L / 2 - 0.15, yr, zf + 1.1), 0.09, RED if rnd.random() < 0.5 else WOOD_D)
    # roof: main gable and a lower porch skirt
    thai_roof(mb, cx, cy, ang, L + 1.0, W + 1.3, zf + 2.55, 2.6 if big else 2.2, roof, GOLD if big else "#7A5A3C")
    # pots, a hanging lantern pair and laundry
    for i in range(3):
        x = -L / 2 + 0.6 + i * 0.7
        px, py, _ = Q(x, -W / 2 - 0.45, 0)
        F.cyl(mb, px, py, zf + 0.22, zf + 0.5, 0.16, 0.2, 6, TERRA, bottom=False)
        F.cyl(mb, px, py, zf + 0.5, zf + 0.95, 0.28, 0.0, 5, LEAF[i % 4], bottom=False)
    # ladder down to the water
    for i in range(5):
        z = zf - 0.3 * i
        box(L / 2 - 1.1, L / 2 - 0.5, -W / 2 - 0.95 - 0.05, -W / 2 - 0.95 + 0.05, z - 0.04, z, WOOD_D)
    if big:   # a signboard
        q = [Q(-1.2, yf - 0.03, zf + 2.15), Q(1.2, yf - 0.03, zf + 2.15), Q(1.2, yf - 0.03, zf + 2.5), Q(-1.2, yf - 0.03, zf + 2.5)]
        mb.face(q, RED, hint=T(ang, 0, -1, 0))
        q = [Q(-1.0, yf - 0.04, zf + 2.22), Q(1.0, yf - 0.04, zf + 2.22), Q(1.0, yf - 0.04, zf + 2.43), Q(-1.0, yf - 0.04, zf + 2.43)]
        mb.face(q, YEL, hint=T(ang, 0, -1, 0))


def small_boat(mb, rnd, cx, cy, ang, scale=0.62):
    st = [(x * scale, hw * 0.9, WATER_Z + (zb + 0.25) * 0.55, WATER_Z + 0.2 + (zt - 0.36) * 0.6) for x, hw, zb, zt in BOAT_ST]
    tmp = A.MB()
    boat_hull(tmp, st, paint=(rnd.choice(["#2A5FA8", "#3E8A48", RED]), YEL))
    tmp.bm.normal_update()
    # move into place: rebuild faces transformed (cheap: hull is small)
    bm = tmp.bm
    for f in bm.faces:
        pts = [T(ang, v.co.x, v.co.y, v.co.z) for v in f.verts]
        pts = [(p[0] + cx, p[1] + cy, p[2]) for p in pts]
        code = f[tmp.cl]
        col = A._cellpx(code % 16, code // 16)
        mb.face(pts, "#%02x%02x%02x" % col[:3], hint=tuple(T(ang, f.normal.x, f.normal.y, f.normal.z)))
    bm.free()
    dz = WATER_Z + 0.2
    px, py, _ = T(ang, -1.0, 0, 0)
    person(mb, cx + px, cy + py, dz, rnd.choice(["#E63326", "#3A66C8", "#3E8A48", "#F28C26"]), rnd.choice(SKIN), face_ang=ang + math.pi / 2)
    for i in range(3):
        qx, qy, _ = T(ang, 0.3 + i * 0.6, 0, 0)
        F.cyl(mb, cx + qx, cy + qy, dz, dz + 0.2, 0.22, 0.26, 7, RATTAN[0], top="#8E7F4C", bottom=False)
        kind = rnd.choice(list(FRUIT))
        oct_ball(mb, cx + qx, cy + qy, dz + 0.3, 0.13, FRUIT[kind][0], FRUIT[kind][1])


def palm(mb, rnd, x, y, z, h):
    lean = rnd.uniform(-0.6, 0.6), rnd.uniform(-0.6, 0.6)
    segs = 4
    prev = None
    for s in range(segs + 1):
        t = s / segs
        cx, cy, cz = x + lean[0] * t * t * 2, y + lean[1] * t * t * 2, z + h * t
        r = 0.32 - 0.12 * t
        ring = [(cx + r * math.cos(2 * math.pi * i / 6), cy + r * math.sin(2 * math.pi * i / 6), cz) for i in range(6)]
        if prev:
            for i in range(6):
                j = (i + 1) % 6
                mb.face([prev[i], prev[j], ring[j], ring[i]], "#7A5A30" if s % 2 else "#6A4A28", away=(cx, cy, cz - h / segs / 2))
        prev = ring
    tx, ty, tz = x + lean[0] * 2, y + lean[1] * 2, z + h
    for k in range(8):
        a = 2 * math.pi * k / 8 + rnd.uniform(-0.2, 0.2)
        ca, sa = math.cos(a), math.sin(a)
        ln = rnd.uniform(2.6, 3.4)
        tip = (tx + ca * ln, ty + sa * ln, tz - 1.3)
        mid = (tx + ca * ln * 0.5, ty + sa * ln * 0.5, tz + 0.3)
        l = (mid[0] - sa * 0.55, mid[1] + ca * 0.55, mid[2])
        r = (mid[0] + sa * 0.55, mid[1] - ca * 0.55, mid[2])
        mb.face([(tx, ty, tz), l, tip], LEAF[k % 2], hint=UP)
        mb.face([(tx, ty, tz), tip, r], LEAF[2 + k % 2], hint=UP)
        mb.face([(tx, ty, tz - 0.03), (l[0], l[1], l[2] - 0.03), (tip[0], tip[1], tip[2] - 0.03)], "#2F4A2B", hint=DN)
        mb.face([(tx, ty, tz - 0.03), (tip[0], tip[1], tip[2] - 0.03), (r[0], r[1], r[2] - 0.03)], "#2F4A2B", hint=DN)
    for k in range(3):
        a = 2 * math.pi * k / 3
        oct_ball(mb, tx + 0.28 * math.cos(a), ty + 0.28 * math.sin(a), tz - 0.25, 0.16, "#5C9E4D")


def broad_tree(mb, rnd, x, y, z, h):
    F.cyl(mb, x, y, z, z + h * 0.45, 0.35, 0.25, 6, "#5E4A36", bottom=False)
    for k in range(4):
        r = rnd.uniform(1.8, 2.8)
        dx, dy = rnd.uniform(-1.2, 1.2), rnd.uniform(-1.2, 1.2)
        zc = z + h * 0.45 + rnd.uniform(0.3, 1.8) + 0.07 * k + uniq()
        F.cyl(mb, x + dx, y + dy, zc, zc + r * 0.9, r, r * 0.55, 7, LEAF[k % 4], top=LEAF[(k + 1) % 4], rot=rnd.uniform(0, 1), bottom=False)


def banana(mb, rnd, x, y, z):
    F.cyl(mb, x, y, z, z + 1.6, 0.16, 0.12, 5, "#6B9E5C", bottom=False)
    for k in range(6):
        a = 2 * math.pi * k / 6 + rnd.uniform(-0.3, 0.3)
        ca, sa = math.cos(a), math.sin(a)
        base = (x, y, z + 1.6)
        tip = (x + ca * 1.7, y + sa * 1.7, z + 1.9 + rnd.uniform(-0.4, 0.3))
        w = (-sa * 0.4, ca * 0.4)
        mid = (x + ca * 0.9, y + sa * 0.9, z + 2.3)
        mb.face([base, (mid[0] + w[0], mid[1] + w[1], mid[2]), tip, (mid[0] - w[0], mid[1] - w[1], mid[2])], LEAF[k % 4], hint=UP)
        mb.face([(base[0], base[1], base[2] - 0.03), (mid[0] - w[0], mid[1] - w[1], mid[2] - 0.03), (tip[0], tip[1], tip[2] - 0.03),
                 (mid[0] + w[0], mid[1] + w[1], mid[2] - 0.03)], "#2F4A2B", hint=DN)


def temple(mb, cx, cy, ang):
    def Q(x, y, z):
        p = T(ang, x, y, z)
        return (p[0] + cx, p[1] + cy, p[2])
    def box(x0, x1, y0, y1, z0, z1, col, top=None, bottom=False):
        F.pprism(mb, [Q(x0, y0, 0)[:2], Q(x1, y0, 0)[:2], Q(x1, y1, 0)[:2], Q(x0, y1, 0)[:2]], z0, z1, col, top=top, bottom=bottom)
    zb = 0.5
    for i in range(3):
        box(-11 + i * 0.8, 11 - i * 0.8, -7.5 + i * 0.8, 7.5 - i * 0.8, zb - 0.6 + i * 0.6 if i else zb - 0.6, zb + 0.6 * (i + 1), "#D8D1BE" if i % 2 == 0 else "#BDB5A2")
    z = zb + 1.8
    box(-8.5, 8.5, -5.0, 5.0, z, z + 6.0, WHITE)
    for i in range(5):   # columns along the front (2 cm proud)
        x = -7 + 3.5 * i
        box(x - 0.35, x + 0.35, -5.4, -5.02, z, z + 6.0, "#F0E6D0")
        box(x - 0.42, x + 0.42, -5.46, -4.98, z + 5.6, z + 6.05, GOLD)
    box(-1.2, 1.2, -5.08, -5.01, z, z + 4.0, RED)
    thai_roof(mb, cx, cy, ang, 19.5, 13.5, z + 5.9, 5.0, "#A6402F", GOLD)
    zz = T(ang, 0, 0, 0)
    thai_roof(mb, cx, cy, ang, 13.0, 9.0, z + 8.3, 4.6, "#2F5E9E", GOLD)
    thai_roof(mb, cx, cy, ang, 7.0, 5.0, z + 10.6, 3.6, "#A6402F", GOLD)


def chedi(mb, cx, cy, z0, s=1.0):
    prof = [(5.0, 0.0), (5.0, 1.2), (4.2, 1.2), (4.2, 2.4), (3.4, 2.4), (3.4, 3.4), (3.8, 4.4), (3.9, 6.4), (3.4, 8.2), (2.4, 9.4),
            (1.6, 9.8), (1.6, 11.0), (1.1, 11.0), (0.9, 14.0), (0.5, 17.0), (0.12, 20.0), (0.0, 21.0)]
    cols = []
    for i in range(len(prof) - 1):
        cols.append(WHITE if i < 5 else GOLD)
    prof = [(r * s, z0 + z * s) for r, z in prof]
    F.revolve(mb, prof, 12, cols, cx=cx, cy=cy)


def cloud(mb, rnd, cx, cy, cz, s):
    """A soft cumulus (decor_lib), about 2.4 s long."""
    import decor_lib
    decor_lib.soft_cloud(mb, rnd, cx, cy, cz, s * 2.4, ("#F2F2ED", "#EDEDEB"), detail=7)


def cloud_boxes_old(mb, rnd, cx, cy, cz, s):
    for k in range(rnd.randint(3, 5)):
        dx, dy = rnd.uniform(-s, s), rnd.uniform(-s, s)
        w, h, d = s * rnd.uniform(0.7, 1.3), s * rnd.uniform(0.25, 0.4), s * rnd.uniform(0.5, 0.9)
        u = uniq()
        F.b2(mb, cx + dx - w / 2, cx + dx + w / 2, cy + dy - d / 2, cy + dy + d / 2, cz + 0.05 * k + u, cz + 0.05 * k + h + 2 * u, "#F2F2ED" if k % 2 else "#EDEDEB")


# ================================================================== build
def build():
    A.new_scene()
    rnd = random.Random(606)
    root = A.mk("ARENA_06_market", (0, 0, 0), display="PLAIN_AXES", size=3.0)
    A.mk("MK_ARENA_CENTER", (0, 0, 0), parent=root)
    meta = {"barges": {}, "bridges": [], "boat": None, "parasols": [], "lanterns": 0, "crates": []}
    stats = {}

    # spawns: two per barge either side of the mat (exactly the islands' starts)
    def sp_pt(k, side):
        cx, cy = C[k]
        ux, uy = cx / RC, cy / RC
        px, py = -uy, ux
        return (cx - ux * 1.0 + px * side * 6.0, cy - uy * 1.0 + py * side * 6.0, 0.3)
    order = [("E", 1), ("W", 1), ("N", 1), ("S", 1), ("E", -1), ("W", -1), ("N", -1), ("S", -1)]

    barges = {}
    for k in ("E", "N", "W", "S"):
        cx, cy = C[k]
        piv = A.mk("MK_BARGE_%s" % k, (cx, cy, 0), parent=root, display="PLAIN_AXES", size=2.0)
        barges[k] = piv
        dirs = [d for d in barge_dirs(k)]
        al = barge_angles(dirs)
        mb = A.MB(); barge_deck(mb, k, al, dirs); mb.build("ROAD_SumoMarketBarge_%s_deck" % k, parent=piv)
        mb = A.MB(); barge_mat(mb); mb.build("ROAD_SumoMarketBarge_%s_mat" % k, parent=piv)
        mb = A.MB(); barge_rim(mb, al, dirs); mb.build("SOLID_SumoMarketBarge_%s_rim" % k, parent=piv)
        mb = A.MB(); barge_hull(mb, al, k); mb.build("DECO_SumoMarketBarge_%s_hull" % k, parent=piv)
        mb = A.MB(); barge_paint(mb, al, dirs, k); mb.build("DECO_SumoMarketBarge_%s_paint" % k, parent=piv)
        for i, (px, py) in enumerate(parasol_spots(k), 1):
            mb = A.MB(); parasol_stand(mb, px, py); mb.build("SOLID_SumoMarketParasol_%s_%d_stand" % (k, i), parent=piv)
            pp = A.mk("MK_PARASOL_%s_%d" % (k, i), (px, py, 2.75), parent=piv, display="PLAIN_AXES", size=0.6)
            mb = A.MB(); parasol_canopy(mb, k); mb.build("DECO_SumoMarketParasol_%s_%d" % (k, i), parent=pp)
            meta["parasols"].append(pp.name)
            for q in range(4):
                a = 2 * math.pi * (q + 0.5) / 4
                lp = A.mk("MK_LANTERN_P_%s_%d_%d" % (k, i, q), (1.3 * math.cos(a), 1.3 * math.sin(a), -0.2), parent=pp, display="PLAIN_AXES", size=0.2)
                mb = A.MB(); lantern_mesh(mb, h=0.5, body=["#E63326", "#FAD940", "#F28C26", "#E63326"][q]); mb.build("DECO_SumoMarketLantern_P_%s_%d_%d" % (k, i, q), parent=lp)
                meta["lanterns"] += 1
        meta["barges"][k] = {"centre": [cx, cy], "phase": PHASE[k]}
    for n, (k, side) in enumerate(order, 1):
        x, y, z = sp_pt(k, side)
        A.mk("MK_SPAWN_%d" % n, (x - C[k][0], y - C[k][1], z), A.face_dir_deg(-x, -y), parent=barges[k])

    # bridges
    for a, b in PAIRS:
        ang = math.atan2(C[b][1] - C[a][1], C[b][0] - C[a][0])
        mx, my = (C[a][0] + C[b][0]) / 2, (C[a][1] + C[b][1]) / 2
        piv = A.mk("MK_BRIDGE_%s_%s" % (a, b), (mx, my, 0), parent=root, display="PLAIN_AXES", size=2.0)
        mb = A.MB(); bridge_deck(mb, ang); mb.build("ROAD_SumoMarketBridge_%s_%s" % (a, b), parent=piv)
        mb = A.MB(); bridge_posts(mb, ang); mb.build("SOLID_SumoMarketBridge_%s_%s_posts" % (a, b), parent=piv)
        mb = A.MB(); bridge_under(mb, ang); mb.build("DECO_SumoMarketBridge_%s_%s_under" % (a, b), parent=piv)
        mb = A.MB(); bridge_rope(mb, ang); mb.build("DECO_SumoMarketBridge_%s_%s_rope" % (a, b), parent=piv)
        for sy in (-1, 1):
            pts = rope_pts(sy)
            for i in range(1, len(pts) - 1, 2):
                p = T(ang, *pts[i])
                lp = A.mk("MK_LANTERN_B_%s_%s_%d_%d" % (a, b, sy + 1, i), (p[0], p[1], p[2] - 0.02), parent=piv, display="PLAIN_AXES", size=0.2)
                mb = A.MB(); lantern_mesh(mb, h=0.62, r=0.2, body="#E63326" if i % 4 == 1 else "#FAD940")
                mb.build("DECO_SumoMarketLantern_B_%s_%s_%d_%d" % (a, b, sy + 1, i), parent=lp)
                meta["lanterns"] += 1
        meta["bridges"].append({"name": piv.name, "a": a, "b": b})

    # the long-tail boat, moored on the S barge's lagoon side, bow toward +x (counter-clockwise lap)
    boat = A.mk("MK_BOAT", (0, -BOAT_R, 0), parent=root, display="PLAIN_AXES", size=2.0)
    mb = A.MB(); boat_hull(mb); mb.build("SOLID_SumoMarketBoat_hull", parent=boat)
    mb = A.MB(); boat_gunwales(mb); boat_details(mb); mb.build("DECO_SumoMarketBoat_details", parent=boat)
    A.mk("MK_BOAT_BOW", (5.0, 0, 0), parent=boat, display="PLAIN_AXES", size=0.4)
    shaft = Vector((-7.55 + 4.75, 0, -0.78 - 0.72)).normalized()
    pv = A.mk("MK_PROP", (-7.62, 0, -0.82), parent=boat, display="PLAIN_AXES", size=0.4)
    mb = A.MB(); boat_prop(mb, shaft); mb.build("DECO_SumoMarketBoat_prop", parent=pv)
    A.mk("MK_PROP_AXIS", tuple(shaft * 0.5), parent=pv, display="PLAIN_AXES", size=0.2)
    meta["boat"] = {"moor": [0, -BOAT_R], "lap_radius": BOAT_R}

    # fruit crates (breakables): one on the outer side of every barge, one on the lagoon side, 0.21 m up (they settle
    # onto the heaving deck when the map starts, never inside it)
    kinds = ["mango", "dragon", "rambutan", "lime"]
    n = 0
    for k in ("E", "N", "W", "S"):
        cx, cy = C[k]
        ux, uy = cx / RC, cy / RC
        for s in (1, -1):
            n += 1
            loc = (cx + ux * 7.0 * s, cy + uy * 7.0 * s, 0.21)
            mb = A.MB(); crate_mesh(mb, kinds[(n - 1) % 4])
            ob = mb.build("BRK_crate_%d" % n, loc=loc, parent=root)
            ob.rotation_euler = (0, 0, math.atan2(uy, ux))
            meta["crates"].append(ob.name)

    # the water
    mb = A.MB()
    ring = [(190 * math.cos(2 * math.pi * i / 32), 190 * math.sin(2 * math.pi * i / 32), WATER_Z) for i in range(32)]
    mb.face(ring, WATER, hint=UP)
    mb.build("WATER_SumoMarket_water", parent=root)

    # lily pads and water hyacinth by the houses, the shrine raft in the lagoon's middle (no collider: decor)
    mb = A.MB()
    for i in range(70):
        a = rnd.uniform(0, 2 * math.pi)
        r = rnd.uniform(44, 92)
        x, y = r * math.cos(a), r * math.sin(a)
        rr = rnd.uniform(0.4, 0.9)
        pts = [(x + rr * math.cos(2 * math.pi * j / 7), y + rr * math.sin(2 * math.pi * j / 7), WATER_Z + 0.03 + 0.0015 * i) for j in range(7)]
        mb.face(pts, LEAF[i % 4], hint=UP)
        if i % 5 == 0:
            oct_ball(mb, x, y, WATER_Z + 0.12, 0.14, "#F0B8C0", WHITE)
    # the spirit-house shrine on its raft in the middle
    F.cyl(mb, 0, 0, WATER_Z - 0.3, WATER_Z + 0.25, 3.2, 3.2, 12, WOOD_D, top=WOOD[0], bottom=False)
    for i in range(12):
        a = 2 * math.pi * (i + 0.5) / 12
        oct_ball(mb, 2.6 * math.cos(a), 2.6 * math.sin(a), WATER_Z + 0.36, 0.2, ["#F28C26", "#FAD940", "#E63326"][i % 3], WHITE)
    F.cyl(mb, 0, 0, WATER_Z + 0.25, WATER_Z + 2.4, 0.22, 0.2, 8, WHITE, bottom=False)
    F.b2(mb, -0.9, 0.9, -0.9, 0.9, WATER_Z + 2.4, WATER_Z + 2.55, GOLD, skip=("-z",))
    F.b2(mb, -0.6, 0.6, -0.6, 0.6, WATER_Z + 2.551, WATER_Z + 3.5, RED, skip=("-z",))
    thai_roof(mb, 0, 0, 0.0, 1.8, 1.8, WATER_Z + 3.48, 1.3, GOLD, RED)
    mb.build("DECO_SumoMarket_env_water", parent=root)

    # stilt houses round the lagoon (SumoMarketStilts), piers between some
    mb = A.MB()
    nh = 22
    for i in range(nh):
        a = 2 * math.pi * (i + 0.3) / nh + rnd.uniform(-0.04, 0.04)
        r = rnd.uniform(56, 66) if i % 2 else rnd.uniform(64, 74)
        x, y = r * math.cos(a), r * math.sin(a)
        face = math.atan2(-y, -x)
        # the house's front (local -y) toward the lagoon
        stilt_house(mb, rnd, x, y, face + math.pi / 2, big=(i % 4 == 0))
        if i % 2 == 0:
            bx, by = (r - 7.0) * math.cos(a + 0.05), (r - 7.0) * math.sin(a + 0.05)
            small_boat(mb, rnd, bx, by, face + math.pi / 2 + rnd.uniform(-0.2, 0.2))
    mb.build("DECO_SumoMarketStilts_houses", parent=root)

    # vendor boats moored off the barges' outer sides and out in the canal: each its own object (they bob in Unity)
    spots = []
    for k in ("E", "N", "W", "S"):
        out = math.atan2(C[k][1], C[k][0])
        for s_ in (-1, 1):
            a = out + s_ * math.radians(24)
            spots.append((C[k][0] + 17.5 * math.cos(a), C[k][1] + 17.5 * math.sin(a), a + math.pi / 2 + s_ * 0.25))
    for i in range(6):
        a = 2 * math.pi * (i + 0.5) / 6 + rnd.uniform(-0.15, 0.15)
        r = rnd.uniform(44, 50)
        spots.append((r * math.cos(a), r * math.sin(a), a + math.pi / 2 + rnd.uniform(-0.5, 0.5)))
    for i, (x, y, ang) in enumerate(spots, 1):
        mb = A.MB()
        small_boat(mb, rnd, 0.0, 0.0, ang, scale=0.62 if i % 3 else 0.75)
        mb.build("DECO_SumoMarketVendor_%d" % i, loc=(x, y, 0.0), parent=root)

    # the shore: a jagged green bank all round (its inner face runs down under the water), palms, banana and trees
    mb = A.MB()
    NB = 48
    inner = []
    for i in range(NB):
        a = 2 * math.pi * i / NB
        r = 92 + 7 * math.sin(a * 3 + 1.0) + rnd.uniform(-3, 3)
        inner.append((r * math.cos(a), r * math.sin(a)))
    outer = [(260 * math.cos(2 * math.pi * i / NB), 260 * math.sin(2 * math.pi * i / NB)) for i in range(NB)]
    for i in range(NB):
        j = (i + 1) % NB
        mb.face([P3(inner[i], 0.5), P3(outer[i], 0.5), P3(outer[j], 0.5), P3(inner[j], 0.5)], ["#4C7A38", "#579940", "#4A7838"][i % 3], hint=UP)
        mb.face([P3(inner[i], -2.0), P3(inner[j], -2.0), P3(inner[j], 0.5), P3(inner[i], 0.5)], "#5C452E",
                hint=(-(inner[i][0] + inner[j][0]), -(inner[i][1] + inner[j][1]), 0))
    mb.build("DECO_SumoMarket_env_shore", parent=root)

    mb = A.MB()
    for i in range(70):
        a = rnd.uniform(0, 2 * math.pi)
        r = rnd.uniform(100, 135)
        x, y = r * math.cos(a), r * math.sin(a)
        if abs(dd(a, math.radians(50))) < 0.16:
            continue
        kind = rnd.random()
        if kind < 0.5:
            palm(mb, rnd, x, y, 0.5, rnd.uniform(7, 11))
        elif kind < 0.75:
            banana(mb, rnd, x, y, 0.5)
        else:
            broad_tree(mb, rnd, x, y, 0.5, rnd.uniform(6, 9))
    for i in range(40):
        a = 2 * math.pi * i / 40 + rnd.uniform(-0.05, 0.05)
        r = rnd.uniform(150, 175)
        broad_tree(mb, rnd, r * math.cos(a), r * math.sin(a), 0.5, rnd.uniform(9, 14))
    mb.build("DECO_SumoMarket_env_trees", parent=root)

    mb = A.MB()
    ta = math.radians(50)
    temple(mb, 128 * math.cos(ta), 128 * math.sin(ta), ta + math.pi / 2)
    tb = math.radians(62)
    chedi(mb, 140 * math.cos(tb), 140 * math.sin(tb), 0.5, 1.3)
    tc = math.radians(38)
    chedi(mb, 138 * math.cos(tc), 138 * math.sin(tc), 0.5, 0.75)
    # far hills
    for i in range(14):
        a = 2 * math.pi * i / 14 + rnd.uniform(-0.1, 0.1)
        r = rnd.uniform(215, 240)
        # limestone karst towers: a green skirt, sheer grey-green cliffs, a jungle crown
        x, y = r * math.cos(a), r * math.sin(a)
        H, R = rnd.uniform(38, 62), rnd.uniform(16, 26)
        rot = rnd.uniform(0, 1)
        F.cyl(mb, x, y, 0.4, H * 0.28, R, R * 0.72, 9, ["#3F7A3A", "#4A7838", "#38853D"][i % 3], rot=rot, bottom=False)
        F.cyl(mb, x, y, H * 0.28, H * 0.8, R * 0.72, R * 0.6, 9, ["#8D8478", "#7D746A", "#9E9C94"][i % 3], rot=rot, bottom=False)
        F.cyl(mb, x, y, H * 0.8, H, R * 0.6, R * 0.22, 9, ["#4A7838", "#3F7A3A", "#4F7A44"][i % 3], rot=rot, bottom=False)
    mb.build("DECO_SumoMarket_env_temple", parent=root)

    mb = A.MB()
    for i in range(12):
        a = rnd.uniform(0, 2 * math.pi)
        r = rnd.uniform(110, 190)
        cloud(mb, rnd, r * math.cos(a), r * math.sin(a), rnd.uniform(45, 65), rnd.uniform(6, 10))
    ob = mb.build("DECO_SumoMarket_env_clouds", parent=root)

    # flatten: every object a direct child of the root at its own world pose (the FBX exporter's baked axis
    # conversion mangles deeper hierarchies); the Unity builder parents them again by name (MK_ pivots)
    bpy.context.view_layer.update()
    mws = {o.name: o.matrix_world.copy() for o in bpy.data.objects}
    for o in bpy.data.objects:
        if o.parent is not None and o.parent != root:
            o.parent = root
    for o in bpy.data.objects:
        if o != root:
            o.matrix_world = mws[o.name]
    bpy.context.view_layer.update()

    # report the tris
    for o in bpy.data.objects:
        if o.type == "MESH":
            stats[o.name] = sum(len(p.vertices) - 2 for p in o.data.polygons)
    return root, meta, stats


def export(path):
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    bpy.ops.object.select_all(action="DESELECT")
    for o in bpy.data.objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'EMPTY', 'MESH'}, apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                             use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='AUTO')


def render(shots):
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = 16
    try:
        sc.cycles.use_denoising = True
        sc.cycles.denoiser = "OPENIMAGEDENOISE"
    except Exception:
        pass
    sc.render.threads_mode = "FIXED"
    sc.render.threads = 6
    sc.render.resolution_x = 512
    sc.render.resolution_y = 384
    sc.render.image_settings.file_format = "PNG"
    sc.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.new("MarketSky")
    w.use_nodes = True
    bg = w.node_tree.nodes["Background"]
    bg.inputs[0].default_value = (0.62, 0.8, 0.95, 1.0)
    bg.inputs[1].default_value = 0.9
    sc.world = w
    sun = bpy.data.lights.new("Sun", "SUN")
    sun.energy = 3.6
    sun.color = (1.0, 0.92, 0.78)
    so = bpy.data.objects.new("Sun", sun)
    so.rotation_euler = (math.radians(62), 0, math.radians(-35))
    sc.collection.objects.link(so)
    cam = bpy.data.cameras.new("Cam")
    cam.lens = 30
    cam.clip_end = 1200
    co = bpy.data.objects.new("Cam", cam)
    sc.collection.objects.link(co)
    sc.camera = co
    os.makedirs(OUT_REN, exist_ok=True)
    for name, loc, look, lens in shots:
        cam.lens = lens
        co.location = loc
        d = Vector(look) - Vector(loc)
        co.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
        sc.render.filepath = os.path.join(OUT_REN, "sumomarket_%s.png" % name)
        bpy.ops.render.render(write_still=True)
        print("RENDERED", sc.render.filepath)


SHOTS = [
    ("overview", (52, -58, 44), (0, 0, -2), 26),
    ("barge", (14, -10, 6.5), (RC, 0, 0.5), 30),
    ("bridge", (2, 8, 4.0), (C["E"][0] / 2, C["N"][1] / 2, 1.0), 32),
    ("boat", (6, -6.5, 2.6), (0, -BOAT_R, 0.3), 34),
    ("backdrop", (-10, -20, 5), (60, 90, 6), 30),
    ("crate", (RC - 3.2, 2.4, 1.6), (RC - 7.0, 0, 0.6), 40),
]


def main():
    root, meta, stats = build()
    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND, compress=False)
    export(OUT_FBX)
    print("EXPORTED", OUT_FBX, os.path.getsize(OUT_FBX))
    snapped = {("#" + k).upper(): ("#" + v).upper() for k, v in F._SNAP.items() if k != v}
    total = sum(stats.values())
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"fbx": OUT_FBX, "tris_total": total, "tris": stats, "meta": meta, "snapped_colors": snapped,
                   "rmax": RMAX, "water_z": WATER_Z, "boat_r": BOAT_R, "palette_cells_added": dict(A._P["new"])}, f, indent=1)
    print("TRIS_TOTAL", total, "NEWCELLS", A._P["new"])
    if os.environ.get("SM_RENDER") == "1":
        render(SHOTS if not os.environ.get("SM_SHOTS") else [s for s in SHOTS if s[0] in os.environ["SM_SHOTS"].split(",")])


if __name__ == "__main__":
    main()
