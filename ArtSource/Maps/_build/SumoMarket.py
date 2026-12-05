# -*- coding: utf-8 -*-
# SUMO "Yuzen Pazar" (Thai floating market, bright morning): the whole map as one prefixed model
# retheme of Map_Sumo_06_islands: the four islets are moored market barges (same centres, radius, spawns, rmax),
# bridges are arched canal bridges, the lagoon is the canal the long-tail boat laps every 30 s
# water sits 0.8 m under the decks (the splash is seen before the mode's elimination 3 m down)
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
import build_bomb_factory as F  # noqa: E402
import crowd_lib as CL  # noqa: E402
A = F.A

OUT_FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas", "SumoMarket.fbx")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "SumoMarket.blend")
OUT_REPORT = os.path.join(HERE, "sumomarket_report.json")
OUT_REN = os.path.join(BASE, "ArtSource", "Renders")

UP = (0, 0, 1)
DN = (0, 0, -1)

RIS = 11.0
DEL = math.asin(3.5 / RIS)
OLD_RIS = 8.0
SPAN = 30.0 - 2 * OLD_RIS * math.cos(math.asin(3.5 / OLD_RIS))   # 15.61 m
D = SPAN + 2 * RIS * math.cos(DEL)
RC = D / math.sqrt(2)                                                # 25.79 m
C = {"E": (RC, 0.0), "N": (0.0, RC), "W": (-RC, 0.0), "S": (0.0, -RC)}
PAIRS = [("E", "N"), ("N", "W"), ("W", "S"), ("S", "E")]
RMAX = RC + RIS
WATER_Z = -0.8
RIM_W, RIM_H = 0.6, 0.08
BOAT_R = 13.0          # the boat's lap radius round the lagoon (hull side 0.19 m off the barge rims)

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
    """a hair of height for stacked decor blobs (no two share a plane)"""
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


def lantern_mesh(mb, h=0.58, r=0.19, body="#E63326"):
    """12-sided ribbed Thai silk lantern with flared gold lotus caps and silk tassel."""
    F.b2(mb, -0.014, 0.014, -0.014, 0.014, -0.15, 0.0, ROPE, skip=("-z",))
    # Flared gold top lotus cap
    F.cyl(mb, 0, 0, -0.19, -0.14, 0.095, 0.055, 10, GOLD, bottom=False)
    F.cyl(mb, 0, 0, -0.21, -0.19, 0.105, 0.095, 10, "#9E2E24", bottom=False)
    prof = [(0.085, -0.21), (r * 0.84, -0.26), (r * 1.04, -0.34), (r * 1.04, -0.43), (r * 0.84, -0.51), (0.085, -0.55)]
    sides = 12
    for k in range(len(prof) - 1):
        a, b = prof[k], prof[k + 1]
        for i in range(sides):
            t0, t1 = 2 * math.pi * i / sides, 2 * math.pi * (i + 1) / sides
            # Subtle vertical rib fluting
            r0a = a[0] * (1.04 if i % 2 == 0 else 0.96)
            r1a = a[0] * (1.04 if (i + 1) % 2 == 0 else 0.96)
            r0b = b[0] * (1.04 if i % 2 == 0 else 0.96)
            r1b = b[0] * (1.04 if (i + 1) % 2 == 0 else 0.96)
            pts = [(r0a * math.cos(t0), r0a * math.sin(t0), a[1]), (r1a * math.cos(t1), r1a * math.sin(t1), a[1]),
                   (r1b * math.cos(t1), r1b * math.sin(t1), b[1]), (r0b * math.cos(t0), r0b * math.sin(t0), b[1])]
            tm = (t0 + t1) / 2
            col = body if k in (1, 2, 3) else ("#FAD940" if i % 3 == 0 else "#9E2E24")
            mb.face(pts, col, hint=(math.cos(tm), math.sin(tm), 0))
    # Gold bottom collar + flared silk tassel
    F.cyl(mb, 0, 0, -0.60, -0.55, 0.095, 0.085, 10, GOLD, top=None)
    F.cyl(mb, 0, 0, -h - 0.14, -0.60, 0.065, 0.025, 8, GOLD, bottom=False)
    F.cyl(mb, 0, 0, -h - 0.24, -h - 0.14, 0.02, 0.065, 8, "#E63326")


def person(mb, x, y, z, shirt, skin, hat=True, sitting=True, face_ang=0.0):
    """a boat vendor (shared spectator) sitting on the floor facing face_ang, in an ngob straw hat"""
    look = dict(shirt=shirt, skin=skin, pants="#1E2E52", hair="1c1c1e", shoes="2a2a2e", hat=None, scarf=None)
    _, top = CL.spectator(mb, x, y, z, rnd=random.Random(int(abs(x) * 97 + abs(y) * 13)), look_at=(x + math.cos(face_ang), y + math.sin(face_ang)),
                          pose=("stand" if sitting else "wave"), lod=1, look=look, sit=sitting, height=1.62)
    if hat:
        hx, hy, hz = top[0], top[1], top[2] - 0.07
        F.cyl(mb, hx, hy, hz, hz + 0.22, 0.4, 0.0, 10, STRAW, bottom=False)
        ring = [(hx + 0.4 * math.cos(2 * math.pi * i / 10), hy + 0.4 * math.sin(2 * math.pi * i / 10), hz - 0.001) for i in range(10)]
        mb.face(ring, "#B89966", hint=DN)


def barge_deck(mb, k, al, dirs):
    """Clean, harmonious sunlit teak deck planks (calm tones so cars & arena lines read clearly)."""
    P = [circ(RIS, a) for a in al]
    out = math.atan2(C[k][1], C[k][0])
    ux, uy = math.cos(out), math.sin(out)
    vx, vy = -uy, ux
    Q = [(p[0] * ux + p[1] * uy, p[0] * vx + p[1] * vy) for p in P]
    # Calm, closely matched teak plank shades (eliminates noisy patchwork contrast)
    calm_wood = ["#B5834E", "#AC7B47", "#B5834E", "#A47442"]
    w = 1.15
    n0 = int(math.floor(-RIS / w)) - 1
    for i in range(n0, -n0 + 1):
        u0, u1 = i * w, (i + 1) * w
        band = A.clip_poly(Q, 0, u0, True)
        if len(band) >= 3:
            band = A.clip_poly(band, 0, u1, False)
        if len(band) < 3:
            continue
        L = 6.5
        off = (i % 2) * (L * 0.5)
        v = -RIS - L + off
        j = 0
        while v < RIS:
            piece = A.clip_poly(band, 1, v, True)
            if len(piece) >= 3:
                piece = A.clip_poly(piece, 1, v + L, False)
            if len(piece) >= 3:
                pts = [(a * ux + b * vx, a * uy + b * vy, 0.0) for a, b in piece]
                mb.face(pts, calm_wood[(i + j) % len(calm_wood)], hint=UP)
            v += L
            j += 1
    n = len(al)
    for i in range(n):
        a0, a1 = al[i], al[(i + 1) % n]
        if in_arc(a0, dirs) and in_arc(a1, dirs):
            mb.face([P3(circ(RIS, a0), 0), P3(circ(RIS + RIM_W, a0), 0), P3(circ(RIS + RIM_W, a1), 0), P3(circ(RIS, a1), 0)],
                    WOOD_D, hint=UP)


def barge_mat(mb):
    """Clean concentric Thai courtyard medallion dome (0.3 m center lift, calm woven rings)."""
    zr = lambda r: 0.3 * (1 - (r / 4.0) ** 2)
    radii = [0.0, 1.1, 2.2, 3.3, 3.72, 4.0]
    ring_cols = ["#D9B226", "#C89B54", "#DFC68C", "#A82A22", "#6E4330"]
    ND = 32
    for j in range(len(radii) - 1):
        ra, rb = radii[j], radii[j + 1]
        col = ring_cols[j]
        for i in range(ND):
            a, b = 2 * math.pi * i / ND, 2 * math.pi * (i + 1) / ND
            pb = [(rb * math.cos(b), rb * math.sin(b), zr(rb)), (rb * math.cos(a), rb * math.sin(a), zr(rb))]
            if ra == 0:
                mb.face([(0, 0, zr(0)), pb[1], pb[0]], col, hint=UP)
            else:
                pa = [(ra * math.cos(a), ra * math.sin(a), zr(ra)), (ra * math.cos(b), ra * math.sin(b), zr(ra))]
                mb.face([pa[0], pb[1], pb[0], pa[1]], col, hint=UP)


def barge_rim(mb, al, dirs):
    """Clean lacquered teak & crimson gunwale lip (0.08 m high, 0.6 m wide) with gold outer accent; open at bridges."""
    n = len(al)
    for i in range(n):
        a0, a1 = al[i], al[(i + 1) % n]
        if in_arc(a0, dirs) and in_arc(a1, dirs):
            continue
        p0, p1 = circ(RIS, a0), circ(RIS, a1)
        m0, m1 = circ(RIS + RIM_W * 0.65, a0), circ(RIS + RIM_W * 0.65, a1)
        q0, q1 = circ(RIS + RIM_W, a0), circ(RIS + RIM_W, a1)
        tm = a0 + dd(a1, a0) * 0.5
        # Inner dark teak rail + crisp crimson outer lip
        mb.face([P3(p0, 0), P3(p1, 0), P3(m1, RIM_H * 0.7), P3(m0, RIM_H * 0.7)], WOOD_D, hint=UP)
        mb.face([P3(m0, RIM_H * 0.7), P3(m1, RIM_H * 0.7), P3(q1, RIM_H), P3(q0, RIM_H)], RED, hint=UP)
        mb.face([P3(q0, 0), P3(q1, 0), P3(q1, RIM_H), P3(q0, RIM_H)], GOLD, hint=(math.cos(tm), math.sin(tm), 0))


def barge_hull(mb, al, k):
    rings = [(RIS + RIM_W, 0.0), (RIS + RIM_W, -0.26), (RIS + 0.52, -0.55), (RIS + 0.25, -0.92), (RIS - 0.6, -1.45), (RIS - 2.5, -1.95)]
    cols = [WOOD_D, RED, GOLD, WOOD_DD, WOOD_K]
    R = [[(math.cos(a) * r, math.sin(a) * r, z) for a in al] for r, z in rings]
    n = len(al)
    for s in range(len(R) - 1):
        for i in range(n):
            j = (i + 1) % n
            am = (al[i] + dd(al[j], al[i]) / 2)
            mb.face([R[s][i], R[s][j], R[s + 1][j], R[s + 1][i]], cols[s], hint=(math.cos(am), math.sin(am), 0.2))
    mb.face(R[-1], WOOD_K, hint=DN)
    dirs = barge_dirs(k)
    # Sculpted exterior timber hull ribs & mooring bollards + rubber tire fenders
    for f in range(12):
        a = 2 * math.pi * f / 12 + 0.13
        if in_arc(a, dirs) or any(abs(dd(a, ph)) < DEL + 0.14 for ph in dirs):
            continue
        ca, sa = math.cos(a), math.sin(a)
        tx, ty = -sa, ca
        r0, r1 = RIS + RIM_W + 0.005, RIS + RIM_W + 0.22
        zc, rr = -0.40, 0.26
        ring = [(tx * rr * math.cos(2 * math.pi * i / 10), ty * rr * math.cos(2 * math.pi * i / 10), zc + rr * math.sin(2 * math.pi * i / 10)) for i in range(10)]
        for i in range(10):
            j = (i + 1) % 10
            pa = [(ca * r0 + ring[i][0], sa * r0 + ring[i][1], ring[i][2]), (ca * r0 + ring[j][0], sa * r0 + ring[j][1], ring[j][2]),
                  (ca * r1 + ring[j][0], sa * r1 + ring[j][1], ring[j][2]), (ca * r1 + ring[i][0], sa * r1 + ring[i][1], ring[i][2])]
            mb.face(pa, "#1A1A1C", away=(ca * (r0 + r1) / 2, sa * (r0 + r1) / 2, zc))
        mb.face([(ca * r1 + p[0], sa * r1 + p[1], p[2]) for p in ring], "#2E2C2A", hint=(ca, sa, 0))
        F.beam(mb, (ca * (r1 - 0.06), sa * (r1 - 0.06), zc + rr), (ca * (RIS + RIM_W + 0.03), sa * (RIS + RIM_W + 0.03), -0.02), 0.032, ROPE)
        # Exterior mooring cleat / bollard mounted just outside the rim (zero collision interference)
        if f % 2 == 0:
            bx, by = ca * (RIS + RIM_W + 0.14), sa * (RIS + RIM_W + 0.14)
            F.cyl(mb, bx, by, -0.42, 0.28, 0.14, 0.12, 8, WOOD_DD, top=GOLD, bottom=False)


def barge_paint(mb, al, dirs, k):
    """Clean inlaid Sumo ring boundary & subtle bridge entry guides (no visual clutter)."""
    # Crisp inlaid golden-cream Sumo boundary ring (r = 9.45..9.80 m, open at bridges)
    for i in range(64):
        a0, a1 = 2 * math.pi * i / 64, 2 * math.pi * (i + 1) / 64
        if in_arc(a0, dirs) or in_arc(a1, dirs):
            continue
        q = [circ(9.45, a0), circ(9.45, a1), circ(9.80, a1), circ(9.80, a0)]
        mb.face([P3(p, 0.012) for p in q], "#E8D7A8", hint=UP)
        q_in = [circ(9.35, a0), circ(9.35, a1), circ(9.45, a1), circ(9.45, a0)]
        mb.face([P3(p, 0.012) for p in q_in], WOOD_D, hint=UP)
    # Subtle dark-teak framing ring around the center medallion (r = 4.05..4.32 m)
    for i in range(48):
        a0, a1 = 2 * math.pi * i / 48, 2 * math.pi * (i + 1) / 48
        q = [circ(4.05, a0), circ(4.05, a1), circ(4.32, a1), circ(4.32, a0)]
        mb.face([P3(p, 0.012) for p in q], WOOD_D, hint=UP)
    # Clean directional entry threshold bars at both bridge mouths
    for ph in dirs:
        ca, sa = math.cos(ph), math.sin(ph)
        tx, ty = -sa, ca
        for r_bar, col in ((RIS - 1.1, "#E8D7A8"), (RIS - 0.5, RED)):
            cx, cy = ca * r_bar, sa * r_bar
            pts = [(cx - tx * 2.7 - ca * 0.18, cy - ty * 2.7 - sa * 0.18, 0.013),
                   (cx + tx * 2.7 - ca * 0.18, cy + ty * 2.7 - sa * 0.18, 0.013),
                   (cx + tx * 2.7 + ca * 0.18, cy + ty * 2.7 + sa * 0.18, 0.013),
                   (cx - tx * 2.7 + ca * 0.18, cy - ty * 2.7 + sa * 0.18, 0.013)]
            mb.face(pts, col, hint=UP)


def parasol_spots(k):
    out = math.atan2(C[k][1], C[k][0])
    return [circ(8.3, out + s * math.radians(38)) for s in (-1, 1)]


def parasol_stand(mb, x, y):
    """Sculpted terracotta lotus planter with arching fern fronds, hibiscus blooms, and banded bamboo pole."""
    # Curved terracotta urn via revolve (12 sides)
    urn_prof = [(0.38, 0.0), (0.48, 0.14), (0.56, 0.34), (0.50, 0.48), (0.59, 0.56), (0.55, 0.62)]
    F.revolve(mb, urn_prof, 12, [TERRA, "#B85D3B", TERRA, "#9C4F32", GOLD], cx=x, cy=y)
    F.cyl(mb, x, y, 0.56, 0.59, 0.48, 0.48, 10, "#4B3524", bottom=False)
    # 10 arching tropical fern fronds + 5 hibiscus flowers spilling over the urn
    for i in range(10):
        a = 2 * math.pi * i / 10 + 0.15
        ca, sa = math.cos(a), math.sin(a)
        p0 = (x + ca * 0.16, y + sa * 0.16, 0.60)
        p1 = (x + ca * 0.46, y + sa * 0.46, 0.92 + (i % 2) * 0.12)
        p2 = (x + ca * 0.72, y + sa * 0.72, 0.68 + (i % 2) * 0.08)
        w = (-sa * 0.14, ca * 0.14)
        mb.face([p0, (p1[0] + w[0], p1[1] + w[1], p1[2]), p2, (p1[0] - w[0], p1[1] - w[1], p1[2])], LEAF[i % 4], hint=UP)
        mb.face([(p0[0], p0[1], p0[2] - 0.02), (p1[0] - w[0], p1[1] - w[1], p1[2] - 0.02), (p2[0], p2[1], p2[2] - 0.02), (p1[0] + w[0], p1[1] + w[1], p1[2] - 0.02)], "#2F4A2B", hint=DN)
    for i in range(5):
        a = 2 * math.pi * i / 5 + 0.4
        oct_ball(mb, x + 0.36 * math.cos(a), y + 0.36 * math.sin(a), 0.76, 0.12, "#F2268C" if i % 2 else "#FAD940", WHITE, n=6)
    # Banded bamboo pole with gold collar rings and 4 decorative diagonal strut brackets near top
    zs = [0.58, 1.05, 1.52, 2.0, 2.42, 2.75]
    for s in range(len(zs) - 1):
        F.cyl(mb, x, y, zs[s], zs[s + 1] - 0.04, 0.08, 0.075, 8, BAMBOO[s % 2], bottom=False, top=None)
        F.cyl(mb, x, y, zs[s + 1] - 0.04, zs[s + 1], 0.10, 0.10, 8, GOLD if s == len(zs) - 2 else "#8E7F4C", bottom=False)
    for i in range(4):
        a = 2 * math.pi * i / 4 + math.pi / 4
        F.beam(mb, (x + 0.08 * math.cos(a), y + 0.08 * math.sin(a), 2.15),
               (x + 0.45 * math.cos(a), y + 0.45 * math.sin(a), 2.55), 0.035, WOOD_D)


def parasol_canopy(mb, k):
    """Curved 16-panel domed Thai market umbrella (3.3 m across) with scalloped valance, inner ribs, and gold spire finial."""
    c1, c2 = CANOPY[k]
    n = 16
    R_mid, R_rim = 0.92, 1.65
    za, zm, zr = 0.48, 0.16, -0.26
    mid = [(R_mid * math.cos(2 * math.pi * i / n), R_mid * math.sin(2 * math.pi * i / n)) for i in range(n)]
    rim = [(R_rim * math.cos(2 * math.pi * i / n), R_rim * math.sin(2 * math.pi * i / n)) for i in range(n)]
    for i in range(n):
        j = (i + 1) % n
        col = c1 if (i // 2) % 2 == 0 else c2
        col_alt = c2 if (i // 2) % 2 == 0 else c1
        # Upper dome + lower curved skirt (2-ring curved silhouette)
        mb.face([(0, 0, za), P3(mid[i], zm), P3(mid[j], zm)], col, hint=UP)
        mb.face([P3(mid[i], zm), P3(rim[i], zr), P3(rim[j], zr), P3(mid[j], zm)], col, hint=UP)
        # Underside
        mb.face([(0, 0, za - 0.035), P3(mid[j], zm - 0.035), P3(mid[i], zm - 0.035)], F.shade(col, 0.72), hint=DN)
        mb.face([P3(mid[i], zm - 0.035), P3(mid[j], zm - 0.035), P3(rim[j], zr - 0.035), P3(rim[i], zr - 0.035)], F.shade(col, 0.68), hint=DN)
        # Gold trim lip + scalloped hanging valance
        nx, ny = math.cos(2 * math.pi * (i + 0.5) / n), math.sin(2 * math.pi * (i + 0.5) / n)
        mb.face([P3(rim[i], zr), P3(rim[j], zr), P3(rim[j], zr - 0.05), P3(rim[i], zr - 0.05)], GOLD, hint=(nx, ny, 0))
        a0, a1 = rim[i], rim[j]
        o = 0.008
        mx, my = (a0[0] + a1[0]) * 0.5 + nx * o, (a0[1] + a1[1]) * 0.5 + ny * o
        q = [(a0[0] + nx * o, a0[1] + ny * o, zr - 0.05), (a1[0] + nx * o, a1[1] + ny * o, zr - 0.05), (mx, my, zr - 0.28)]
        mb.face(q, col_alt, hint=(nx, ny, 0))
        mb.face([(p[0] - nx * 0.01, p[1] - ny * 0.01, p[2]) for p in (q[0], q[2], q[1])], F.shade(col_alt, 0.75), hint=(-nx, -ny, 0))
        if i % 2 == 0:
            F.beam(mb, (rim[i][0] * 0.05, rim[i][1] * 0.05, -0.04), (rim[i][0] * 0.96, rim[i][1] * 0.96, zr - 0.05), 0.032, "#5E4A36")
    # Sculpted tiered golden lotus finial spire on top
    finial = [(0.18, za - 0.02), (0.14, za + 0.08), (0.09, za + 0.14), (0.12, za + 0.22), (0.05, za + 0.34), (0.0, za + 0.56)]
    F.revolve(mb, finial, 10, [RED, GOLD, GOLD, RED, GOLD], cx=0, cy=0)
    F.cyl(mb, 0, 0, -0.10, 0.05, 0.11, 0.11, 8, GOLD)


XR = D / 2 - RIS * math.cos(DEL)          # 7.81: rim at the bridge's edges (to the arc ends)
XN = XR + 1.45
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
    """Clean, harmonious teak arched bridge deck with crisp dark-teak side trim strips (no zebra striping)."""
    xs = bridge_stations()
    calm_bridge = ["#B5834E", "#AE7D49"]
    cw = HW - 0.38
    for i in range(len(xs) - 1):
        a, b = xs[i], xs[i + 1]
        ta, tb, ba, bb = bridge_top(a), bridge_top(b), bridge_bot(a), bridge_bot(b)
        is_span = abs(a) < XR - 0.01 or abs(b) < XR - 0.01
        col = calm_bridge[i % 2] if is_span else WOOD_D
        # Main clean driving surface
        mb.face([T(ang, a, -cw, ta), T(ang, b, -cw, tb), T(ang, b, cw, tb), T(ang, a, cw, ta)], col, hint=UP)
        # Crisp longitudinal side border strips for clear edge readability
        for s in (-1, 1):
            y0, y1 = (cw, HW) if s > 0 else (-HW, -cw)
            mb.face([T(ang, a, y0, ta), T(ang, b, y0, tb), T(ang, b, y1, tb), T(ang, a, y1, ta)], WOOD_D if is_span else WOOD_DD, hint=UP)
        mb.face([T(ang, a, -HW, ba), T(ang, b, -HW, bb), T(ang, b, HW, bb), T(ang, a, HW, ba)], WOOD_K, hint=DN)
        for s in (-1, 1):
            nrm = T(ang, 0, s, 0)
            mb.face([T(ang, a, s * HW, ba), T(ang, b, s * HW, bb), T(ang, b, s * HW, tb), T(ang, a, s * HW, ta)],
                    RED if is_span else WOOD_D, hint=nrm)
    for x, s in ((-XN, -1), (XN, 1)):
        mb.face([T(ang, x, -HW, bridge_bot(x)), T(ang, x, HW, bridge_bot(x)), T(ang, x, HW, bridge_top(x)), T(ang, x, -HW, bridge_top(x))],
                WOOD_D, hint=T(ang, s, 0, 0))


def bridge_under(mb, ang):
    """Curved timber arch ribs, structural cross-ties, and carved gold/crimson fascia along both bridge sides."""
    xs = [x for x in bridge_stations() if abs(x) <= XR - 0.5]
    for y in (-2.5, 2.5):
        for i in range(len(xs) - 1):
            a, b = xs[i], xs[i + 1]
            za, zb = bridge_bot(a), bridge_bot(b)
            # Deeper arch near the abutments, sleeker at the crown
            ha = 0.30 + 0.52 * ((a / XR) ** 2)
            hb = 0.30 + 0.52 * ((b / XR) ** 2)
            pts = [(a, y - 0.20), (b, y - 0.20), (b, y + 0.20), (a, y + 0.20)]
            for (p, q) in ((pts[0], pts[1]), (pts[2], pts[3])):
                zp = za if p[0] == a else zb
                zq = za if q[0] == a else zb
                hp = ha if p[0] == a else hb
                hq = ha if q[0] == a else hb
                mb.face([T(ang, p[0], p[1], zp - hp), T(ang, q[0], q[1], zq - hq), T(ang, q[0], q[1], zq - 0.004), T(ang, p[0], p[1], zp - 0.004)],
                        WOOD_DD, hint=T(ang, 0, 1 if p[1] > y else -1, 0))
            mb.face([T(ang, a, y - 0.20, za - ha), T(ang, b, y - 0.20, zb - hb), T(ang, b, y + 0.20, zb - hb), T(ang, a, y + 0.20, za - ha)],
                    WOOD_K, hint=DN)
    # Cross-ties connecting the two curved arch ribs
    for i in range(1, len(xs) - 1, 3):
        x = xs[i]
        zb = bridge_bot(x) - (0.28 + 0.45 * ((x / XR) ** 2))
        F.beam(mb, T(ang, x, -2.5, zb + 0.12), T(ang, x, 2.5, zb + 0.12), 0.14, WOOD_DD)
    # Carved gold trim rails + decorative side timber edge bumpers (0.14 m lip just outside driving width)
    for s in (-1, 1):
        for i in range(len(xs) - 1):
            a, b = xs[i], xs[i + 1]
            y = s * (HW + 0.012)
            ta, tb = bridge_top(a), bridge_top(b)
            # Upper gold molding + lower gold molding framing the red bridge side
            mb.face([T(ang, a, y, ta - 0.08), T(ang, b, y, tb - 0.08), T(ang, b, y, ta * 0 + tb), T(ang, a, y, ta)], GOLD, hint=T(ang, 0, s, 0))
            mb.face([T(ang, a, y, ta - 0.29), T(ang, b, y, tb - 0.29), T(ang, b, y, tb - 0.22), T(ang, a, y, ta - 0.22)], GOLD, hint=T(ang, 0, s, 0))
        # Subtle low timber curb posts along the bridge edges (visual only, flush at outer edge)
        for i in range(2, len(xs) - 2, 4):
            x = xs[i]
            zt = bridge_top(x)
            px, py, _ = T(ang, x, s * (HW + 0.08), 0)
            F.cyl(mb, px, py, zt - 0.22, zt + 0.28, 0.085, 0.075, 6, RED, top=GOLD, bottom=False)


POST_X = XR + 0.55
POST_Y = HW + 0.3
POST_H = 3.9


def bridge_posts(mb, ang):
    """Ornate Thai temple-style octagonal gateway pillars with stepped stone plinths, gold collars, and miniature pagoda roof caps."""
    for sx in (-1, 1):
        for sy in (-1, 1):
            x, y = sx * POST_X, sy * POST_Y
            cx, cy, _ = T(ang, x, y, 0)
            # Stepped octagonal white & gold stone plinth
            F.cyl(mb, cx, cy, -0.05, 0.26, 0.26, 0.24, 8, WHITE, rot=ang, bottom=False)
            F.cyl(mb, cx, cy, 0.26, 0.44, 0.22, 0.18, 8, GOLD, rot=ang, bottom=False)
            # Fluted octagonal crimson lacquered shaft with decorative mid & capital gold rings
            F.cyl(mb, cx, cy, 0.44, 2.0, 0.145, 0.135, 8, RED, rot=ang, bottom=False)
            F.cyl(mb, cx, cy, 2.0, 2.14, 0.165, 0.165, 8, GOLD, rot=ang, bottom=False)
            F.cyl(mb, cx, cy, 2.14, POST_H - 0.15, 0.135, 0.125, 8, RED, rot=ang, bottom=False)
            F.cyl(mb, cx, cy, POST_H - 0.15, POST_H + 0.08, 0.18, 0.22, 8, GOLD, rot=ang, bottom=False)
            # Miniature curved Thai pagoda roof cap + golden finial spire
            thai_roof(mb, cx, cy, ang, 0.82, 0.82, POST_H + 0.06, 0.52, "#A82A22", GOLD)
            F.cyl(mb, cx, cy, POST_H + 0.56, POST_H + 1.05, 0.075, 0.0, 8, GOLD, rot=ang, bottom=False)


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
        for i in range(len(pts) - 1):
            a, b = pts[i], pts[i + 1]
            m = ((a[0] + b[0]) / 2, a[1], (a[2] + b[2]) / 2 - 0.04)
            col = ["#E63326", "#FAD940", "#2A5FA8", "#3E8A48"][i % 4]
            q = [T(ang, a[0] * 0.75 + b[0] * 0.25, a[1], m[2] + 0.02), T(ang, a[0] * 0.25 + b[0] * 0.75, a[1], m[2] + 0.02), T(ang, m[0], a[1], m[2] - 0.32)]
            mb.face(q, col, hint=T(ang, 0, 1, 0))
            mb.face([T(ang, p[0], p[1], p[2]) for p in [(a[0] * 0.75 + b[0] * 0.25, a[1] - 0.006, m[2] + 0.02),
                                                         (m[0], a[1] - 0.006, m[2] - 0.32), (a[0] * 0.25 + b[0] * 0.75, a[1] - 0.006, m[2] + 0.02)]],
                    col, hint=T(ang, 0, -1, 0))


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
            if e == 5:
                mb.face(q, WOOD[k % 4] if k < len(rings) - 3 else WOOD_D, hint=UP)
            else:
                mb.face(q, cols_side[e], away=(xm, 0, zc))
    mb.face(rings[0], WOOD_D, hint=(-1, 0, 0))
    mb.face(rings[-1], paint[1], hint=(1, 0, 0))


def boat_gunwales(mb, st=BOAT_ST, col=RED, col2=YEL):
    """rails 1 cm above the deck edge (no shared plane) and a yellow sheer stripe 1 cm proud"""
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
    for i, col in enumerate(["#E63326", "#FAD940", "#F28C26", "#3E8A48", "#F0B8C0"]):
        x = 4.62 + i * 0.075
        hw = 0.28 - i * 0.045
        z = 0.98 + i * 0.1
        F.b2(mb, x, x + 0.06, -hw - 0.02, hw + 0.02, z - 0.06, z + 0.08, col)
    oct_ball(mb, 4.9, 0.0, 1.62, 0.12, "#F2F2ED", "#FAD940")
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
    for x, y in ((1.0, -0.62), (-0.1, 0.62)):
        z0 = deck(x) + 0.01
        for i in range(5):
            F.b2(mb, x - 0.2 + i * 0.09, x - 0.13 + i * 0.09, y - 0.1, y + 0.1, z0, z0 + 0.12 + 0.03 * (i % 2), "#FAD940", top="#E8C547", skip=("-z",))
    x0, x1, yw = -3.55, -1.25, 0.88
    for x in (x0 + 0.05, x1 - 0.05):
        for y in (-yw, yw):
            F.cyl(mb, x, y, deck(x) + 0.01, 1.92, 0.04, 0.038, 6, BAMBOO[0], bottom=False)
    # Curved arched Thai boat canopy roof (6 stripes x 4 curved arch segments)
    arch_y = [-yw - 0.16, -yw * 0.55, 0.0, yw * 0.55, yw + 0.16]
    arch_z = [1.88, 2.12, 2.22, 2.12, 1.88]
    for i in range(6):
        a = x0 + (x1 - x0) * i / 6
        b = x0 + (x1 - x0) * (i + 1) / 6
        col = "#E63326" if i % 2 == 0 else WHITE
        for s in range(len(arch_y) - 1):
            q = [(a, arch_y[s], arch_z[s]), (b, arch_y[s], arch_z[s]),
                 (b, arch_y[s + 1], arch_z[s + 1]), (a, arch_y[s + 1], arch_z[s + 1])]
            mb.face(q, col, hint=(0, (arch_y[s] + arch_y[s + 1]) * 0.25, 1))
            mb.face([(p[0], p[1], p[2] - 0.025) for p in (q[0], q[3], q[2], q[1])], F.shade(col, 0.72), hint=(0, 0, -1))
    # Flowing ceremonial silk bow ribbons fluttering from the upturned Thai prow
    for i, col in enumerate(["#E63326", "#FAD940", "#F2268C", "#3E8A48"]):
        s = -1 if i % 2 == 0 else 1
        ry = s * (0.14 + (i // 2) * 0.08)
        rz = 1.48 - i * 0.08
        mb.face([(4.92, ry * 0.4, rz), (4.42, ry * 1.4, rz - 0.34), (4.35, ry * 1.2, rz - 0.48), (4.88, ry * 0.3, rz - 0.10)], col, hint=(0, s, 0.2))
    person(mb, -2.4, 0.15, deck(-2.4) + 0.01, "#E63326", SKIN[0], face_ang=math.pi / 2 + 0.3)
    person(mb, -4.15, 0.0, deck(-4.15) + 0.01, "#3A66C8", SKIN[1], face_ang=0.0)
    F.cyl(mb, -4.45, 0.0, 0.42, 0.62, 0.09, 0.09, 6, "#3A3C41", bottom=False)
    F.b2(mb, -4.75, -4.2, -0.22, 0.22, 0.62, 1.0, "#8F979F", top="#B6BDC4", skip=("-z",))
    F.b2(mb, -4.65, -4.3, -0.16, 0.16, 1.0, 1.18, "#CC1F1A", top="#F23333", skip=("-z",))
    F.beam(mb, (-4.2, 0.0, 0.85), (-3.3, 0.0, 1.0), 0.05, "#2A2A2E")
    F.beam(mb, (-4.75, 0.0, 0.72), (-7.55, 0.0, -0.78), 0.09, "#5A5F66")


def boat_prop(mb, axis):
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


def crate_mesh(mb, kind):
    """Detailed slatted Thai market fruit crate with diagonal braces, gold-framed sign, woven liner, and sculpted tropical fruit."""
    h = 0.84
    o = 0.62
    F.b2(mb, -o + 0.06, o - 0.06, -o + 0.06, o - 0.06, 0.0, h - 0.04, WOOD_DD, top=RATTAN[1], skip=("-z",))
    # Top woven rattan rim collar
    for s, ax in ((1, "x"), (-1, "x"), (1, "y"), (-1, "y")):
        for k, (z0, z1) in enumerate(((0.04, 0.24), (0.31, 0.51), (0.58, 0.79))):
            col = WOOD[(k + (1 if ax == "x" else 0)) % 4]
            if ax == "x":
                x0, x1 = (o - 0.045, o) if s > 0 else (-o, -o + 0.045)
                F.b2(mb, x0, x1, -o + 0.08, o - 0.08, z0, z1, col, skip=("+y", "-y", "-x" if s > 0 else "+x"))
            else:
                y0, y1 = (o - 0.045, o) if s > 0 else (-o, -o + 0.045)
                F.b2(mb, -o + 0.08, o - 0.08, y0, y1, z0, z1, col, skip=("+x", "-x", "-y" if s > 0 else "+y"))
        # Diagonal reinforcement timber brace on all 4 sides
        if ax == "x":
            F.beam(mb, (s * (o - 0.01), -o + 0.14, 0.10), (s * (o - 0.01), o - 0.14, h - 0.10), 0.045, WOOD_D)
        else:
            F.beam(mb, (-o + 0.14, s * (o - 0.01), 0.10), (o - 0.14, s * (o - 0.01), h - 0.10), 0.045, WOOD_D)
    for sx in (-1, 1):
        for sy in (-1, 1):
            x0, x1 = (o - 0.09, o + 0.015) if sx > 0 else (-o - 0.015, -o + 0.09)
            y0, y1 = (o - 0.09, o + 0.015) if sy > 0 else (-o - 0.015, -o + 0.09)
            F.b2(mb, x0, x1, y0, y1, 0.0, h + 0.06, WOOD_D, top=GOLD, skip=("-z",))
    # Gold-framed painted market signboard on two opposite faces
    for s in (1, -1):
        x = s * (o + 0.015)
        mb.face([(x, -0.32, 0.32), (x, 0.32, 0.32), (x, 0.32, 0.72), (x, -0.32, 0.72)], GOLD, hint=(s, 0, 0))
        mb.face([(x + s * 0.004, -0.27, 0.37), (x + s * 0.004, 0.27, 0.37), (x + s * 0.004, 0.27, 0.67), (x + s * 0.004, -0.27, 0.67)], RED, hint=(s, 0, 0))
        mb.face([(x + s * 0.008, -0.15, 0.44), (x + s * 0.008, 0.15, 0.44), (x + s * 0.008, 0.15, 0.60), (x + s * 0.008, -0.15, 0.60)],
                FRUIT[kind][0] if kind != "mango" else YEL, hint=(s, 0, 0))
    # Lush sculpted tropical fruit mound + leafy green crown garnishes
    cols = FRUIT[kind]
    r = 0.165
    k = 0
    for i in range(3):
        for j in range(3):
            x, y = (i - 1) * 0.34, (j - 1) * 0.34
            oct_ball(mb, x, y, h + r * 0.78, r, cols[k % 3], cols[(k + 1) % 3], n=8, squash=1.18 if kind in ("mango", "dragon") else 0.95)
            k += 1
    for idx, (x, y) in enumerate(((-0.18, -0.18), (0.18, 0.18), (0.18, -0.18), (-0.18, 0.18), (0.0, 0.0))):
        zz = h + (0.48 if idx == 4 else 0.34)
        oct_ball(mb, x, y, zz, 0.155, cols[idx % 3], cols[0], n=8, squash=1.15)
        # Leafy green fruit crown / tropical leaf garnish
        for lf in range(3):
            la = 2 * math.pi * lf / 3 + idx * 0.7
            ca, sa = math.cos(la), math.sin(la)
            mb.face([(x, y, zz + 0.15), (x + ca * 0.18 - sa * 0.06, y + sa * 0.18 + ca * 0.06, zz + 0.28),
                     (x + ca * 0.24, y + sa * 0.24, zz + 0.22), (x + ca * 0.18 + sa * 0.06, y + sa * 0.18 - ca * 0.06, zz + 0.28)],
                    LEAF[lf % 4], hint=UP)


def thai_roof(mb, cx, cy, ang, L, W, z0, h, col, trim):
    """steep gable along local x, flared eaves, chofa horns at the gable tips"""
    hl, hw = L / 2, W / 2
    ridge = z0 + h
    P = lambda x, y, z: T(ang, x, y, z)
    off = (cx, cy)
    def Q(x, y, z):
        p = P(x, y, z)
        return (p[0] + off[0], p[1] + off[1], p[2])
    for s in (-1, 1):
        mb.face([Q(-hl, s * hw, z0), Q(hl, s * hw, z0), Q(hl, s * hw * 0.78, z0 + h * 0.18), Q(-hl, s * hw * 0.78, z0 + h * 0.18)], col,
                hint=P(0, s, 2.5))
        mb.face([Q(-hl, s * hw * 0.78, z0 + h * 0.18), Q(hl, s * hw * 0.78, z0 + h * 0.18), Q(hl, 0, ridge), Q(-hl, 0, ridge)], col,
                hint=P(0, s, 0.6))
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
    for i in range(4):
        for j in range(3):
            x = -L / 2 + 0.3 + (L - 0.6) * i / 3
            y = -W / 2 - 0.9 + 0.3 + (W + 1.8 - 0.6) * j / 2
            box(x - 0.12, x + 0.12, y - 0.12, y + 0.12, WATER_Z - 1.5, zf - 0.005, WOOD_K, skip=("-z",))
    # Diagonal X-bracing between front stilts for authentic timber waterfront construction
    yr_stilt = -W / 2 - 0.6
    for i in range(3):
        x0 = -L / 2 + 0.3 + (L - 0.6) * i / 3
        x1 = -L / 2 + 0.3 + (L - 0.6) * (i + 1) / 3
        F.beam(mb, Q(x0, yr_stilt, WATER_Z + 0.05), Q(x1, yr_stilt, zf - 0.12), 0.07, WOOD_DD)
        F.beam(mb, Q(x1, yr_stilt, WATER_Z + 0.05), Q(x0, yr_stilt, zf - 0.12), 0.07, WOOD_DD)
    box(-L / 2, L / 2, -W / 2 - 0.9, W / 2 + 0.9, zf, zf + 0.22, WOOD_D, top=WOOD[1])
    # walls set back, windows and door 2 cm proud on the front
    box(-L / 2 + 0.3, L / 2 - 0.3, -W / 2 + 0.3, W / 2 - 0.3, zf + 0.22, zf + 2.6, walls, skip=("-z",))
    yf = -W / 2 + 0.3 - 0.02
    for x in (-L / 4 - 0.3, L / 4 + 0.3):
        q = [Q(x - 0.5, yf, zf + 1.1), Q(x + 0.5, yf, zf + 1.1), Q(x + 0.5, yf, zf + 2.0), Q(x - 0.5, yf, zf + 2.0)]
        mb.face(q, "#3B4F60", hint=T(ang, 0, -1, 0))
        # Window sill & header trim
        box(x - 0.56, x + 0.56, yf - 0.08, yf + 0.02, zf + 1.03, zf + 1.11, WOOD_D)
        box(x - 0.56, x + 0.56, yf - 0.06, yf + 0.02, zf + 2.0, zf + 2.07, WOOD_D)
        for sx in (-1, 1):
            q = [Q(x + sx * 0.52, yf - 0.01, zf + 1.1), Q(x + sx * 0.98, yf - 0.01, zf + 1.1), Q(x + sx * 0.98, yf - 0.01, zf + 2.0), Q(x + sx * 0.52, yf - 0.01, zf + 2.0)]
            mb.face(q, TEAL if walls not in ("#9DB08A",) else RED, hint=T(ang, 0, -1, 0))
    q = [Q(-0.45, yf, zf + 0.23), Q(0.45, yf, zf + 0.23), Q(0.45, yf, zf + 2.1), Q(-0.45, yf, zf + 2.1)]
    mb.face(q, WOOD_K, hint=T(ang, 0, -1, 0))
    yr = -W / 2 - 0.8
    for i in range(7):
        x = -L / 2 + 0.15 + (L - 0.3) * i / 6
        box(x - 0.05, x + 0.05, yr - 0.05, yr + 0.05, zf + 0.22, zf + 1.05, WOOD_D, skip=("-z",))
    F.beam(mb, Q(-L / 2 + 0.15, yr, zf + 1.1), Q(L / 2 - 0.15, yr, zf + 1.1), 0.09, RED if rnd.random() < 0.5 else WOOD_D)
    # Front veranda bamboo posts + sloped awning canopy
    awning_col = rnd.choice([TEAL, "#E63326", "#2A5FA8", "#F28C26"])
    for sx in (-1, 1):
        px_a = sx * (L / 2 - 0.22)
        box(px_a - 0.06, px_a + 0.06, yr - 0.06, yr + 0.06, zf + 1.05, zf + 2.25, BAMBOO[0], skip=("-z",))
        # Hanging lantern under veranda corner
        lx, ly, lz = Q(px_a * 0.85, yr + 0.05, zf + 2.15)
        oct_ball(mb, lx, ly, lz - 0.22, 0.15, "#E63326" if sx < 0 else "#FAD940", GOLD, n=6, squash=1.25)
    aw_pts = [Q(-L / 2 + 0.05, yr - 0.25, zf + 2.15), Q(L / 2 - 0.05, yr - 0.25, zf + 2.15),
              Q(L / 2 - 0.05, -W / 2 + 0.28, zf + 2.55), Q(-L / 2 + 0.05, -W / 2 + 0.28, zf + 2.55)]
    mb.face(aw_pts, awning_col, hint=T(ang, 0, -0.35, 0.94))
    mb.face([(p[0], p[1], p[2] - 0.04) for p in aw_pts], WOOD_D, hint=T(ang, 0, 0.35, -0.94))
    thai_roof(mb, cx, cy, ang, L + 1.1, W + 1.4, zf + 2.55, 2.75 if big else 2.3, roof, GOLD if big else "#7A5A3C")
    for i in range(3):
        x = -L / 2 + 0.6 + i * 0.7
        px, py, _ = Q(x, -W / 2 - 0.45, 0)
        F.cyl(mb, px, py, zf + 0.22, zf + 0.5, 0.16, 0.2, 6, TERRA, bottom=False)
        F.cyl(mb, px, py, zf + 0.5, zf + 0.95, 0.28, 0.0, 5, LEAF[i % 4], bottom=False)
    for i in range(5):
        z = zf - 0.3 * i
        box(L / 2 - 1.1, L / 2 - 0.5, -W / 2 - 0.95 - 0.05, -W / 2 - 0.95 + 0.05, z - 0.04, z, WOOD_D)
    if big:
        q = [Q(-1.2, yf - 0.03, zf + 2.15), Q(1.2, yf - 0.03, zf + 2.15), Q(1.2, yf - 0.03, zf + 2.5), Q(-1.2, yf - 0.03, zf + 2.5)]
        mb.face(q, RED, hint=T(ang, 0, -1, 0))
        q = [Q(-1.0, yf - 0.04, zf + 2.22), Q(1.0, yf - 0.04, zf + 2.22), Q(1.0, yf - 0.04, zf + 2.43), Q(-1.0, yf - 0.04, zf + 2.43)]
        mb.face(q, YEL, hint=T(ang, 0, -1, 0))


def small_boat(mb, rnd, cx, cy, ang, scale=0.62):
    st = [(x * scale, hw * 0.9, WATER_Z + (zb + 0.25) * 0.55, WATER_Z + 0.2 + (zt - 0.36) * 0.6) for x, hw, zb, zt in BOAT_ST]
    tmp = A.MB()
    boat_hull(tmp, st, paint=(rnd.choice(["#2A5FA8", "#3E8A48", RED]), YEL))
    tmp.bm.normal_update()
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
    """Curved ringed coconut palm with 3-segment arched V-folded fronds and coconut cluster."""
    lean_a = rnd.uniform(0, 2 * math.pi)
    lean_r = rnd.uniform(1.0, 2.4)
    lx, ly = math.cos(lean_a) * lean_r, math.sin(lean_a) * lean_r
    segs = 7
    sides = 7
    prev = None
    for s in range(segs + 1):
        t = s / segs
        bend = t * t * (0.7 + 0.3 * t)
        cx, cy, cz = x + lx * bend, y + ly * bend, z + h * t
        r = (0.44 if s == 0 else 0.32 - 0.15 * t) * (1.06 if s % 2 else 0.96)
        ring = [(cx + r * math.cos(2 * math.pi * i / sides), cy + r * math.sin(2 * math.pi * i / sides), cz) for i in range(sides)]
        if prev:
            col = "#7A5A30" if s % 2 else "#6A4A28"
            for i in range(sides):
                j = (i + 1) % sides
                mb.face([prev[i], prev[j], ring[j], ring[i]], col, away=(cx, cy, cz - h / segs * 0.5))
        prev = ring
    tx, ty, tz = x + lx, y + ly, z + h
    # Two tiers of gracefully arched 3-segment V-folded palm fronds
    for tier, (n_fronds, len_mul, lift, droop, z_off) in enumerate(((7, 1.0, 0.95, 1.65, 0.0), (5, 0.72, 1.35, 0.55, 0.22))):
        for k in range(n_fronds):
            a = 2 * math.pi * (k + tier * 0.5) / n_fronds + rnd.uniform(-0.18, 0.18)
            ca, sa = math.cos(a), math.sin(a)
            ln = rnd.uniform(3.0, 4.1) * len_mul
            w1, w2 = 0.42 * len_mul, 0.52 * len_mul
            p0 = (tx, ty, tz + z_off)
            p1 = (tx + ca * ln * 0.36, ty + sa * ln * 0.36, tz + z_off + lift * 0.75)
            p2 = (tx + ca * ln * 0.74, ty + sa * ln * 0.74, tz + z_off + lift * 0.35 - droop * 0.35)
            p3 = (tx + ca * ln, ty + sa * ln, tz + z_off - droop)
            l1 = (p1[0] - sa * w1, p1[1] + ca * w1, p1[2] - 0.14)
            r1 = (p1[0] + sa * w1, p1[1] - ca * w1, p1[2] - 0.14)
            l2 = (p2[0] - sa * w2, p2[1] + ca * w2, p2[2] - 0.22)
            r2 = (p2[0] + sa * w2, p2[1] - ca * w2, p2[2] - 0.22)
            c_top = LEAF[(k + tier) % 4]
            c_side = LEAF[(k + tier + 1) % 4]
            # Upper arched V-ribbed frond
            mb.face([p0, l1, p1], c_top, hint=UP)
            mb.face([p0, p1, r1], c_side, hint=UP)
            mb.face([p1, l1, l2, p2], c_top, hint=UP)
            mb.face([p1, p2, r2, r1], c_side, hint=UP)
            mb.face([p2, l2, p3], c_top, hint=UP)
            mb.face([p2, p3, r2], c_side, hint=UP)
            # Dark underside for solid silhouette from below
            dz = -0.04
            mb.face([(p0[0], p0[1], p0[2] + dz), (p1[0], p1[1], p1[2] + dz), (l1[0], l1[1], l1[2] + dz)], "#2F4A2B", hint=DN)
            mb.face([(p0[0], p0[1], p0[2] + dz), (r1[0], r1[1], r1[2] + dz), (p1[0], p1[1], p1[2] + dz)], "#2F4A2B", hint=DN)
            mb.face([(p1[0], p1[1], p1[2] + dz), (p2[0], p2[1], p2[2] + dz), (l2[0], l2[1], l2[2] + dz), (l1[0], l1[1], l1[2] + dz)], "#2F4A2B", hint=DN)
            mb.face([(p1[0], p1[1], p1[2] + dz), (r1[0], r1[1], r1[2] + dz), (r2[0], r2[1], r2[2] + dz), (p2[0], p2[1], p2[2] + dz)], "#2F4A2B", hint=DN)
            mb.face([(p2[0], p2[1], p2[2] + dz), (p3[0], p3[1], p3[2] + dz), (l2[0], l2[1], l2[2] + dz)], "#2F4A2B", hint=DN)
            mb.face([(p2[0], p2[1], p2[2] + dz), (r2[0], r2[1], r2[2] + dz), (p3[0], p3[1], p3[2] + dz)], "#2F4A2B", hint=DN)
    for k in range(4):
        a = 2 * math.pi * k / 4 + 0.3
        oct_ball(mb, tx + 0.32 * math.cos(a), ty + 0.32 * math.sin(a), tz - 0.24, 0.17, "#6B522E", "#5C9E4D", n=6)


def broad_tree(mb, rnd, x, y, z, h):
    """Sculpted tropical rain/banyan tree with flared root trunk, angled branches, and layered organic foliage puffs."""
    # Flared root base + slightly leaning tapered trunk
    F.cyl(mb, x, y, z - 0.2, z + h * 0.18, 0.65, 0.38, 7, "#4E3A28", bottom=False)
    F.cyl(mb, x, y, z + h * 0.16, z + h * 0.48, 0.38, 0.26, 7, "#5E4A36", bottom=False)
    top_z = z + h * 0.46
    # 3-4 spreading branches with rich organic faceted foliage domes
    n_branches = 4
    base_a = rnd.uniform(0, 2 * math.pi)
    for k in range(n_branches):
        a = base_a + 2 * math.pi * k / n_branches + rnd.uniform(-0.28, 0.28)
        reach = rnd.uniform(1.6, 2.7)
        bz = top_z + rnd.uniform(0.9, 1.8)
        bx, by = x + math.cos(a) * reach, y + math.sin(a) * reach
        F.beam(mb, (x, y, top_z - 0.15), (bx, by, bz), 0.2, "#5E4A36")
        r = rnd.uniform(1.85, 2.65)
        oct_ball(mb, bx, by, bz + r * 0.28 + uniq(), r, LEAF[k % 4], LEAF[(k + 2) % 4], n=8, squash=0.72)
    # Lush crown puff over the center
    cr = rnd.uniform(2.3, 3.1)
    oct_ball(mb, x + rnd.uniform(-0.4, 0.4), y + rnd.uniform(-0.4, 0.4), top_z + 2.3 + uniq(), cr, LEAF[2], LEAF[3], n=8, squash=0.75)


def banana(mb, rnd, x, y, z):
    """Multi-stem banana grove clump with arching broad V-folded leaves."""
    for s_idx in range(2):
        sx = x + (0.0 if s_idx == 0 else rnd.uniform(-0.65, 0.65))
        sy = y + (0.0 if s_idx == 0 else rnd.uniform(-0.65, 0.65))
        sh = 1.9 if s_idx == 0 else 1.45
        F.cyl(mb, sx, sy, z - 0.1, z + sh, 0.18, 0.12, 6, "#6B9E5C", bottom=False)
        for k in range(6):
            a = 2 * math.pi * k / 6 + rnd.uniform(-0.25, 0.25) + s_idx * 0.4
            ca, sa = math.cos(a), math.sin(a)
            ln = rnd.uniform(1.7, 2.3) * (1.0 if s_idx == 0 else 0.82)
            base = (sx, sy, z + sh)
            mid = (sx + ca * ln * 0.52, sy + sa * ln * 0.52, z + sh + 0.72)
            tip = (sx + ca * ln, sy + sa * ln, z + sh + 0.18 + rnd.uniform(-0.35, 0.15))
            w = (-sa * 0.42, ca * 0.42)
            ml = (mid[0] + w[0], mid[1] + w[1], mid[2] - 0.1)
            mr = (mid[0] - w[0], mid[1] - w[1], mid[2] - 0.1)
            mb.face([base, ml, tip, mid], LEAF[k % 4], hint=UP)
            mb.face([base, mid, tip, mr], LEAF[(k + 1) % 4], hint=UP)
            mb.face([(base[0], base[1], base[2] - 0.03), (mid[0], mid[1], mid[2] - 0.03), (tip[0], tip[1], tip[2] - 0.03), (ml[0], ml[1], ml[2] - 0.03)], "#2F4A2B", hint=DN)
            mb.face([(base[0], base[1], base[2] - 0.03), (mr[0], mr[1], mr[2] - 0.03), (tip[0], tip[1], tip[2] - 0.03), (mid[0], mid[1], mid[2] - 0.03)], "#2F4A2B", hint=DN)


def rock_boulder(mb, rnd, cx, cy, cz, rx, ry, rz, col="#8D8478", col_top="#4F7A44"):
    """Organic faceted coastal limestone boulder with optional mossy cap."""
    n = 7
    ph = rnd.uniform(0, 2 * math.pi)
    r_bot = [(cx + rx * 0.92 * math.cos(2 * math.pi * i / n + ph) * (0.85 + 0.3 * math.sin(i * 2.1 + ph)),
              cy + ry * 0.92 * math.sin(2 * math.pi * i / n + ph) * (0.85 + 0.3 * math.cos(i * 1.7 + ph)),
              cz - rz * 0.35) for i in range(n)]
    r_mid = [(cx + rx * math.cos(2 * math.pi * i / n + ph + 0.2) * (0.82 + 0.32 * math.sin(i * 2.3 + ph)),
              cy + ry * math.sin(2 * math.pi * i / n + ph + 0.2) * (0.82 + 0.32 * math.cos(i * 1.9 + ph)),
              cz + rz * 0.35) for i in range(n)]
    r_top = [(cx + rx * 0.55 * math.cos(2 * math.pi * i / n + ph + 0.35),
              cy + ry * 0.55 * math.sin(2 * math.pi * i / n + ph + 0.35),
              cz + rz * 0.85) for i in range(n)]
    peak = (cx + rnd.uniform(-rx * 0.15, rx * 0.15), cy + rnd.uniform(-ry * 0.15, ry * 0.15), cz + rz)
    for i in range(n):
        j = (i + 1) % n
        mb.face([r_bot[i], r_bot[j], r_mid[j], r_mid[i]], col, away=(cx, cy, cz))
        mb.face([r_mid[i], r_mid[j], r_top[j], r_top[i]], "#7D746A" if i % 2 else col, away=(cx, cy, cz))
        mb.face([r_top[i], r_top[j], peak], col_top, away=(cx, cy, cz))


def karst_peak(mb, rnd, cx, cy, z0, H, R, is_shoulder=False):
    """Sculpted Thai/Krabi karst limestone spire with craggy vertical ridges, rock strata, and jungle crown."""
    n = 14 if not is_shoulder else 10
    ph = rnd.uniform(0, 2 * math.pi)
    lean_x = rnd.uniform(-R * 0.18, R * 0.18)
    lean_y = rnd.uniform(-R * 0.18, R * 0.18)
    # Height strata: (t_height, radius_factor, color)
    strata = [
        (0.00, 1.25, "#3A6E35"),
        (0.14, 1.02, "#467B3A"),
        (0.26, 0.82, "#578A42"),
        (0.38, 0.76, "#7A7369"),
        (0.54, 0.72, "#8F877B"),
        (0.68, 0.66, "#9E978B"),
        (0.79, 0.58, "#7D766B"),
        (0.88, 0.45, "#4A7E3C"),
        (0.95, 0.28, "#3B6E34"),
    ]
    rings = []
    for s_idx, (t, rf, _) in enumerate(strata):
        ring = []
        zz = z0 + H * t
        ox = cx + lean_x * (t ** 1.4)
        oy = cy + lean_y * (t ** 1.4)
        for i in range(n):
            a = 2 * math.pi * i / n + ph
            # Multi-harmonic craggy karst ribs + strata variation
            ridge = 1.0 + 0.24 * math.sin(3 * a + ph) + 0.15 * math.cos(5 * a - ph * 1.3 + s_idx * 0.25) + 0.08 * math.sin(7 * a + s_idx * 0.6)
            rr = R * rf * ridge
            dz = (0.04 * H * math.sin(4 * a + ph)) if 0 < s_idx < len(strata) - 1 else 0.0
            ring.append((ox + rr * math.cos(a), oy + rr * math.sin(a), zz + dz))
        rings.append(ring)
    apex = (cx + lean_x, cy + lean_y, z0 + H)
    for s in range(len(rings) - 1):
        col = strata[s][2]
        col_alt = strata[min(s + 1, len(strata) - 1)][2]
        for i in range(n):
            j = (i + 1) % n
            c_use = col if (i + s) % 3 != 0 else col_alt
            mb.face([rings[s][i], rings[s][j], rings[s + 1][j], rings[s + 1][i]], c_use, away=(cx, cy, z0 + H * strata[s][0]))
    for i in range(n):
        j = (i + 1) % n
        mb.face([rings[-1][i], rings[-1][j], apex], "#4A7E3C" if i % 2 else "#387236", away=(cx, cy, z0 + H * 0.85))


def floating_shrine(mb):
    """Ornate Floating Thai Lotus Pavilion in the center of the lagoon."""
    z0 = WATER_Z
    # Octagonal timber deck + stone lotus plinth + mooring bollards
    F.cyl(mb, 0, 0, z0 - 0.5, z0 + 0.28, 3.6, 3.45, 12, WOOD_D, top=WOOD[0], bottom=False)
    F.cyl(mb, 0, 0, z0 + 0.28, z0 + 0.42, 3.55, 3.48, 12, RED, top=WOOD[1], bottom=False)
    for i in range(8):
        a = 2 * math.pi * i / 8
        bx, by = 3.15 * math.cos(a), 3.15 * math.sin(a)
        F.cyl(mb, bx, by, z0 + 0.42, z0 + 0.88, 0.14, 0.12, 6, WOOD_DD, top=GOLD, bottom=False)
    # 12 floral offerings around the outer deck ring
    for i in range(12):
        a = 2 * math.pi * (i + 0.5) / 12
        oct_ball(mb, 2.55 * math.cos(a), 2.55 * math.sin(a), z0 + 0.52, 0.22, ["#F28C26", "#FAD940", "#F2268C"][i % 3], WHITE, n=6)
    # Tiered white & gold carved lotus pedestal
    ped = [(2.1, z0 + 0.42), (1.95, z0 + 0.72), (1.55, z0 + 0.85), (1.42, z0 + 1.15), (1.25, z0 + 1.25)]
    F.revolve(mb, ped, 12, [WHITE, GOLD, WHITE, GOLD], cx=0, cy=0)
    # 4 ornate red & gold corner pillars supporting the shrine pavilion
    zp = z0 + 1.25
    for sx in (-1, 1):
        for sy in (-1, 1):
            px, py = sx * 0.92, sy * 0.92
            F.cyl(mb, px, py, zp, zp + 2.25, 0.13, 0.11, 8, RED, bottom=False)
            F.cyl(mb, px, py, zp, zp + 0.25, 0.18, 0.16, 8, GOLD, bottom=False)
            F.cyl(mb, px, py, zp + 2.1, zp + 2.3, 0.17, 0.17, 8, GOLD, bottom=False)
            # Corner hanging lanterns
            oct_ball(mb, sx * 1.38, sy * 1.38, zp + 1.85, 0.18, "#E63326", "#FAD940", n=6, squash=1.3)
    # Golden inner altar & spire statue
    F.b2(mb, -0.52, 0.52, -0.52, 0.52, zp, zp + 0.75, GOLD, top=YEL, skip=("-z",))
    F.cyl(mb, 0, 0, zp + 0.75, zp + 1.65, 0.28, 0.05, 8, GOLD, bottom=False)
    # Double-tiered sweeping Thai gable pavilion roofs + golden finial spire
    thai_roof(mb, 0, 0, 0.0, 3.1, 3.1, zp + 2.25, 1.55, "#A82A22", GOLD)
    thai_roof(mb, 0, 0, math.pi / 4, 2.0, 2.0, zp + 3.25, 1.25, GOLD, RED)
    F.cyl(mb, 0, 0, zp + 4.45, zp + 5.55, 0.14, 0.0, 8, GOLD, bottom=False)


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
    for i in range(5):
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
    import decor_lib
    decor_lib.soft_cloud(mb, rnd, cx, cy, cz, s * 2.4, ("#F2F2ED", "#EDEDEB"), detail=7)


def cloud_boxes_old(mb, rnd, cx, cy, cz, s):
    for k in range(rnd.randint(3, 5)):
        dx, dy = rnd.uniform(-s, s), rnd.uniform(-s, s)
        w, h, d = s * rnd.uniform(0.7, 1.3), s * rnd.uniform(0.25, 0.4), s * rnd.uniform(0.5, 0.9)
        u = uniq()
        F.b2(mb, cx + dx - w / 2, cx + dx + w / 2, cy + dy - d / 2, cy + dy + d / 2, cz + 0.05 * k + u, cz + 0.05 * k + h + 2 * u, "#F2F2ED" if k % 2 else "#EDEDEB")


def build():
    A.new_scene()
    rnd = random.Random(606)
    root = A.mk("ARENA_06_market", (0, 0, 0), display="PLAIN_AXES", size=3.0)
    A.mk("MK_ARENA_CENTER", (0, 0, 0), parent=root)
    meta = {"barges": {}, "bridges": [], "boat": None, "parasols": [], "lanterns": 0, "crates": []}
    stats = {}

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

    # long-tail boat moored on the S barge's lagoon side, bow toward +x (counter-clockwise lap)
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

    # Subdivided concentric radial water mesh (20 rings x 64 segments) for smooth Gerstner wave displacement
    mb = A.MB()
    w_radii = [4.0, 8.5, 13.5, 19.0, 25.0, 31.0, 37.5, 44.5, 52.0, 60.0, 68.5, 77.5, 86.5, 96.0, 108.0, 124.0, 145.0, 172.0, 205.0]
    wn = 64
    prev_ring = None
    for ri, r in enumerate(w_radii):
        ring = [(r * math.cos(2 * math.pi * i / wn), r * math.sin(2 * math.pi * i / wn), WATER_Z) for i in range(wn)]
        if prev_ring is None:
            for i in range(wn):
                j = (i + 1) % wn
                mb.face([(0.0, 0.0, WATER_Z), ring[i], ring[j]], WATER, hint=UP)
        else:
            for i in range(wn):
                j = (i + 1) % wn
                mb.face([prev_ring[i], ring[i], ring[j], prev_ring[j]], WATER, hint=UP)
        prev_ring = ring
    mb.build("WATER_SumoMarket_water", parent=root)

    # Floating lily pads with blooming lotus flowers + ornate center Floating Thai Lotus Pavilion
    mb = A.MB()
    for i in range(85):
        a = rnd.uniform(0, 2 * math.pi)
        r = rnd.uniform(43, 91)
        x, y = r * math.cos(a), r * math.sin(a)
        rr = rnd.uniform(0.45, 0.95)
        rot_pad = rnd.uniform(0, 2 * math.pi)
        # Notched lily pad leaf (9-sided fan with V-notch)
        pad_pts = [(x, y, WATER_Z + 0.04 + 0.0012 * i)]
        for j in range(9):
            ang_p = rot_pad + 0.25 + (2 * math.pi - 0.5) * j / 8
            pad_pts.append((x + rr * math.cos(ang_p), y + rr * math.sin(ang_p), WATER_Z + 0.04 + 0.0012 * i))
        for j in range(1, len(pad_pts) - 1):
            mb.face([pad_pts[0], pad_pts[j], pad_pts[j + 1]], LEAF[i % 4], hint=UP)
        if i % 4 == 0:
            # Multi-petaled lotus bloom
            lz = WATER_Z + 0.09 + 0.0012 * i
            for pet in range(6):
                pa = rot_pad + 2 * math.pi * pet / 6
                ca, sa = math.cos(pa), math.sin(pa)
                mb.face([(x, y, lz), (x + ca * 0.24 - sa * 0.1, y + sa * 0.24 + ca * 0.1, lz + 0.14),
                         (x + ca * 0.34, y + sa * 0.34, lz + 0.09), (x + ca * 0.24 + sa * 0.1, y + sa * 0.24 - ca * 0.1, lz + 0.14)],
                        "#F0B8C0" if pet % 2 else "#F2268C", hint=UP)
            oct_ball(mb, x, y, lz + 0.1, 0.09, YEL, WHITE, n=5)
    floating_shrine(mb)
    mb.build("DECO_SumoMarket_env_water", parent=root)

    mb = A.MB()
    nh = 22
    for i in range(nh):
        a = 2 * math.pi * (i + 0.3) / nh + rnd.uniform(-0.04, 0.04)
        r = rnd.uniform(56, 66) if i % 2 else rnd.uniform(64, 74)
        x, y = r * math.cos(a), r * math.sin(a)
        face = math.atan2(-y, -x)
        stilt_house(mb, rnd, x, y, face + math.pi / 2, big=(i % 4 == 0))
        if i % 2 == 0:
            bx, by = (r - 7.0) * math.cos(a + 0.05), (r - 7.0) * math.sin(a + 0.05)
            small_boat(mb, rnd, bx, by, face + math.pi / 2 + rnd.uniform(-0.2, 0.2))
    mb.build("DECO_SumoMarketStilts_houses", parent=root)

    # each vendor boat is its own object (they bob in Unity)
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

    # Sculpted multi-ring tropical shoreline: sandy water edge, gentle grass bank, rolling valley hills & coastal boulders
    mb = A.MB()
    NB = 72
    shore_r = []
    for i in range(NB):
        a = 2 * math.pi * i / NB
        r = 92.0 + 7.0 * math.sin(a * 3.0 + 1.0) + 2.5 * math.cos(a * 7.0 - 0.6) + rnd.uniform(-1.5, 1.5)
        shore_r.append(r)

    def shore_ring(offset_r, z_fn):
        pts = []
        for i in range(NB):
            a = 2 * math.pi * i / NB
            rr = shore_r[i] + offset_r
            pts.append((rr * math.cos(a), rr * math.sin(a), z_fn(a, i)))
        return pts

    r_sub = shore_ring(-4.5, lambda a, i: -2.4)
    r_beach0 = shore_ring(0.0, lambda a, i: WATER_Z - 0.15)
    r_beach1 = shore_ring(5.0, lambda a, i: 0.52 + 0.12 * math.sin(a * 5.0))
    r_meadow = shore_ring(46.0, lambda a, i: 1.6 + 1.1 * math.sin(a * 4.0 + 0.5) + 0.5 * math.cos(a * 9.0))
    r_hills = shore_ring(105.0, lambda a, i: 7.5 + 3.5 * math.sin(a * 5.0 - 0.4) + 2.2 * math.cos(a * 8.0))
    r_outer = [(275 * math.cos(2 * math.pi * i / NB), 275 * math.sin(2 * math.pi * i / NB),
                18.0 + 6.5 * math.sin(2 * math.pi * i / NB * 4.0 + 1.0)) for i in range(NB)]

    bands = [
        (r_sub, r_beach0, ["#6E5538", "#654D32", "#755B3D"]),
        (r_beach0, r_beach1, ["#C4A978", "#B89D6E", "#CCB282"]),
        (r_beach1, r_meadow, ["#4C7A38", "#579940", "#4A7838"]),
        (r_meadow, r_hills, ["#3F7335", "#487E3B", "#3A6B32"]),
        (r_hills, r_outer, ["#35642E", "#3D6E34", "#2F5B2A"]),
    ]
    for ring_a, ring_b, cols in bands:
        for i in range(NB):
            j = (i + 1) % NB
            mb.face([ring_a[i], ring_b[i], ring_b[j], ring_a[j]], cols[i % len(cols)], hint=UP)

    # Organic mossy coastal boulders clustered along the sandy shoreline
    for i in range(32):
        idx = int(i * NB / 32) % NB
        a = 2 * math.pi * idx / NB + rnd.uniform(-0.04, 0.04)
        rr = shore_r[idx] + rnd.uniform(0.5, 4.5)
        bx, by = rr * math.cos(a), rr * math.sin(a)
        rock_boulder(mb, rnd, bx, by, WATER_Z + 0.45, rnd.uniform(1.4, 3.2), rnd.uniform(1.2, 2.8), rnd.uniform(1.1, 2.5))
        if i % 2 == 0:
            rock_boulder(mb, rnd, bx + rnd.uniform(-2.2, 2.2), by + rnd.uniform(-2.2, 2.2), WATER_Z + 0.25,
                         rnd.uniform(0.9, 1.8), rnd.uniform(0.8, 1.7), rnd.uniform(0.7, 1.4))
    mb.build("DECO_SumoMarket_env_shore", parent=root)

    mb = A.MB()
    for i in range(78):
        a = rnd.uniform(0, 2 * math.pi)
        r = rnd.uniform(100, 138)
        x, y = r * math.cos(a), r * math.sin(a)
        if abs(dd(a, math.radians(50))) < 0.16:
            continue
        z_g = 0.55 + (r - 98.0) * 0.025
        kind = rnd.random()
        if kind < 0.52:
            palm(mb, rnd, x, y, z_g, rnd.uniform(7.5, 12.0))
        elif kind < 0.74:
            banana(mb, rnd, x, y, z_g)
        else:
            broad_tree(mb, rnd, x, y, z_g, rnd.uniform(6.5, 10.0))
    for i in range(44):
        a = 2 * math.pi * i / 44 + rnd.uniform(-0.05, 0.05)
        r = rnd.uniform(148, 178)
        z_g = 1.8 + (r - 145.0) * 0.08
        broad_tree(mb, rnd, r * math.cos(a), r * math.sin(a), z_g, rnd.uniform(9, 14))
    mb.build("DECO_SumoMarket_env_trees", parent=root)

    mb = A.MB()
    ta = math.radians(50)
    temple(mb, 128 * math.cos(ta), 128 * math.sin(ta), ta + math.pi / 2)
    tb = math.radians(62)
    chedi(mb, 140 * math.cos(tb), 140 * math.sin(tb), 0.9, 1.3)
    tc = math.radians(38)
    chedi(mb, 138 * math.cos(tc), 138 * math.sin(tc), 0.9, 0.75)
    # Dramatic sculpted Krabi-style karst limestone peaks + shoulder crags + base boulders
    for i in range(14):
        a = 2 * math.pi * i / 14 + rnd.uniform(-0.1, 0.1)
        r = rnd.uniform(208, 238)
        x, y = r * math.cos(a), r * math.sin(a)
        H, R = rnd.uniform(44, 72), rnd.uniform(18, 28)
        karst_peak(mb, rnd, x, y, 4.0, H, R, is_shoulder=False)
        # Secondary shoulder spire beside main peak for organic mountain range silhouette
        sa = a + rnd.choice((-1, 1)) * rnd.uniform(0.08, 0.14)
        sr = r - rnd.uniform(6, 16)
        karst_peak(mb, rnd, sr * math.cos(sa), sr * math.sin(sa), 3.0, H * rnd.uniform(0.48, 0.68), R * rnd.uniform(0.58, 0.75), is_shoulder=True)
        # Base talus boulders
        for b_i in range(2):
            ba = a + rnd.uniform(-0.12, 0.12)
            br = r - R * rnd.uniform(0.9, 1.35)
            rock_boulder(mb, rnd, br * math.cos(ba), br * math.sin(ba), 5.0, rnd.uniform(4, 7), rnd.uniform(4, 7), rnd.uniform(3.5, 6.5))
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
