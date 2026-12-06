# Football: inside a caldera. A basalt mesa over a lava lake: cracked glowing floor, iron cage on basalt pylons with fire
# bowls, terraces cut into the rock, spires and boulders in the lava, lava falls down the caldera wall, the cone behind.
# MK_VENT_n with DECO_vent_n / DECO_vent_glow_n puff, MK_LIGHT_n shine up from the lava, MK_SMOKE_n smoke.
import math, random, sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from mathutils import Vector, noise as N
import arena_lib as L
from arena_lib import MB, mk
import football_shell as S
import football_kit as K
import crowd_lib as CL

rnd = random.Random(5)
S.snap_palette()
L.new_scene()
BAS, BAS2, BAS3, IRON = "2a2826", "3a3836", "34363c", "1f1d1c"
HOT, HOT2 = "f2801a", "f5cc1a"
INFO = S.build(dict(pitch_a="333339", pitch_b="2d2b29", line="f2c230", wall_top=BAS2, wall_out=BAS, ramp_red="d91f1f", ramp_blue="1f66d9",
                    goal_red="5a1618", goal_blue="1a2e4d", net="c9cdd2", wall_low=None, goal_out=BAS))
K.skin_pitch()
HX, HY, G = S.HX, S.HY, S.G
LAVA_Z = -9.6
NB = 128
RIN = [math.hypot(*p) for p in K.rr_ring(HX + 1.0, HY + 1.0, 11.0, NB)]


def edge_r(a):
    c, s = math.cos(a), math.sin(a)
    return (1.0 / math.sqrt((c / (HX + 41.0)) ** 2 + (s / (HY + 34.0)) ** 2)) * (1.0 + 0.1 * N.noise(Vector((c * 2.2, s * 2.2, 3.0))) + 0.05 * N.noise(Vector((c * 7.0, s * 7.0, 1.0))))


def mesa(x, y, t=0.0):
    r, a = math.hypot(x, y), math.atan2(y, x)
    re = edge_r(a)
    u = (r - re) / 16.0     # 0 at the cliff edge, 1 at its foot
    top = G + 0.25 * K.fbm(x, y, 9.0, 3, 2.0) * S.smooth((r - RIN[int(round(a / math.tau * NB)) % NB] - 3.0) / 6.0) + 1.2 * S.smooth((u + 0.5) / 0.5) * max(0.0, K.fbm(x, y, 14.0, 3, 7.0))
    if u <= 0.0:
        return top
    drop = S.smooth(u) ** 0.6
    return top + (LAVA_Z - 3.0 - top) * drop + 1.6 * K.fbm(x, y, 6.0, 3, 5.0) * math.sin(min(1.0, u) * math.pi)


inner = K.rr_ring(HX + 1.0, HY + 1.0, 11.0, NB)
outer = [((edge_r(math.tau * i / NB) + 17.0) * math.cos(math.tau * i / NB), (edge_r(math.tau * i / NB) + 17.0) * math.sin(math.tau * i / NB)) for i in range(NB)]
K.terrain_um("DECO_ground_Basalt", inner, outer, 30, mesa, 5.0, power=1.25)

# the lava lake; falls down the caldera wall (v runs down the sheet)
lake = K.UM()
rings = K.grid_rings(K.circle(40.0, 48), K.circle(380.0, 48), 6, 1.4)
for k in range(6):
    for i in range(48):
        j = (i + 1) % 48
        q = [(rings[k][i][0], rings[k][i][1], LAVA_Z), (rings[k][j][0], rings[k][j][1], LAVA_Z), (rings[k + 1][j][0], rings[k + 1][j][1], LAVA_Z), (rings[k + 1][i][0], rings[k + 1][i][1], LAVA_Z)]
        lake.face(q, [(p[0] / 16.0, p[1] / 16.0) for p in q], (0, 0, 1))
lake.build("DECO_lavaflow_sea")

# the caldera wall around, the cone beyond
RIM = 235.0


def caldera(x, y, t=0.0):
    r, a = math.hypot(x, y), math.atan2(y, x)
    crest = 62.0 + 46.0 * K.ridge(math.cos(a) * 2.0, math.sin(a) * 2.0, 1.0, 3, 3.0) + 30.0 * max(0.0, math.sin(a)) ** 2
    u = (r - 150.0) / (RIM - 150.0)
    if u < 1.0:
        z = LAVA_Z - 4.0 + (crest + 14.0) * S.smooth(u) ** 0.8
    else:
        z = LAVA_Z + 10.0 + crest - (crest * 0.75) * S.smooth((u - 1.0) / 2.6)
    return z + 9.0 * K.fbm(x, y, 40.0, 4, 6.0) * S.smooth(u * 2.0)


K.terrain_um("DECO_caldera", K.circle(150.0, 96), K.circle(560.0, 96), 24, caldera, 1.0, power=1.5)
CX, CY, CH = 60.0, 760.0, 330.0
cone = lambda x, y, t: -20.0 + CH * max(0.0, 1.0 - math.hypot(x - CX, y - CY) / 430.0) ** 1.5 * (1.0 if math.hypot(x - CX, y - CY) > 60.0 else 0.82 + 0.18 * math.hypot(x - CX, y - CY) / 60.0) + 10.0 * K.fbm(x, y, 70.0, 3, 8.0)
K.terrain_um("DECO_caldera_cone", [(CX + 12.0 * math.cos(math.tau * i / 40), CY + 12.0 * math.sin(math.tau * i / 40)) for i in range(40)],
             [(CX + 430.0 * math.cos(math.tau * i / 40), CY + 430.0 * math.sin(math.tau * i / 40)) for i in range(40)], 16, cone, 1.0)
crater = MB()
crater.face([(CX + 50.0 * math.cos(math.tau * i / 16), CY + 50.0 * math.sin(math.tau * i / 16), CH * 0.79 - 20.0) for i in range(16)], "f2801a", hint=(0, 0, 1))
crater.build("DECO_glow_crater")
mk("MK_SMOKE_1", (CX, CY, CH * 0.8))
falls = 0
for a in (0.35, 1.2, 1.95, 2.75, 4.0, 5.3):   # falls from notches in the wall
    falls += 1
    um = K.UM()
    w = rnd.uniform(5.0, 9.0)
    prev, v = None, 0.0
    for k in range(13):
        r = 232.0 - k * 6.4
        x, y = r * math.cos(a), r * math.sin(a)
        z = caldera(x, y) + 0.8 if k < 12 else LAVA_Z - 0.5
        tx, ty = -math.sin(a) * w * (0.6 + 0.05 * k), math.cos(a) * w * (0.6 + 0.05 * k)
        cur = ((x - tx, y - ty, z), (x + tx, y + ty, z))
        if prev:
            d = math.dist(prev[0], cur[0]) / 14.0
            um.face([prev[0], prev[1], cur[1], cur[0]], [(0.0, v), (1.0, v), (1.0, v + d), (0.0, v + d)], (-math.cos(a), -math.sin(a), 0.6))
            v += d
        prev = cur
    um.build("DECO_lavaflow_fall_%d" % falls)
    if falls <= 3:
        mk("MK_SMOKE_%d" % (falls + 1), (155.0 * math.cos(a), 155.0 * math.sin(a), LAVA_Z + 1.0))
um = K.UM()   # streams down the cone
for k, da in enumerate((-0.5, 0.1, 0.55)):
    prev, v = None, 0.0
    for q in range(10):
        r = 30.0 + q * 34.0
        b = -math.pi / 2 + da + 0.12 * math.sin(q * 0.9 + k)
        x, y = CX + r * math.cos(b), CY + r * math.sin(b)
        z = cone(x, y, 0) + 1.5
        tx, ty = -math.sin(b) * (5.0 + q), math.cos(b) * (5.0 + q)
        cur = ((x - tx, y - ty, z), (x + tx, y + ty, z))
        if prev:
            um.face([prev[0], prev[1], cur[1], cur[0]], [(0.0, v), (1.0, v), (1.0, v + 2.0), (0.0, v + 2.0)], (0, -1, 0.5))
            v += 2.0
        prev = cur
um.build("DECO_lavaflow_fall_cone")

# iron cage on basalt pylons, fire bowls, a glowing band along the wall top
bars, frames, glow = K.UM(), MB(), MB()
K.boards(bars, frames, 6.0, IRON, tile=0.5, post=0.22, rail=0.16, step=4.0)
for P in (S.A, S.B):
    Q = L.offset_path(P, -1.03)
    for a, b in zip(Q, Q[1:]):
        glow.face([(a[0], a[1], S.WALL - 0.3), (b[0], b[1], S.WALL - 0.3), (b[0], b[1], S.WALL - 0.08), (a[0], a[1], S.WALL - 0.08)], HOT, hint=(a[0], a[1] * 2.2, 0))
    Q = L.offset_path(P, -0.5)
    ln = K.lengths(Q, closed=False)
    nxt = 6.0
    for i in range(len(Q)):
        if ln[i] >= nxt:
            nxt = ln[i] + 12.0
            x, y = Q[i]
            S.cylz(frames, x, y, 6.0, 6.5, 0.2, 0.55, 8, IRON)
            S.cylz(glow, x, y, 6.42, 6.53, 0.5, 0.5, 8, HOT, top=HOT2)
            glow.loft([[(x + 0.38 * math.cos(math.tau * j / 6), y + 0.38 * math.sin(math.tau * j / 6), 6.5) for j in range(6)], [(x + 0.02 * math.cos(math.tau * j / 6), y + 0.02 * math.sin(math.tau * j / 6), 7.7) for j in range(6)]], [HOT, HOT2])
for s in (-1, 1):
    x1 = s * (HX + S.GD + S.GT + 0.1)
    for y in (-7.7, 0.0, 7.7):
        S.beam(frames, (x1, y, G), (x1, y, S.GH + S.GT + 0.1), 0.26, IRON)
        S.beam(frames, (s * (HX + 0.3), y, S.GH + S.GT + 0.1), (x1, y, S.GH + S.GT + 0.1), 0.26, IRON)
bars.build("DECO_boards_bars")
frames.build("DECO_frames")

# terraces cut into the rock on both sides, the crowd with torches
stands = MB()
seats = []
for sy in (-1, 1):
    for x0, x1 in ((-(HX - 7.0), -2.0), (2.0, HX - 7.0)):
        seats += K.bleacher(stands, x0, x1, sy * (HY + 3.4), 5, lambda i, r: None if i % 8 == 7 else (BAS2 if r % 2 else BAS3), frame_col=BAS,
                            concrete="232428", nosing="5a1618", tread=0.6, seat=0.5, up=0.45, back=0.15)
        for x in (x0 - 0.6, x1 + 0.6):
            K.boulder(stands, (x, sy * (HY + 6.2), 1.2), 2.6, (BAS, BAS2, "232428"), seed=x, squash=(0.6, 1.3, 1.2), rough=0.45, sub=2)
K.shade(stands.build("DECO_stands"), 50.0)


def look(r, s):
    return CL.look(r, shirts=("18181a", "2a2a2e", "5a1618", "7a2024", "40335a", "24204f", "3a3a40"), hat=(None, "18181a", "7a2024"))


INFO["crowd"] = K.crowd(seats, rnd, look, fill=0.62, groups=6, lod=2, poses=("stand", "cheer", "wave", "clap", "cheer"), glow=glow, glow_cols=(HOT, HOT2))

# spires and boulders: on the mesa's edge and out in the lava; crystals of cooling glass
rocks = MB()
for k in range(26):
    a = math.tau * k / 26 + rnd.uniform(-0.08, 0.08)
    r = edge_r(a) - rnd.uniform(1.0, 6.0)
    x, y = r * math.cos(a), r * math.sin(a)
    if abs(x) < HX - 1 and abs(y) < HY + 12:
        continue
    K.boulder(rocks, (x, y, mesa(x, y) + 0.5), rnd.uniform(1.5, 3.4), (BAS, BAS2, "232428"), seed=k * 1.3, squash=(1, 1, rnd.uniform(0.7, 1.5)), rough=0.5, sub=2)
for k in range(22):
    a, r = rnd.uniform(0, math.tau), rnd.uniform(102.0, 148.0)
    x, y = r * math.cos(a), r * math.sin(a) * 0.85
    h = rnd.uniform(9.0, 30.0)
    K.boulder(rocks, (x, y, LAVA_Z + h * 0.35), h * 0.3, (BAS, "232428", BAS2), seed=30 + k, squash=(1.0, 1.0, 3.2), rough=0.4, sub=2, freq=1.0)
    K.boulder(rocks, (x + 2.0, y - 1.0, LAVA_Z + 0.5), h * 0.34, (BAS, "5a1618"), seed=60 + k, squash=(1.3, 1.2, 0.5), rough=0.5, sub=2)
K.shade(rocks.build("DECO_rocks"), 180.0)
crys = MB()
for k in range(18):
    a = rnd.uniform(0, math.tau)
    r = edge_r(a) - rnd.uniform(2.0, 9.0)
    x, y = r * math.cos(a), r * math.sin(a)
    if abs(x) < HX - 1 and abs(y) < HY + 12:
        continue
    z = mesa(x, y) - 0.2
    for q in range(rnd.randint(2, 4)):
        tx, ty, hh, rr = rnd.uniform(-1.3, 1.3), rnd.uniform(-1.3, 1.3), rnd.uniform(1.4, 3.6), rnd.uniform(0.25, 0.5)
        crys.loft([[(x + rr * math.cos(math.tau * j / 5), y + rr * math.sin(math.tau * j / 5), z) for j in range(5)],
                   [(x + tx * 0.8 + rr * 0.8 * math.cos(math.tau * j / 5), y + ty * 0.8 + rr * 0.8 * math.sin(math.tau * j / 5), z + hh * 0.8) for j in range(5)],
                   [(x + tx, y + ty, z + hh)] * 5], [HOT, HOT2])
crys.build("DECO_glow_crystals")
glow.build("DECO_glow_fire")

# vents on the halfway line: a scorched ring flush with the floor round a hot core
for k, y in enumerate((HY - 10.5, -(HY - 10.5))):
    mb, vg = MB(), MB()
    n = 16
    ring_o = [(2.9 * math.cos(math.tau * i / n), 2.9 * math.sin(math.tau * i / n), 0.03) for i in range(n)]
    ring_i = [(2.1 * math.cos(math.tau * i / n), 2.1 * math.sin(math.tau * i / n), 0.03) for i in range(n)]
    for i in range(n):
        j = (i + 1) % n
        mb.face([ring_i[i], ring_i[j], ring_o[j], ring_o[i]], BAS if i % 2 else "29292e", hint=(0, 0, 1))
    vg.face(ring_i, HOT, hint=(0, 0, 1))
    vg.face([(1.1 * math.cos(math.tau * i / 8), 1.1 * math.sin(math.tau * i / 8), 0.05) for i in range(8)], HOT2, hint=(0, 0, 1))
    mb.build("DECO_vent_%d" % (k + 1), loc=(0, y, 0))
    vg.build("DECO_vent_glow_%d" % (k + 1), loc=(0, y, 0))
    mk("MK_VENT_%d" % (k + 1), (0, y, 0))

lights = [(sx * (HX + 47.0), sy * (HY + 38.0), LAVA_Z + 3.5) for sx in (-1, 1) for sy in (-1, 1)] + [(0, HY + 46.0, LAVA_Z + 3.5), (0, -(HY + 46.0), LAVA_Z + 3.5)]
S.finish("Volcano", INFO, lights)
